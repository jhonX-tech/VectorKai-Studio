using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Xml;
using System.Text.RegularExpressions;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        sealed class Piece {
            internal XmlElement Source,Group;
            internal RectangleF Box;
            internal Color Color;
            internal string Path,Name;
            internal byte[] Mask;
            internal LabelSet Learned;
            internal LocalOcr.Line Line;
            internal bool Glint,Paint;
            internal float X {get{return Box.Left+Box.Width/2;}}
            internal float Y {get{return Box.Top+Box.Height/2;}}
            internal float Area {get{return Box.Width*Box.Height;}}
            internal float Size {get{return Math.Max(Box.Width,Box.Height);}}
            internal int Light {get{return (Color.R*3+Color.G*6+Color.B)/10;}}
        }
        sealed class Ring {
            internal GraphicsPath Geometry;
            internal RectangleF Box;
            internal string Data;
            internal Ring Parent;
            internal int Depth;
            internal float Area {get{return Box.Width*Box.Height;}}
        }

        // Las islas de un trazado evenodd conservan sus propios huecos. Reutilizamos
        // literalmente las curvas del motor para no redondear los puntos de control.
        static List<Piece> Islands(XmlElement element,Shape shape,Func<bool> stale){
            var source=new Piece{Source=element,Group=(XmlElement)element.ParentNode,Box=shape.WorldBounds,
                Color=shape.Fill,Paint=shape.Paint!=null};
            var whole=new List<Piece>{source};
            if(element.LocalName!="path" || source.Paint || shape.World!=null || element.GetAttribute("fill-rule")!="evenodd")return whole;
            string d=element.GetAttribute("d");
            if(d.Length>3000000 || d.IndexOf('M',1)<0)return whole;
            var rings=new List<Ring>();
            try{
                for(int start=0;start<d.Length;){
                    if(stale())throw new OperationCanceledException();
                    if(rings.Count>=1200)return whole;
                    int next=d.IndexOf('M',start+1);if(next<0)next=d.Length;
                    var r=new Ring{Data=d.Substring(start,next-start),Geometry=new GraphicsPath()};
                    rings.Add(r);start=next;
                    AppendPath(r.Geometry,r.Data,stale);
                    if(r.Geometry.PointCount<2)return whole;
                    r.Box=r.Geometry.GetBounds();
                }
                var ordered=new List<Ring>(rings);
                ordered.Sort((a,b)=>b.Area.CompareTo(a.Area));
                for(int i=0;i<ordered.Count;i++){
                    var r=ordered[i];
                    PointF sample=r.Geometry.PathPoints[0];
                    for(int j=i-1;j>=0;j--){
                        var outer=ordered[j];
                        if(!outer.Box.Contains(r.Box) || !outer.Geometry.IsVisible(sample))continue;
                        r.Parent=outer;r.Depth=outer.Depth+1;break;
                    }
                }
                var pieces=new List<Piece>();
                foreach(var r in rings){
                    if(r.Depth%2!=0)continue;
                    var p=new Piece{Source=element,Group=source.Group,Box=r.Box,Color=source.Color};
                    var path=new StringBuilder(r.Data);
                    foreach(var h in rings)if(h.Parent==r){
                        path.Append(h.Data);
                        if(h.Area>r.Area*.012 && h.Area<r.Area*.32)p.Glint=true;
                    }
                    p.Path=path.ToString();pieces.Add(p);
                }
                return pieces;
            }finally{foreach(var ring in rings)ring.Geometry.Dispose();}
        }

        static float Similar(float a,float b){return Math.Min(a,b)/Math.Max(.001f,Math.Max(a,b));}
        static bool NearColor(Color a,Color b){
            return Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)<45;
        }
        static RectangleF JoinBoxes(List<Piece> pieces){
            var result=RectangleF.Empty;
            foreach(var p in pieces)result=result.IsEmpty?p.Box:RectangleF.Union(result,p.Box);
            return result;
        }
        void FindLetters(List<Piece> pieces,LocalOcr ocr,Func<bool> stale){
            foreach(var line in ocr.Lines){
                if(stale())throw new OperationCanceledException();
                var n=line.Box;
                var box=new RectangleF(n.X*Width,n.Y*Height,n.Width*Width,n.Height*Height);
                var margin=box; margin.Inflate(box.Height*.14f,box.Height*.2f);
                int letters=0;
                foreach(char ch in line.Text)if(char.IsLetterOrDigit(ch))letters++;
                if(pieces.Exists(p=>p.Learned!=null && box.IntersectsWith(p.Box)))continue;
                var match=new List<Piece>();
                foreach(var p in pieces){
                    if(p.Paint || p.Line!=null || !margin.Contains(p.X,p.Y) || p.Box.Height>box.Height*1.35 ||
                        p.Box.Width>box.Width*1.05 || p.Area<box.Height*box.Height*.0006)continue;
                    var overlap=RectangleF.Intersect(margin,p.Box);
                    if(overlap.Width*overlap.Height>=p.Area*.85f)match.Add(p);
                }
                var ink=JoinBoxes(match);
                int glyphs=match.FindAll(p=>p.Box.Height>box.Height*.32f).Count;
                if(glyphs<Math.Max(2,letters*.4) || glyphs>letters*2.6 || Similar(ink.Width,box.Width)<.76f ||
                    Similar(ink.Height,box.Height)<.57f)continue;
                // Evita convertir una fila de símbolos o fotos en una palabra.
                if(letters<=4 && match.Exists(p=>!NearColor(p.Color,match[0].Color)))continue;
                var detected=new LocalOcr.Line{Text=CheckSpanish(line.Text,match,box),Box=line.Box};
                foreach(var p in match)p.Line=detected;
            }
        }

        static string CheckSpanish(string text,List<Piece> glyphs,RectangleF box){
            // La admiración invertida baja de la línea base. Una i normal,
            // incluso en una marca con mayúsculas, no debe convertirse en signo.
            if(text[0]=='i' && char.IsUpper(text[1]) && text.Contains("!") && !text.Contains("¡")){
                var bottoms=new List<float>();Piece first=null;
                foreach(var p in glyphs){
                    if(p.Box.Height<box.Height*.4f)continue;
                    bottoms.Add(p.Box.Bottom);
                    if(first==null || p.X<first.X)first=p;
                }
                bottoms.Sort();
                if(first!=null && first.Box.Width<box.Height*.24 && first.Box.Bottom>bottoms[bottoms.Count/2]+box.Height*.11f)
                    text="¡"+text.Substring(1);
            }
            return Regex.Replace(text,@"\b\p{Lu}{2,}[áéíóú]\p{Lu}{2,}\b",m=>m.Value.ToUpperInvariant());
        }

        // Para ilustraciones frontales se exige una pareja proporcionada y
        // evidencia adicional de cara, reflejos o un rasgo en el centro.
        void FindCharacter(List<Piece> pieces){
            float scale=Math.Min(Width,Height);
            var candidates=pieces.FindAll(p=>p.Line==null && !p.Paint && p.Light<182 &&
                p.Size>=scale*.018 && p.Size<scale*.145 && p.Y<Height*.71 && p.Y>Height*.10 &&
                Similar(p.Box.Width,p.Box.Height)>.52);
            if(candidates.Count>120 || pieces.Count>1800)return;
            Piece left=null,right=null,face=null,mouth=null;
            double best=0;
            foreach(var a in candidates)foreach(var b in candidates){
                float dx=b.X-a.X,dy=Math.Abs(b.Y-a.Y),diameter=(a.Size+b.Size)*.5f;
                if(dx<diameter*1.75 || dx>diameter*9 || dx<Width*.095 || dx>Width*.59 ||
                    dy>dx*.22 || !NearColor(a.Color,b.Color) || Similar(a.Box.Width,b.Box.Width)<.68 ||
                    Similar(a.Box.Height,b.Box.Height)<.68)continue;
                float cx=(a.X+b.X)/2,cy=(a.Y+b.Y)/2;
                Piece head=null,center=null;
                foreach(var q in pieces){
                    if(q.Line!=null || q==a || q==b)continue;
                    if(q.Box.Contains(a.Box) && q.Box.Contains(b.Box) && q.Box.Width<Width*.96 &&
                        q.Box.Width>dx*1.35 && q.Box.Width<dx*4.8 && q.Box.Height>diameter*2.4 &&
                        Math.Abs(q.X-cx)<dx*.55 && q.Light>a.Light+20 && (head==null || q.Area<head.Area))head=q;
                    if(Math.Abs(q.X-cx)<dx*.24 && q.Y>cy+dx*.10 && q.Y<cy+dx*.78 && q.Box.Width>dx*.075 &&
                        q.Box.Width<dx*.85 && q.Box.Height<dx*.50 && q.Light<195 && (center==null || q.Area>center.Area))center=q;
                }
                bool highlights=a.Glint && b.Glint;
                if(head==null && !highlights || center==null && !highlights && (head==null || !HasTorso(pieces,head,dx)))continue;
                double score=4*(highlights?1:0)+(head!=null?4:0)+(center!=null?3:0)+Similar(a.Area,b.Area)
                    -dy/dx-Math.Abs(cx/Width-.5)-Math.Abs(cy/Height-.40);
                if(score<=best)continue;
                best=score;left=a;right=b;face=head;mouth=center;
            }
            if(left==null)return;
            // En un sello, las marcas de un anillo presentan simetría radial
            // y muchos ángulos distintos. No son dos ojos de un personaje.
            if(Similar(Width,Height)>.87 && OnRing(pieces,left) && OnRing(pieces,right))return;
            left.Name="Ojo izquierdo";right.Name="Ojo derecho";
            if(face!=null)face.Name="Rostro";
            float gap=right.X-left.X,x=(left.X+right.X)/2,y=(left.Y+right.Y)/2;
            if(mouth!=null)mouth.Name=mouth.Box.Width>gap*.26?"Boca":"Nariz";
            Piece body=null,combined=null;
            foreach(var p in pieces){
                if(p.Line!=null || p.Name!=null)continue;
                if(p.Box.Contains(left.Box) && p.Box.Contains(right.Box) && p.Box.Bottom>y+gap &&
                    p.Box.Height<Height*.97 && p.Box.Width<Width*.97 && (combined==null || p.Area<combined.Area))combined=p;
                if(p.Y>y+.66*gap && Math.Abs(p.X-x)<.62*gap && p.Box.Width>.51*gap &&
                    p.Box.Height>.55*gap && p.Box.Top>=y+.24*gap && (body==null || p.Area>body.Area))body=p;
            }
            if(body!=null)body.Name="Cuerpo";
            if(combined!=null)combined.Name=body==null?"Cuerpo y cabeza":"Silueta";
            var cheekL=Cheek(pieces,left,gap);var cheekR=Cheek(pieces,right,gap);
            if(cheekL!=null && cheekR!=null && cheekL!=cheekR && NearColor(cheekL.Color,cheekR.Color) && Similar(cheekL.Area,cheekR.Area)>.48){
                cheekL.Name="Mejilla izquierda";cheekR.Name="Mejilla derecha";
            }
        }
        bool OnRing(List<Piece> pieces,Piece eye){
            float cx=Width/2,cy=Height/2;
            double radius=Math.Sqrt((eye.X-cx)*(eye.X-cx)+(eye.Y-cy)*(eye.Y-cy));
            if(radius<Width*.14)return false;
            var sectors=new HashSet<int>();
            foreach(var p in pieces){
                if(!NearColor(eye.Color,p.Color) || Similar(p.Size,eye.Size)<.52)continue;
                double x=p.X-cx,y=p.Y-cy;
                if(Math.Abs(Math.Sqrt(x*x+y*y)-radius)<radius*.12)
                    sectors.Add((int)Math.Floor(8+Math.Atan2(y,x)*8/Math.PI)%16);
            }
            return sectors.Count>=6;
        }
        static bool HasTorso(List<Piece> pieces,Piece head,float gap){
            return pieces.Exists(p=>p.Line==null && p.Box.Top>=head.Y && p.Box.Top<head.Box.Bottom+.35*gap &&
                p.Box.Bottom>head.Box.Bottom+.45*gap && p.Box.Width>.85*gap && Math.Abs(head.X-p.X)<.5*gap);
        }
        static Piece Cheek(List<Piece> pieces,Piece eye,float gap){
            return pieces.Find(p=>p.Name==null && p.Line==null && p.Color.R>p.Color.G+18 &&
                Math.Abs(p.X-eye.X)<.30*gap && p.Y>eye.Y+eye.Size*.49 && p.Y<eye.Y+.52*gap &&
                Similar(p.Box.Width,p.Box.Height)>.57 && Similar(p.Size,eye.Size)>.49);
        }
        internal static string TextLabel(string value){
            string shortName=value.Length>72?value.Substring(0,char.IsHighSurrogate(value[71])?71:72)+"…":value;
            return Idioma.T("Texto")+" · "+shortName;
        }

        List<Piece> ReadPieces(XmlDocument doc,Func<bool> stale){
            doc.LoadXml(FullSvg(_sourcePath));
            var parts=new List<Piece>();int index=0;
            foreach(XmlElement group in doc.GetElementsByTagName("g")){
                foreach(XmlNode node in group.ChildNodes){
                    var e=node as XmlElement;if(e==null)continue;
                    if(stale())throw new OperationCanceledException();
                    if(index>=Count || _shapes[index].Group==null)return null;
                    parts.AddRange(Islands(e,_shapes[index++],stale));
                    if(parts.Count>40000)return null;
                }
            }
            return index==Count?parts:null;
        }
        // Sólo se reúnen piezas de una línea si no se altera la superposición
        // de otros colores. Los grupos desconocidos siguen con sus nombres.
        internal string Recognize(LocalOcr ocr,Func<bool> stale){
            if(Layers.Count==0 || Count>30000 || new FileInfo(_sourcePath).Length>32000000)return null;
            var doc=new XmlDocument{XmlResolver=null};
            var parts=ReadPieces(doc,stale);if(parts==null)return null;
            bool learned=false;
            try{learned=LabelFromExamples(parts,stale);}
            catch(OperationCanceledException){throw;}
            catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
            FindLetters(parts,ocr,stale);
            if(!learned)FindCharacter(parts);
            if(!parts.Exists(p=>p.Line!=null || p.Name!=null))return null;
            // Si hay tinta intercalada que se solapa, se mantiene el trazado inicial.
            var matches=new HashSet<LocalOcr.Line>();
            foreach(var p in parts)if(p.Line!=null)matches.Add(p.Line);
            foreach(var line in matches){
                int start=parts.FindIndex(p=>p.Line==line);
                if(start<0)continue;
                int last=parts.FindLastIndex(p=>p.Line==line);
                var letters=parts.FindAll(p=>p.Line==line);
                var ink=JoinBoxes(letters);
                for(int k=start;k<last;k++){
                    var other=parts[k];
                    if(other.Line!=line && other.Box.IntersectsWith(ink) &&
                        letters.Exists(p=>p.Source!=other.Source && p.Box.IntersectsWith(other.Box))){
                        // Una letra tapada por otra capa se conserva en su
                        // posición y se identifica como detalle de la palabra.
                        if(letters[0].Learned!=null){
                            for(int q=k+1;q<=last;q++)if(parts[q].Line==line){
                                parts[q].Line=null;parts[q].Learned=null;
                                parts[q].Name=Idioma.T("Detalle")+" · "+line.Text;
                            }
                            letters[0].Learned.Kind="art";
                        }else foreach(var glyph in letters)glyph.Line=null;
                        break;
                    }
                }
            }
            if(!parts.Exists(p=>p.Line!=null || p.Name!=null))return null;
            // No adelantar los remates de otro tono en una capa compuesta
            // al separar una de sus figuras para darle nombre.
            var splitSources=new HashSet<XmlElement>();
            foreach(var p in parts)if(p.Line!=null || p.Name!=null)splitSources.Add(p.Source);
            var buckets=new Dictionary<object,List<Piece>>();
            var keys=new List<object>();
            XmlElement run=null,previous=null;
            foreach(var p in parts){
                // Agrupar las secuencias intactas para no crear una capa por
                // cada fragmento de fotografía que queda en el mismo color.
                if(previous==null || previous.ParentNode!=p.Group || (previous!=p.Source &&
                    (splitSources.Contains(previous) || splitSources.Contains(p.Source))))run=p.Source;
                previous=p.Source;
                object key=p.Learned!=null?(object)p.Learned:p.Line!=null?(object)p.Line:p.Name!=null?(object)p:run;
                if(!buckets.ContainsKey(key)){keys.Add(key);buckets.Add(key,new List<Piece>());}
                buckets[key].Add(p);
            }
            var root=doc.DocumentElement;
            var originals=new List<XmlElement>();
            foreach(XmlElement old in doc.GetElementsByTagName("g"))originals.Add(old);
            foreach(var old in originals)root.RemoveChild(old);
            int serial=0;
            var existing=new HashSet<string>();
            foreach(var key in keys){
                if(stale())throw new OperationCanceledException();
                var list=buckets[key];var first=list[0];
                var group=(XmlElement)first.Group.CloneNode(false);
                if(first.Name!=null || first.Line!=null){
                    group.SetAttribute("id","vk-part-"+(++serial));
                    group.SetAttribute("inkscape:label",first.Line==null?Idioma.T(first.Name):TextLabel(first.Line.Text));
                    group.SetAttribute("data-name","1");
                    if(first.Line!=null)group.SetAttribute("data-ocr",first.Line.Text);
                    if(first.Learned!=null && first.Learned.Kind=="art")group.SetAttribute("data-art","1");
                }
                if(!existing.Add(group.GetAttribute("id")))group.SetAttribute("id","vk-rest-"+(++serial));
                if(!first.Paint){
                    string color=Hex(first.Color).ToLowerInvariant(),old=group.GetAttribute("data-color");
                    if(first.Name==null && first.Line==null && old!=color && group.GetAttribute("inkscape:label").EndsWith(" ("+old+")"))
                        group.SetAttribute("inkscape:label","Capa - "+ColorName(first.Color)+" ("+color+")");
                    group.SetAttribute("data-color",color);
                }
                if((first.Line!=null || first.Learned!=null) && list.Exists(p=>p.Color!=first.Color))group.SetAttribute("data-mixed","1");
                // Agrupar los subtrazados restantes del mismo elemento evita una
                // explosión de nodos y conserva la regla de relleno del motor.
                for(int i=0;i<list.Count;i++){
                    var p=list[i];var el=(XmlElement)p.Source.CloneNode(true);
                    if(!splitSources.Contains(p.Source)){
                        while(i+1<list.Count && list[i+1].Source==p.Source)i++;
                    }else if(p.Path!=null){
                        var data=new StringBuilder(p.Path);
                        while(i+1<list.Count && list[i+1].Source==p.Source)data.Append(list[++i].Path);
                        el.SetAttribute("d",data.ToString());
                        if(el.HasAttribute("id"))el.SetAttribute("id","vk-path-"+(++serial));
                    }
                    group.AppendChild(el);
                }
                group.SetAttribute("data-shapes",group.ChildNodes.Count.ToString());
                root.AppendChild(group);
            }
            return doc.OuterXml;
        }
    }
}
