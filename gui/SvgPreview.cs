// Lee el subconjunto de SVG emitido por el motor local. Conserva las curvas al ampliar.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Xml;
using KaiEngire_for_vector;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview : IDisposable
    {
        private sealed class Shape : Primitive {
            public Layer Group;
            public Color SourceFill;
            public int Edits;
        }
        Renderer<Shape> _renderer;
        Renderer<Shape> Engine {
            get{return _renderer??(_renderer=new Renderer<Shape>(_shapes,new SizeF(Width,Height)));}
        }
        internal int RenderCandidates {get{return Engine.LastCandidates;}}
        bool DisplayShape(int i){return _shapes[i].Group==null || !Hidden.Contains(_shapes[i].Group.Id);}
        public sealed class Layer {
            public string Name, Hex, Count, Id, SourceName, SourceHex, Transcript, Typeface;
            public bool Heavy,Artistic;
            public Color First, Last;
            public bool Gradient,Locked,Mixed,Custom;
            public int Percent=100;
            public Color[] Colors;
            public float[] Offsets;
            public bool Radial;
            public int Changes;
        }
        private readonly List<Shape> _shapes = new List<Shape>();
        public readonly List<Layer> Layers = new List<Layer>();
        public readonly List<Color> Palette = new List<Color>();
        public HashSet<string> Hidden = new HashSet<string>();
        public float Width, Height;
        public int Count { get { return _shapes.Count; } }

        public void Dispose()
        {
            foreach(var shape in _shapes) shape.Path.Dispose();
            _shapes.Clear();_renderer=null;
        }
        private string _sourcePath,_baseXml;
        public static SvgPreview Read(string path, Func<bool> stale,string markup=null)
        {
            var svg = new SvgPreview{_sourcePath=path,_baseXml=markup};
            var palette = new HashSet<int>();
            var gradients=new Dictionary<string,Gradient>();
            Gradient current=null;
            Layer group=null;
            try {
                var settings = new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null };
                using (var xml=markup==null?XmlReader.Create(path,settings):XmlReader.Create(new StringReader(markup),settings)) {
                    while(xml.Read()) {
                        if(stale()) throw new OperationCanceledException();
                        if(xml.NodeType==XmlNodeType.EndElement && xml.LocalName=="g") group=null;
                        if(xml.NodeType != XmlNodeType.Element) continue;
                        string tag = xml.LocalName;
                        if(tag == "svg") {
                            svg.Width = F(xml["width"]); svg.Height = F(xml["height"]);
                        } else if(tag=="linearGradient" || tag=="radialGradient") {
                            current=new Gradient {Radial=tag=="radialGradient",Id=xml["id"]};
                            if(current.Radial)current.Center=new PointF(Fraction(xml["cx"]),Fraction(xml["cy"]));
                            if(!current.Radial) {
                                current.Start=new PointF(F(xml["x1"]),F(xml["y1"]));
                                current.End=new PointF(F(xml["x2"]),F(xml["y2"]));
                            }
                            gradients.Add("url(#"+xml["id"]+")",current);
                        } else if(tag=="stop" && current!=null) {
                            var stop=ColorTranslator.FromHtml(xml["stop-color"]);
                            stop=Color.FromArgb((int)Math.Round(255*F(xml["stop-opacity"])),stop);
                            current.Stops.Add(stop); current.Offsets.Add(Fraction(xml["offset"]));
                        } else if(tag == "g") {
                            group=new Layer { Name=xml["inkscape:label"], Hex=xml["data-color"], Id=xml["id"], Count=xml["data-shapes"] };
                            group.Transcript=xml["data-ocr"];group.Artistic=xml["data-art"]=="1";
                            group.Typeface=xml["data-font"];group.Heavy=xml["data-bold"]=="1";
                            group.Custom=xml["data-name"]=="1";group.Locked=xml["data-lock"]=="1";group.Mixed=xml["data-mixed"]=="1";
                            group.SourceName=group.Name;group.SourceHex=group.Hex;
                            group.First=ColorTranslator.FromHtml(group.Hex);
                            group.Colors=new[]{group.First};
                            svg.Layers.Add(group);
                        } else if(tag=="path" || tag=="circle" || tag=="ellipse" || tag=="rect" || tag=="polygon") {
                            Gradient paint;
                            bool strokeOnly=xml["fill"]=="none";
                            if(strokeOnly && (tag!="path" || xml["stroke"]==null || !(F(xml["stroke-width"])>0)))throw new InvalidDataException("SVG");
                            var color = gradients.TryGetValue(xml["fill"],out paint) ? paint.Inner : ColorTranslator.FromHtml(xml[strokeOnly?"stroke":"fill"]);
                            if(paint!=null)foreach(var stop in paint.Stops)
                                if(stop.A>0 && palette.Add(stop.ToArgb()))svg.Palette.Add(stop);
                            if(palette.Add(color.ToArgb())) svg.Palette.Add(color);
                            var gp = new GraphicsPath(FillMode.Alternate);
                            try {
                                string tr=xml["transform"];
                                var matrixValues=ReadMatrix(ref tr);
                                if(tag=="path") AppendPath(gp,xml["d"],stale);
                                else if(tag=="rect") gp.AddRectangle(new RectangleF(F(xml["x"]),F(xml["y"]),F(xml["width"]),F(xml["height"])));
                                else if(tag=="polygon") {
                                    var points=new List<PointF>();
                                    foreach(var token in xml["points"].Split(' ')) {
                                        var coord=token.Split(',');
                                        points.Add(new PointF(F(coord[0]),F(coord[1])));
                                    }
                                    gp.AddPolygon(points.ToArray());
                                }
                                else {
                                    float x=F(xml["cx"]), y=F(xml["cy"]);
                                    float rx=F(xml[tag=="circle" ? "r":"rx"]), ry=F(xml[tag=="circle" ? "r":"ry"]);
                                    gp.AddEllipse(x-rx,y-ry,2*rx,2*ry);
                                    if(!string.IsNullOrEmpty(tr) && tr.StartsWith("rotate(")) {
                                        using(var matrix=new Matrix()) {
                                            matrix.RotateAt(F(tr.Substring(7,tr.IndexOf(' ')-7)),new PointF(x,y));
                                            gp.Transform(matrix);
                                        }
                                    }
                                }
                                if(gp.PointCount<2)throw new InvalidDataException("SVG");
                                if(matrixValues!=null)using(var matrix=MatrixOf(matrixValues))if(!matrix.IsInvertible)throw new InvalidDataException("SVG");
                                float opacity=xml["opacity"]==null?1:F(xml["opacity"]);
                                if(!(opacity>=0 && opacity<=1))throw new InvalidDataException("Opacity");
                                if(group!=null)group.Percent=(int)Math.Round(100*opacity);
                                if(group!=null && paint!=null && !group.Mixed) {
                                    group.Gradient=true;group.First=paint.Inner;group.Last=paint.Outer;
                                    group.Colors=paint.Stops.ToArray();group.Offsets=paint.Offsets.ToArray();group.Radial=paint.Radial;
                                }
                                svg._shapes.Add(new Shape { Group=group,Path=gp, Opacity=opacity, Fill=color, SourceFill=color, Paint=paint, World=matrixValues,
                                    StrokeOnly=strokeOnly,Stroke=xml["stroke-width"] == null ? 0 : F(xml["stroke-width"]) });
                                Rebound(svg._shapes[svg.Count-1]);
                            } catch { gp.Dispose(); throw; }
                        }
                    }
                }
                if(!(svg.Width>0 && svg.Height>0)) throw new InvalidDataException("El SVG no tiene dimensiones válidas.");
                return svg;
            } catch { svg.Dispose(); throw; }
        }
        // El SVG temporal permanece intacto. Así se pueden reactivar las capas de la versión.
        public string VisibleSvg(string path){return Serialize(path,true);}
        internal string FullSvg(string path){return Serialize(path,false);}
        private string Serialize(string path,bool filter)
        {
            if((!filter || Hidden.Count==0) && !Edited)return File.ReadAllText(path,System.Text.Encoding.UTF8);
            var doc=new XmlDocument {XmlResolver=null,PreserveWhitespace=true};
            if(_baseXml!=null)doc.LoadXml(_baseXml);
            else using(var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))doc.Load(reader);
            if(Edited)WriteChanges(doc);
            if(!filter || Hidden.Count==0)return doc.OuterXml;
            var used=new HashSet<string>();
            var remove=new List<XmlElement>();
            foreach(XmlElement group in doc.GetElementsByTagName("g")) {
                if(Hidden.Contains(group.GetAttribute("id")))remove.Add(group);
                else foreach(XmlNode n in group.ChildNodes) {
                    var el=n as XmlElement;
                    if(el!=null)used.Add(el.GetAttribute("fill"));
                }
            }
            foreach(XmlElement defs in doc.GetElementsByTagName("defs"))
                foreach(XmlNode n in defs.ChildNodes) {
                    var grad=n as XmlElement;
                    if(grad!=null && !used.Contains("url(#"+grad.GetAttribute("id")+")"))remove.Add(grad);
                }
            foreach(var item in remove)item.ParentNode.RemoveChild(item);
            return doc.OuterXml;
        }
        public void Draw(Graphics g, RectangleF dest,bool outline=false)
        {
            Engine.Draw(g,dest,DisplayShape,outline);
        }
        public void ExportPng(string file,int multiplier=0)
        {
            Engine.ExportPng(file,DisplayShape,multiplier);
        }
        private static float Fraction(string value) {return value.EndsWith("%")?F(value.TrimEnd('%'))/100f:F(value);}
        private static float F(string value) {
            float x=float.Parse(value,CultureInfo.InvariantCulture);
            if(!(Math.Abs(x)<=10000000))throw new InvalidDataException("SVG");
            return x;
        }
        private static float Number(string s,ref int i)
        {
            while (i<s.Length && s[i]==' ') i++;
            bool neg = i<s.Length && s[i]=='-';
            if(neg) i++;
            int start=i;
            double v=0;
            while(i<s.Length && s[i]>='0' && s[i]<='9') v=v*10+(s[i++]-'0');
            if(start==i) throw new FormatException("Coordenada inválida.");
            if(i<s.Length && s[i]=='.') {
                i++; double d=0.1;
                while(i<s.Length && s[i]>='0' && s[i]<='9') { v+=(s[i++]-'0')*d; d*=0.1; }
            }
            if(v>10000000)throw new InvalidDataException("SVG");
            return (float)(neg ? -v : v);
        }
        private static PointF ReadPoint(string s,ref int i) { return new PointF(Number(s,ref i),Number(s,ref i)); }
        private static void AppendPath(GraphicsPath gp,string d,Func<bool> stale)
        {
            PointF cur=PointF.Empty;
            int i=0,commands=0;
            while(i<d.Length) {
                if((++commands & 1023)==0 && stale()) throw new OperationCanceledException();
                switch(d[i++]) {
                    case 'M': gp.StartFigure(); cur=ReadPoint(d,ref i); break;
                    case 'L':
                        var p=ReadPoint(d,ref i); gp.AddLine(cur,p); cur=p; break;
                    case 'C':
                        var a=ReadPoint(d,ref i); var b=ReadPoint(d,ref i); var c=ReadPoint(d,ref i);
                        gp.AddBezier(cur,a,b,c); cur=c; break;
                    case 'Z': gp.CloseFigure(); break;
                    default: throw new FormatException("Comando de trazado desconocido.");
                }
            }
        }
    }
}
