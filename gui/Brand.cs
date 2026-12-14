using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;

namespace VectorKai.Ui
{
    internal sealed class BrandButton : DarkControl
    {
        internal static readonly Bitmap Art=LoadArt();
        private readonly bool _small;
        private static Bitmap LoadArt()
        {
            using(var stream=typeof(BrandButton).Assembly.GetManifestResourceStream("VectorKai.Marca"))
            using(var img=Image.FromStream(stream)) return new Bitmap(img);
        }

        public BrandButton(bool small)
        {
            _small=small;
            Cursor=Cursors.Hand;
            AccessibleName="VectorKai · Inicio";
        }
        internal static void Signature(Graphics g,Rectangle bounds)
        {
            StudioMark.Draw(g,bounds);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;PaintBack(g);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if(_small) {
                var area=new Rectangle(0,0,Width-1,Height-1);
                using(var edge=Gfx.RoundRect(area,9)) {
                    var state=g.Save();
                    g.SetClip(edge);
                    g.Clear(Theme.Ink);
                    int cut=(int)(Width*.49);
                    g.DrawImage(Art,new Rectangle(0,0,cut,Height),new Rectangle(30,0,721,721*Height/Math.Max(1,cut)),GraphicsUnit.Pixel);
                    using(var fade=new LinearGradientBrush(new Point(cut-27,0),new Point(cut,0),Color.FromArgb(0,Theme.Ink),Theme.Ink))
                        {fade.WrapMode=WrapMode.TileFlipXY; g.FillRectangle(fade,cut-27,0,27,Height);}
                    int w=Width-cut-9, h=(int)(w*.35);
                    Signature(g,new Rectangle(cut,(Height-h)/2,w,h));
                    using(var pen=new Pen(Theme.Red,7)) g.DrawLine(pen,Width-48,Height+3,Width-36,Height-5);
                    using(var pen=new Pen(Theme.Accent,7))g.DrawLine(pen,Width-33,Height,Width,Height);
                    g.Restore(state);
                    using(var pen=new Pen(Hover ? Theme.Accent : Theme.Border))g.DrawPath(pen,edge);
                }
                return;
            }
            Mascot.Draw(g,0,(Height-49)/2,50);
            using(var letters=new GraphicsPath())
            using(var family=new FontFamily("Arial Black"))
            using(var orange=new SolidBrush(Theme.Accent))
            using(var red=new Pen(Theme.Red,3)) {
                int cy=Height/2;
                var state=g.Save();
                g.TranslateTransform(56,cy-18);
                using(var shear=new Matrix()) {shear.Shear(-.14f,0);g.MultiplyTransform(shear);}
                letters.AddString("Vector",family,0,25,new Point(0,0),StringFormat.GenericTypographic);
                g.FillPath(Brushes.White,letters);
                float pos=letters.GetBounds().Right;
                letters.Reset();
                letters.AddString("Kai",family,0,25,new PointF(pos-1,0),StringFormat.GenericTypographic);
                g.FillPath(orange,letters);
                float end=letters.GetBounds().Right;
                g.DrawBezier(red,pos-22,38,pos-14,34,end-21,30,end+7,33);
                red.Width=1;
                g.DrawLine(red,pos-17,39,end+3,34);
                g.Restore(state);
            }
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
        }
    }

    internal sealed class WelcomePage : DarkControl
    {
        internal sealed class Entry : IDisposable
        {
            public string Path,Label;
            public Bitmap Thumb;
            public Entry(string path,string label,Image img)
            {
                Path=path;Label=label;
                double f=Math.Min(1,Math.Min(360.0/img.Width,250.0/img.Height));
                Thumb=new Bitmap(Math.Max(1,(int)(img.Width*f)),Math.Max(1,(int)(img.Height*f)));
                using(var g=Graphics.FromImage(Thumb)) {
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img,new Rectangle(0,0,Thumb.Width,Thumb.Height));
                }
            }
            public void Dispose(){Thumb.Dispose();}
        }

