using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        // Formato nativo clásico de Illustrator 7. Los operadores pertenecen a AI,
        // no se incluye una imagen de previsualización ni un intérprete PostScript.
        internal bool NeedsMatte(){
            foreach(var s in _shapes){
                if(s.Group!=null && Hidden.Contains(s.Group.Id))continue;
                if(s.Opacity<1 || (s.Paint!=null && s.Paint.Stops.Exists(c=>c.A<255)))return true;
            }
            return false;
        }
        static string Num(double value){return value.ToString("0.#####",CultureInfo.InvariantCulture);}
        static string PsName(string text){
            // Una cadena PostScript literal acotada. No insertar nombres como código o comentarios.
            var b=new StringBuilder("(");
            var bytes=Encoding.GetEncoding(1252).GetBytes(text);
            for(int i=0;i<bytes.Length && b.Length<218;i++){
                int c=bytes[i];
                if(c<32 || c>126 || c=='(' || c==')' || c=='\\')b.Append('\\').Append(Convert.ToString(c,8).PadLeft(3,'0'));
                else b.Append((char)c);
            }
            return b.Append(')').ToString();
        }
        static string Tint(Color color,float opacity,bool stop){
            double alpha=color.A*opacity/255.0;
            double r=1-(1-color.R/255.0)*alpha,g=1-(1-color.G/255.0)*alpha,b=1-(1-color.B/255.0)*alpha;
            string rgb=Num(r)+" "+Num(g)+" "+Num(b);
            if(!stop)return rgb;
            double v=Math.Max(r,Math.Max(g,b));
            return (v==0?"0 0 0 1":Num(1-r/v)+" "+Num(1-g/v)+" "+Num(1-b/v)+" "+Num(1-v))+" "+rgb;
        }
        static void DefineRamp(TextWriter w,Shape shape,string key){
            var paint=shape.Paint;
            w.WriteLine("%AI5_BeginGradient: "+key);
            w.WriteLine(key+(paint.Radial?" 1 ":" 0 ")+paint.Stops.Count+" Bd");
            w.WriteLine("[");
            for(int i=0;i<paint.Stops.Count;i++){
                int j=paint.Radial?i:paint.Stops.Count-1-i;
                w.WriteLine(Tint(paint.Stops[j],shape.Opacity,true)+" 2 50 "+Num(100.0*paint.Offsets[j])+" %_Bs");
            }
            w.WriteLine("BD");
            w.WriteLine("%AI5_EndGradient");
        }
        void RampGeometry(TextWriter w,Shape s,string key){
            var p=s.Paint;
            PointF a=p.Start,b=p.End;
            double aspect=1;
            if(p.Radial){
                var r=s.Bounds;
                a=new PointF(r.X+r.Width*p.Center.X,r.Y+r.Height*p.Center.Y);
                b=new PointF(a.X+r.Width*.5f,a.Y);
                if(r.Width>0 && r.Height>0)aspect=r.Height/r.Width;
            }
            var points=new[]{a,b};
            if(s.World!=null)using(var m=MatrixOf(s.World))m.TransformPoints(points);
            a=points[0];b=points[1];
            double x=b.X-a.X,y=a.Y-b.Y;
            double angle=Math.Atan2(y,x);
            string matrix="1 0 0 1 0 0";
            if(p.Radial && Math.Abs(aspect-1)>.00001){
                // Escala unitaria en la dirección del radio y elíptica en el otro eje.
                double sin=Math.Sin(angle),cos=Math.Cos(angle);
                double xx=cos*cos+aspect*sin*sin,xy=(1-aspect)*cos*sin,yy=sin*sin+aspect*cos*cos;
                double ty=Height-a.Y;
                matrix=Num(xx)+" "+Num(xy)+" "+Num(xy)+" "+Num(yy)+" "+Num(a.X*(1-xx)-ty*xy)+" "+Num(ty*(1-yy)-a.X*xy);
            }
            w.WriteLine("Bb");
            if(p.Radial)w.WriteLine("0 0 0 0 Bh");
            w.WriteLine("1 "+key+" "+Num(a.X)+" "+Num(Height-a.Y)+" "+Num(180*angle/Math.PI)+" "+
                Num(Math.Max(.0001,Math.Sqrt(x*x+y*y)))+" "+matrix+" Bg");
        }
        string AiPoint(PointF point){return Num(point.X)+" "+Num(Height-point.Y);}
        void WriteObject(TextWriter w,int index,string key){
            Shape shape=_shapes[index];
            var d=Geometry(index);
            int contours=0;
            foreach(byte type in d.Types)if((type&7)==0)contours++;
            bool stroke=shape.Stroke>0;
            string color=Tint(shape.Fill,shape.Opacity,false);
            if(contours>1)w.WriteLine("*u");
            w.WriteLine("0 O");
            w.WriteLine(color+" Xa");
            if(stroke){
                w.WriteLine("0 R");
                w.WriteLine(color+" XA");
                w.WriteLine("1 j "+Num(shape.Stroke)+" w");
            }
            w.WriteLine("1 XR");
            for(int j=0;j<d.Points.Length;j++){
                int type=d.Types[j]&7;
                if(type==3){
                    w.WriteLine(AiPoint(d.Points[j])+" "+AiPoint(d.Points[j+1])+" "+AiPoint(d.Points[j+2])+" C");j+=2;
                }else w.WriteLine(AiPoint(d.Points[j])+(type==0?" m":" L"));
                if(j+1==d.Points.Length || (d.Types[j+1]&7)==0){
                    if(key!=null)RampGeometry(w,shape,key);
                    bool close=(d.Types[j]&128)!=0;
                    w.WriteLine(shape.StrokeOnly?(close?"s":"S"):stroke && key==null?(close?"b":"B"):(close?"f":"F"));
                    if(key!=null)w.WriteLine(stroke?"2 BB":"0 BB");
                }
            }
            if(contours>1)w.WriteLine("*U");
        }
        internal void WriteClassicAi(string path){
            var ramps=new Dictionary<int,string>();
            var groups=new HashSet<Layer>();
            for(int i=0;i<Count;i++){
                var shape=_shapes[i];
                if(shape.Group!=null && Hidden.Contains(shape.Group.Id))continue;
                groups.Add(shape.Group);
                if(shape.Paint!=null)ramps[i]="(VK"+(i+1)+")";
            }
            if(groups.Count==0)throw new InvalidOperationException(Idioma.T("Muestra una capa para exportar."));
            using(var w=new StreamWriter(path,false,Encoding.ASCII)){
                w.NewLine="\n";
                string size=Num(Width)+" "+Num(Height);
                w.WriteLine("%!PS-Adobe-3.0");
                w.WriteLine("%%Creator: VectorKai "+MainShell.Release);
                w.WriteLine("%%BoundingBox: 0 0 "+Math.Ceiling(Width)+" "+Math.Ceiling(Height));
                w.WriteLine("%%HiResBoundingBox: 0 0 "+size);
                w.WriteLine("%AI5_FileFormat 3");
                w.WriteLine("%AI3_ColorUsage: Color");
                w.WriteLine("%AI3_TileBox: 0 0 "+size);
                w.WriteLine("%AI3_DocumentPreview: None");
                w.WriteLine("%AI5_ArtSize: "+size);
                w.WriteLine("%AI5_NumLayers: "+groups.Count);
                w.WriteLine("%%EndComments");
                w.WriteLine("%%BeginProlog");
                w.WriteLine("%%EndProlog");
                w.WriteLine("%%BeginSetup");
                if(ramps.Count>0){
                    w.WriteLine(ramps.Count+" Bn");
                    foreach(var pair in ramps)DefineRamp(w,_shapes[pair.Key],pair.Value);
                }
                w.WriteLine("%%EndSetup");
                bool opened=false;
                Layer previous=null;
                for(int i=0;i<Count;i++){
                    var layer=_shapes[i].Group;
                    if(layer!=null && Hidden.Contains(layer.Id))continue;
                    if(!opened || previous!=layer){
                        if(opened)w.WriteLine("LB\n%AI5_EndLayer");
                        w.WriteLine("%AI5_BeginLayer");
                        w.WriteLine("1 1 "+(layer!=null && layer.Locked?"0":"1")+" 1 0 0 9 253 119 27 Lb");
                        w.WriteLine(PsName(layer==null?"VectorKai":layer.Name)+" Ln");
                        previous=layer;opened=true;
                    }
                    string key;ramps.TryGetValue(i,out key);
                    WriteObject(w,i,key);
                }
                w.WriteLine("LB\n%AI5_EndLayer");
                w.WriteLine("%%Trailer");
                w.WriteLine("%%EOF");
            }
        }
    }
}