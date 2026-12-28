using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace VectorKai.Ui {
    internal sealed class CutPlan {
        internal sealed class Line {
            public PointF[] Points;
            public bool Closed,Repeat;
            public int Shape;
        }
        internal readonly List<Line> Lines=new List<Line>();
        readonly HashSet<string> seen=new HashSet<string>();
        internal int Open,Duplicates,Points,Skipped;
        internal float Width,Height;
        static string Number(double x){return x.ToString("0.######",CultureInfo.InvariantCulture);}
        static int Compare(PointF p,PointF q){return p.X==q.X?p.Y.CompareTo(q.Y):p.X.CompareTo(q.X);}
        static string Key(PointF[] p,bool closed) {
            int n=p.Length,first=0;
            if(closed)for(int i=1;i<n;i++)if(Compare(p[i],p[first])<0)first=i;
            int step=1;
            if(closed){if(Compare(p[(first+1)%n],p[(first+n-1)%n])>0)step=-1;}
            else if(Compare(p[0],p[n-1])>0){first=n-1;step=-1;}
            var b=new StringBuilder(closed?"C":"L");
            for(int i=0;i<n;i++){
                var a=p[(first+n+step*i)%n];
                b.Append(Number(a.X)).Append(',').Append(Number(a.Y)).Append(';');
            }
            return b.ToString();
        }
        internal void Add(int shape,PointF[] points,bool closed){
            var list=new List<PointF>();
            foreach(var p in points){
                if(!(Math.Abs(p.X)<1e7 && Math.Abs(p.Y)<1e7))throw new InvalidDataException("XY");
                if(list.Count==0 || list[list.Count-1]!=p)list.Add(p);
            }
            if(list.Count>2 && list[0]==list[list.Count-1]){closed=true;list.RemoveAt(list.Count-1);}
            if(list.Count<(closed?3:2)){Skipped++;return;}
            Points+=list.Count;
            if(Points>500000 || Lines.Count>=50000)throw new InvalidDataException("DXF > 500 000 pts / 50 000 polylines");
            var pts=list.ToArray();
            bool repeat=!seen.Add(Key(pts,closed));
            Lines.Add(new Line{Points=pts,Closed=closed,Repeat=repeat,Shape=shape});
            if(repeat)Duplicates++;
            if(!closed)Open++;
        }
        internal bool CanJoin(Line l,double mm,double gap){
            if(l.Closed || l.Points.Length<3)return false;
            var a=l.Points[0];var b=l.Points[l.Points.Length-1];
            return (mm/Width)*Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2))<=gap;
        }
        internal void Write(string file,double mm,bool unique,bool closeGaps,double gap){
            if(!(mm>=1 && mm<=10000 && Width>0 && Height>0) || Lines.Count==0)throw new InvalidDataException("DXF");
            double scale=mm/Width;
            using(var w=new StreamWriter(file,false,Encoding.ASCII)){
                w.NewLine="\r\n";
                w.WriteLine("0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1015\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES".Replace("\n","\r\n"));
                foreach(var l in Lines){
                    if(unique && l.Repeat)continue;
                    bool closed=l.Closed || (closeGaps && CanJoin(l,mm,gap));
                    w.WriteLine("0\r\nLWPOLYLINE\r\n100\r\nAcDbEntity\r\n8\r\nVK_"+(l.Shape+1)+"\r\n100\r\nAcDbPolyline\r\n90\r\n"+l.Points.Length+"\r\n70\r\n"+(closed?1:0));
                    foreach(var p in l.Points)w.WriteLine("10\r\n"+Number(p.X*scale)+"\r\n20\r\n"+Number((Height-p.Y)*scale));
                }
                w.WriteLine("0\r\nENDSEC\r\n0\r\nEOF");
            }
        }
    }
    internal sealed partial class SvgPreview {
        string InkKey(int i){
            var s=_shapes[i];
            return s.Paint==null?"RGB-"+(s.Fill.ToArgb()&0xffffff).ToString("X6"):"Gradients";
        }
        internal SortedSet<string> Inks(){
            var inks=new SortedSet<string>();
            for(int i=0;i<Count;i++)if(DisplayShape(i))inks.Add(InkKey(i));
            return inks;
        }
        internal int InkExport(string file){
            var inks=Inks();
            if(inks.Count==0 || inks.Count>32)throw new InvalidDataException(Idioma.T("Usa entre 1 y 32 grupos de color visibles."));
            string temp=Path.Combine(Path.GetDirectoryName(file),Guid.NewGuid().ToString("N")+".png");
            try{
                using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){
                    foreach(var ink in inks){
                        Engine.ExportPng(temp,i=>DisplayShape(i) && InkKey(i)==ink,1);
                        using(var entry=zip.CreateEntry(ink+".png",CompressionLevel.Fastest).Open())
                        using(var input=File.OpenRead(temp))input.CopyTo(entry);
                        File.Delete(temp);
                    }
                }
            }finally{if(File.Exists(temp))File.Delete(temp);}
            return inks.Count;
        }
        internal CutPlan Plan(float tolerance){
            var plan=new CutPlan{Width=Width,Height=Height};
            for(int i=0;i<Count;i++){
                if(!DisplayShape(i))continue;
                var data=Geometry(i);
                using(var path=new GraphicsPath(data.Points,data.Types)){
                    path.Flatten(null,tolerance);
                    var p=path.PathPoints;var t=path.PathTypes;
                    for(int j=0;j<p.Length;){
                        int start=j++;
                        while(j<p.Length && (t[j]&7)!=0)j++;
                        var pts=new PointF[j-start];Array.Copy(p,start,pts,0,pts.Length);
                        plan.Add(i,pts,(t[j-1]&128)!=0);
                    }
                }
            }
            return plan;
        }
    }
}