        sealed class Preview : DarkControl
        {
            public Entry Item;
            public readonly FlatButton Remove=new FlatButton("",false){IconName="close",AccessibleName="Quitar de recientes",Size=new Size(26,26),Visible=false};
            public Preview() {
                Cursor=Cursors.Hand;Controls.Add(Remove);
                Resize+=delegate{Remove.Location=new Point(Width-33,7);};
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                if(Item==null || Width<24 || Height<50) return;
                var g=e.Graphics;PaintBack(g);
                int h=Height-32;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                using(var path=Gfx.RoundRect(new Rectangle(1,1,Width-3,h-2),9))
                using(var edge=new Pen(Theme.Accent,2)){
                    g.FillPath(Brushes.White,path);
                    float ratio=Math.Min((Width-16f)/Item.Thumb.Width,(h-16f)/Item.Thumb.Height);
                    int a=(int)(Item.Thumb.Width*ratio),b=(int)(Item.Thumb.Height*ratio);
                    g.DrawImage(Item.Thumb,new Rectangle((Width-a)/2,(h-b)/2,a,b));
                    if(Hover || Focused)g.DrawPath(edge,path);
                }
                Gfx.Text(g,Item.Label,Theme.Body,new Rectangle(1,h+4,Width-3,26),Hover?Theme.Text:Theme.Muted,TextFormatFlags.SingleLine,!Remove.Visible);
            }
        }
        readonly List<Entry> _examples=new List<Entry>(),_recent=new List<Entry>();
        readonly Preview[] _cards=new Preview[3];
        readonly FlatButton _open=new FlatButton("Abrir imagen",true){IconName="folder",Font=Theme.Title};
        readonly FlatButton _project=new FlatButton("Abrir proyecto",false){IconName="project"};
        internal event Action OpenProject;
        internal event Action<string> Open;
        bool _dragging;
        internal int Count { get { return _recent.Count; } }
        internal WelcomePage()
        {
            AccessibleName="Inicio";
            BackColor=Theme.Ink;AllowDrop=true;
            _open.Click+=delegate{Open(null);};
            Controls.Add(_open);
            Controls.Add(_project);
            _project.Click+=delegate{if(OpenProject!=null)OpenProject();};
            for(int i=0;i<3;i++){
                var card=new Preview();
                _cards[i]=card;
                card.Remove.Click+=delegate{if(card.Item!=null)Forget(card.Item.Path);};
                card.Click+=delegate { if(card.Item!=null)Open(card.Item.Path); };
                Controls.Add(card);
            }
        }

