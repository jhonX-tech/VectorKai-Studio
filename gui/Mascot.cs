using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace VectorKai.Ui
{
    // Símbolo de VectorKai. Se comparte entre el encabezado y el icono de Windows.
    internal static class Mascot
    {
        static void Fill(Graphics g,Brush brush,params int[] xy)
        {
            var pts=new Point[xy.Length/2];
            for(int i=0;i<pts.Length;i++) pts[i]=new Point(xy[i*2],xy[i*2+1]);
            g.FillPolygon(brush,pts);
        }

        public static void Draw(Graphics g,float x,float y,float size)
        {
            var saved=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(x,y);
            g.ScaleTransform(size/62f,size/62f);
            using(var orange=new SolidBrush(Color.FromArgb(253,119,27)))
            using(var red=new SolidBrush(Color.FromArgb(253,36,47)))
            using(var ink=new SolidBrush(Color.FromArgb(15,15,16)))
            using(var shade=new LinearGradientBrush(new Point(28,17),new Point(34,61),Color.FromArgb(255,145,30),Color.FromArgb(255,52,27))) {
                Fill(g,orange,20,14,17,2,26,7,33,0,38,7,48,2,44,14,42,7,36,12,32,6,27,12,21,8);
                Fill(g,red,20,16,29,14,37,14,43,15,42,17,32,17,20,19);
                Fill(g,shade,3,10,25,24,32,22,39,24,60,10,54,32,61,31,51,44,57,43,32,60,6,43,12,44,2,31,9,32);
                Fill(g,ink,9,19,19,27,13,30);
                Fill(g,ink,54,19,44,27,50,30);
                Fill(g,ink,12,34,28,41,24,44,17,41);
                Fill(g,ink,51,34,35,41,39,44,46,41);
                Fill(g,ink,28,49,36,49,32,53);
                Fill(g,Brushes.White,17,37,23,41,20,41);
                Fill(g,Brushes.White,46,37,40,41,43,41);
            }
            g.Restore(saved);
        }
#if BUILD_ICON
        static void Main()
        {
            int[] sizes={16,24,32,48,64,128,256};
            using(var writer=new BinaryWriter(File.Create(@"assets\vectorkai.ico"))) {
                writer.Write((short)0); writer.Write((short)1); writer.Write((short)sizes.Length);
                var offset=6+16*sizes.Length;
                var frames=new byte[sizes.Length][];
                for(int i=0;i<sizes.Length;i++) {
                    int size=sizes[i];
                    using(var bitmap=new Bitmap(size,size))
                    using(var data=new MemoryStream()) {
                        using(var g=Graphics.FromImage(bitmap)) Draw(g,0,0,size);
                        bitmap.Save(data,ImageFormat.Png);
                        frames[i]=data.ToArray();
                    }
                    writer.Write((byte)(size%256));writer.Write((byte)(size%256));
                    writer.Write((short)0);writer.Write((short)1);writer.Write((short)32);
                    writer.Write(frames[i].Length);writer.Write(offset);
                    offset+=frames[i].Length;
                }
                foreach(var frame in frames) writer.Write(frame);
                File.WriteAllBytes(@"assets\vectorkai_icon.png",frames[frames.Length-1]);
            }
        }
#endif
    }
}
