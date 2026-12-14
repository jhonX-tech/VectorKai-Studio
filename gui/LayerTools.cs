using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;
using System.Xml;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        // Sólo los cambios de estructura necesitan un SVG de referencia nuevo.
        static byte[] Pack(string text){
            using(var data=new MemoryStream()){
                using(var stream=new DeflateStream(data,CompressionLevel.Fastest,true))
                using(var writer=new StreamWriter(stream,new UTF8Encoding(false)))writer.Write(text);
                return data.ToArray();
            }
        }
        static string Expand(byte[] bytes){
            using(var data=new MemoryStream(bytes))
            using(var stream=new DeflateStream(data,CompressionMode.Decompress))
            using(var reader=new StreamReader(stream))return reader.ReadToEnd();
        }
        void RestoreStructure(){
            int start=History.Position;
            while(start>0 && History.Entries[start-1].Snapshot==null)start--;
            if(start!=0 || _baseXml!=null){
                string xml=start==0?null:Expand(History.Entries[start-1].Snapshot);
                using(var next=Read(_sourcePath,()=>false,xml)){
                    foreach(var shape in _shapes)shape.Path.Dispose();
                    _renderer=null;_shapes.Clear();_shapes.AddRange(next._shapes);next._shapes.Clear();
                    Layers.Clear();Layers.AddRange(next.Layers);
                    Palette.Clear();Palette.AddRange(next.Palette);_baseXml=xml;
                }
            }
            for(int i=start;i<History.Position;i++)Apply(History.Entries[i],true);
            RefreshPalette();
        }
        internal void CommitDocument(XmlDocument doc){
            string after=doc.OuterXml;
            var removed=new HashSet<string>(Hidden);
            using(var check=Read(_sourcePath,()=>false,after)){
                foreach(var layer in check.Layers)removed.Remove(layer.Id);
            }
            var ids=new string[removed.Count];removed.CopyTo(ids);
            Commit(new Change{Snapshot=Pack(after),RemovedHidden=ids});
        }
        static void CopyPaint(XmlDocument doc,XmlElement clone){
            var defs=new Dictionary<string,XmlElement>();
            foreach(XmlElement el in doc.GetElementsByTagName("*")){
                if(el.LocalName=="linearGradient" || el.LocalName=="radialGradient")defs["url(#"+el.GetAttribute("id")+")"]=el;
            }
            foreach(XmlNode node in clone.ChildNodes){
                var child=node as XmlElement;if(child==null)continue;
                if(child.HasAttribute("id"))child.SetAttribute("id","shape-"+Guid.NewGuid().ToString("N"));
                XmlElement def;
                if(!defs.TryGetValue(child.GetAttribute("fill"),out def))continue;
                var copy=(XmlElement)def.CloneNode(true);
                string id="grad-"+Guid.NewGuid().ToString("N");
                copy.SetAttribute("id",id);def.ParentNode.AppendChild(copy);child.SetAttribute("fill","url(#"+id+")");
            }
        }
        static void CleanPaint(XmlDocument doc){
            var paints=new HashSet<string>();
            foreach(XmlElement el in doc.GetElementsByTagName("*"))if(el.HasAttribute("fill"))paints.Add(el.GetAttribute("fill"));
            var unused=new List<XmlElement>();
            foreach(XmlElement defs in doc.GetElementsByTagName("defs"))foreach(XmlNode child in defs.ChildNodes){
                var el=child as XmlElement;
                if(el!=null && !paints.Contains("url(#"+el.GetAttribute("id")+")"))unused.Add(el);
            }
            foreach(var el in unused)el.ParentNode.RemoveChild(el);
        }
        internal string ChangeLayers(string op,string[] ids,int target,string value){
            var doc=new XmlDocument{XmlResolver=null};
            doc.LoadXml(FullSvg(_sourcePath));
            var wanted=new HashSet<string>(ids);
            var selected=new List<XmlElement>();
            var layers=new List<XmlElement>();
            foreach(XmlElement el in doc.GetElementsByTagName("g")){
                layers.Add(el);
                if(wanted.Contains(el.GetAttribute("id")))selected.Add(el);
            }
            if(op=="all" || op=="simplify"){
                int removed=OptimizePaths(doc,op=="all"?null:wanted,Hidden,float.Parse(value,CultureInfo.InvariantCulture));
                if(removed>0)CommitDocument(doc);
                return removed.ToString();
            }
            if(selected.Count==0 || selected.Count!=wanted.Count)return null;
            bool locked=selected.Exists(x=>x.GetAttribute("data-lock")=="1");
            if(locked && op!="lock")return null;
            XmlElement top=selected[selected.Count-1];
            var root=doc.DocumentElement;
            string id=top.GetAttribute("id");
            switch(op){
                case "up":case "down":case "move":
                    int index=layers.IndexOf(top);
                    if(op!="move")target=index+(op=="up"?1:-1);
                    if(selected.Count!=1 || target<0 || target>=layers.Count || index==target)return null;
                    if(target>index)root.InsertAfter(top,layers[target]);else root.InsertBefore(top,layers[target]);
                    break;
                case "rename":
                    if(selected.Count!=1 || string.IsNullOrWhiteSpace(value) || value.Length>96 || top.GetAttribute("inkscape:label")==value.Trim())return null;
                    top.SetAttribute("data-name","1");top.SetAttribute("inkscape:label",value.Trim());break;
                case "lock":
                    foreach(var group in selected)group.SetAttribute("data-lock",locked?"0":"1");
                    break;
                case "opacity":
                    int percent=int.Parse(value,CultureInfo.InvariantCulture);
                    if(percent<0 || percent>100)return null;
                    foreach(var group in selected)foreach(XmlNode node in group.ChildNodes){
                        var shape=node as XmlElement;
                        if(shape!=null)shape.SetAttribute("opacity",(percent/100.0).ToString("0.##",CultureInfo.InvariantCulture));
                    }
                    break;
                case "duplicate":
                    foreach(var group in selected){
                        var clone=(XmlElement)group.CloneNode(true);
                        id="layer-"+Guid.NewGuid().ToString("N");
                        clone.SetAttribute("id",id);clone.SetAttribute("data-name","1");
                        string name=group.GetAttribute("inkscape:label")+" · "+Idioma.T("Copia");
                        clone.SetAttribute("inkscape:label",name.Length<=96?name:Idioma.T("Copia"));
                        CopyPaint(doc,clone);root.InsertAfter(clone,top);top=clone;
                    }
                    break;
                case "marktext":
                    if(string.IsNullOrWhiteSpace(value) || value.Length>256 || !CanMarkText(ids))return null;
                    value=XmlConvert.VerifyXmlChars(value.Trim());
                    if(selected.Count==1 && value==top.GetAttribute("data-ocr"))return null;
                    goto case "merge";
                case "merge":
                    if((op=="merge" && selected.Count<2) || selected.Exists(x=>Hidden.Contains(x.GetAttribute("id"))))return null;
                    // Reunir las figuras en el orden de pintura, sin rasterizar ni combinar sus rellenos.
                    var content=doc.CreateDocumentFragment();int count=0;
                    foreach(var group in selected){
                        while(group.FirstChild!=null){if(group.FirstChild is XmlElement)count++;content.AppendChild(group.FirstChild);}
                        if(group!=top)root.RemoveChild(group);
                    }
                    top.AppendChild(content);
                    top.SetAttribute("data-shapes",count.ToString());top.SetAttribute("data-name","1");
                    if(op=="marktext"){
                        top.SetAttribute("data-ocr",value);top.SetAttribute("inkscape:label",TextLabel(value));
                    }else{
                        top.RemoveAttribute("data-art");top.RemoveAttribute("data-ocr");top.RemoveAttribute("data-font");top.RemoveAttribute("data-bold");top.SetAttribute("data-mixed","1");
                        top.SetAttribute("inkscape:label",Idioma.T("Grupo")+" · "+count);
                    }
                    break;
                case "delete":
                    if(selected.Count>=layers.Count)return null;
                    foreach(var group in selected)root.RemoveChild(group);
                    CleanPaint(doc);id="";break;
                default:return null;
            }
            CommitDocument(doc);return id;
        }
    }
    internal sealed partial class VectorKaiController
    {
        internal void LayerCommand(string op,string[] ids,int target){
            if(_ready==null || !_canvas.CanEdit || !_canvas.PenReady())return;
            var svg=_canvas.Vector;
            var layer=svg.Layers.FindLast(l=>Array.IndexOf(ids,l.Id)>=0);
            if(layer==null && op!="all")return;
            if(op!="lock" && op!="all" && svg.Layers.Exists(l=>l.Locked && Array.IndexOf(ids,l.Id)>=0)){
                _status.Text="Capa bloqueada";return;
            }
            if(op=="delete" && ids.Length>=svg.Layers.Count){_status.Text="Conserva al menos una capa.";return;}
            if(op=="merge" && (ids.Length<2 || _ready.Hidden.Overlaps(ids))){_status.Text="Selecciona dos o más capas visibles con Ctrl.";return;}
            string value="";
            if(op=="marktext")value=AskValue("Texto de la selección",ids.Length==1?layer.Transcript??"":"",-1);
            if(op=="rename")value=AskValue("Nombre de la capa",layer.Name,-1);
            if(op=="opacity")value=AskValue("Opacidad de las figuras (%)",layer.Percent.ToString(),0);
            bool optimize=op=="all" || op=="simplify";
            if(optimize)value=AskValue("Tolerancia de nodos (px)","0.25",2);
            if(value==null)return;
            try{
                _canvas.Tool(0);
                string result=svg.ChangeLayers(op,ids,target,value);
                if(result==null)return;
                if(result!="0"){
                    _canvas.FinishEdit();
                    if(!optimize)Shell.Layers.FocusLayer(result);
                }
                if(optimize)_status.Text=Idioma.Format("Nodos eliminados · {0}",result);
            }catch(Exception ex){_status.Text=ex.Message;}
        }
        string AskValue(string title,string initial,int decimals){
            using(var box=new Form{Text=Idioma.T(title),Font=Theme.Body,BackColor=Theme.Panel,ForeColor=Theme.Text,
                StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog,
                ClientSize=new Size(392,156),MinimizeBox=false,MaximizeBox=false}){
                var label=new Label{Text=Idioma.T(title),Font=Theme.BodyBold,AutoSize=true,Location=new Point(20,15)};
                var text=new TextBox{Text=initial,MaxLength=title=="Texto de la selección"?256:96};
                var number=new NumericUpDown{DecimalPlaces=Math.Max(0,decimals),Maximum=decimals==2?2:100,
                    Minimum=decimals==2?.01M:0,Increment=decimals==2?.05M:1};
                if(decimals>=0)number.Value=decimal.Parse(initial,CultureInfo.InvariantCulture);
                Control input=decimals<0?(Control)text:number;
                input.SetBounds(21,47,350,34);input.BackColor=Theme.Panel2;input.ForeColor=Theme.Text;
                var ok=new FlatButton("Aplicar",true){Bounds=new Rectangle(249,95,122,42)};
                var cancel=new FlatButton("Cancelar",false){Bounds=new Rectangle(114,95,123,42)};
                ok.Click+=delegate{box.DialogResult=DialogResult.OK;};cancel.Click+=delegate{box.DialogResult=DialogResult.Cancel;};
                box.KeyPreview=true;box.KeyDown+=delegate(object sender,KeyEventArgs e){
                    if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Escape){
                        e.SuppressKeyPress=true;box.DialogResult=e.KeyCode==Keys.Enter?DialogResult.OK:DialogResult.Cancel;
                    }
                };
                box.Controls.AddRange(new Control[]{label,input,ok,cancel});
                if(decimals<0)number.Dispose();else text.Dispose();
                if(box.ShowDialog(Shell)!=DialogResult.OK)return null;
                return decimals<0?text.Text:number.Value.ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}
