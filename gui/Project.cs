using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace VectorKai.Ui
{
    // VKP 1. Rutas fijas del paquete, sin extraer nombres proporcionados por el proyecto.
    internal sealed class ProjectFile : IDisposable
    {
        const int MaxFile=128*1024*1024,MaxTotal=256*1024*1024;
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        internal readonly List<RoundState> Rounds=new List<RoundState>();
        internal int Active,Mode;
        internal float Zoom;
        internal string Source;
        internal Bitmap Image;
        internal SvgPreview Vector;
        internal bool Keep;
        public void Dispose(){
            if(Image!=null)Image.Dispose();
            if(Vector!=null)Vector.Dispose();
            if(Keep)return;
            Remove(Source);
            foreach(var r in Rounds)Remove(r.SvgPath);
        }
        static void Remove(string path){
            try{if(path!=null)File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static void Require(bool ok){if(!ok)throw new InvalidDataException(Idioma.T("Proyecto dañado o incompatible."));}
        static string Entry(int i){return "versions/"+i+".svg";}
        static string Contents(RoundState r,RoundState selected,VectorCanvas canvas){
            if(r==selected)return canvas.Vector.FullSvg(r.SvgPath);
            using(var svg=SvgPreview.Read(r.SvgPath,()=>false)){
                svg.Hidden=r.Hidden;svg.Attach(r.Edits);return svg.FullSvg(r.SvgPath);
            }
        }
        static void Add(ZipArchive archive,string name,byte[] data,ref long remaining){
            Require(data.Length>0 && data.Length<=MaxFile && (remaining-=data.Length)>=0);
            using(var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open())stream.Write(data,0,data.Length);
        }
        internal static void Write(string path,List<RoundState> versions,RoundState active,VectorCanvas canvas){
            var tmp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
            var xml=new XElement("VectorKai",new XAttribute("version",1),new XAttribute("active",versions.IndexOf(active)),
                new XAttribute("mode",canvas.Mode),new XAttribute("zoom",canvas.Zoom));
            try{
                long budget=MaxTotal;
                using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var archive=new ZipArchive(output,ZipArchiveMode.Create)){
                    using(var data=new MemoryStream()){
                        Require((long)canvas.Original.Width*canvas.Original.Height<=64000000);
                        canvas.Original.Save(data,ImageFormat.Png);
                        Add(archive,"source.png",data.ToArray(),ref budget);
                    }
                    for(int i=0;i<versions.Count;i++){
                        var r=versions[i];
                        var child=Settings(r);
                        foreach(var id in r.Hidden)child.Add(new XElement("hide",new XAttribute("id",id)));
                        Parse(child);
                        xml.Add(child);
                        string svg=Contents(r,active,canvas);
                        ValidateSvg(svg);
                        Add(archive,Entry(i),Utf8.GetBytes(svg),ref budget);
                    }
                    byte[] manifest=Utf8.GetBytes(xml.ToString());
                    Require(manifest.Length<=4194304);
                    Add(archive,"project.xml",manifest,ref budget);
                }
                if(File.Exists(path))File.Replace(tmp,path,null);
                else File.Move(tmp,path);
            }finally{Remove(tmp);}
        }
        static int Int(XElement e,string key,int max,int min=0){
            int value=(int)e.Attribute(key);
            Require(value>=min && value<=max);return value;
        }
        static double Real(XElement e,string key,double min,double max){
            double value=(double)e.Attribute(key);
            Require(value>=min && value<=max);return value;
        }
        internal static XElement Settings(RoundState r){
            return new XElement("round",new XAttribute("summary",r.Summary??""),
                            new XAttribute("ai",r.Ai),new XAttribute("auto",r.Automatic),new XAttribute("editable",r.Editable),
                            new XAttribute("preset",r.Preset),new XAttribute("layout",r.Layout),new XAttribute("fit",r.Fit),
                            new XAttribute("scheme",r.Scheme),new XAttribute("background",r.Background),new XAttribute("palette",r.Palette),
                            new XAttribute("colors",r.Colors),new XAttribute("threshold",r.Threshold),new XAttribute("speckle",r.Speckle),
                            new XAttribute("epsilon",r.Epsilon),new XAttribute("smooth",r.Smooth),new XAttribute("precision",r.Precision),
                            new XAttribute("levels",r.Levels),new XAttribute("binary",r.Binary));
        }
        internal static RoundState Parse(XElement e){
            var r=new RoundState{
                Ai=(bool)e.Attribute("ai"),Automatic=(bool)e.Attribute("auto"),Editable=(bool)e.Attribute("editable"),
                Preset=Int(e,"preset",4),Layout=Int(e,"layout",1),Fit=Int(e,"fit",2),Scheme=Int(e,"scheme",2),
                Background=Int(e,"background",1),Palette=Int(e,"palette",1),Colors=Int(e,"colors",64),
                Threshold=Real(e,"threshold",.005,.30),Speckle=Int(e,"speckle",64),Epsilon=Real(e,"epsilon",0,5),
                Smooth=Int(e,"smooth",4),Precision=Int(e,"precision",6),Levels=Int(e,"levels",6,1),Binary=Int(e,"binary",255),
                Summary=(string)e.Attribute("summary")
            };
            Require(r.Summary!=null && r.Summary.Length<512 && r.Summary.IndexOfAny(new[]{'\r','\n'})<0);
            foreach(var hide in e.Elements()){
                string id=(string)hide.Attribute("id");
                Require(hide.Name=="hide" && id!=null && r.Hidden.Add(id));
            }
            r.SavedHidden.UnionWith(r.Hidden);return r;
        }
        static byte[] Get(ZipArchive archive,string name,int limit){
            var entry=archive.GetEntry(name);
            Require(entry!=null && entry.Length>0 && entry.Length<=limit);
            var b=new byte[(int)entry.Length];
            using(var src=entry.Open()){
                int at=0;
                while(at<b.Length){
                    int n=src.Read(b,at,b.Length-at);Require(n>0);at+=n;
                }
                Require(src.ReadByte()==-1);
            }
            return b;
        }
        static int BigEndian(byte[] b,int i){return (b[i]<<24)|(b[i+1]<<16)|(b[i+2]<<8)|b[i+3];}
        static XmlReader Reader(string text){
            return XmlReader.Create(new StringReader(text),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
        }
        internal static ProjectFile Read(string path,string folder){
            var file=new ProjectFile();
            try{
                string prefix=Path.Combine(folder,Guid.NewGuid().ToString("N"));
                using(var input=File.OpenRead(path)){
                    Require(input.Length<=MaxTotal+1048576);
                    using(var archive=new ZipArchive(input,ZipArchiveMode.Read)){
                        Require(archive.Entries.Count>=3 && archive.Entries.Count<=14);
                        long budget=MaxTotal;
                        foreach(var e in archive.Entries)Require(e.Length<=MaxFile && (budget-=e.Length)>=0);
                        XElement root;
                        string manifest=Utf8.GetString(Get(archive,"project.xml",4194304));
                        using(var check=Reader(manifest))while(check.Read())Require(check.Depth<=3);
                        using(var reader=Reader(manifest))root=XElement.Load(reader);
                        Require(root.Name=="VectorKai" && Int(root,"version",1)==1);
                        file.Active=Int(root,"active",archive.Entries.Count-3);
                        file.Mode=Int(root,"mode",2);file.Zoom=(float)Real(root,"zoom",.25,24);
                        byte[] png=Get(archive,"source.png",MaxFile);
                        Require(png.Length>32 && BigEndian(png,0)==unchecked((int)0x89504e47) && BigEndian(png,4)==0x0d0a1a0a && BigEndian(png,12)==0x49484452);
                        int w=BigEndian(png,16),h=BigEndian(png,20);
                        Require(w>0 && h>0 && (long)w*h<=64000000);
                        file.Source=prefix+".png";File.WriteAllBytes(file.Source,png);
                        using(var src=new MemoryStream(png))using(var image=new Bitmap(src)){
                            Require(image.Width==w && image.Height==h);
                            file.Image=new Bitmap(image);
                        }
                        foreach(var node in root.Elements()){
                            int i=file.Rounds.Count;
                            Require(i<12 && node.Name=="round");
                            var r=Parse(node);
                            byte[] data=Get(archive,Entry(i),MaxFile);
                            ValidateSvg(Utf8.GetString(data));
                            r.SvgPath=prefix+"-"+i+".svg";file.Rounds.Add(r);
                            File.WriteAllBytes(r.SvgPath,data);
                            var svg=SvgPreview.Read(r.SvgPath,()=>false);
                            try{
                                var ids=new HashSet<string>();
                                foreach(var layer in svg.Layers)ids.Add(layer.Id);
                                Require(svg.Width<=100000 && svg.Height<=100000 && r.Hidden.IsSubsetOf(ids));
                                if(i==file.Active){svg.Hidden=r.Hidden;file.Vector=svg;}
                            }finally{if(file.Vector!=svg)svg.Dispose();}
                        }
                        Require(file.Vector!=null && file.Rounds.Count+2==archive.Entries.Count);
                    }
                }
                return file;
            }catch{file.Dispose();throw;}
        }
        static readonly HashSet<string> Attrs=new HashSet<string>(
            ("xmlns xmlns:inkscape viewBox width height id inkscape:label inkscape:groupmode data-color data-role data-shapes data-name data-lock data-mixed data-ocr data-art data-font data-bold "+
            "fill fill-rule stroke stroke-width stroke-linejoin x y x1 x2 y1 y2 opacity cx cy r rx ry d points transform gradientUnits offset stop-color stop-opacity").Split(' '));
        static readonly Regex ColorHex=new Regex(@"\A#[a-fA-F0-9]{6}\z");
        static readonly Regex Identifier=new Regex(@"\A[A-Za-z0-9_-]{1,128}\z");
        static void ValidateSvg(string text){
            var ids=new HashSet<string>();var paints=new HashSet<string>();
            int shapes=0;bool mixed=false;string groupFill=null;
            var parents=new string[4];int stops=0;float last=0;
            using(var x=Reader(text))while(x.Read()){
                if(x.NodeType==XmlNodeType.EndElement){
                    if(x.Name=="linearGradient" || x.Name=="radialGradient")Require(stops>=2 && last==1);
                    continue;
                }
                if(x.NodeType==XmlNodeType.Whitespace)continue;
                Require(x.NodeType==XmlNodeType.Element && x.Depth<4 && x.NamespaceURI=="http://www.w3.org/2000/svg");
                string tag=x.Name,parent=x.Depth==0?"":parents[x.Depth-1];
                parents[x.Depth]=tag;
                switch(tag){
                    case "svg":Require(x.Depth==0);break;
                    case "defs":Require(parent=="svg");break;
                    case "g":
                        Require(parent=="svg" && !x.IsEmptyElement && x["id"]!=null && x["inkscape:label"]!=null && x["data-color"]!=null);
                        mixed=x["data-mixed"]=="1";groupFill=null;break;
                    case "radialGradient":case "linearGradient":
                        Require(parent=="defs" && !x.IsEmptyElement && x["id"]!=null);
                        paints.Add("url(#"+x["id"]+")");stops=0;last=0;break;
                    case "stop":
                        Require(parent=="radialGradient" || parent=="linearGradient");
                        float offset=XmlConvert.ToSingle(x["offset"]);
                        Require((stops==0?offset==0:offset>last) && offset<=1 && ++stops<=256);
                        last=offset;break;
                    case "circle":case "rect":case "polygon":case "ellipse":case "path":
                        Require((parent=="svg" || parent=="g") && x["fill"]!=null && ++shapes<=500000);
                        if(x["fill"]=="none")Require(tag=="path" && x["stroke"]!=null && x["stroke-width"]!=null &&
                            XmlConvert.ToSingle(x["stroke-width"])>0);
                        if(parent=="g" && !mixed){
                            string fill=x["fill"];
                            if(groupFill!=null && (fill.StartsWith("url(") || groupFill.StartsWith("url(")))Require(groupFill==fill);
                            groupFill=fill;
                        }
                        break;
                    default:throw new InvalidDataException("SVG");
                }
                while(x.MoveToNextAttribute()){
                    Require(Attrs.Contains(x.Name));
                    switch(x.Name){
                        case "id":Require(Identifier.IsMatch(x.Value) && ids.Add(x.Value));break;
                        case "fill":Require(ColorHex.IsMatch(x.Value) || paints.Contains(x.Value) || (tag=="path" && x.Value=="none"));break;
                        case "stroke":case "stop-color":case "data-color":Require(ColorHex.IsMatch(x.Value));break;
                        case "xmlns:inkscape":Require(x.Value=="http://www.inkscape.org/namespaces/inkscape");break;
                        case "data-font":Require(tag=="g" && x.Value.Length>0 && x.Value.Length<=128 && !x.Value.Contains("\n") && !x.Value.Contains("\r"));break;
                        case "data-bold":Require(tag=="g" && (x.Value=="0" || x.Value=="1"));break;
                        case "data-art":Require(tag=="g" && x.Value=="1");break;
                        case "data-ocr":Require(tag=="g" && x.Value.Length<=256 && !x.Value.Contains("\n") && !x.Value.Contains("\r"));break;
                        case "inkscape:label":Require(x.Value.Length<=256);break;
                        case "stroke-width":float width=XmlConvert.ToSingle(x.Value);Require(width>=0 && width<=1000);break;
                        case "stop-opacity":case "opacity":float alpha=XmlConvert.ToSingle(x.Value);Require(alpha>=0 && alpha<=1);break;
                    }
                }
                x.MoveToElement();
            }
        }
    }
}