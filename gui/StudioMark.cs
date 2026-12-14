using System.Drawing;
using System.Drawing.Drawing2D;

namespace VectorKai.Ui
{
    // La firma se dibuja en curvas tanto en el estudio como en el instalador.
    internal static class StudioMark
    {
        public const string Name="jhonX-tech";
        public static void Draw(Graphics g,Rectangle bounds)
        {
            if(bounds.Width<1 || bounds.Height<1) return;
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var font=new FontFamily("Segoe UI"))
            using(var white=new GraphicsPath())
            using(var warm=new GraphicsPath())
            using(var type=(StringFormat)StringFormat.GenericTypographic.Clone())
            {
                white.AddString("jhon",font,(int)FontStyle.Bold,78,new PointF(5,17),type);
                float x=white.GetBounds().Right+2;
                warm.AddString("X",font,(int)FontStyle.Bold,89,new PointF(x,5),type);
                warm.AddString("-tech",font,(int)FontStyle.Bold,76,new PointF(warm.GetBounds().Right-1,19),type);
                float width=warm.GetBounds().Right+4;
                float scale=System.Math.Min(bounds.Width/width,bounds.Height/116f);
                g.TranslateTransform(bounds.Left+(bounds.Width-width*scale)/2,bounds.Top+(bounds.Height-116*scale)/2);
                g.ScaleTransform(scale,scale);
                using(var gradient=new LinearGradientBrush(new Point(0,27),new Point(0,101),Color.FromArgb(255,147,25),Color.FromArgb(255,47,23))){
                    g.FillPath(Brushes.White,white);
                    g.FillPath(gradient,warm);
                }
                using(var pen=new Pen(Color.FromArgb(255,119,17),5)){
                    pen.LineJoin=LineJoin.Miter;
                    g.DrawLines(pen,new[]{new Point(80,32),new Point(74,12),new Point(88,20),
                        new Point(97,6),new Point(108,19),new Point(122,10),new Point(118,29)});
                    g.DrawBezier(pen,82,32,95,29,104,27,118,29);
                }
                using(var red=new SolidBrush(Color.FromArgb(255,45,37)))
                    g.FillPolygon(red,new[]{new PointF(x-8,109),new PointF(x+19,101),new PointF(width-24,98),new PointF(x+31,106)});
            }
            g.Restore(state);
        }
    }
}