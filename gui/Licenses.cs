using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal sealed class LicenseDialog : Form
    {
        // Leer los mismos textos que se distribuyen en la raíz del paquete.
        // Así también se pueden consultar si se mueve el ejecutable.
        static readonly string[] Files={"LICENSE-MIT","LICENSE-APACHE","THIRD-PARTY-NOTICES.txt"};
        internal readonly SegmentedControl Tabs=new SegmentedControl("MIT","Apache 2.0","Avisos de terceros");
        internal readonly TextBox Document=new TextBox();
        readonly Label _file=new Label();
        readonly Font _mono=new Font("Consolas",10f);

        internal LicenseDialog(){
            Text=Idioma.T("Licencias")+"   ·   VectorKai Studio";
            StartPosition=FormStartPosition.CenterParent;
            MinimizeBox=ShowInTaskbar=false;
            Font=Theme.Body;BackColor=Theme.Panel;ForeColor=Theme.Text;
            ClientSize=new Size(748,528);MinimumSize=new Size(590,372);
            var wide=AnchorStyles.Left|AnchorStyles.Right;
            var title=new Label{Text="VectorKai "+MainShell.Release+"     ·     © 2026 jhonX-tech",
                Font=Theme.Title,ForeColor=Theme.Accent,Anchor=wide|AnchorStyles.Top};
            title.SetBounds(21,16,706,26);
            var info=new Label{Text=Idioma.T("Puedes elegir MIT o Apache 2.0 para el código de VectorKai."),
                Anchor=wide|AnchorStyles.Top,AutoEllipsis=true};
            info.SetBounds(21,45,706,26);
            Tabs.SetBounds(20,78,708,40);Tabs.Anchor=wide|AnchorStyles.Top;
            Tabs.AccessibleName=Idioma.T("Licencias");
            Document.Multiline=true;Document.ReadOnly=true;Document.WordWrap=true;
            Document.MaxLength=0;Document.ScrollBars=ScrollBars.Vertical;
            Document.BackColor=Theme.Bg;Document.ForeColor=Theme.Text;
            Document.BorderStyle=BorderStyle.None;Document.Font=_mono;
            Document.Anchor=wide|AnchorStyles.Top|AnchorStyles.Bottom;
            Document.SetBounds(20,132,708,324);
            Document.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyData==(Keys.Control|Keys.A)){Document.SelectAll();e.SuppressKeyPress=true;}
            };
            _file.Font=Theme.Small;_file.ForeColor=Theme.Muted;_file.TextAlign=ContentAlignment.MiddleLeft;
            _file.Anchor=wide|AnchorStyles.Bottom;_file.SetBounds(20,473,516,36);
            var done=new FlatButton("Cerrar ventana",true){Anchor=AnchorStyles.Right|AnchorStyles.Bottom};
            done.SetBounds(558,473,170,36);
            done.Click+=delegate{Close();};
            Controls.AddRange(new Control[]{title,info,Tabs,Document,_file,done});
            Gfx.DarkScroll(Document);
            Tabs.SelectedIndexChanged+=delegate{ReadDocument();};
            ReadDocument();
        }
        void ReadDocument(){
            string name=Files[Tabs.SelectedIndex];
            using(var input=typeof(LicenseDialog).Assembly.GetManifestResourceStream("VectorKai."+name))
            using(var reader=new StreamReader(input,Encoding.UTF8))
                Document.Text=reader.ReadToEnd().Replace("\r\n","\n").Replace("\n","\r\n");
            _file.Text=Document.AccessibleName=name;
            Document.Select(0,0);Document.ScrollToCaret();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==Keys.Escape){Close();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void Dispose(bool disposing){
            if(disposing)_mono.Dispose();
            base.Dispose(disposing);
        }
    }
}
