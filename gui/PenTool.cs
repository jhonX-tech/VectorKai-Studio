using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal sealed partial class VectorCanvas
    {
        bool _pen,_penHolding,_penHover;
        PointF _tipPoint;
        Point _tipOrigin;
        readonly PenContour _draft=new PenContour();
        readonly Stack<PenKnot> _future=new Stack<PenKnot>();
        Color _penColor=Color.FromArgb(255,109,19);
        readonly Panel _penBar=new Panel{BackColor=Theme.Panel2,Visible=false,Size=new Size(408,40)};
        sealed class InkButton:FlatButton
        {
            internal Color Ink;
            internal InkButton():base("",false){AccessibleName="Color de pluma";}
            protected override void OnPaint(PaintEventArgs e){
                base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var brush=new SolidBrush(Ink)){
                    e.Graphics.FillEllipse(brush,11,7,20,20);e.Graphics.DrawEllipse(Pens.White,11,7,20,20);
                }
            }
        }
        readonly InkButton _ink=new InkButton();
        readonly FlatButton _finish=new FlatButton("Terminar",false){AccessibleName="Trazo abierto · Intro"};
        readonly FlatButton _closePath=new FlatButton("Cerrar",true){AccessibleName="Cerrar y rellenar"};
        readonly FlatButton _cancelPath=new FlatButton("",false){IconName="close",Ghost=true,AccessibleName="Cancelar · Esc"};
        static readonly float[] Weights={.5f,1,2,3,4,6,8,12,16,24,32,48,64};
        readonly DarkSelect _weight=new DarkSelect(Array.ConvertAll(Weights,w=>w+" px")){AccessibleName="Grosor del trazo"};
        float Weight {get{return Weights[_weight.SelectedIndex];}}
        internal bool PenPending {get{return _pen && _draft.Knots.Count>0;}}
        void BuildPen(){
            Controls.Add(_penBar);
            _penBar.Controls.AddRange(new Control[]{_ink,_weight,_finish,_closePath,_cancelPath});
            using(var path=Gfx.RoundRect(new Rectangle(0,0,408,40),9))_penBar.Region=new Region(path);
            _ink.SetBounds(4,3,42,34);_weight.SetBounds(51,3,92,34);_weight.SelectedIndex=4;
            _finish.SetBounds(150,3,108,34);_closePath.SetBounds(264,3,99,34);_cancelPath.SetBounds(368,3,36,34);
            _weight.SelectedIndexChanged+=delegate{Invalidate();Focus();};
            _ink.Ink=_penColor;
            _ink.Click+=delegate{
                using(var dlg=new ColorDialog{FullOpen=true,Color=_penColor}){
                    if(dlg.ShowDialog(FindForm())==DialogResult.OK){_ink.Ink=_penColor=dlg.Color;_ink.Invalidate();Invalidate();}
                }
                Focus();
            };
            _finish.Click+=delegate{FinishPen(false);};
            _closePath.Click+=delegate{FinishPen(true);};
            _cancelPath.Click+=delegate{CancelPen();};
        }
        void CancelPen(){
            Tool(0);Focus();Hint("Pluma cancelada. Pulsa P para empezar otro trazo.");
        }
        void ShowPen(bool active){
            if(_pen==active)return;
            _pen=active;_penHolding=_penHover=false;
            _draft.Knots.Clear();_draft.Closed=false;_future.Clear();
            _penBar.Visible=active;
            if(active){
                _penBar.BringToFront();Focus();
                Hint("Pluma · Clic para rectas, arrastra para curvas. Intro termina el trazo. Clic en el inicio para rellenar.");
            }else if(Capture)Capture=false;
            RefreshActions();
        }
        void RefreshPen(){
            _closePath.Enabled=_draft.Knots.Count>=3 && !_penHolding;
            _finish.Enabled=_draft.Knots.Count>=2 && !_penHolding;
            if(PenPending || _future.Count>0){
                _buttons[6].Enabled=PenPending;
                _buttons[7].Enabled=_future.Count>0;
            }
        }
        void PenUndo(bool redo){
            _penHolding=false;Capture=false;
            var knots=_draft.Knots;
            if(redo){if(_future.Count>0)knots.Add(_future.Pop());}
            else if(knots.Count>0){
                _future.Push(knots[knots.Count-1]);knots.RemoveAt(knots.Count-1);
            }
            RefreshActions();
        }
        void FinishPen(bool closed){
            if(!_pen || !CanEdit || _penHolding || _draft.Knots.Count<(closed?3:2))return;
            _draft.Closed=closed;
            try{
                int index=Vector.AddPenPath(_draft,_penColor,Weight);
                ShowPen(false);Tool(5);SelectShape(index);FinishEdit();Focus();
                Hint("Trazo creado · Doble clic para añadir un nodo. Clic derecho para editarlo. P para dibujar otro.");
            }catch(Exception ex){_draft.Closed=false;Hint(ex.Message);}
        }
        internal bool PenReady(){
            if(!PenPending)return true;
            Hint("Termina o cierra el trazo antes de continuar. Esc lo cancela.");
            return false;
        }
        internal bool PenKey(Keys key){
            if(key==Keys.P){Tool(9);return true;}
            if(_pen){
                if(key==Keys.Enter && _mode==2){FinishPen(false);return true;}
                if(key==Keys.Escape){CancelPen();return true;}
                if(key==Keys.Back || key==Keys.Delete){PenUndo(false);return true;}
            }
            if(_nodes && _shape>=0 && _anchor>=0 && Focused && _drag==null && !_moving){
                if(key==Keys.Delete || key==Keys.Back){ChangeKnot(_anchor,"delete");return true;}
                if(key==Keys.S){ChangeKnot(_anchor,"smooth");return true;}
                if(key==Keys.C){ChangeKnot(_anchor,"corner");return true;}
            }
            return false;
        }
        PointF ToDocument(Point pt,RectangleF f){
            return new PointF((pt.X-f.X)*Vector.Width/f.Width,(pt.Y-f.Y)*Vector.Height/f.Height);
        }
        static PointF Constrain(PointF anchor,PointF pt){
            double angle=Math.Atan2(pt.Y-anchor.Y,pt.X-anchor.X);
            angle=Math.Round(angle*4/Math.PI)*Math.PI/4;
            double size=Math.Sqrt(PenContour.Square(pt,anchor));
            return new PointF(anchor.X+(float)(size*Math.Cos(angle)),anchor.Y+(float)(size*Math.Sin(angle)));
        }
        PointF PenPoint(Point pt,RectangleF frame){
            var q=ToDocument(pt,frame);var knots=_draft.Knots;
            if(knots.Count>0 && (ModifierKeys&Keys.Shift)!=0)q=Constrain(knots[knots.Count-1].At,q);
            return q;
        }
        bool IsClosing(PointF p,RectangleF frame){
            float radius=9*Vector.Width/frame.Width;
            return _draft.Knots.Count>=3 && PenContour.Square(_draft.Knots[0].At,p)<=radius*radius;
        }
        void PenDown(Point pt){
            var frame=Frame();
            if(IsClosing(ToDocument(pt,frame),frame)){FinishPen(true);return;}
            if(!frame.Contains(pt))return;
            var q=PenPoint(pt,frame);
            if(q.X<0 || q.Y<0 || q.X>Vector.Width || q.Y>Vector.Height)return;
            var knots=_draft.Knots;
            if(knots.Count>0 && PenContour.Square(knots[knots.Count-1].At,q)<.0001f)return;
            knots.Add(new PenKnot(q));_future.Clear();_tipOrigin=pt;_penHolding=true;_penHover=false;
            Capture=true;RefreshActions();
        }
        void PenMove(Point pt){
            var frame=Frame();Cursor=Cursors.Cross;
            var knots=_draft.Knots;
            if(_penHolding && knots.Count>0){
                var k=knots[knots.Count-1];
                if(PenContour.Square(pt,_tipOrigin)<9){k.In=k.Out=null;}
                else{
                    PointF q=PenPoint(pt,frame);
                    k.Out=q;
                    k.In=(ModifierKeys&Keys.Alt)!=0?(PointF?)null:new PointF(2*k.At.X-q.X,2*k.At.Y-q.Y);
                }
            }else{
                if(IsClosing(ToDocument(pt,frame),frame)){
                    _tipPoint=knots[0].At;Cursor=Cursors.Hand;_penHover=true;
                }else{_tipPoint=PenPoint(pt,frame);_penHover=frame.Contains(pt);}
            }
            Invalidate();
        }
        void PenUp(Point pt){
            if(!_penHolding)return;
            PenMove(pt);_penHolding=false;Capture=false;RefreshActions();
        }
        static void Segment(GraphicsPath path,PenKnot a,PenKnot b){
            if(a.Out.HasValue || b.In.HasValue)path.AddBezier(a.At,a.Out??a.At,b.In??b.At,b.At);
            else path.AddLine(a.At,b.At);
        }
        void DrawDraft(Graphics g,RectangleF f){
            var knots=_draft.Knots;
            if(knots.Count==0)return;
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float sx=f.Width/Vector.Width,sy=f.Height/Vector.Height;
            using(var transform=new Matrix(sx,0,0,sy,f.X,f.Y))
            using(var stroke=new Pen(_penColor,Math.Max(1,Weight*sx)){LineJoin=LineJoin.Round})
            using(var guide=new Pen(Theme.Accent,1.5f))
            using(var edge=new Pen(Color.FromArgb(45,30,25),1.5f))
            using(var path=new GraphicsPath()){
                for(int i=1;i<knots.Count;i++)Segment(path,knots[i-1],knots[i]);
                var last=knots[knots.Count-1];
                bool closing=_penHover && IsClosing(_tipPoint,f);
                if(_penHover)Segment(path,last,closing?knots[0]:new PenKnot(_tipPoint));
                if(path.PointCount>1){
                    path.Transform(transform);
                    if(closing)using(var fill=new SolidBrush(Color.FromArgb(82,_penColor)))g.FillPath(fill,path);
                    g.DrawPath(stroke,path);
                }
                foreach(var k in knots){
                    float x=f.Left+k.At.X*sx,y=f.Top+k.At.Y*sy;
                    if(knots.Count<=16 || k==last || k==knots[0]){
                        foreach(var handle in new[]{k.In,k.Out})if(handle.HasValue){
                            float u=f.Left+handle.Value.X*sx,v=f.Top+handle.Value.Y*sy;
                            g.DrawLine(guide,x,y,u,v);g.FillEllipse(Brushes.White,u-4,v-4,8,8);g.DrawEllipse(edge,u-4,v-4,8,8);
                        }
                    }
                    g.FillRectangle(Brushes.White,x-4,y-4,8,8);g.DrawRectangle(edge,x-4,y-4,8,8);
                    if(k==knots[0])g.DrawEllipse(guide,x-9,y-9,18,18);
                }
            }
            g.Restore(state);
        }
        void ApplyContour(List<PenContour> contours,PenKnot active){
            var data=PenContour.Write(contours);
            Vector.ReshapePath(_shape,data);
            SelectShape(_shape);
            if(active!=null)SetAnchor(active.Index);
            FinishEdit();Focus();Invalidate();
        }
        void ChangeKnot(int index,string action){
            if(!_nodes || _data==null || !Vector.Visible(_shape) || _drag!=null || _moving)return;
            var contours=PenContour.Read(_data);
            foreach(var part in contours){
                int i=part.Knots.FindIndex(k=>k.Index==index);
                if(i<0)continue;
                if(!part.Reshape(i,action)){
                    Hint("No se puede aplicar a este nodo.");return;
                }
                ApplyContour(contours,action=="delete"?null:part.Knots[i]);return;
            }
        }
        bool InsertAt(Point pt){
            if(_data==null || !Vector.Visible(_shape))return false;
            var frame=Frame();
            float radius=8*Vector.Width/frame.Width,best=radius*radius,t=0;
            var at=ToDocument(pt,frame);var contours=PenContour.Read(_data);
            PenContour hit=null;int edge=-1;
            foreach(var part in contours){
                for(int i=0;i<part.Edges;i++){
                    float f=part.Closest(i,at,ref best);
                    if(f<0)continue;
                    edge=i;t=f;hit=part;
                }
            }
            if(hit==null)return false;
            ApplyContour(contours,hit.Split(edge,t));return true;
        }
        void NodeContext(Point pt){
            if(_drag!=null || _moving || _data==null || !Vector.Visible(_shape))return;
            NodeMenu(pt).Show(this,pt);
        }
        ContextMenuStrip NodeMenu(Point pt){
            bool handle;int i=Nearest(pt,Frame(),out handle);
            if(handle)i=_anchor;
            var menu=Theme.TransientMenu(this);
            if(i<0){
                menu.Items.Add(Idioma.T("Añadir nodo"),null,delegate{if(!InsertAt(pt))Hint("Haz doble clic sobre el borde de la figura seleccionada.");});
            }else{
                SetAnchor(i);Invalidate();
                menu.Items.Add(Idioma.T("Nodo suave")+"     S",null,delegate{ChangeKnot(i,"smooth");});
                menu.Items.Add(Idioma.T("Esquina")+"     C",null,delegate{ChangeKnot(i,"corner");});
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(Idioma.T("Eliminar nodo"),null,delegate{ChangeKnot(i,"delete");});
            }
            float width=Vector.PenWidth(_shape);
            if(width>0){
                menu.Items.Add(new ToolStripSeparator());
                var sizes=new ToolStripMenuItem(Idioma.T("Grosor del trazo")+"   "+width+" px");
                var options=(ToolStripDropDownMenu)sizes.DropDown;
                options.Renderer=menu.Renderer;options.BackColor=menu.BackColor;options.ForeColor=menu.ForeColor;
                options.ShowImageMargin=false;options.ShowCheckMargin=true;
                foreach(float size in Weights){
                    var item=new ToolStripMenuItem(size+" px"){Checked=size==width};
                    item.Click+=delegate{
                        if(Vector.SetPenWidth(_shape,size))FinishEdit();
                        Focus();
                    };
                    sizes.DropDownItems.Add(item);
                }
                menu.Items.Add(sizes);
            }
            return menu;
        }
    }
}