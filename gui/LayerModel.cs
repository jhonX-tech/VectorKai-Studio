using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        // Clasificación supervisada por vecinos próximos. Cada etiqueta reúne
        // uno o más contornos. El modelo no usa rutas ni nombres de imágenes.
        sealed class Symbol {
            internal RectangleF Box;
            internal Color Ink;
            internal byte[] Bits;
        }
        sealed class LabelSet {
            internal string Kind,Name;
            internal readonly List<Symbol> Symbols=new List<Symbol>();
        }
        static byte[] Signature(Piece p){
            if(p.Mask!=null)return p.Mask;
            if(p.Paint || p.Source.LocalName!="path" || p.Box.Width<=0 || p.Box.Height<=0 ||
                p.Source.HasAttribute("transform"))return null;
            using(var path=new GraphicsPath(FillMode.Alternate)){
                AppendPath(path,p.Path??p.Source.GetAttribute("d"),()=>false);
                float sx=96/p.Box.Width,sy=96/p.Box.Height;
                using(var m=new Matrix(sx,0,0,sy,-p.Box.Left*sx,-p.Box.Top*sy))path.Transform(m);
                var bits=new byte[18];
                for(int i=0;i<144;i++)
                    if(path.IsVisible((i%12)*8+4,(i/12)*8+4))bits[i/8]|=(byte)(1<<(i%8));
                return p.Mask=bits;
            }
        }
        static int Differences(byte[] a,byte[] b){
            int count=0;
            for(int i=0;i<a.Length;i++){
                int n=a[i]^b[i];
                while(n>0){n&=n-1;count++;}
            }
            return count;
        }
        static List<List<LabelSet>> ReadExamples(string file){
            var result=new List<List<LabelSet>>();
            if(!File.Exists(file) || new FileInfo(file).Length>512000)return result;
            var examples=new List<LabelSet>();
            LabelSet label=null;
            using(var input=new StreamReader(file,Encoding.UTF8)){
                if(input.ReadLine()!="VK-LAYERS-1")throw new InvalidDataException();
                string row;int count=0;
                while((row=input.ReadLine())!=null){
                    if(++count>3000)throw new InvalidDataException();
                    if(row=="*"){
                        examples=new List<LabelSet>();result.Add(examples);label=null;continue;
                    }
                    var v=row.Split('\t');
                    if(v.Length==2 && (v[0]=="object" || v[0]=="text" || v[0]=="art")){
                        if(v[1].Length<1 || v[1].Length>96)throw new InvalidDataException();
                        label=new LabelSet{Kind=v[0],Name=XmlConvert.VerifyXmlChars(v[1])};examples.Add(label);continue;
                    }
                    if(label==null || v.Length!=6 || v[4].Length!=7 || v[4][0]!='#')throw new InvalidDataException();
                    var box=new RectangleF(F(v[0]),F(v[1]),F(v[2]),F(v[3]));
                    var bits=Convert.FromBase64String(v[5]);
                    if(bits.Length!=18 || box.Width<=0 || box.Height<=0 || box.Width>1.1f || box.Height>1.1f)
                        throw new InvalidDataException();
                    var ink=Color.FromArgb(255,Color.FromArgb(int.Parse(v[4].Substring(1),NumberStyles.HexNumber)));
                    label.Symbols.Add(new Symbol{Box=box,Ink=ink,Bits=bits});
                }
            }
            return result;
        }
        Piece Nearest(Symbol t,List<Piece> pieces,HashSet<Piece> used,bool text){
            float w=t.Box.Width*Width,h=t.Box.Height*Height;
            float x=t.Box.X*Width+w/2,y=t.Box.Y*Height+h/2;
            Piece best=null;double distance=double.PositiveInfinity;
            foreach(var p in pieces){
                float dx=Math.Abs(x-p.X),dy=Math.Abs(y-p.Y);
                if(dx>2+w*.14f || dy>2+h*.14f || used.Contains(p) || p.Paint ||
                    Similar(w,p.Box.Width)<.72f || Similar(h,p.Box.Height)<.72f)continue;
                int ink=Math.Abs(t.Ink.R-p.Color.R)+Math.Abs(t.Ink.G-p.Color.G)+Math.Abs(t.Ink.B-p.Color.B);
                if(ink>75)continue;
                var signature=Signature(p);if(signature==null)continue;
                int delta=Differences(t.Bits,signature);
                if(delta>(text?14:23))continue;
                double score=delta/144d+.32*(dx/(w+2)+dy/(h+2))+.12*ink/75+
                    .3*(2-Similar(w,p.Box.Width)-Similar(h,p.Box.Height));
                if(score<distance){best=p;distance=score;}
            }
            return distance<=(text?.17:.23)?best:null;
        }
        bool LabelFromExamples(List<Piece> pieces,Func<bool> stale){
            string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"modelos","capas.vkm");
            var best=new Dictionary<LabelSet,List<Piece>>();int high=0;
            foreach(var sheet in ReadExamples(file)){
                var matches=new Dictionary<LabelSet,List<Piece>>();var taken=new HashSet<Piece>();
                foreach(var label in sheet){
                    if(stale())throw new OperationCanceledException();
                    var group=new List<Piece>();
                    foreach(var t in label.Symbols){
                        var candidate=Nearest(t,pieces,taken,label.Kind!="object");
                        if(candidate==null)break;
                        group.Add(candidate);taken.Add(candidate);
                    }
                    // Un carácter perdido invalida la palabra completa.
                    if(group.Count>0 && group.Count==label.Symbols.Count)matches.Add(label,group);
                    else foreach(var p in group)taken.Remove(p);
                }
                // Exigir corroboración de dos zonas y tres piezas de un mismo diseño.
                if(matches.Count>=2 && taken.Count>=3 && taken.Count>high){best=matches;high=taken.Count;}
            }
            foreach(var pair in best){
                var tag=pair.Key;
                var line=tag.Kind=="object"?null:new LocalOcr.Line{Text=tag.Name};
                foreach(var p in pair.Value){
                    p.Learned=tag;p.Line=line;
                    if(line==null)p.Name=tag.Name;
                }
            }
            return best.Count>0;
        }
    }
}