        public void Examples(string root)
        {
            string ramps=@"pruebas\Degradados.png";
            foreach(string name in new[]{@"pruebas\Diseno.png", File.Exists(Path.Combine(root,ramps))?ramps:@"pruebas\Ejemplo.png",@"pruebas\Geometria.png"}) {
                var path=Path.Combine(root,name);
                if(!File.Exists(path))continue;
                try {
                    string label=name==ramps?"Degradados.png":name.Contains("Diseno")?"Diseño.png":name.Contains("Ejemplo")?"Símbolo.png":"Geometría.png";
                    using(var image=Image.FromFile(path))_examples.Add(new Entry(path,label,image));
                }catch(ArgumentException){}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            Bind();
        }

        internal void Remember(string path,Bitmap image)
        {
            if(image==null || (_recent.Count>0 && string.Equals(path,_recent[0].Path,StringComparison.OrdinalIgnoreCase))) return;
            int found=_recent.FindIndex(a=>string.Equals(a.Path,path,StringComparison.OrdinalIgnoreCase));
            if(found>=0){_recent[found].Dispose();_recent.RemoveAt(found);}
            _recent.Insert(0,new Entry(path,Path.GetFileName(path),image));
            if(_recent.Count>3){_recent[3].Dispose();_recent.RemoveAt(3);}
            Bind();
        }
        internal void Forget(string path){
            int k=_recent.FindIndex(a=>string.Equals(a.Path,path,StringComparison.OrdinalIgnoreCase));
            if(k>=0){_recent[k].Dispose();_recent.RemoveAt(k);Bind();}
        }
        void Bind()
        {
            var entries=Count==0 ? _examples:_recent;
            for(int i=0;i<_cards.Length;i++){
                var c=_cards[i];
                c.Item=i<entries.Count?entries[i]:null;
                c.Remove.Visible=c.Item!=null && Count>0;
                c.Visible=c.Item!=null;
                c.AccessibleName=c.Item==null?"":c.Item.Label;
                c.Invalidate();
            }
            Invalidate();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){foreach(var e in _examples)e.Dispose();foreach(var e in _recent)e.Dispose();}
            base.Dispose(disposing);
        }
        protected override void OnDragEnter(DragEventArgs e)
        {
            _dragging=e.Data.GetDataPresent(DataFormats.FileDrop);
            if(_dragging)e.Effect=DragDropEffects.Copy;
            Invalidate();
        }
        protected override void OnDragLeave(EventArgs e) {_dragging=false;Invalidate();}
        protected override void OnDragDrop(DragEventArgs e)
        {
            _dragging=false;Invalidate();
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files!=null && files.Length>0) Open(files[0]);
        }
        int LeftEdge {get{return Width*53/100;}}
        int Column {get{return Math.Min(550,Width*39/100);}}
        int Content {get{return Math.Min(585,Height-26);}}
        int At(int pct) {return (Height-Content)/2+Content*pct/100;}
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if(_cards[2]==null || Width<200 || Height<220)return;
            _open.SetBounds(LeftEdge,At(46),Math.Min(185,(Column-12)/2),Math.Min(52,Content*10/100));
            _project.SetBounds(_open.Right+10,_open.Top,Math.Min(177,(Column-12)/2),_open.Height);
            int w=(Column-26)/3;
            for(int i=0;i<3;i++)_cards[i].SetBounds(LeftEdge+i*(w+13),At(73),w,At(100)-At(73));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Theme.Ink);
            if(Width<200 || Height<220)return;
            int left=LeftEdge,w=Column,h=Content;
            int cut=Math.Min(Width*50/100,(int)(Height*.95));
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(BrandButton.Art,new Rectangle(0,0,cut,Height),
                new Rectangle(Math.Max(0,749-cut*809/Height),0,cut*809/Height,809),GraphicsUnit.Pixel);
            using(var fade=new LinearGradientBrush(new Point(cut-cut/5,0),new Point(cut,0),Color.FromArgb(0,Theme.Ink),Theme.Ink))
                {fade.WrapMode=WrapMode.TileFlipXY;g.FillRectangle(fade,cut-cut/5,0,cut/5,Height);}
            using(var dots=new SolidBrush(Color.FromArgb(23,23,24)))
                for(int x=cut+9;x<Width;x+=20)for(int y=10;y<Height;y+=20)g.FillRectangle(dots,x,y,1,1);
            int logoW=Math.Min(182,Math.Min(h/3,w/2));
            Gfx.Text(g,"STUDIO    /    BETA  0.4.2",Theme.Caption,new Rectangle(left,At(0)-11,w,18),Theme.AccentHover,TextFormatFlags.SingleLine);
            int logoH=logoW*224/643;
            string credit=Idioma.T("Creado por");
            int creditWidth=TextRenderer.MeasureText(credit,Theme.Title).Width;
            Gfx.Text(g,credit,Theme.Title,new Rectangle(left,At(0)+15,creditWidth+4,logoH),Theme.Muted,TextFormatFlags.SingleLine);
            BrandButton.Signature(g,new Rectangle(left+creditWidth+8,At(0)+12,logoW,logoH));
            float sz=Math.Min(48,Math.Min(w/10.45f,h/10f));
            using(var f=new Font("Segoe UI",sz,FontStyle.Bold,GraphicsUnit.Pixel))
            {
                string title=Idioma.T("Arrastra tu imagen aquí");
                float ratio=Math.Min(1f,(Width-left-12f)/Math.Max(1,TextRenderer.MeasureText(title,f).Width));
                using(var fit=new Font("Segoe UI",sz*ratio,FontStyle.Bold,GraphicsUnit.Pixel))
                    Gfx.Text(g,title,fit,new Rectangle(left-2,At(16),Width-left-8,At(29)-At(16)),Theme.Text,TextFormatFlags.SingleLine);
            }
            using(var f=new Font("Segoe UI",Math.Max(14,Math.Min(17,w/27)),FontStyle.Regular,GraphicsUnit.Pixel)) {
                Gfx.Text(g,"Convierte tus diseños en vectores editables.",f,new Rectangle(left,At(30),Width-left-8,26),Theme.Muted,0);
                Gfx.Text(g,"PNG, JPG, WebP, BMP y proyectos VKP.",f,new Rectangle(left,At(30)+25,Width-left-8,26),Theme.Muted,0);
            }
            if(Column>470)Gfx.Text(g,"Ctrl + O",Theme.Body,new Rectangle(_project.Right+19,_open.Top,78,_open.Height),Theme.Muted,0);
            if(_recent.Count+_examples.Count>0){
                using(var line=new Pen(Theme.Border))g.DrawLine(line,left,At(62),left+w,At(62));
                Gfx.Text(g,Count>0?"Imágenes recientes":"Ejemplos para probar",Theme.Section,new Rectangle(left,At(63),w,At(73)-At(63)),Theme.Text,0);
            }
            if(_dragging)using(var p=new Pen(Theme.Accent,4))g.DrawRectangle(p,2,2,Width-4,Height-4);
        }
    }
}
