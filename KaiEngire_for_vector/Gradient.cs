using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace KaiEngire_for_vector
{
    internal sealed class Gradient {
        public bool Radial;
        public PointF Start, End;
        public readonly List<Color> Stops=new List<Color>();
        public readonly List<float> Offsets=new List<float>();
        public PointF Center=new PointF(.5f,.5f);
        public Color Inner {get{return Stops[0];}}
        public Color Outer {get{return Stops[Stops.Count-1];}}
        public string Id;
        private ColorBlend RadialBlend(float opacity) {
            int n=Stops.Count;
            var b=new ColorBlend(n);
            for(int i=0;i<n;i++){
                int k=n-1-i;
                b.Colors[i]=Alpha(Stops[k],opacity); b.Positions[i]=1-Offsets[k];
            }
            return b;
        }

        static Color Alpha(Color c,float opacity){return Color.FromArgb((int)Math.Round(c.A*opacity),c);}
        public void Draw(Graphics g,Primitive shape) {
            var inner=Alpha(Inner,shape.Opacity);var outer=Alpha(Outer,shape.Opacity);
            if(!Radial) {
                // SVG prolonga el color extremo cuando se arrastra un nodo
                // más allá del eje. GDI+ de forma predeterminada repetiría la rampa.
                float dx=End.X-Start.X,dy=End.Y-Start.Y,len=dx*dx+dy*dy;
                if(len==0)return;
                var r=shape.Bounds;
                float t=((r.Left-Start.X)*dx+(r.Top-Start.Y)*dy)/len;
                float u=r.Width*dx/len,v=r.Height*dy/len;
                // Margen en los extremos para evitar que GDI+ repita el inicio de la rampa al redondear.
                float lo=Math.Min(0,t+Math.Min(0,u)+Math.Min(0,v))-.05f;
                float hi=Math.Max(1,t+Math.Max(0,u)+Math.Max(0,v))+.05f;
                var first=new PointF(Start.X+lo*dx,Start.Y+lo*dy);
                var last=new PointF(Start.X+hi*dx,Start.Y+hi*dy);
                var blend=new ColorBlend(Stops.Count+2);
                blend.Colors[0]=inner;
                for(int i=0;i<Stops.Count;i++){
                    blend.Colors[i+1]=Alpha(Stops[i],shape.Opacity);blend.Positions[i+1]=(Offsets[i]-lo)/(hi-lo);
                }
                blend.Colors[Stops.Count+1]=outer;
                blend.Positions[Stops.Count+1]=1f;
                using(var brush=new LinearGradientBrush(first,last,inner,outer)) {
                    brush.WrapMode=WrapMode.TileFlipXY;
                    brush.InterpolationColors=blend;
                    g.FillPath(brush,shape.Path);
                }
                return;
            }
            using(var circle=new GraphicsPath()) {
                var box=shape.Bounds;
                if(box.Width<=0 || box.Height<=0)return;
                box.Offset((Center.X-.5f)*box.Width,(Center.Y-.5f)*box.Height);
                circle.AddEllipse(box);
                using(var brush=new PathGradientBrush(circle)) {
                    brush.CenterPoint=new PointF(box.Left+box.Width/2,box.Top+box.Height/2);
                    brush.CenterColor=inner;
                    brush.SurroundColors=new[]{outer};
                    if(Stops.Count>2)brush.InterpolationColors=RadialBlend(shape.Opacity);
                    if(outer.A>0)using(var solid=new SolidBrush(outer)){
                        if(outer.A==255 && shape.Opacity==1)g.FillPath(solid,shape.Path);
                        else using(var outside=new Region(shape.Path)){outside.Exclude(circle);g.FillRegion(solid,outside);}
                    }
                    var old=g.Save();
                    try {
                        g.SetClip(shape.Path,CombineMode.Intersect);
                        g.FillPath(brush,circle);
                    } finally {g.Restore(old);}
                }
            }
        }
    }
}
