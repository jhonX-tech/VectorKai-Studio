using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Xml;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        // Los trazados se conservan en el VKP. Los atributos permiten volver a componer la línea.
        internal bool CanTypeset(Layer line){
            if(line==null || line.Locked || line.Mixed || line.Artistic || line.Gradient ||
               Hidden.Contains(line.Id) || string.IsNullOrWhiteSpace(line.Transcript))return false;
            return !_shapes.Exists(s=>s.Group==line && (s.StrokeOnly || !TranslationOnly(s.World) || s.Paint!=null ||
                Math.Abs(s.Fill.R-line.First.R)+Math.Abs(s.Fill.G-line.First.G)+Math.Abs(s.Fill.B-line.First.B)>12));
        }
        static bool TranslationOnly(float[] m){
            return m==null || (m[0]==1 && m[1]==0 && m[2]==0 && m[3]==1);
        }
        internal static GraphicsPath Lettering(string value,string family,bool bold){
            var path=new GraphicsPath(FillMode.Alternate);
            try{
                using(var font=new FontFamily(family))
                using(var format=StringFormat.GenericTypographic){
                    var style=bold?FontStyle.Bold:FontStyle.Regular;
                    if(!font.IsStyleAvailable(style))throw new ArgumentException(Idioma.T("Elige otra fuente o estilo."));
                    path.AddString(value,font,(int)style,100,PointF.Empty,format);
                }
                return path;
            }catch{path.Dispose();throw;}
        }
        internal string Typeset(string id,string value,string family,bool bold,float height,Color color){
            var line=id==null?null:Layers.Find(l=>l.Id==id);
            if(id!=null && !CanTypeset(line))throw new InvalidOperationException(Idioma.T("No hay líneas visibles compatibles."));
            value=XmlConvert.VerifyXmlChars(value.Trim());
            if(value.Length<1 || value.Length>256 || value.IndexOfAny(new[]{'\r','\n'})>=0 ||
               !(height>0 && height<=Height))throw new InvalidDataException(Idioma.T("Revisa el texto y su altura."));
            var doc=new XmlDocument{XmlResolver=null};doc.LoadXml(FullSvg(_sourcePath));
            var root=doc.DocumentElement;
            XmlElement group=null;
            if(line==null){
                const string ns="http://www.inkscape.org/namespaces/inkscape";
                if(root.GetNamespaceOfPrefix("inkscape")!=ns)root.SetAttribute("xmlns:inkscape",ns);
                group=doc.CreateElement("g",root.NamespaceURI);
                group.Attributes.Append(doc.CreateAttribute("inkscape","groupmode",ns)).Value="layer";
                group.Attributes.Append(doc.CreateAttribute("inkscape","label",ns));
                id="text-"+Guid.NewGuid().ToString("N");
                group.SetAttribute("id",id);root.AppendChild(group);
            }else{
                foreach(XmlElement el in doc.GetElementsByTagName("g"))
                    if(el.GetAttribute("id")==id){group=el;break;}
                if(group==null)throw new InvalidDataException("SVG");
                while(group.HasChildNodes)group.RemoveChild(group.FirstChild);
            }
            var obj=doc.CreateElement("path",root.NamespaceURI);
            using(var path=Lettering(value,family,bold)){
                var ink=path.GetBounds();
                if(ink.Width<=0 || ink.Height<=0)throw new InvalidDataException(Idioma.T("Revisa el texto y su altura."));
                var box=line==null?new RectangleF(0,0,Width,Height):LetterBox(line);
                float scale=Math.Min(height/ink.Height,Width/ink.Width);
                float x=Math.Max(0,Math.Min(Width-ink.Width*scale,box.X+(box.Width-ink.Width*scale)/2));
                float y=Math.Max(0,Math.Min(Height-ink.Height*scale,box.Y+(box.Height-ink.Height*scale)/2));
                using(var m=new Matrix(scale,0,0,scale,x-ink.X*scale,y-ink.Y*scale))path.Transform(m);
                obj.SetAttribute("d",PathText(path.PathData));
            }
            string hex=Hex(color);
            group.SetAttribute("inkscape:label",TextLabel(value));
            group.SetAttribute("data-name","1");group.SetAttribute("data-ocr",value);
            group.SetAttribute("data-font",family);group.SetAttribute("data-bold",bold?"1":"0");
            group.SetAttribute("data-shapes","1");group.SetAttribute("data-color",hex);
            obj.SetAttribute("fill",hex);obj.SetAttribute("fill-rule","evenodd");
            if(line!=null && line.Percent<100)obj.SetAttribute("opacity",Coord(line.Percent/100f));
            group.AppendChild(obj);CommitDocument(doc);
            return id;
        }
    }

    internal sealed class TextEditor : Form
    {
        readonly SvgPreview _svg;
        readonly List<SvgPreview.Layer> _rows;
        internal readonly ComboBox Lines=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        internal readonly ComboBox Families=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,MaxDropDownItems=10};
        internal readonly TextBox Input=new TextBox{MaxLength=256,BorderStyle=BorderStyle.FixedSingle};
        internal readonly CheckBox Bold=new CheckBox();
        internal readonly NumericUpDown SizePx=new NumericUpDown{Minimum=1,DecimalPlaces=1};
        internal readonly FlatButton Apply=new FlatButton("Aplicar al lienzo",true);
        readonly FlatButton _color=new FlatButton("",false);
        readonly Panel _preview=new Panel();
        readonly Label _hint=new Label();
        bool _setting;
        internal Color Ink=Color.FromArgb(32,34,41);
        internal string SelectedId {get{return Lines.SelectedIndex<=0?null:_rows[Lines.SelectedIndex-1].Id;}}
        public TextEditor(SvgPreview svg,string preferred){
            Name="TypeDialog";_svg=svg;
            Text=Idioma.T("Editor de texto")+"   ·   VectorKai Studio";
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=ShowInTaskbar=false;
            StartPosition=FormStartPosition.CenterParent;KeyPreview=true;
            Font=Theme.Body;BackColor=Theme.Panel;ForeColor=Theme.Text;ClientSize=new Size(630,484);
            Caption("Capa de texto",22,13,570);Place(Lines,22,40,586,31);
            _rows=svg.Layers.FindAll(svg.CanTypeset);_rows.Reverse();
            Lines.Items.Add("+  "+Idioma.T("Nuevo texto"));
            foreach(var l in _rows)Lines.Items.Add(l.Transcript);
            Caption("Texto",22,81,570);Place(Input,22,108,586,31);
            Caption("Fuente",22,150,209);Caption("Altura (px)",268,150,112);Caption("Color",505,150,105);
            Place(Families,22,177,231,31);SizePx.Maximum=(decimal)Math.Max(1,svg.Height);
            Place(SizePx,268,177,95,31);
            Bold.Text=Idioma.T("Negrita");Place(Bold,380,175,117,30);
            Place(_color,503,171,105,38);
            _color.Click+=delegate{
                using(var choose=new ColorDialog{FullOpen=true,Color=Ink}){
                    if(choose.ShowDialog(this)==DialogResult.OK){Ink=choose.Color;RefreshText();}
                }
            };
            Caption("Vista previa",22,222,570);Place(_preview,22,250,586,92);
            _preview.Paint+=PaintPreview;
            _hint.ForeColor=Theme.Muted;_hint.Font=Theme.Small;_hint.TextAlign=ContentAlignment.MiddleLeft;
            Place(_hint,22,350,584,53);
            var cancel=new FlatButton("Cancelar",false);
            Place(cancel,284,421,130,41);Place(Apply,424,421,184,41);
            Apply.Click+=delegate{if(Apply.Enabled)DialogResult=DialogResult.OK;};
            cancel.Click+=delegate{DialogResult=DialogResult.Cancel;};
            Input.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.Enter && Apply.Enabled){e.SuppressKeyPress=true;DialogResult=DialogResult.OK;}
            };
            KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.Escape && !Lines.DroppedDown && !Families.DroppedDown)DialogResult=DialogResult.Cancel;
            };
            var names=new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
            foreach(var f in FontFamily.Families)using(f){
                if(f.IsStyleAvailable(FontStyle.Regular) && f.Name.Length<=128 && !f.Name.StartsWith("@"))names.Add(f.Name);
            }
            foreach(string name in names)Families.Items.Add(name);
            Input.TextChanged+=delegate{RefreshText();};Bold.CheckedChanged+=delegate{RefreshText();};
            SizePx.ValueChanged+=delegate{RefreshText();};Families.SelectedIndexChanged+=delegate{RefreshText();};
            Lines.SelectedIndexChanged+=delegate{LoadLine();};
            Lines.SelectedIndex=_rows.FindIndex(r=>r.Id==preferred)+1;
            Shown+=delegate{Input.Focus();Input.SelectAll();};
        }
        void Place(Control ctl,int x,int y,int w,int h){
            if(ctl is TextBox || ctl is ComboBox || ctl is NumericUpDown){ctl.BackColor=Theme.Panel2;ctl.ForeColor=Theme.Text;}
            ctl.SetBounds(x,y,w,h);Controls.Add(ctl);
        }
        void Caption(string text,int x,int y,int width){
            Place(new Label{Text=Idioma.T(text),Font=Theme.BodyBold,ForeColor=Theme.Text,TextAlign=ContentAlignment.MiddleLeft},x,y,width,24);
        }
        void LoadLine(){
            _setting=true;
            var line=Lines.SelectedIndex<=0?null:_rows[Lines.SelectedIndex-1];
            Input.Text=line==null?"":line.Transcript;
            Ink=line==null?Color.FromArgb(32,34,41):line.First;
            Bold.Checked=line==null || line.Typeface==null || line.Heavy;
            string family=line==null?null:line.Typeface;
            int idx=Families.FindStringExact(family??new[]{"Arial","Arial","Microsoft YaHei","Yu Gothic"}[Idioma.Index]);
            if(idx<0)idx=Families.FindStringExact("Segoe UI");
            Families.SelectedIndex=Math.Max(0,idx);
            var height=line==null?_svg.Height*.09f:_svg.LetterBox(line).Height;
            SizePx.Value=Math.Min(SizePx.Maximum,Math.Max(1,Math.Round((decimal)height,1)));
            _setting=false;RefreshText();
        }
        void PaintPreview(object sender,PaintEventArgs e){
            if(!Apply.Enabled)return;
            using(var letters=SvgPreview.Lettering(Input.Text.Trim(),Families.Text,Bold.Checked)){
                var rect=letters.GetBounds();
                float k=Math.Min((_preview.Width-24)/rect.Width,Math.Min((float)SizePx.Value,_preview.Height-18)/rect.Height);
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                e.Graphics.TranslateTransform((_preview.Width-rect.Width*k)/2-rect.X*k,(_preview.Height-rect.Height*k)/2-rect.Y*k);
                e.Graphics.ScaleTransform(k,k);
                using(var paint=new SolidBrush(Ink))e.Graphics.FillPath(paint,letters);
            }
        }
        void RefreshText(){
            if(_setting)return;
            _color.Text=SvgPreview.Hex(Ink);
            _preview.BackColor=Ink.GetBrightness()>.54?Theme.Ink:Color.WhiteSmoke;
            bool enabled=false;
            string hint=SelectedId==null?"Se creará una capa centrada. Pulsa N para moverla.":"Se sustituirán los contornos de esta línea por la fuente elegida. Ctrl + Z deshace el cambio.";
            if(!string.IsNullOrWhiteSpace(Input.Text)){
                try{
                    XmlConvert.VerifyXmlChars(Input.Text);
                    using(var letters=SvgPreview.Lettering(Input.Text.Trim(),Families.Text,Bold.Checked)){
                        var rect=letters.GetBounds();
                        enabled=rect.Width>0 && rect.Height>0;
                        if(!enabled)hint="Elige otra fuente o estilo.";
                        else if(rect.Width*(float)SizePx.Value>rect.Height*_svg.Width)hint="El texto se reducirá para caber en el lienzo.";
                    }
                }catch(ArgumentException){hint="Elige otra fuente o estilo.";}
                catch(XmlException){hint="Revisa el texto y su altura.";}
            }
            Apply.Enabled=enabled;_hint.Text=Idioma.T(hint);_preview.Invalidate();
        }
    }
    internal sealed partial class VectorKaiController
    {
        void EditText(){
            var round=_ready;var svg=_canvas.Vector;
            if(round==null || svg==null || !_canvas.CanEdit || Shell.Home)return;
            if(!_canvas.PenReady())return;
            _canvas.EndDrag(true);
            try{
                using(var editor=new TextEditor(svg,Shell.Layers.SelectedId)){
                    if(editor.ShowDialog(Shell)!=DialogResult.OK || round!=_ready || svg!=_canvas.Vector)return;
                    _canvas.Tool(0);
                    string id=svg.Typeset(editor.SelectedId,editor.Input.Text,editor.Families.Text,
                        editor.Bold.Checked,(float)editor.SizePx.Value,editor.Ink);
                    _canvas.FinishEdit();
                    Shell.Views.SelectedIndex=2;
                    Shell.ShowTab(1);Shell.Layers.FocusLayer(id);
                }
            }catch(Exception ex){MessageBox.Show(Shell,ex.Message,Idioma.T("Editor de texto"));}
        }
    }
}