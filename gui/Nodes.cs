using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal sealed partial class VectorCanvas
    {
        bool _nodes,_canEdit;
        int _shape=-1,_anchor=-1;
        PathData _data;
        int[] _anchors=new int[0];
        readonly List<int> _handles=new List<int>();
        // Un cierre explícito puede tener dos índices para el mismo nodo.
        readonly Dictionary<int,int> _seams=new Dictionary<int,int>();
        int[] _drag;
        PointF[] _before;
        Point _origin;
        internal event Action<string> Message;
        internal event Action Edited;
        internal event Action<SvgPreview.Layer> Selected;
        internal bool CanEdit {
            get{return _canEdit;}
            set{
                _canEdit=value;
                if(!value && (_nodes || _pen))Tool(0);
                RefreshActions();
            }
        }
        internal void RefreshActions(){
            bool ready=CanEdit && Vector!=null;
            _buttons[9].Enabled=_buttons[5].Enabled=_buttons[8].Enabled=ready;
            _buttons[6].Enabled=ready && Vector.Edited;
            _buttons[7].Enabled=ready && Vector.History.CanRedo;
            if(_pen)RefreshPen();
            if(_shape>=0 && (Vector==null || !Vector.Visible(_shape)))SelectShape(-1);
            Invalidate();
        }
        internal void FinishEdit(){
            RefreshActions();
            if(Edited!=null)Edited();
        }
        void Hint(string s){if(Message!=null)Message(s);}
        internal void Undo(bool redo) {
            if(!CanEdit || Vector==null)return;
            if(_pen && (PenPending || _future.Count>0)){PenUndo(redo);return;}
            if(_drag!=null || _moving){EndDrag(false);return;}
            int index=Vector.History.Position-(redo?0:1);
            if(index>=0 && index<Vector.History.Entries.Count && Vector.History.Entries[index].Snapshot!=null)Tool(0);
            if(!Vector.Step(redo))return;
            if(_shape>=0){
                if(Vector.History.Entries[index].NewPath!=null)SelectShape(_shape);
                else _data=Vector.Geometry(_shape);
            }
            FinishEdit();
            Hint((redo?"Rehecho":"Deshecho")+"   ·   "+(Vector.Edited?"Cambios en esta versión":"Trazado original"));
        }
        internal void EscapeEdit() {
            if(_drag!=null || _moving)EndDrag(false);
            else if(_nodes)Tool(0);
        }
        internal void SelectLayer(SvgPreview.Layer layer) {
            if(!CanEdit || Vector==null || !PenReady())return;
            if(layer.Locked){Hint("Capa bloqueada");return;}
            int index=Vector.FirstShape(layer);
            if(!Vector.Visible(index)){Hint("Activa el ojo de esta capa para editar sus nodos.");return;}
            Tool(5);SelectShape(index);Focus();
        }
        void SelectShape(int index) {
            _transforms.Visible=index>=0;
            if(index>=0)_transforms.BringToFront();
            _shape=index;_anchor=-1;_handles.Clear();_seams.Clear();
            _data=index<0?null:Vector.Geometry(index);
            if(_data!=null) {
                var points=new List<int>();
                int start=0;
                for(int i=0;i<_data.Points.Length;i++){
                    int type=_data.Types[i]&7;
                    if(type==0)start=i;
                    if(type==3)i+=2;
                    if(i!=start && (_data.Types[i]&128)!=0 && _data.Points[i]==_data.Points[start]){
                        _seams[start]=i;
                    }else points.Add(i);
                }
                _anchors=points.ToArray();
                Hint("Nodos   ·   "+_anchors.Length+" puntos   ·   Doble clic en el borde para añadir un nodo. Clic derecho para editarlo.");
            }
            if(Selected!=null)Selected(index<0?null:Vector.GroupOf(index));
            Invalidate();
        }
        void SetAnchor(int k){
            _anchor=k;
            _handles.Clear();
            int end;
            if(!_seams.TryGetValue(k,out end))end=k;
            if((_data.Types[end]&7)==3)_handles.Add(end-1);
            if(k+1<_data.Types.Length && (_data.Types[k+1]&7)==3)_handles.Add(k+1);
        }
        PointF Pixel(int k,RectangleF frame) {
            PointF p=_data.Points[k];
            return new PointF(frame.X+p.X*frame.Width/Vector.Width,frame.Y+p.Y*frame.Height/Vector.Height);
        }
        int Nearest(Point p,RectangleF frame,out bool handle) {
            handle=false;
            if(_data==null)return -1;
            float best=64;
            int hit=-1;
            foreach(int i in _anchors) {
                var v=Pixel(i,frame);
                float dx=p.X-v.X,dy=p.Y-v.Y,dist=dx*dx+dy*dy;
                if(dist<best){hit=i;best=dist;}
            }
            foreach(int i in _handles) {
                var v=Pixel(i,frame);
                float dx=p.X-v.X,dy=p.Y-v.Y,dist=dx*dx+dy*dy;
                if(dist<best){hit=i;best=dist;handle=true;}
            }
            return hit;
        }
        void NodeDown(Point p){
            var frame=Frame();
            bool handle;
            int index=Nearest(p,frame,out handle);
            if(index<0) {
                float scale=Vector.Width/frame.Width;
                var at=new PointF((p.X-frame.X)*scale,(p.Y-frame.Y)*Vector.Height/frame.Height);
                SelectShape(frame.Contains(p)?Vector.Hit(at,4*scale):-1);
                BeginMove(p);
                return;
            }
            var slots=new List<int>{index};
            if(!handle) {
                SetAnchor(index);
                int other;
                if(_seams.TryGetValue(index,out other))slots.Add(other);
                slots.AddRange(_handles);
            }
            _drag=slots.ToArray();
            _before=slots.ConvertAll(i=>_data.Points[i]).ToArray();
            _origin=p;Capture=true;Invalidate();
        }
        void NodeMove(MouseEventArgs e) {
            var f=Frame();
            if(_moving){Cursor=Cursors.SizeAll;MoveTo(e.Location,f);return;}
            if(_drag==null){
                bool handle;
                Cursor=Nearest(e.Location,f,out handle)>=0?Cursors.SizeAll:Cursors.Cross;
                return;
            }
            if(e.Button!=MouseButtons.Left)return;
            float dx=(e.X-_origin.X)*Vector.Width/f.Width,dy=(e.Y-_origin.Y)*Vector.Height/f.Height;
            for(int i=0;i<_drag.Length;i++)
                _data.Points[_drag[i]]=new PointF(_before[i].X+dx,_before[i].Y+dy);
            Vector.SetGeometry(_shape,_data);
            Invalidate();
        }
        internal void EndDrag(bool commit) {
            if(_moving){FinishMove(commit);return;}
            if(_drag==null)return;
            var indices=_drag;_drag=null;
            Capture=false;
            if(commit){
                var after=Array.ConvertAll(indices,i=>_data.Points[i]);
                if(Vector.CommitMove(_shape,indices,_before,after))FinishEdit();
            }else{
                for(int i=0;i<indices.Length;i++)_data.Points[indices[i]]=_before[i];
                Vector.SetGeometry(_shape,_data);
            }
            Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            base.OnMouseCaptureChanged(e);
            if(!Capture && _penHolding)PenUndo(false);
            if(!Capture && (_drag!=null || _moving))EndDrag(false);
        }
        void DrawNodes(Graphics g,RectangleF frame) {
            if(_data==null || !Vector.Visible(_shape))return;
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var outline=new Pen(Color.FromArgb(205,30,31,37),2.8f))
            using(var ink=new Pen(Theme.Accent,1.4f))
            using(var dark=new Pen(Color.FromArgb(28,28,33),1.2f))
            using(var selected=new SolidBrush(Theme.Accent))
            using(var path=new GraphicsPath(_data.Points,_data.Types,FillMode.Alternate))
            using(var matrix=new Matrix(frame.Width/Vector.Width,0,0,frame.Height/Vector.Height,frame.X,frame.Y)) {
                path.Transform(matrix);
                g.DrawPath(outline,path); g.DrawPath(ink,path);
                foreach(int i in _handles) {
                    if(_data.Points[i]==_data.Points[_anchor])continue;
                    var a=Pixel(_anchor,frame);var p=Pixel(i,frame);
                    g.DrawLine(outline,a,p);g.DrawLine(ink,a,p);
                }
                var last=new PointF(-100,-100);
                foreach(int i in _anchors){
                    PointF p=Pixel(i,frame);
                    if(p.X< -5 || p.Y< -5 || p.X>Width+5 || p.Y>Height+5)continue;
                    if(i!=_anchor && Math.Abs(last.X-p.X)<7 && Math.Abs(last.Y-p.Y)<7)continue;
                    last=p;
                    g.FillRectangle(i==_anchor?selected:Brushes.White,p.X-3.5f,p.Y-3.5f,7,7);
                    g.DrawRectangle(dark,p.X-3.5f,p.Y-3.5f,7,7);
                }
                foreach(int i in _handles) {
                    if(_data.Points[i]==_data.Points[_anchor])continue;
                    var p=Pixel(i,frame);
                    g.FillEllipse(selected,p.X-4.5f,p.Y-4.5f,9,9);
                    g.DrawEllipse(dark,p.X-4.5f,p.Y-4.5f,9,9);
                }
            }
            g.Restore(state);
        }
    }
}