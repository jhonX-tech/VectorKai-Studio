using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Xml;

namespace VectorKai.Ui
{
    // Las coordenadas están en píxeles del documento. Un nodo del cierre tiene dos
    // tiradores y una sola posición incluso cuando el SVG repite el primer punto.
    internal sealed class PenKnot
    {
        internal PointF At;
        internal PointF? In,Out;
        internal int Index;
        internal PenKnot(PointF p){At=p;}
    }

    internal sealed class PenContour
    {
        internal readonly List<PenKnot> Knots=new List<PenKnot>();
        internal bool Closed;
        internal int Edges {get{return Math.Max(0,Knots.Count-(Closed?0:1));}}
        internal static PointF Mix(PointF a,PointF b,float t){
            return new PointF(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
        }
        internal static float Square(PointF a,PointF b){
            float x=a.X-b.X,y=a.Y-b.Y;return x*x+y*y;
        }
        internal static List<PenContour> Read(PathData d){
            var result=new List<PenContour>();
            PenContour part=null;
            for(int i=0;i<d.Points.Length;i++){
                int type=d.Types[i]&7;
                if(type==0){part=new PenContour();result.Add(part);}
                var k=new PenKnot(d.Points[i]);
                if(type==3){
                    var last=part.Knots[part.Knots.Count-1];
                    if(last.At!=d.Points[i])last.Out=d.Points[i];
                    k.At=d.Points[i+2];
                    if(k.At!=d.Points[i+1])k.In=d.Points[i+1];
                    i+=2;
                }
                k.Index=i;part.Closed=(d.Types[i]&128)!=0;
                if(part.Closed && part.Knots.Count>0 && part.Knots[0].At==k.At)
                    part.Knots[0].In=k.In;
                else part.Knots.Add(k);
            }
            return result;
        }
        internal static PathData Write(IEnumerable<PenContour> parts){
            var points=new List<PointF>();var types=new List<byte>();
            foreach(var part in parts){
                var nodes=part.Knots;
                if(nodes.Count==0)continue;
                nodes[0].Index=points.Count;points.Add(nodes[0].At);types.Add(0);
                for(int i=0;i<part.Edges;i++){
                    var a=nodes[i];var b=nodes[(i+1)%nodes.Count];
                    if(a.Out.HasValue || b.In.HasValue){
                        points.Add(a.Out??a.At);types.Add(3);
                        points.Add(b.In??b.At);types.Add(3);
                        points.Add(b.At);types.Add(3);
                    }else if(i+1<nodes.Count){points.Add(b.At);types.Add(1);}
                    if(i+1<nodes.Count)b.Index=points.Count-1;
                }
                if(part.Closed)types[types.Count-1]|=128;
            }
            return new PathData{Points=points.ToArray(),Types=types.ToArray()};
        }
        internal PointF Evaluate(int i,float t){
            var a=Knots[i];var b=Knots[(i+1)%Knots.Count];
            if(!a.Out.HasValue && !b.In.HasValue)return Mix(a.At,b.At,t);
            var p=a.Out??a.At;var q=b.In??b.At;
            var middle=Mix(p,q,t);
            return Mix(Mix(Mix(a.At,p,t),middle,t),Mix(middle,Mix(q,b.At,t),t),t);
        }
        // Proyectar el clic, descartar segmentos lejanos y refinar en la curva original.
        internal float Closest(int i,PointF hit,ref float best){
            var a=Knots[i];var b=Knots[(i+1)%Knots.Count];
            bool curve=a.Out.HasValue || b.In.HasValue;
            var p=a.Out??a.At;var q=b.In??b.At;
            float left=Math.Min(Math.Min(a.At.X,b.At.X),Math.Min(p.X,q.X));
            float right=Math.Max(Math.Max(a.At.X,b.At.X),Math.Max(p.X,q.X));
            float top=Math.Min(Math.Min(a.At.Y,b.At.Y),Math.Min(p.Y,q.Y));
            float bottom=Math.Max(Math.Max(a.At.Y,b.At.Y),Math.Max(p.Y,q.Y));
            float dx=Math.Max(0,Math.Max(left-hit.X,hit.X-right));
            float dy=Math.Max(0,Math.Max(top-hit.Y,hit.Y-bottom));
            if(dx*dx+dy*dy>best)return -1;
            int steps=curve?32:1;
            float min=float.MaxValue,t=0;
            var u=a.At;
            for(int j=1;j<=steps;j++){
                PointF v=Evaluate(i,j/(float)steps);
                float len=Square(u,v);
                if(len>0){
                    float f=((hit.X-u.X)*(v.X-u.X)+(hit.Y-u.Y)*(v.Y-u.Y))/len;
                    f=Math.Min(1,Math.Max(0,f));
                    float dist=Square(hit,Mix(u,v,f));
                    if(dist<min){min=dist;t=(j-1+f)/steps;}
                }
                u=v;
            }
            if(curve){
                float lo=Math.Max(0,t-1f/steps),hi=Math.Min(1,t+1f/steps);
                for(int j=0;j<18;j++){
                    float l=(lo*2+hi)/3,r=(lo+hi*2)/3;
                    if(Square(hit,Evaluate(i,l))<Square(hit,Evaluate(i,r)))hi=r;else lo=l;
                }
                t=(lo+hi)/2;
            }
            float error=Square(hit,Evaluate(i,t));
            if(error>=best || t<=.0001f || t>=.9999f)return -1;
            best=error;return t;
        }
        internal PenKnot Split(int i,float t){
            var a=Knots[i];var b=Knots[(i+1)%Knots.Count];
            var middle=new PenKnot(Evaluate(i,t));
            // De Casteljau: conservar exactamente las dos mitades de la cúbica.
            if(a.Out.HasValue || b.In.HasValue){
                var p=a.Out??a.At;var q=b.In??b.At;
                var inner=Mix(p,q,t);
                a.Out=Mix(a.At,p,t);b.In=Mix(q,b.At,t);
                middle.In=Mix(a.Out.Value,inner,t);middle.Out=Mix(inner,b.In.Value,t);
            }
            Knots.Insert(i+1,middle);return middle;
        }
        internal bool Reshape(int i,string action){
            int n=Knots.Count;
            var k=Knots[i];
            if(action=="delete"){
                if(n<=(Closed?3:2))return false;
                Knots.RemoveAt(i);
                if(!Closed){Knots[0].In=null;Knots[n-2].Out=null;}
                return true;
            }
            var prev=Closed || i>0?Knots[(i+n-1)%n]:null;
            var next=Closed || i+1<n?Knots[(i+1)%n]:null;
            if(action=="corner"){
                if(k.In==null && k.Out==null)return false;
                k.In=null;k.Out=null;return true;
            }
            if(action!="smooth" || prev==null || next==null)return false;
            float d=(float)Math.Sqrt(Square(prev.At,next.At));
            if(d<.0001f)return false;
            float x=(next.At.X-prev.At.X)/d,y=(next.At.Y-prev.At.Y)/d;
            float left=(float)Math.Sqrt(Square(k.At,prev.At))/3;
            float right=(float)Math.Sqrt(Square(k.At,next.At))/3;
            k.In=new PointF(k.At.X-x*left,k.At.Y-y*left);k.Out=new PointF(k.At.X+x*right,k.At.Y+y*right);
            return true;
        }
    }
    internal sealed partial class SvgPreview
    {
        internal int AddPenPath(PenContour part,Color color,float width){
            if(part.Knots.Count<(part.Closed?3:2) || !(width>0 && width<=1000))throw new ArgumentException("Pluma");
            var doc=new XmlDocument{XmlResolver=null};doc.LoadXml(FullSvg(_sourcePath));
            var root=doc.DocumentElement;
            const string inkscape="http://www.inkscape.org/namespaces/inkscape";
            if(root.GetNamespaceOfPrefix("inkscape")!=inkscape)root.SetAttribute("xmlns:inkscape",inkscape);
            string id="pen-"+Guid.NewGuid().ToString("N"),hex=Hex(color);
            var group=doc.CreateElement("g",root.NamespaceURI);
            group.Attributes.Append(doc.CreateAttribute("inkscape","groupmode",inkscape)).Value="layer";
            group.Attributes.Append(doc.CreateAttribute("inkscape","label",inkscape)).Value=Idioma.T(part.Closed?"Figura de pluma":"Trazo de pluma")+" "+(Layers.Count+1);
            group.SetAttribute("id",id);group.SetAttribute("data-name","1");
            group.SetAttribute("data-shapes","1");group.SetAttribute("data-color",hex);
            var path=doc.CreateElement("path",root.NamespaceURI);
            path.SetAttribute("d",PathText(PenContour.Write(new[]{part})));
            path.SetAttribute("fill",part.Closed?hex:"none");
            if(part.Closed)path.SetAttribute("fill-rule","evenodd");
            else{
                path.SetAttribute("stroke",hex);
                path.SetAttribute("stroke-width",Coord(width));path.SetAttribute("stroke-linejoin","round");
            }
            group.AppendChild(path);root.AppendChild(group);CommitDocument(doc);
            return FirstShape(Layers.Find(l=>l.Id==id));
        }
        internal float PenWidth(int index){
            return Visible(index) && _shapes[index].StrokeOnly?_shapes[index].Stroke:0;
        }
        internal bool SetPenWidth(int index,float width){
            float old=PenWidth(index);
            if(old<=0 || old==width || !(width>0 && width<=1000))return false;
            Commit(new Change{Shape=index,OldStroke=old,NewStroke=width});
            return true;
        }
        internal void ReshapePath(int index,PathData path){
            if(!Visible(index))return;
            Commit(new Change{Shape=index,OldPath=Geometry(index),NewPath=path});
        }
    }
}