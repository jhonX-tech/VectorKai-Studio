using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Xml;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        internal bool CanMarkText(string[] ids){
            var selected=new HashSet<string>(ids);
            bool found=false;int ink=0;float opacity=0;
            var bounds=RectangleF.Empty;
            var inBetween=new List<RectangleF>();
            foreach(var p in _shapes){
                if(p.Group==null || !selected.Contains(p.Group.Id)){
                    if(found)inBetween.Add(p.WorldBounds);
                    continue;
                }
                if(p.StrokeOnly || p.Group.Locked || p.Group.Mixed || Hidden.Contains(p.Group.Id) || p.Paint!=null || p.World!=null)return false;
                if(found && (ink!=p.Fill.ToArgb() || opacity!=p.Opacity))return false;
                if(inBetween.Exists(r=>r.IntersectsWith(bounds)))return false;
                bounds=found?RectangleF.Union(bounds,p.WorldBounds):p.WorldBounds;
                found=true;ink=p.Fill.ToArgb();opacity=p.Opacity;
            }
            return found;
        }
        internal bool CorrectText(Dictionary<string,string> values){
            var doc=new XmlDocument{XmlResolver=null};doc.LoadXml(FullSvg(_sourcePath));
            bool changed=false;
            foreach(XmlElement group in doc.GetElementsByTagName("g")){
                string value;
                if(!group.HasAttribute("data-ocr") || group.GetAttribute("data-lock")=="1" ||
                    !values.TryGetValue(group.GetAttribute("id"),out value))continue;
                string old=group.GetAttribute("data-ocr");
                value=value.Trim();
                if(value==old)continue;
                if(value.Length>256 || value.IndexOfAny(new[]{'\n','\r'})>=0)throw new InvalidDataException("OCR");
                XmlConvert.VerifyXmlChars(value);
                if(value.Length==0){
                    group.RemoveAttribute("data-ocr");group.RemoveAttribute("data-art");
                    group.RemoveAttribute("data-font");group.RemoveAttribute("data-bold");
                    group.SetAttribute("inkscape:label",Idioma.T("Contorno"));
                }else{
                    group.SetAttribute("data-ocr",value);
                    group.SetAttribute("inkscape:label",TextLabel(value));
                }
                changed=true;
            }
            if(changed)CommitDocument(doc);
            return changed;
        }
        internal RectangleF LetterBox(Layer layer){
            var box=RectangleF.Empty;
            foreach(var s in _shapes)if(s.Group==layer)
                box=box.IsEmpty?s.WorldBounds:RectangleF.Union(box,s.WorldBounds);
            return box;
        }
        static string Coord(float n){return n.ToString("0.#####",CultureInfo.InvariantCulture);}
        // El SVG del proyecto siempre contiene los contornos. Sólo la copia
        // solicitada por el usuario incorpora elementos de texto reales.
        internal string EditableText(string family,bool bold,out int converted,bool keepFonts=true){
            converted=0;
            var doc=new XmlDocument{XmlResolver=null};doc.LoadXml(VisibleSvg(_sourcePath));
            foreach(XmlElement group in doc.GetElementsByTagName("g")){
                string value=group.GetAttribute("data-ocr");
                if(value.Length==0 || group.GetAttribute("data-art")=="1" || group.GetAttribute("data-lock")=="1")continue;
                var layer=Layers.Find(l=>l.Id==group.GetAttribute("id"));
                if(!CanTypeset(layer))continue;
                var box=LetterBox(layer);
                bool saved=keepFonts && !string.IsNullOrEmpty(layer.Typeface);
                bool heavy=saved?layer.Heavy:bold;
                var style=heavy?FontStyle.Bold:FontStyle.Regular;
                FontFamily chosen;
                try{chosen=new FontFamily(saved?layer.Typeface:family);}
                catch(ArgumentException){continue;} // Fuente ausente en este equipo. Conservar sus contornos.
                using(var font=chosen){
                    if(!font.IsStyleAvailable(style))continue;
                    float baseline=100f*font.GetCellAscent(style)/font.GetEmHeight(style);
                    using(var glyphs=new GraphicsPath())
                    using(var format=StringFormat.GenericTypographic){
                        glyphs.AddString(value,font,(int)style,100,PointF.Empty,format);
                        var ink=glyphs.GetBounds();
                        if(ink.Width<=0 || ink.Height<=0 || box.Width<=0 || box.Height<=0)continue;
                        float sx=box.Width/ink.Width,sy=box.Height/ink.Height;
                        var text=doc.CreateElement("text",group.NamespaceURI);
                        text.SetAttribute("x","0");text.SetAttribute("y","0");
                        text.SetAttribute("font-family",font.Name);text.SetAttribute("font-size","100");
                        text.SetAttribute("font-weight",heavy?"bold":"normal");
                        text.SetAttribute("fill",layer.Hex);
                        var space=doc.CreateAttribute("xml","space","http://www.w3.org/XML/1998/namespace");
                        space.Value="preserve";text.Attributes.Append(space);
                        if(layer.Percent<100)text.SetAttribute("opacity",Coord(layer.Percent/100f));
                        text.SetAttribute("transform","matrix("+Coord(sx)+" 0 0 "+Coord(sy)+" "+
                            Coord(box.X-ink.X*sx)+" "+Coord(box.Y+(baseline-ink.Y)*sy)+")");
                        text.InnerText=value;
                        while(group.HasChildNodes)group.RemoveChild(group.FirstChild);
                        group.AppendChild(text);group.SetAttribute("data-shapes","1");converted++;
                    }
                }
            }
            return doc.OuterXml;
        }
    }

    internal sealed class TextReview : Form
    {
        internal readonly Dictionary<string,string> Values=new Dictionary<string,string>();
        internal readonly ComboBox FontList=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        internal readonly CheckBox Bold=new CheckBox{Checked=true};
        internal readonly CheckBox KeepFonts=new CheckBox{Checked=true};
        internal readonly TextBox Input=new TextBox{MaxLength=256,BorderStyle=BorderStyle.FixedSingle};
        internal string ActionName,SelectedId;
        readonly ComboBox _lines=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        readonly Panel _sample=new Panel{BackColor=Color.White};
        internal TextReview(SvgPreview svg,Bitmap source,Action<string> copy){
            Text=Idioma.T("Revisar texto")+"   ·   VectorKai Studio";
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=ShowInTaskbar=false;KeyPreview=true;
            BackColor=Theme.Panel;ForeColor=Theme.Text;Font=Theme.Body;ClientSize=new Size(634,450);
            var rows=svg.Layers.FindAll(l=>!string.IsNullOrWhiteSpace(l.Transcript));
            var boxes=new Dictionary<string,RectangleF>();
            foreach(var l in rows){Values.Add(l.Id,l.Transcript);boxes[l.Id]=svg.LetterBox(l);}
            rows.Sort((a,b)=>boxes[a.Id].Top.CompareTo(boxes[b.Id].Top));
            int i=0;
            foreach(var l in rows)_lines.Items.Add((++i)+"   ·   "+l.Transcript);
            Title("Texto detectado",20,13,590,24,true);
            Place(_lines,20,43,594,30);Place(_sample,20,84,594,88);
            Place(Input,20,185,450,31);
            var copyButton=ButtonAt("Copiar",482,180,132,false);
            copyButton.Click+=delegate{if(Input.TextLength!=0)copy(Input.Text);};
            Title("Aplicar corrige la lectura. Para cambiar el dibujo, usa el editor de texto.",20,219,594,32,false);
            Title("Exportar copia con texto editable",20,261,594,27,true);
            FontList.Items.AddRange(new object[]{"Arial","Segoe UI","Times New Roman","Verdana","Tahoma"});
            FontList.SelectedIndex=0;Place(FontList,20,296,182,32);
            Bold.Text=Idioma.T("Negrita");Place(Bold,217,295,110,30);
            var svgButton=ButtonAt("SVG",339,289,131,false);
            var aiButton=ButtonAt("Illustrator AI",482,289,132,false);
            if(rows.Exists(l=>l.Typeface!=null)){
                KeepFonts.Text=Idioma.T("Mantener las fuentes del editor");
                Place(KeepFonts,20,343,580,30);
            }else Title("Fuente aproximada. Las letras artísticas, curvas o multicolor conservan sus trazados. Puedes copiar su lectura.",20,336,594,47,false);
            var cancel=ButtonAt("Cancelar",338,394,132,false);
            var apply=ButtonAt("Aplicar",482,394,132,true);
            _lines.SelectedIndexChanged+=delegate{
                var layer=rows[_lines.SelectedIndex];SelectedId=layer.Id;
                Input.ReadOnly=layer.Locked;Input.Text=Values[SelectedId];_sample.Invalidate();
            };
            Input.TextChanged+=delegate{if(SelectedId!=null && !Input.ReadOnly)Values[SelectedId]=Input.Text;};
            _sample.Paint+=delegate(object sender,PaintEventArgs e){
                if(SelectedId==null || source==null)return;
                var r=boxes[SelectedId];
                r=new RectangleF(r.X*source.Width/svg.Width,r.Y*source.Height/svg.Height,
                    r.Width*source.Width/svg.Width,r.Height*source.Height/svg.Height);
                if(r.Width<=0 || r.Height<=0)return;
                r.Inflate(r.Height*.14f,r.Height*.12f);
                float ratio=Math.Min(574/r.Width,80/r.Height),w=r.Width*ratio,h=r.Height*ratio;
                e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(source,new RectangleF((594-w)/2,(88-h)/2,w,h),r,GraphicsUnit.Pixel);
            };
            _lines.SelectedIndex=0;
            apply.Click+=delegate{Finish("apply");};svgButton.Click+=delegate{Finish("svg");};aiButton.Click+=delegate{Finish("ai");};
            cancel.Click+=delegate{DialogResult=DialogResult.Cancel;};
            KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape)DialogResult=DialogResult.Cancel;};
        }
        void Finish(string kind){ActionName=kind;DialogResult=DialogResult.OK;}
        void Place(Control c,int x,int y,int w,int h){
            if(c is ComboBox || c is TextBox){c.BackColor=Theme.Panel2;c.ForeColor=Theme.Text;}
            c.SetBounds(x,y,w,h);Controls.Add(c);
        }
        void Title(string caption,int x,int y,int w,int h,bool title){
            Place(new Label{Text=Idioma.T(caption),ForeColor=title?Theme.Text:Theme.Muted,
                Font=title?Theme.BodyBold:Theme.Small,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
        }
        FlatButton ButtonAt(string caption,int x,int y,int w,bool primary){
            var b=new FlatButton(caption,primary);Place(b,x,y,w,38);return b;
        }
    }

    internal sealed partial class VectorKaiController
    {
        void ReviewText(){
            var round=_ready;var svg=_canvas.Vector;
            if(round==null || svg==null || !_canvas.CanEdit || !svg.Layers.Exists(l=>!string.IsNullOrWhiteSpace(l.Transcript)))return;
            if(!_canvas.PenReady())return;
            _canvas.EndDrag(true);
            try{
                using(var form=new TextReview(svg,_canvas.Original,Copy)){
                    if(form.ShowDialog(Shell)!=DialogResult.OK || round!=_ready)return;
                    _canvas.Tool(0);
                    if(svg.CorrectText(form.Values))_canvas.FinishEdit();
                    Shell.Layers.FocusLayer(form.SelectedId);
                    if(form.ActionName=="apply")return;
                    int count;
                    string xml=svg.EditableText(form.FontList.Text,form.Bold.Checked,out count,form.KeepFonts.Checked);
                    if(count==0){MessageBox.Show(Shell,Idioma.T("No hay líneas visibles compatibles."),"VectorKai Studio");return;}
                    if(form.ActionName=="ai"){ExportAi(round,false,xml);return;}
                    using(var d=new SaveFileDialog{Filter="SVG (*.svg)|*.svg",DefaultExt="svg",AddExtension=true,
                        FileName=Path.GetFileNameWithoutExtension(_projectPath??_currentInputPath)+"_texto.svg"}){
                        if(d.ShowDialog(Shell)!=DialogResult.OK || round!=_ready)return;
                        if(!string.Equals(Path.GetExtension(d.FileName),".svg",StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("*.svg");
                        PublishExport(d.FileName,".svg",tmp=>File.WriteAllText(tmp,xml,new UTF8Encoding(false)));
                        _status.Text="Guardado en "+Path.GetFileName(d.FileName);
                    }
                }
            }catch(Exception ex){MessageBox.Show(Shell,ex.Message,"VectorKai Studio");}
        }
    }
}
