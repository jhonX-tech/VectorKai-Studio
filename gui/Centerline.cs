using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace VectorKai.Ui {
    internal sealed partial class VectorKaiController {
        internal Bitmap OriginalLines { get { return _canvas.Original; } }
        internal string TraceAxis(Bitmap snapshot,int threshold,bool inverse){
            string root=Path.Combine(_sessionTempDir,"axis-"+Guid.NewGuid().ToString("N"));
            string png=root+".png",svg=root+".svg";
            try{
                snapshot.Save(png,ImageFormat.Png);
                RunProcess(_version,_coreExePath,QuoteArg(png)+" "+QuoteArg(svg)+" --centerline --binary-threshold "+threshold+(inverse?" --invert-ink":""));
                return svg;
            }catch{DeleteTemp(svg);throw;}
            finally{DeleteTemp(png);}
        }
        internal void UseAxis(string file){
            if(ActiveArtwork==null || !File.Exists(file))throw new InvalidOperationException("SVG");
            // Validar antes de reemplazar la vista. La versión anterior sigue en el historial.
            var next=SvgPreview.Read(file,()=>false);
            if(!_rounds.Contains(_ready.SvgPath))Record(_ready);
            var round=new RoundState(Shell){SvgPath=file,Summary=Idioma.T("Línea central")+" · "+next.Count+" "+Idioma.T("contornos"),PendingVersion=true};
            next.Hidden=round.Hidden;next.Attach(round.Edits);
            Shell.ShowHome(false);
            _canvas.Tool(0);_canvas.SetVector(next);_ready=round;
            Record(round);Shell.Views.SelectedIndex=2;
            UpdateLayers();UpdateLearning();Shell.SetState(true,false,CanExport(),true);
            _status.Text=round.Summary;
        }
    }

    internal sealed partial class ProductionWindow {
        internal string AxisFile;
        string draftFile;
        SvgPreview draft;
        void ClearAxis(){
            if(draft!=null){draft.Dispose();draft=null;}
            if(draftFile!=null && draftFile!=AxisFile){
                try{File.Delete(draftFile);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            draftFile=null;
        }
        void Axis(){
            Header("Línea central","Convierte trazos en rutas sin relleno. Usa la imagen original y conserva el vector actual en Versiones.");
            var original=host.OriginalLines;
            if(original==null || host.ActiveArtwork==null){feedback.Text=T("Primero abre una imagen o un proyecto.");return;}
            if((long)original.Width*original.Height>12000000 || Math.Max(original.Width,original.Height)>16000){
                feedback.Text=T("Usa una imagen de hasta 12 MP y 16000 px por lado.");return;
            }
            var box=new Panel{BackColor=Color.White,AccessibleName=T("Línea central")};
            box.SetBounds(0,99,340,258);body.Controls.Add(box);
            var compare=Check("Ver original",266,true);
            box.Paint+=delegate(object sender,PaintEventArgs e){
                float k=Math.Min(322f/original.Width,240f/original.Height);
                var r=new RectangleF((340-k*original.Width)/2,(258-k*original.Height)/2,k*original.Width,k*original.Height);
                if(draft!=null && !compare.Checked)draft.Draw(e.Graphics,r);
                else e.Graphics.DrawImage(original,r);
            };
            compare.CheckedChanged+=delegate{box.Invalidate();};
            AddLabel(body,T("Umbral de tinta"),353,99,237,32,Theme.BodyBold,Theme.Text);
            var value=new NumericUpDown{Minimum=1,Maximum=255,Value=128,BackColor=Theme.Panel2,ForeColor=Theme.Text,AccessibleName=T("Umbral de tinta"),Font=Theme.Title};
            value.SetBounds(354,144,155,32);body.Controls.Add(value);
            var inverse=Check("Invertir tinta",201,true);
            var go=Btn(body,"Calcular eje",0,381,182,false,delegate{});
            var use=Btn(body,"Crear versión",391,381,212,true,delegate{
                if(draftFile==null)return;
                AxisFile=draftFile;Close();
            });
            use.Enabled=compare.Enabled=false;
            EventHandler reset=delegate{
                ClearAxis();use.Enabled=compare.Enabled=false;compare.Checked=false;
                feedback.Text=T("Ajusta el umbral y pulsa Calcular eje.");box.Invalidate();
            };
            value.ValueChanged+=reset;inverse.CheckedChanged+=reset;reset(null,null);
            go.Click+=async delegate{
                if(running)return;
                reset(null,null);running=true;stop=false;
                foreach(var t in tabs)t.Enabled=false;
                go.Enabled=value.Enabled=inverse.Enabled=false;
                feedback.Text=T("Procesando…");
                int limit=(int)value.Value;bool inv=inverse.Checked;
                try{
                    using(var snapshot=new Bitmap(original)){
                        draftFile=await Task.Run(()=>host.TraceAxis(snapshot,limit,inv));
                    }
                    if(stop){ClearAxis();return;}
                    draft=SvgPreview.Read(draftFile,()=>false);
                    feedback.Text=T("Línea central")+" · "+draft.Count+" "+T("contornos")+" · "+original.Width+" × "+original.Height+" px";
                    use.Enabled=compare.Enabled=true;box.Invalidate();
                }catch(Exception ex){ClearAxis();feedback.Text=ex.Message;}
                finally{
                    running=false;foreach(var t in tabs)t.Enabled=true;
                    go.Enabled=value.Enabled=inverse.Enabled=true;
                    if(stop)Close();
                }
            };
        }
    }
}
