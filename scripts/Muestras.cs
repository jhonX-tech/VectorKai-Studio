// Generador de entrenamiento y comprobación local. Solo usa GDI+ y fuentes de Windows.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class Muestras
{
    static readonly string[] categories={"texto","tinta","circulo","cuadrado","hexagono","lineal","radial","sombra"};
    static readonly string[] words={"B8O","Nube","DISEÑO","Aro","KAI","Gato","2026","pq","Órbita","Árbol","Vélo","89"};
    static readonly string[] fonts={"Arial","Segoe UI","Times New Roman","Verdana","Georgia","Calibri"};
    static readonly string[] newWords={"Píxel","Kaí 08","Café","ARTE","fino","Diseña","ÁÉí","Rótulo","Gráfica","Ñandú","80%","Q4","FLOR","KaiX","Vértice","A&B","Edición","Oferta","Mi logo","Luz","Taller","Tinta","SV","Zigzag"};
    static readonly string[] newFonts={"Tahoma","Trebuchet MS","Cambria","Consolas","Arial","Georgia","Segoe UI","Verdana"};
    static GraphicsPath Figure(string kind,RectangleF box,float angle) {
        var path=new GraphicsPath();
        if(kind=="circulo") path.AddEllipse(box);
        else if(kind=="cuadrado") path.AddRectangle(box);
        else {
            var pts=new PointF[6];
            for(int i=0;i<6;i++) {
                double a=i*Math.PI/3;
                pts[i]=new PointF(box.X+box.Width*(float)(0.5+0.5*Math.Cos(a)),box.Y+box.Height*(float)(0.5+0.5*Math.Sin(a)));
            }
            path.AddPolygon(pts);
        }
        if(angle!=0) using(var matrix=new Matrix()) {
            matrix.RotateAt(angle,new PointF(box.X+box.Width/2,box.Y+box.Height/2));
            path.Transform(matrix);
        }
        return path;
    }

    static void Shadow(Graphics g,RectangleF box,int alpha) {
        using(var path=Figure("circulo",box,0))
        using(var brush=new PathGradientBrush(path)) {
            brush.CenterColor=Color.FromArgb(alpha,0,0,0);
            brush.SurroundColors=new[]{Color.FromArgb(0,0,0,0)};
            g.FillPath(brush,path);
        }
    }

    static void Example(string file,string kind,int i,Random r) {
        bool extra=i>=68;
        int size=extra?r.Next(110,261):r.Next(94,175);
        bool text=kind=="texto" || kind=="tinta";
        using(var bmp=new Bitmap(text ? size*2 : size,size))
        using(var g=Graphics.FromImage(bmp)) {
            g.Clear((kind=="sombra" && i%2==1) || (extra && kind!="tinta" && i%5==0) ? Color.Transparent : Color.White);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Color ink=kind=="tinta" ? Color.Black : Color.FromArgb(r.Next(15,136),r.Next(30,146),r.Next(110,220));
            if(extra && kind!="tinta"){
                var palette=new[]{0xE62A43,0xED7112,0x194538,0x29368C,0x9D52AA,0x118782,0x351752,0x2372BB};
                ink=Color.FromArgb(palette[r.Next(palette.Length)] | unchecked((int)0xff000000));
            }
            if(text) {
                using(var path=new GraphicsPath())
                using(var family=new FontFamily(extra?newFonts[i%newFonts.Length]:fonts[i%fonts.Length]))
                using(var brush=new SolidBrush(ink))
                using(var matrix=new Matrix()) {
                    var style=i%3==0 ? FontStyle.Regular:FontStyle.Bold;
                    if(extra && i%2==0 && family.IsStyleAvailable(style|FontStyle.Italic))style|=FontStyle.Italic;
                    path.AddString(extra?newWords[(i+i/8)%newWords.Length]:words[(i+i/6)%words.Length],family,(int)style,80,Point.Empty,StringFormat.GenericTypographic);
                    if(extra)matrix.Rotate(i%3==0?-5:i%3==1?0:5);
                    path.Transform(matrix);matrix.Reset();
                    RectangleF b=path.GetBounds();
                    float scale=Math.Min(bmp.Width*0.85f/b.Width,bmp.Height*0.67f/b.Height);
                    matrix.Translate(bmp.Width/2f,bmp.Height/2f);
                    matrix.Scale(scale,scale); matrix.Translate(-b.X-b.Width/2,-b.Y-b.Height/2);
                    path.Transform(matrix);
                    g.FillPath(brush,path);
                }
            } else {
                bool shade=kind=="sombra";
                if(shade && extra) {
                    float w=(float)(.48+.4*r.NextDouble()),h=(float)(.09+.13*r.NextDouble());
                    Shadow(g,new RectangleF(size*(1-w)*.5f,size*.74f,size*w,size*h),r.Next(24,104));
                }
                else if(shade) Shadow(g,new RectangleF(size*.12f,size*.76f,size*.76f,size*.19f),r.Next(34,81));
                float d=size*(float)(.45+r.NextDouble()*(shade?.14:.22));
                string shape=i%3==0 ? "cuadrado" : i%3==1 ? "hexagono" : "circulo";
                if(kind=="circulo" || kind=="cuadrado" || kind=="hexagono") shape=kind;
                var box=new RectangleF((size-d)/2,(shade?.38f:.5f)*size-d/2,d,d);
                float angle=shape=="hexagono" ? r.Next(0,60) : shape=="cuadrado" && !shade && i%4==0 ? r.Next(12,44):0;
                if(extra && shape=="cuadrado" && !shade && i%2==0)angle=r.Next(7,83);
                using(var path=Figure(shape,box,angle)) {
                    if(kind=="lineal") {
                        using(var brush=new LinearGradientBrush(path.GetBounds(),ink,extra?Color.FromArgb(251,183,75):Color.FromArgb(203,115,71),r.Next(0,180))){
                            if(extra && i%2==0)brush.InterpolationColors=new ColorBlend(3){
                                Colors=new[]{ink,Color.FromArgb(226,66,97),Color.FromArgb(251,183,75)},Positions=new[]{0f,.4f,1f}};
                            g.FillPath(brush,path);
                        }
                    } else if(kind=="radial") {
                        using(var solid=new SolidBrush(ink)) g.FillPath(solid,path);
                        using(var ellipse=Figure("circulo",path.GetBounds(),0))
                        using(var brush=new PathGradientBrush(ellipse)) {
                            brush.CenterColor=Color.FromArgb(140,224,230); brush.SurroundColors=new[]{ink};
                            if(extra){
                                var b=path.GetBounds();
                                brush.CenterPoint=new PointF(b.Left+b.Width*(i%2==0?.4f:.6f),b.Top+b.Height*.45f);
                            }
                            g.FillPath(brush,path);
                        }
                    } else using(var brush=new SolidBrush(ink)) g.FillPath(brush,path);
                }
            }
            bmp.Save(file,ImageFormat.Png);
        }
    }

    // Lote separado para medir figuras giradas sin reutilizar las semillas de 0.2.
    static GraphicsPath Triangle(RectangleF box,int type,float rotation){
        var path=new GraphicsPath();
        float tip=type==0?.5f:type==1?0f:type==2?.26f:.76f;
        path.AddPolygon(new[]{new PointF(box.X+tip*box.Width,box.Top),
            new PointF(box.Right,box.Bottom),new PointF(box.Left,box.Bottom)});
        using(var turn=new Matrix()){
            turn.RotateAt(rotation,new PointF(box.X+box.Width/2,box.Y+box.Height/2));
            path.Transform(turn);
        }
        return path;
    }
    static void FillShape(Graphics g,GraphicsPath shape,int kind,Color ink,Color end,float tilt,bool triple){
        var b=shape.GetBounds();
        if(kind==0){using(var brush=new SolidBrush(ink))g.FillPath(brush,shape);return;}
        if(kind==1){
            using(var brush=new LinearGradientBrush(b,ink,end,tilt)){
                if(triple)brush.InterpolationColors=new ColorBlend(3){Colors=new[]{ink,Color.FromArgb(210,51,112),end},Positions=new[]{0f,.46f,1f}};
                g.FillPath(brush,shape);
            }
        }else{
            using(var brush=new SolidBrush(ink))g.FillPath(brush,shape);
            using(var oval=Figure("circulo",b,0))
            using(var brush=new PathGradientBrush(oval)){
                brush.CenterPoint=new PointF(b.X+b.Width*(triple?.43f:.5f),b.Y+b.Height*(triple?.41f:.5f));
                brush.CenterColor=end;brush.SurroundColors=new[]{ink};
                g.FillPath(brush,shape);
            }
        }
    }
    static void Shapes04(string root){
        var truth=new System.Collections.Generic.List<string>();
        string[] names={"triangulo","triangulo-lineal","triangulo-radial","circulo-plano","circulo-lineal","circulo-radial"};
        for(int bucket=0;bucket<names.Length;bucket++){
            string dest=Directory.CreateDirectory(Path.Combine(root,names[bucket])).FullName;
            // 00–63 entrenamiento, 64–95 control independiente.
            for(int i=0;i<96;i++){
                var rng=new Random(530137+bucket*9001+i*977);
                int size=rng.Next(126,321);
                float d=size*(float)(.48+rng.NextDouble()*.19);
                float h=bucket<3?d*(i%4==0?.866f:(float)(.63+.40*rng.NextDouble())):d;
                var box=new RectangleF((size-d)/2,(size-h)/2,d,h);
                var ink=Color.FromArgb(rng.Next(17,139),rng.Next(30,124),rng.Next(125,226));
                var end=Color.FromArgb(rng.Next(230,255),rng.Next(143,218),rng.Next(26,104));
                using(var bmp=new Bitmap(size,size))
                using(var g=Graphics.FromImage(bmp))
                using(var shape=bucket<3?Triangle(box,i%4,i%8==1?0:rng.Next(360)):Figure("circulo",box,0)){
                    if(i>=64){
                        var pts=shape.PathPoints;
                        string values=bucket<3?
                            string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0} {1} {2} {3} {4} {5}",
                                pts[0].X,pts[0].Y,pts[1].X,pts[1].Y,pts[2].X,pts[2].Y):
                            string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0} {1} {2}",size*.5,size*.5,d*.5);
                        truth.Add(names[bucket]+"-"+i+" "+values);
                    }
                    g.Clear(i%5==0?Color.Transparent:Color.White);
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    FillShape(g,shape,bucket%3,ink,end,rng.Next(180),rng.Next(2)==1);
                    bmp.Save(Path.Combine(dest,i.ToString("D2")+".png"),ImageFormat.Png);
                }
            }
        }
        File.WriteAllLines(Path.Combine(root,"control04.txt"),truth);
        using(var bmp=new Bitmap(960,600))
        using(var g=Graphics.FromImage(bmp)){
            g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
            var colors=new[]{0xFF6820,0x672BC9,0x006783,0x222238,0xF32251,0x31128E};
            for(int i=0;i<6;i++){
                var box=new RectangleF(78+i%3*286,58+i/3*265,220,220);
                using(var shape=i<3?Figure("circulo",box,0):Triangle(box,i==4?1:0,i==5?13:0))
                    FillShape(g,shape,i%3,Color.FromArgb(colors[i]|unchecked((int)0xff000000)),i==2?Color.Aquamarine:i==5?Color.DeepSkyBlue:Color.Orange,55,true);
            }
            bmp.Save(Path.Combine(root,"Geometria.png"),ImageFormat.Png);
        }
    }
    static void Demo(string path) {
        using(var bmp=new Bitmap(960,540))
        using(var g=Graphics.FromImage(bmp)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            using(var title=new GraphicsPath())
            using(var font=new FontFamily("Segoe UI"))
            using(var brush=new SolidBrush(Color.FromArgb(27,40,76))) {
                title.AddString("VectorKai  08",font,(int)FontStyle.Bold,83,new PointF(71,25),StringFormat.GenericTypographic);
                g.FillPath(brush,title);
            }
            for(int i=0;i<3;i++) {
                int x=76+i*290;
                var box=new RectangleF(x,183,221,221);
                Shadow(g,new RectangleF(x-5,431,231,44),65);
                using(var fig=Figure(new[]{"circulo","cuadrado","hexagono"}[i],box,0)) {
                    if(i==0) using(var b=new PathGradientBrush(fig)) {
                        b.CenterColor=Color.FromArgb(80,227,211);
                        b.SurroundColors=new[]{Color.FromArgb(6,133,153)};
                        g.FillPath(b,fig);
                    } else using(var b=new LinearGradientBrush(box,i==1?Color.FromArgb(143,104,244):Color.FromArgb(255,176,54),
                        i==1? Color.FromArgb(62,72,196):Color.FromArgb(225,61,85),i==1?55:90)) g.FillPath(b,fig);
                }
            }
            bmp.Save(path,ImageFormat.Png);
        }
    }

    static void Main(string[] args) {
        Directory.CreateDirectory(args[0]);
        foreach(string kind in categories) {
            string folder=Directory.CreateDirectory(Path.Combine(args[0],kind)).FullName;
            // 48 muestras de entrenamiento, 12 de validación y 8 para la prueba de exportación.
            // Extensión beta 0.2 con otras semillas. 68–131 entrenamiento, 132–147 validación, 148–155 prueba y 156–171 control independiente.
            for(int i=0;i<172;i++) Example(Path.Combine(folder,i.ToString("D2")+".png"),kind,i,new Random(157+i*4271+Array.IndexOf(categories,kind)*1817));
        }
        Shapes04(args[0]);
        Demo(Path.Combine(args[0],"Demostracion.png"));
    }
}
