using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    // Edición provisional. Aceptar crea una sola operación para todas las paradas.
    internal sealed class ColorEditor : Form
    {
        readonly TextBox _hex=new TextBox {BorderStyle=BorderStyle.None,BackColor=Theme.Bg,ForeColor=Theme.Text,
            Font=Theme.Title,MaxLength=7,CharacterCasing=CharacterCasing.Upper,AccessibleName="Color hexadecimal"};
        readonly Panel _sample=new Panel();
        readonly FlatButton _apply=new FlatButton("Aplicar",true);
        readonly SegmentedControl _tabs;
        internal readonly Color[] Values;
        readonly Label _message=new LocalLabel{Font=Theme.Small,ForeColor=Theme.Muted};
        internal ColorEditor(SvgPreview.Layer layer)
        {
            Values=(Color[])layer.Colors.Clone();
            Text="VectorKai   ·   "+Idioma.T("Color de capa"); BackColor=Theme.Panel;ForeColor=Theme.Text;
            FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;
            ShowInTaskbar=false;ShowIcon=false;MaximizeBox=false;MinimizeBox=false;KeyPreview=true;
            AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(398,395);
            string name=!layer.Gradient?"Relleno de capa":layer.Radial?"Degradado radial":"Degradado lineal";
            var title=new LocalLabel{Text=name,Font=Theme.Section,Bounds=new Rectangle(24,18,350,27)};
            _sample.SetBounds(24,55,350,62);
            _sample.Paint+=delegate(object sender,PaintEventArgs e){
                var rect=new Rectangle(0,0,_sample.Width-1,_sample.Height-1);
                using(var path=Gfx.RoundRect(rect,8)){
                    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(Brushes.White,path);
                    if(Values.Length==1)using(var fill=new SolidBrush(Values[0]))e.Graphics.FillPath(fill,path);
                    else using(var brush=new LinearGradientBrush(rect,Values[0],Values[Values.Length-1],0f)){
                        brush.InterpolationColors=new ColorBlend(Values.Length){Colors=Values,Positions=layer.Offsets};
                        e.Graphics.FillPath(brush,path);
                    }
                }
            };
            string[] labels=new string[Values.Length];
            for(int i=0;i<labels.Length;i++)labels[i]=layer.Gradient?"Parada "+Math.Round(layer.Offsets[i]*100)+" %":"Color";
            _tabs=new SegmentedControl(labels){Bounds=new Rectangle(24,129,350,40),Visible=layer.Gradient};
            _tabs.SelectedIndexChanged+=delegate{ReadStop();};
            var label=new LocalLabel{Text=Idioma.Layer(layer.Name),Font=Theme.Body,ForeColor=Theme.Muted,Visible=!layer.Gradient,
                Bounds=_tabs.Bounds,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            var box=new Panel{BackColor=Theme.Bg,Bounds=new Rectangle(24,184,164,42)};
            _hex.SetBounds(14,10,138,26);
            _hex.TextChanged+=delegate{ParseColor();};
            box.Controls.Add(_hex);
            var pick=new FlatButton("Más colores…",false){Bounds=new Rectangle(198,184,176,42)};
            pick.Click+=delegate{
                using(var dlg=new ColorDialog {Color=Values[_tabs.SelectedIndex],FullOpen=true,AnyColor=true})
                    if(dlg.ShowDialog(this)==DialogResult.OK)_hex.Text=SvgPreview.Hex(dlg.Color);
            };
            var swatches=new SwatchBar{Bounds=new Rectangle(24,240,350,36),BackColor=Theme.Panel};
            swatches.Set(new System.Collections.Generic.List<Color>{Theme.Accent,Theme.Red,Theme.Ink,Color.White,
                Color.FromArgb(252,195,62),Color.FromArgb(81,214,173),Color.FromArgb(74,152,255),
                Color.FromArgb(154,102,221),Color.FromArgb(234,128,159)});
            swatches.Pick+=delegate(string hex){_hex.Text=hex;};
            swatches.AccessibleName="Colores rápidos";
            _message.SetBounds(24,283,350,28);
            var cancel=new FlatButton("Cancelar",false){Bounds=new Rectangle(24,327,148,44)};
            cancel.Click+=delegate{DialogResult=DialogResult.Cancel;};
            _apply.SetBounds(185,327,189,44);
            _apply.Click+=delegate{DialogResult=DialogResult.OK;};
            Controls.AddRange(new Control[]{title,_sample,label,_tabs,box,pick,swatches,_message,cancel,_apply});
            Shown+=delegate{_hex.Focus();_hex.SelectAll();};
            ReadStop();
        }
        void ReadStop(){
            _hex.Text=SvgPreview.Hex(Values[_tabs.SelectedIndex]); ParseColor();
        }
        void ParseColor(){
            string hex=_hex.Text.Trim();
            if(hex.StartsWith("#"))hex=hex.Substring(1);
            int rgb;
            bool ok=int.TryParse(hex,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb) && hex.Length==6;
            _apply.Enabled=ok; _message.ForeColor=ok?Theme.Muted:Theme.Gold;
            if(!ok){_message.Text="Escribe seis cifras hexadecimales, por ejemplo #FD771B.";return;}
            int slot=_tabs.SelectedIndex;
            Values[slot]=Color.FromArgb(Values[slot].A,Color.FromArgb(rgb));
            _message.Text=Values[slot].A==255?"Pulsa Aplicar para actualizar la capa.":"Se conserva la opacidad de esta parada.";
            _sample.Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
            if(key==Keys.Enter && _apply.Enabled){DialogResult=DialogResult.OK;return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
    }
}