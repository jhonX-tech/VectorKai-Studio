using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace VectorKai.Ui
{
    // Sólo se conservan los resultados de la imagen actual, en memoria.
    internal sealed class LocalOcr
    {
        internal sealed class Line {
            internal string Text;
            internal RectangleF Box; // Coordenadas normalizadas de la imagen ya orientada.
        }
        internal readonly List<Line> Lines=new List<Line>();
        internal bool Unavailable;
        internal static LocalOcr Scan(Bitmap image,int language,Func<bool> stale){
            var result=new LocalOcr();
            try{if(image==null)result.Unavailable=true;else result.Decode(image,language,stale);}
            catch(OperationCanceledException){throw;}
            catch(Exception){result.Unavailable=true;}
            return result;
        }
        void Decode(Bitmap image,int language,Func<bool> stale){
            var tags=new[]{"es","en","zh","ja"};
            OcrEngine engine=null;
            foreach(var lang in OcrEngine.AvailableRecognizerLanguages)
                if(lang.LanguageTag.StartsWith(tags[language],StringComparison.OrdinalIgnoreCase)){
                    engine=OcrEngine.TryCreateFromLanguage(lang);if(engine!=null)break;
                }
            if(engine==null)engine=OcrEngine.TryCreateFromUserProfileLanguages();
            if(engine==null && OcrEngine.AvailableRecognizerLanguages.Count>0)
                engine=OcrEngine.TryCreateFromLanguage(OcrEngine.AvailableRecognizerLanguages[0]);
            if(engine==null){Unavailable=true;return;}
            int side=Math.Max(image.Width,image.Height);
            int previous=0;
            foreach(int goal in side>1500?new[]{2240,1376}:new[]{1280,844}){
                if(stale())throw new OperationCanceledException();
                int size=Math.Min(Math.Min(goal,(int)OcrEngine.MaxImageDimension),side*4);
                if(size==previous)continue;
                previous=size;
                int w=Math.Max(1,(int)Math.Round(image.Width*(double)size/side));
                int h=Math.Max(1,(int)Math.Round(image.Height*(double)size/side));
                if(Math.Min(w,h)<16)continue;
                using(var pixels=new Bitmap(w,h,PixelFormat.Format32bppArgb))
                using(var memory=new MemoryStream()){
                    using(var g=Graphics.FromImage(pixels)){
                        g.Clear(Color.White);
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        g.DrawImage(image,new Rectangle(0,0,w,h));
                    }
                    pixels.Save(memory,ImageFormat.Png);memory.Position=0;
                    using(var input=memory.AsRandomAccessStream()){
                        var decoder=BitmapDecoder.CreateAsync(input).AsTask().GetAwaiter().GetResult();
                        using(var bitmap=decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied).AsTask().GetAwaiter().GetResult()){
                            var result=engine.RecognizeAsync(bitmap).AsTask().GetAwaiter().GetResult();
                            foreach(var line in result.Lines){
                                if(stale())throw new OperationCanceledException();
                                var box=RectangleF.Empty;
                                foreach(var word in line.Words){
                                    var r=word.BoundingRect;
                                    var b=new RectangleF((float)r.X/w,(float)r.Y/h,(float)r.Width/w,(float)r.Height/h);
                                    box=box.IsEmpty?b:RectangleF.Union(box,b);
                                }
                                string text=line.Text.Trim();
                                if(text.Length>256 || box.IsEmpty || box.Height>.85f)continue;
                                int count=0;
                                foreach(char c in text)if(char.IsLetterOrDigit(c))count++;
                                if(count<2 || box.Width*w<box.Height*h*.48 || box.Width*w>count*box.Height*h*1.85)continue;
                                if(Lines.Exists(old=>SameLine(old.Box,box)))continue;
                                Lines.Add(new Line{Text=text,Box=box});
                                if(Lines.Count>=300)return;
                            }
                        }
                    }
                }
            }
            Lines.Sort((a,b)=>a.Box.Y.CompareTo(b.Box.Y));
        }
        static bool SameLine(RectangleF a,RectangleF b){
            var i=RectangleF.Intersect(a,b);
            return i.Width*i.Height>.53*Math.Min(a.Width*a.Height,b.Width*b.Height);
        }
    }

    internal sealed partial class VectorKaiController
    {
        sealed class ScanCache {
            internal string FileName;
            internal int Language;
            internal DateTime Stamp;
            internal LocalOcr Result;
        }
        volatile ScanCache _lastScan;
        void RecognizeDrawing(RoundState round,ref SvgPreview svg,string input,Bitmap original,int id,int language){
            Func<bool> stale=()=>Stale(id);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            try{
                var previous=_lastScan;
                var stamp=File.GetLastWriteTimeUtc(input);
                LocalOcr result;
                if(!round.Ai && previous!=null && previous.FileName==input && stamp==previous.Stamp && previous.Language==language)
                    result=previous.Result;
                else{
                    if(original!=null)result=LocalOcr.Scan(original,language,stale);
                    else{
                        try{using(var source=ReadBitmap(input))result=LocalOcr.Scan(source,language,stale);}
                        catch(ArgumentException){result=new LocalOcr{Unavailable=true};}
                    }
                    if(stale())throw new OperationCanceledException();
                    if(!round.Ai)_lastScan=new ScanCache{FileName=input,Stamp=stamp,Language=language,Result=result};
                }
                string xml=svg.Recognize(result,stale);
                if(xml!=null){
                    var next=SvgPreview.Read(round.SvgPath,stale,xml);
                    string tmp=round.SvgPath+".recognition";
                    try{
                        File.WriteAllText(tmp,xml,new UTF8Encoding(false));
                        if(stale())throw new OperationCanceledException();
                        File.Replace(tmp,round.SvgPath,null);
                        svg.Dispose();svg=next;next=null;
                    }finally{if(next!=null)next.Dispose();DeleteTemp(tmp);}
                    round.Summary=Regex.Replace(round.Summary,@"\d+ formas   ·   [\d.]+ KB",svg.Count+" formas   ·   "+
                        (new FileInfo(round.SvgPath).Length/1024d).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" KB");
                }
                if(result.Unavailable)round.Summary+="   ·   OCR no disponible";
                else if(svg.Layers.Exists(l=>!string.IsNullOrEmpty(l.Transcript)))round.Summary+="   ·   "+Idioma.T("Texto detectado");
                round.Summary=Regex.Replace(round.Summary,@"(\d+) ms",m=>(long.Parse(m.Groups[1].Value)+timer.ElapsedMilliseconds)+" ms");
            }catch(OperationCanceledException){throw;}
            catch(Exception){round.Summary+="   ·   Reconocimiento no disponible";}
        }
    }
}
