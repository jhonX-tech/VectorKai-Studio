using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal static class Glyph
    {
        static void Lines(Graphics g,Pen pen,params int[] xy)
        {
            var points=new Point[xy.Length/2];
            for(int i=0;i<points.Length;i++) points[i]=new Point(xy[2*i],xy[2*i+1]);
            g.DrawLines(pen,points);
        }

        public static void Label(Graphics g,string icon,string text,Font font,Rectangle bounds,Color color,Color ink)
        {
            if(!string.IsNullOrEmpty(icon)) {
                int w=string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text,font,Size.Empty,TextFormatFlags.NoPadding).Width;
                if(w+25<=bounds.Width) {
                    int x=bounds.X+(bounds.Width-w-(w==0?19:26))/2;
                    Draw(g,icon,x,bounds.Y+(bounds.Height-19)/2,19,ink);
                    if(w==0) return;
                    bounds.X+=26; bounds.Width-=26;
                }
            }
            Gfx.Text(g,text,font,bounds,color,TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine,false);
        }

        public static void Draw(Graphics g,string icon,int x,int y,int size,Color color)
        {
            if(icon=="ai") {
                using(var path=Gfx.RoundRect(new Rectangle(x,y,size,size),4))
                using(var brush=new SolidBrush(Color.FromArgb(53,26,5))) g.FillPath(brush,path);
                Gfx.Text(g,"Ai",Theme.Caption,new Rectangle(x,y-1,size,size),Color.FromArgb(255,155,32),TextFormatFlags.HorizontalCenter);
                return;
            }
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(x,y); g.ScaleTransform(size/24f,size/24f);
            using(var p=new Pen(color,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
                switch(icon) {
                    case "type":
                        Lines(g,p,4,8,4,4,20,4,20,8);Lines(g,p,12,4,12,20);Lines(g,p,8,20,16,20);break;
                    case "anchor":
                        Lines(g,p,5,3,20,13,13,14,10,21,5,3); Lines(g,p,13,14,19,21);break;
                    case "undo":
                        Lines(g,p,9,4,3,10,9,16);Lines(g,p,3,10,15,10);g.DrawArc(p,10,10,10,10,270,180);Lines(g,p,15,20,12,20);break;
                    case "redo":
                        Lines(g,p,15,4,21,10,15,16);Lines(g,p,21,10,9,10);g.DrawArc(p,4,10,10,10,90,180);Lines(g,p,9,20,12,20);break;
                    case "globe":
                        g.DrawEllipse(p,2,2,20,20);g.DrawEllipse(p,8,2,8,20);Lines(g,p,2,12,22,12);break;
                    case "close":
                        Lines(g,p,5,5,19,19); Lines(g,p,5,19,19,5);break;
                    case "flipX":
                        Lines(g,p,9,4,9,20,2,20,9,4); Lines(g,p,15,4,15,20,22,20,15,4);break;
                    case "flipY":
                        Lines(g,p,4,9,20,9,20,2,4,9); Lines(g,p,4,15,20,15,20,22,4,15);break;
                    case "cw":
                        g.DrawArc(p,4,4,16,16,-10,290);Lines(g,p,16,2,19,6,14,8);break;
                    case "ccw":
                        g.DrawArc(p,4,4,16,16,180,-280);Lines(g,p,8,2,5,6,10,8);break;
                    case "move":
                        Lines(g,p,12,2,12,22);Lines(g,p,2,12,22,12);Lines(g,p,9,5,12,2,15,5);
                        Lines(g,p,9,19,12,22,15,19); Lines(g,p,5,9,2,12,5,15);Lines(g,p,19,9,22,12,19,15);break;
                    case "project":
                        Lines(g,p,3,4,17,4,21,8,21,21,3,21,3,4);Lines(g,p,7,4,7,10,16,10,16,4);Lines(g,p,7,21,7,14,17,14,17,21);break;
                    case "lock":
                        g.DrawRectangle(p,5,10,14,11);g.DrawArc(p,7,2,10,12,180,180);Lines(g,p,7,8,7,10);Lines(g,p,17,8,17,10);break;
                    case "up":Lines(g,p,5,14,12,7,19,14);break;
                    case "down":Lines(g,p,5,10,12,17,19,10);break;
                    case "duplicate":g.DrawRectangle(p,8,8,13,13);Lines(g,p,5,16,3,16,3,3,16,3,16,5);break;
                    case "folder":
                        Lines(g,p,3,19,3,4,9,4,12,7,19,7,19,9,22,9,19,19,3,19,6,9,19,9); break;
                    case "history":
                        g.DrawArc(p,3,3,18,18,185,310); Lines(g,p,3,5,3,11,8,11); Lines(g,p,12,7,12,12,15,14); break;
                    case "save":
                        Lines(g,p,12,3,12,15); Lines(g,p,7,10,12,15,17,10); Lines(g,p,4,15,4,20,20,20,20,15); break;
                    case "pic":
                        g.DrawRectangle(p,3,3,18,18); Lines(g,p,3,17,8,12,12,16,15,13,21,19); g.DrawEllipse(p,14,6,3,3); break;
                    case "compare":
                        Lines(g,p,12,2,12,22); Lines(g,p,8,4,3,4,3,20,8,20); Lines(g,p,16,4,21,4,21,20,16,20);break;
                    case "nib":
                        Lines(g,p,3,21,5,9,15,5,19,9,15,19,3,21,10,14);
                        Lines(g,p,13,6,17,2,22,7,18,11); g.DrawEllipse(p,9,10,4,4); break;
                    case "minus": Lines(g,p,5,12,19,12);break;
                    case "plus": Lines(g,p,5,12,19,12); Lines(g,p,12,5,12,19);break;
                    case "fit":
                        Lines(g,p,3,9,3,3,9,3); Lines(g,p,15,3,21,3,21,9); Lines(g,p,21,15,21,21,15,21); Lines(g,p,9,21,3,21,3,15); break;
                    case "mag":
                        g.DrawEllipse(p,3,3,14,14); Lines(g,p,15,15,21,21); Lines(g,p,7,10,13,10); Lines(g,p,10,7,10,13); break;
                    case "hand":
                        Lines(g,p,7,14,7,6); g.DrawArc(p,7,4,3.5f,4,180,180); Lines(g,p,10,11,10,4);
                        g.DrawArc(p,10,2,4,4,180,180); Lines(g,p,14,4,14,11); g.DrawArc(p,14,3,3.5f,4,180,180);
                        Lines(g,p,17,5,17,12);g.DrawArc(p,17,6,4,4,180,180);Lines(g,p,21,8,21,15);
                        g.DrawBezier(p,21,15,21,24,10,24,7,19); Lines(g,p,7,19,3,13); g.DrawBezier(p,3,13,2,10,4,10,7,14);break;
                    case "grid":
                        g.DrawRectangle(p,3,3,18,18);
                        using(var brush=new SolidBrush(color))
                            for(int i=0;i<9;i+=2)g.FillRectangle(brush,3+6*(i%3),3+6*(i/3),6,6);
                        break;
                    case "curve":
                        g.DrawRectangle(p,2,17,4,4);g.DrawRectangle(p,18,3,4,4);
                        g.DrawBezier(p,6,19,18,19,6,5,18,5); Lines(g,p,5,5,9,5);Lines(g,p,15,19,19,19);
                        g.DrawEllipse(p,2,3.5f,3,3);g.DrawEllipse(p,19,17.5f,3,3);break;
                    case "sliders": case "adjust":
                        if(icon=="adjust"){g.TranslateTransform(24,0);g.RotateTransform(90);}
                        for(int i=0;i<3;i++) {
                            int cy=6+i*6,cx=i==1?16:8+i;
                            g.DrawEllipse(p,cx-2,cy-2,4,4);Lines(g,p,3,cy,cx-2,cy);Lines(g,p,cx+2,cy,21,cy);
                        } break;
                    case "stack":
                        Lines(g,p,12,3,22,8,12,13,2,8,12,3); Lines(g,p,2,12,12,17,22,12); Lines(g,p,2,16,12,21,22,16);break;
                    case "spark":
                        Lines(g,p,10,4,12,10,18,12,12,14,10,20,8,14,2,12,8,10,10,4);
                        Lines(g,p,19,1,19,7); Lines(g,p,16,4,22,4); Lines(g,p,19,17,19,22); Lines(g,p,17,19,21,19); break;
                    case "nodes":
                        g.DrawRectangle(p,3,3,6,6);g.DrawRectangle(p,15,15,6,6);g.DrawRectangle(p,3,15,6,6);g.DrawRectangle(p,15,3,6,6);
                        Lines(g,p,9,6,15,6);Lines(g,p,6,9,6,15);Lines(g,p,18,9,18,15);break;
                    case "code":Lines(g,p,7,7,2,12,7,17);Lines(g,p,17,7,22,12,17,17);Lines(g,p,14,4,10,20);break;
                    case "eye": case "hide":
                        g.DrawBezier(p,2,12,8,2,16,2,22,12);g.DrawBezier(p,2,12,8,22,16,22,22,12);g.DrawEllipse(p,9,9,6,6);
                        if(icon=="hide") Lines(g,p,3,3,21,21);break;
                    case "back": Lines(g,p,10,5,3,12,10,19);Lines(g,p,3,12,21,12);break;
                    case "right":Lines(g,p,9,6,15,12,9,18);break;
                }
            }
            g.Restore(state);
        }
    }
}
