using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        // Las coordenadas de la figura y del degradado permanecen locales.
        // Una matriz independiente permite mover incluso primitivas nativas.
        static Matrix MatrixOf(float[] a){
            return a==null?new Matrix():new Matrix(a[0],a[1],a[2],a[3],a[4],a[5]);
        }
        static string MatrixText(float[] a){
            return "matrix("+string.Join(" ",Array.ConvertAll(a,v=>v.ToString("0.######",CultureInfo.InvariantCulture)))+")";
        }
        static float[] ReadMatrix(ref string value) {
            if(string.IsNullOrEmpty(value) || !value.StartsWith("matrix("))return null;
            int end=value.IndexOf(')');
            string[] parts=value.Substring(7,end-7).Split(' ');
            value=value.Substring(end+1).Trim();
            if(parts.Length!=6)throw new FormatException("SVG matrix");
            return Array.ConvertAll(parts,F);
        }
        static void Rebound(Shape s){s.Measure();}
        internal float[] TransformOf(int index){return _shapes[index].World;}
        internal void TransformTo(int index,float[] a){
            var s=_shapes[index];s.World=a;
            Rebound(s);if(_renderer!=null)_renderer.Refit(index);
        }
        internal void CommitTransform(int index,float[] before,float[] after) {
            Commit(new Change{Shape=index,IsTransform=true,From=before,To=after});
        }
        internal void Transform(int index,int action,float dx,float dy) {
            if(!Visible(index))return;
            var s=_shapes[index];var box=s.WorldBounds;
            float x=box.Left+box.Width/2,y=box.Top+box.Height/2;
            using(var m=MatrixOf(s.World)){
                if(action==0)m.Translate(dx,dy,MatrixOrder.Append);
                else {
                    m.Translate(-x,-y,MatrixOrder.Append);
                    if(action==1)m.Scale(-1,1,MatrixOrder.Append);
                    else if(action==2)m.Scale(1,-1,MatrixOrder.Append);
                    else m.Rotate(action==3?-90:90,MatrixOrder.Append);
                    m.Translate(x,y,MatrixOrder.Append);
                }
                CommitTransform(index,s.World,m.Elements);
            }
        }
    }

    internal sealed partial class VectorCanvas
    {
        readonly Panel _transforms=new Panel {Width=182,Height=46,Visible=false,BackColor=Theme.Panel2};
        bool _moving;
        float[] _previous;
        void BuildTransforms(){
            Controls.Add(_transforms);
            var names=new[]{"Reflejar horizontalmente","Reflejar verticalmente","Girar 90° a la izquierda","Girar 90° a la derecha"};
            var icons=new[]{"flipX","flipY","ccw","cw"};
            for(int k=0;k<4;k++){
                int id=k+1;
                var b=new FlatButton("",false){Ghost=true,IconName=icons[k],AccessibleName=names[k]};
                b.SetBounds(4+43*k+(k>=2?6:0),4,38,38);
                b.Click+=delegate{TransformSelection(id,0,0);};
                _transforms.Controls.Add(b);
            }
            using(var path=Gfx.RoundRect(new Rectangle(0,0,182,46),10))_transforms.Region=new Region(path);
            _transforms.Paint+=delegate(object sender,PaintEventArgs e){
                using(var line=new Pen(Theme.Border))e.Graphics.DrawLine(line,91,11,91,35);
            };
        }
        internal void TransformSelection(int id,float dx,float dy){
            if(!_nodes || !CanEdit || _shape<0 || _moving || _drag!=null)return;
            Vector.Transform(_shape,id,dx,dy);
            _data=Vector.Geometry(_shape);
            FinishEdit();Focus();
        }
        internal bool MoveKey(Keys key){
            if(!_nodes || !Focused || _shape<0 || (key&(Keys.Alt|Keys.Control))!=0)return false;
            int amount=(key&Keys.Shift)!=0?10:1;
            switch(key&Keys.KeyCode) {
                case Keys.Left:TransformSelection(0,-amount,0);break;
                case Keys.Right:TransformSelection(0,amount,0);break;
                case Keys.Up:TransformSelection(0,0,-amount);break;
                case Keys.Down:TransformSelection(0,0,amount);break;
                default:return false;
            }
            return true;
        }
        void BeginMove(Point p){
            if(_shape<0)return;
            _origin=p;_previous=Vector.TransformOf(_shape);
            _moving=true;Capture=true;
        }
        void MoveTo(Point p,RectangleF frame){
            var a=_previous==null?new float[]{1,0,0,1,0,0}:(float[])_previous.Clone();
            a[4]+=(p.X-_origin.X)*Vector.Width/frame.Width;
            a[5]+=(p.Y-_origin.Y)*Vector.Height/frame.Height;
            Vector.TransformTo(_shape,p==_origin?_previous:a);
            _data=Vector.Geometry(_shape);
            Invalidate();
        }
        void FinishMove(bool commit){
            var after=Vector.TransformOf(_shape);
            _moving=false;Capture=false;
            if(commit && after!=_previous){
                Vector.CommitTransform(_shape,_previous,after);FinishEdit();
            }else{
                Vector.TransformTo(_shape,_previous);
                _data=Vector.Geometry(_shape);
                Invalidate();
            }
            _previous=null;
        }
    }
}