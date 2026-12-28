// Lienzo único, con la misma transformación para ambos lados del comparador.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal sealed partial class VectorCanvas : DarkControl
    {
        private float _zoom = 1, _split = .5f;
        private PointF _offset;
        private Point _last;
        private bool _dividing;
        private int _mode = 2;
        private bool _magnify, _outline, _checker=true;
        readonly Panel _tools=new Panel{Width=52,Height=462,BackColor=Theme.Panel2};
        readonly FlatButton[] _buttons=new FlatButton[10];
        int _toolStep=43;
        private TextureBrush _dots;
        public event Action ShowVector,TextRequested;

        internal void Tool(int i)
        {
            if((i==1 || i==5 || i==8) && !PenReady())return;
            if(i==8){if(CanEdit && Vector!=null && TextRequested!=null)TextRequested();return;}
            if(i==6 || i==7){Undo(i==7);return;}
            if(i==0 || i==1 || i==5 || i==9){
                if((i==5 || i==9) && (!CanEdit || Vector==null))return;
                EndDrag(false);
                if(_nodes && i!=5){SelectShape(-1);Hint("Edición de nodos finalizada. Los cambios se conservan en esta versión.");}
                _magnify=i==1;_nodes=i==5;
                if(i==9 && ShowVector!=null)ShowVector();
                ShowPen(i==9);
                if(_nodes){
                    if(ShowVector!=null)ShowVector();
                    Hint("Nodos   ·   Selecciona una figura y arrastra un punto. Los círculos ajustan la curva.   ·   Esc para salir");
                }
            }
            if(i==2)ResetZoom();
            if(i==3){_outline=!_outline;if(_outline && ShowVector!=null)ShowVector();}
            if(i==4)_checker=!_checker;
            bool[] active={!_magnify && !_nodes && !_pen,_magnify,false,_outline,!_checker,_nodes,false,false,false,_pen};
            for(int k=0;k<_buttons.Length;k++){_buttons[k].Active=active[k];_buttons[k].Invalidate();}
            Invalidate();
        }
        internal void BindTools(ToolTip tip) {
            for(int k=0;k<_buttons.Length;k++)tip.SetToolTip(_buttons[k],Idioma.T(_buttons[k].AccessibleName));
            foreach(Control c in _penBar.Controls)tip.SetToolTip(c,Idioma.T(c.AccessibleName));
            foreach(Control c in _transforms.Controls)tip.SetToolTip(c,Idioma.T(c.AccessibleName));
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if(_transforms!=null)_transforms.Location=new Point(Math.Max(1,Width-_transforms.Width-15),12);
            if(_penBar!=null)_penBar.Location=new Point(Math.Max(65,(Width-_penBar.Width)/2),3);
            if(_tools!=null && _buttons!=null && _buttons[9]!=null)ArrangeTools();
        }
        void ArrangeTools(){
            // Compactar en las ventanas pequeñas para que T, deshacer y rehacer sigan accesibles.
            int step=Math.Max(24,Math.Min(43,(Height-40)/10));
            if(step!=_toolStep || _tools.Region==null){
                _toolStep=step;
                _tools.Height=step*10+32;
                using(var path=Gfx.RoundRect(new Rectangle(0,0,_tools.Width,_tools.Height),12))_tools.Region=new Region(path);
                int[] order={0,4,5,6,7,1,8,9,3,2};
                for(int k=0;k<_buttons.Length;k++){
                    int row=order[k];
                    _buttons[k].SetBounds(7,7+step*row+(row>5?11:0)+(row>7?11:0),38,step-5);
                }
                _tools.Invalidate();
            }
            _tools.Location=new Point(Width<800?10:21,Math.Max(0,(Height-_tools.Height)/2));
        }
        private readonly TextureBrush _grid;
        public Bitmap Original { get; private set; }
        public SvgPreview Vector { get; private set; }
        public event Action<string> FileDropped, ZoomChanged;
        public int Mode { get { return _mode; } set { if(value!=2 && _nodes)Tool(0);_mode=value;_penBar.Visible=_pen && value==2; Invalidate(); } }
        public float Zoom { get { return _zoom; } }

        public VectorCanvas()
        {
            BackColor = Theme.Bg;
            AllowDrop = true;
            Cursor = Cursors.Hand;
            AccessibleName = "Lienzo de comparación";
            Controls.Add(_tools);
            BuildTransforms();BuildPen();
            _tools.Paint+=delegate(object sender,PaintEventArgs e){
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var line=new Pen(Color.FromArgb(60,61,65)))
                using(var path=Gfx.RoundRect(new Rectangle(0,0,_tools.Width-1,_tools.Height-1),11)){
                    e.Graphics.DrawPath(line,path);
                    e.Graphics.DrawLine(line,12,10+6*_toolStep,40,10+6*_toolStep);
                    e.Graphics.DrawLine(line,12,21+8*_toolStep,40,21+8*_toolStep);
                }
            };
            string[] icons={"hand","mag","fit","curve","grid","anchor","undo","redo","type","nib"};
            string[] hints={"Desplazar","Lupa · Alt para reducir","Encajar","Alternar contornos del vector","Alternar fondo blanco y transparencia","Editar nodos · N","Deshacer · Ctrl + Z","Rehacer · Ctrl + Y","Editor de texto · T","Pluma · P"};
            for(int k=0;k<_buttons.Length;k++) {
                int slot=k;
                var button=new FlatButton("",false){Ghost=true,Active=k==0,IconName=icons[k],AccessibleName=hints[k]};
                button.Click+=delegate {if(slot!=0 || PenReady())Tool(slot);};
                _buttons[k]=button;
                _tools.Controls.Add(button);
            }
            ArrangeTools();
            using(var tile=new Bitmap(20,20))
            using(var g=Graphics.FromImage(tile))
            using(var dot=new SolidBrush(Color.FromArgb(36,37,40))) {
                g.Clear(Theme.Bg);g.FillRectangle(dot,9,9,2,2);_dots=new TextureBrush(tile);
            }
            using (var tile = new Bitmap(20,20))
            using (var g = Graphics.FromImage(tile))
            using (var b = new SolidBrush(Color.FromArgb(211,218,227)))
            {
                g.Clear(Color.FromArgb(235,239,244));
                g.FillRectangle(b,0,0,10,10); g.FillRectangle(b,10,10,10,10);
                _grid = new TextureBrush(tile);
            }
        }

        public void SetOriginal(Bitmap bmp)
        {
            if (Original != null) Original.Dispose();
            Original = bmp;
            if(bmp==null){_outline=false;_checker=true;Tool(0);}
            ResetZoom();
        }
        public void SetVector(SvgPreview svg)
        {
            if(_pen)Tool(0);
            EndDrag(false);SelectShape(-1);
            if (Vector != null) Vector.Dispose();
            Vector = svg;
            CanEdit=svg!=null;
            Invalidate();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                if (Original != null) { Original.Dispose(); Original = null; }
                if (Vector != null) { Vector.Dispose(); Vector = null; }
                _grid.Dispose();_dots.Dispose();
            }
            base.Dispose(disposing);
        }
        protected override void OnDragEnter(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }
        protected override void OnDragDrop(DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0 && FileDropped != null) FileDropped(files[0]);
        }

        public void ResetZoom()
        {
            _offset = PointF.Empty; _split = .5f; SetZoom(1);
        }
        public void SetZoom(float z) { ZoomAt(z, new Point(Width/2, Height/2)); }
        private void ZoomAt(float z, Point anchor)
        {
            z = Math.Max(.25f,Math.Min(24f,z));
            float ratio = z/_zoom;
            _offset.X = (anchor.X-Width/2f)*(1-ratio) + _offset.X*ratio;
            _offset.Y = (anchor.Y-Height/2f)*(1-ratio) + _offset.Y*ratio;
            _zoom = z;
            if (_zoom <= 1) _offset = PointF.Empty;
            if (ZoomChanged != null) ZoomChanged((100*z).ToString("0",CultureInfo.InvariantCulture)+"%");
            Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if(_drag!=null || _moving || _penHolding)return;
            ZoomAt(_zoom * (e.Delta > 0 ? 1.25f : .8f),e.Location);
        }
        private RectangleF Frame()
        {
            float w=Original!=null?Original.Width:Vector.Width,h=Original!=null?Original.Height:Vector.Height;
            float scale=Math.Min(Math.Max(1,Width-154f)/w,Math.Max(1,Height-(Height>500?80f:42f))/h)*_zoom;
            return new RectangleF((Width-w*scale)/2+_offset.X,(Height-h*scale)/2+_offset.Y,w*scale,h*scale);
        }
        internal bool AdjustComparison(Keys key){
            if(_mode!=1 || Original==null || Vector==null)return false;
            if(key==(Keys.Alt|Keys.Left))_split=Math.Max(.025f,_split-.05f);
            else if(key==(Keys.Alt|Keys.Right))_split=Math.Min(.975f,_split+.05f);
            else if(key==(Keys.Alt|Keys.Home))_split=.5f;
            else return false;
            Invalidate();return true;
        }
        private bool OnDivider(Point pt) {
            if(_mode!=1 || Vector==null || Original==null)return false;
            var b=RectangleF.Intersect(ClientRectangle,Frame());
            return pt.Y>=b.Top && pt.Y<b.Bottom && Math.Abs(pt.X-b.Left-_split*b.Width)<16;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button==MouseButtons.Right && CanEdit){
                Focus();
                if(_pen && _mode==2)PenUndo(false);
                else if(_nodes)NodeContext(e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            Focus(); _last = e.Location;
            if(_pen && _mode==2 && CanEdit){PenDown(e.Location);return;}
            if(_nodes && CanEdit){
                if(e.Clicks==2 && _data!=null){
                    bool handle;
                    if(Nearest(e.Location,Frame(),out handle)<0 && InsertAt(e.Location))return;
                }
                NodeDown(e.Location);return;
            }
            _dividing=OnDivider(e.Location);
            if(_magnify && !_dividing){ZoomAt(_zoom*((ModifierKeys&Keys.Alt)==Keys.Alt?.8f:1.25f),e.Location);return;}
            Capture = true;
        }
        protected override void OnMouseUp(MouseEventArgs e) { if(_penHolding){PenUp(e.Location);return;} if(_moving)MoveTo(e.Location,Frame());EndDrag(true); Capture = false; _dividing = false; }
        protected override void OnDoubleClick(EventArgs e) { if(!_nodes && !_pen)ResetZoom(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if(_pen && _mode==2 && CanEdit){PenMove(e.Location);return;}
            if(_nodes && CanEdit){NodeMove(e);return;}
            Cursor = _dividing || OnDivider(e.Location) ? Cursors.VSplit : _magnify ? Cursors.Cross : Cursors.Hand;
            if (!Capture || e.Button != MouseButtons.Left) return;
            if(_dividing) {
                var b=RectangleF.Intersect(ClientRectangle,Frame());
                _split=Math.Max(.025f,Math.Min(.975f,(e.X-b.Left)/Math.Max(1f,b.Width)));
            }
            else { _offset.X += e.X-_last.X; _offset.Y += e.Y-_last.Y; }
            _last = e.Location;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.FillRectangle(_dots,ClientRectangle);
            if (Width < 48 || Height < 48) return;
            if (Original == null && Vector == null) {
                Gfx.Text(g,"Sin vista previa",Theme.Body,ClientRectangle,Theme.Muted,TextFormatFlags.HorizontalCenter);
                return;
            }
            float w = Original != null ? Original.Width : Vector.Width;
            float h = Original != null ? Original.Height : Vector.Height;
            var rect=Frame();
            float scale=rect.Width/w;
            var bounds=RectangleF.Intersect(ClientRectangle,rect);
            if(bounds.IsEmpty)return;
            if(_checker && !_outline)g.FillRectangle(_grid,bounds);
            else g.FillRectangle(Brushes.White,bounds);
            int x=(int)Math.Round(bounds.Left+_split*bounds.Width);
            bool compare = _mode == 1 && Vector != null && Original != null;
            if (Original != null && (_mode != 2 || Vector == null)) {
                var state = g.Save();
                if (compare) g.SetClip(new Rectangle(0,0,x,Height));
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.InterpolationMode = scale > 1 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear;
                g.DrawImage(Original,rect, new RectangleF(0,0,w,h), GraphicsUnit.Pixel);
                g.Restore(state);
            }
            if (Vector != null && (_mode != 0 || Original == null)) {
                var state = g.Save();
                if (compare) g.SetClip(new Rectangle(x,0,Width-x,Height));
                Vector.Draw(g,rect,_outline);
                g.Restore(state);
            }
            if(_pen && CanEdit && _mode==2)DrawDraft(g,rect);
            if(_nodes && CanEdit && _mode==2)DrawNodes(g,rect);
            if (compare) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int cy = (int)(bounds.Top+bounds.Height/2);

                using (var light = new Pen(Theme.AccentHover,1.5f))
                using (var handle = new SolidBrush(Theme.Panel)) {
                    g.DrawLine(light,x,bounds.Top,x,bounds.Bottom);
                    g.FillEllipse(handle,x-15,cy-15,30,30);
                    g.DrawEllipse(light,x-15,cy-15,30,30);
                    g.DrawLines(light,new[]{new Point(x-4,cy-4),new Point(x-8,cy),new Point(x-4,cy+4)});
                    g.DrawLines(light,new[]{new Point(x+4,cy-4),new Point(x+8,cy),new Point(x+4,cy+4)});
                }
                int tagX=(int)bounds.Left+14;
                if(_tools.Bounds.IntersectsWith(new Rectangle(tagX,(int)bounds.Top+14,82,26)))tagX=_tools.Right+10;
                if(x-tagX>92)TagView(g,"Original",tagX,(int)bounds.Top+14);
                if(bounds.Right-x>108)TagView(g,"Vector",(int)bounds.Right-96,(int)bounds.Top+14);
            }
        }
        private static void TagView(Graphics g, string text, int x,int y)
        {
            var rect = new Rectangle(x,y,82,26);
            using (var path = Gfx.RoundRect(rect,5))
            using (var b = new SolidBrush(Color.FromArgb(229,Theme.Panel))) g.FillPath(b,path);
            Gfx.Text(g,text,Theme.Caption,rect,Theme.Text,TextFormatFlags.HorizontalCenter);
        }
    }
}
