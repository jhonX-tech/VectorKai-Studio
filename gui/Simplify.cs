using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Xml;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        static PointF Mix(PointF a,PointF b,double t){
            return new PointF((float)(a.X+(b.X-a.X)*t),(float)(a.Y+(b.Y-a.Y)*t));
        }
        static double Distance(PointF a,PointF b){
            double x=a.X-b.X,y=a.Y-b.Y;return Math.Sqrt(x*x+y*y);
        }
        static bool SmoothJoin(PointF a,PointF b,PointF c){
            double length=Distance(a,b)*Distance(b,c);
            return length>.000001 && (b.X-a.X)*(c.X-b.X)+(b.Y-a.Y)*(c.Y-b.Y)>.94*length;
        }
        // Reconstruir una cúbica y dividirla de nuevo mediante De Casteljau.
        // El máximo de las distancias entre controles acota el error de ambas mitades.
        static bool ReduceCurve(PointF[] p,int i,double t,double limit,out PointF u,out PointF v){
            u=v=PointF.Empty;
            if(t<.08 || t>.92)return false;
            var a=p[i-1];var b=p[i+5];
            u=Mix(a,p[i],1/t);v=Mix(b,p[i+4],1/(1-t));
            var left=Mix(a,u,t);var mid=Mix(u,v,t);var right=Mix(v,b,t);
            var l=Mix(left,mid,t);var r=Mix(mid,right,t);
            return Distance(left,p[i])<=limit && Distance(l,p[i+1])<=limit && Distance(Mix(l,r,t),p[i+2])<=limit &&
                Distance(r,p[i+3])<=limit && Distance(right,p[i+4])<=limit;
        }
        internal static string ReducePath(string path,float tolerance,out int removed){
            removed=0;
            using(var gp=new GraphicsPath(FillMode.Alternate)){
                AppendPath(gp,path,()=>false);
                if(gp.PointCount<5)return path;
                PathData data=gp.PathData;
                var p=data.Points;var kinds=data.Types;
                var b=new StringBuilder();
                for(int start=0;start<p.Length;){
                    int end=start+1,segments=0;
                    while(end<p.Length && (kinds[end]&7)!=0){
                        end+=(kinds[end]&7)==3?3:1;segments++;
                    }
                    b.Append('M');PointText(b,p[start]);
                    for(int i=start+1;i<end;){
                        bool curve=(kinds[i]&7)==3;
                        int n=curve?3:1;
                        if(segments>3 && i+2*n<=end && (kinds[i+n]&7)==(kinds[i]&7) && SmoothJoin(p[i+n-2],p[i+n-1],p[i+n])){
                            if(!curve){
                                double t=Distance(p[i-1],p[i])/ (Distance(p[i-1],p[i])+Distance(p[i],p[i+1]));
                                if(Distance(p[i],Mix(p[i-1],p[i+1],t))<=tolerance){
                                    b.Append('L');PointText(b,p[i+1]);i+=2;segments--;removed++;continue;
                                }
                            }else{
                                double a=Distance(p[i+1],p[i+2]),c=Distance(p[i+2],p[i+3]);
                                double x=Distance(p[i-1],p[i+2]),y=Distance(p[i+2],p[i+5]);
                                PointF u,v;
                                if(ReduceCurve(p,i,a/(a+c),tolerance,out u,out v) ||
                                   (x+y>0 && ReduceCurve(p,i,x/(x+y),tolerance,out u,out v))){
                                    b.Append('C');PointText(b,u);b.Append(' ');PointText(b,v);b.Append(' ');PointText(b,p[i+5]);
                                    i+=6;segments--;removed++;continue;
                                }
                            }
                        }
                        b.Append(curve?'C':'L');
                        for(int j=0;j<n;j++){if(j>0)b.Append(' ');PointText(b,p[i++]);}
                    }
                    if((kinds[end-1]&128)!=0)b.Append('Z');
                    start=end;
                }
                return removed==0?path:b.ToString();
            }
        }
        static int OptimizePaths(XmlDocument doc,HashSet<string> wanted,HashSet<string> hidden,float tolerance){
            int total=0;
            foreach(XmlElement path in doc.GetElementsByTagName("path")){
                var parent=(XmlElement)path.ParentNode;
                string id=parent.GetAttribute("id");
                if(hidden.Contains(id) || parent.GetAttribute("data-lock")=="1" || (wanted!=null && !wanted.Contains(id)))continue;
                int removed;
                string result=ReducePath(path.GetAttribute("d"),tolerance,out removed);
                if(removed>0){path.SetAttribute("d",result);total+=removed;}
            }
            return total;
        }
    }
}