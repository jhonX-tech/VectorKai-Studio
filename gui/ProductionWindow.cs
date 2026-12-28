using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VectorKai.Ui {
    internal sealed partial class ProductionWindow : Form {
        readonly VectorKaiController host;
        readonly Panel body=new Panel();
        readonly FlatButton[] tabs=new FlatButton[5];
        readonly Label feedback=new Label();
        readonly List<string> inputs=new List<string>();
        readonly Dictionary<string,string> states=new Dictionary<string,string>();
        readonly Timer perf=new Timer{Interval=2000};
        Label memory;
        ListView queue;
        bool running,stop;
        string destination;
        internal string RestorePath;
        internal bool RequestOptimize;
        static string T(string s){return Idioma.T(s);}
        internal ProductionWindow(VectorKaiController h){
            host=h;Text="VectorKai   /   "+T("Producción");Font=Theme.Body;BackColor=Theme.Bg;ForeColor=Theme.Text;
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
            MinimizeBox=MaximizeBox=false;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;
            ClientSize=new Size(856,532);KeyPreview=true;
            var rail=new Panel{BackColor=Theme.Panel};rail.SetBounds(0,0,202,532);Controls.Add(rail);
            AddLabel(rail,"VectorKai",19,18,172,38,Theme.Hero,Theme.Text);
            AddLabel(rail,T("Producción"),21,56,170,26,Theme.BodyBold,Theme.AccentHover);
            string[] names={"Lotes SVG","Corte DXF","Color PNG","Línea central","Mi espacio"};
            for(int i=0;i<tabs.Length;i++){
                int page=i;
                tabs[i]=Btn(rail,names[i],14,112+54*i,174,false,delegate{Page(page);});
            }
            memory=AddLabel(rail,"",18,412,176,32,Theme.Small,Theme.Muted);
            perf.Tick+=delegate{Memory();};Memory();perf.Start();
            Btn(rail,"Cerrar",14,462,174,false,Close);
            body.SetBounds(225,18,608,432);Controls.Add(body);
            feedback.SetBounds(227,455,600,66);feedback.ForeColor=Theme.AccentHover;feedback.Font=Theme.Body;
            feedback.AutoEllipsis=true;Controls.Add(feedback);
            FormClosing+=delegate(object s,FormClosingEventArgs e){if(running && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Stop();}};
            FormClosed+=delegate{ClearAxis();perf.Dispose();};
            KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.Handled=true;Close();}};
            Page(host.ActiveArtwork!=null?1:0);
        }
        void Memory(){using(var p=Process.GetCurrentProcess())memory.Text="RAM  ·  "+(p.WorkingSet64/1048576)+" MB";}
        static Label AddLabel(Control c,string text,int x,int y,int w,int h,Font f,Color col){
            var l=new Label{Text=text,ForeColor=col,Font=f,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
            l.SetBounds(x,y,w,h);c.Controls.Add(l);return l;
        }
        FlatButton Btn(Control c,string label,int x,int y,int w,bool primary,Action act){
            var b=new FlatButton(T(label),primary){AccessibleName=T(label)};
            b.SetBounds(x,y,w,43);b.Click+=delegate{Guard(act);};c.Controls.Add(b);return b;
        }
        void Guard(Action action){try{action();}catch(Exception e){feedback.Text=e.Message;}}
        void Header(string title,string hint){
            AddLabel(body,T(title),0,0,606,43,Theme.Hero,Theme.Text);
            AddLabel(body,T(hint),0,45,605,46,Theme.Body,Theme.Muted);
        }
        internal void Page(int page){
            if(running)return;
            feedback.Text="";
            ClearAxis();while(body.Controls.Count>0)body.Controls[0].Dispose();
            for(int i=0;i<tabs.Length;i++){tabs[i].Primary=i==page;tabs[i].Invalidate();}
            Guard(delegate{if(page==0)Batch();else if(page==1)Cut();else if(page==2)Colors();else if(page==3)Axis();else Personal();});
        }
        void Stop(){stop=true;feedback.Text=T("Se detendrá al terminar el archivo actual.");}
        void Batch(){
            Header("Vectorizar por lotes","Usa los ajustes actuales del editor. Los archivos existentes se conservan.");
            queue=new ListView{View=View.Details,FullRowSelect=true,HideSelection=false,BackColor=Theme.Panel,
                ForeColor=Theme.Text,Font=Theme.Body,BorderStyle=BorderStyle.None,ShowItemToolTips=true,AccessibleName=T("Lotes SVG")};
            queue.HeaderStyle=ColumnHeaderStyle.None;
            AddLabel(body,T("Imagen"),4,146,306,26,Theme.Caption,Theme.Muted);
            AddLabel(body,T("Estado"),336,146,236,26,Theme.Caption,Theme.Muted);
            queue.SetBounds(0,177,605,185);queue.Columns.Add(T("Imagen"),333);queue.Columns.Add(T("Estado"),244);
            body.Controls.Add(queue);
            foreach(var input in inputs)Row(input);
            Action AddFiles=delegate{
                using(var d=new OpenFileDialog{Multiselect=true,Filter="PNG, JPG, WebP, BMP|*.png;*.jpg;*.jpeg;*.webp;*.bmp"}){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    foreach(string p in d.FileNames)if(!inputs.Contains(p)){inputs.Add(p);Row(p);}
                }
            };
            var add=Btn(body,"Añadir imágenes",0,96,189,false,AddFiles);
            var folder=Btn(body,"Carpeta de salida",198,96,203,false,delegate{
                using(var d=new FolderBrowserDialog{Description=T("Carpeta de salida")}){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    destination=d.SelectedPath;feedback.Text=destination;states.Clear();queue.Items.Clear();foreach(var p in inputs)Row(p);
                }
            });
            var clear=Btn(body,"Vaciar lista",410,96,195,false,delegate{inputs.Clear();states.Clear();queue.Items.Clear();});
            var cancel=Btn(body,"Detener",0,379,159,false,Stop);cancel.Enabled=false;
            var go=Btn(body,"Convertir a SVG",390,379,215,true,delegate{});
            var empty=AddLabel(body,T("Arrastra imágenes aquí")+"  ·  PNG, JPG, WebP, BMP",0,226,604,64,Theme.Body,Theme.Muted);
            empty.BackColor=Theme.Panel;empty.TextAlign=ContentAlignment.MiddleCenter;empty.BringToFront();
            empty.Visible=inputs.Count==0;
            empty.Cursor=Cursors.Hand;
            empty.Click+=delegate{if(add.Enabled)Guard(delegate{AddFiles();empty.Visible=inputs.Count==0;});};
            foreach(Control target in new Control[]{empty,queue}){
                target.AllowDrop=true;
                target.DragEnter+=delegate(object sender,DragEventArgs e){
                    e.Effect=!running && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
                };
                target.DragDrop+=delegate(object sender,DragEventArgs e){
                    if(running || !e.Data.GetDataPresent(DataFormats.FileDrop))return;
                    Guard(delegate{
                        foreach(string p in (string[])e.Data.GetData(DataFormats.FileDrop)){
                            if(!File.Exists(p) || inputs.Contains(p))continue;
                            switch(Path.GetExtension(p).ToLowerInvariant()){
                                case ".png":case ".jpeg":case ".jpg":case ".webp":case ".bmp":inputs.Add(p);Row(p);break;
                            }
                        }
                        empty.Visible=inputs.Count==0;
                    });
                };
            }
            add.Click+=delegate{empty.Visible=inputs.Count==0;};
            clear.Click+=delegate{empty.Visible=true;};
            feedback.Text=destination??T("Selecciona una carpeta de salida.");
            go.Click+=async delegate{
                if(inputs.Count==0){feedback.Text=T("Añadir imágenes");return;}
                if(!Directory.Exists(destination)){feedback.Text=T("Selecciona una carpeta de salida.");return;}
                stop=false;running=true;cancel.Enabled=true;add.Enabled=folder.Enabled=clear.Enabled=go.Enabled=false;
                foreach(var tab in tabs)tab.Enabled=false;
                int ok=0,bad=0,skip=0;
                try{
                    var profile=new RoundState(host.Shell);
                    for(int i=0;i<inputs.Count && !stop;i++){
                        string input=inputs[i];var row=queue.Items[i];row.EnsureVisible();
                        feedback.Text=(i+1)+" / "+inputs.Count+"   ·   "+Path.GetFileName(input);
                        row.SubItems[1].Text=T("Procesando…");row.ForeColor=Theme.AccentHover;
                        if(File.Exists(Path.Combine(destination,Path.GetFileNameWithoutExtension(input)+".svg"))){
                            states[input]=T("Ya existe el SVG");skip++;row.ForeColor=Theme.Muted;
                        }else try{
                            await Task.Run(()=>host.BatchOne(input,destination,profile));
                            states[input]=T("Listo");ok++;row.ForeColor=Color.LightGreen;
                        }catch(Exception ex){states[input]=ex.Message;row.ForeColor=Color.LightSalmon;bad++;}
                        row.SubItems[1].Text=states[input];row.ToolTipText=input+Environment.NewLine+states[input];
                    }
                    feedback.Text=T("Listo")+"  "+ok+"     /     "+T("Omitidos")+"  "+skip+"     /     "+T("Errores")+"  "+bad+"     /     "+T("Pendientes")+"  "+(inputs.Count-ok-bad-skip);
                }catch(Exception e){feedback.Text=e.Message;}
                finally{running=false;cancel.Enabled=false;add.Enabled=folder.Enabled=clear.Enabled=go.Enabled=true;foreach(var t in tabs)t.Enabled=true;}
            };
        }
        void Row(string p){var row=queue.Items.Add(Path.GetFileName(p));row.SubItems.Add(states.ContainsKey(p)?states[p]:"—");row.ToolTipText=p;}
        void Cut(){
            Header("Preparar para corte","Vista de contornos visibles. Las curvas se convierten en segmentos. El DXF no incluye rellenos ni grosor.");
            var art=host.ActiveArtwork;
            if(art==null){feedback.Text=T("Primero abre una imagen o un proyecto.");return;}
            CutPlan plan=art.Plan(.15f);
            if(plan.Lines.Count==0){feedback.Text=T("Sin contornos visibles");return;}
            var preview=new Panel{BackColor=Theme.Ink,AccessibleName=T("Corte DXF")};preview.SetBounds(0,97,328,229);body.Controls.Add(preview);
            var unique=Check("Omitir duplicados",245,plan.Duplicates>0);
            var gaps=Check("Cerrar huecos ≤ 0,2 mm",280,plan.Open>0);
            double canvasMM=200;
            preview.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                float k=Math.Min(298/plan.Width,199/plan.Height);
                g.TranslateTransform((328-k*plan.Width)/2,(229-k*plan.Height)/2);g.ScaleTransform(k,k);
                using(var normal=new Pen(Color.FromArgb(202,214,236),1.25f/k))
                using(var open=new Pen(Theme.AccentHover,2/k))
                using(var repeat=new Pen(Color.FromArgb(130,175,255),2/k))
                foreach(var line in plan.Lines){
                    if(line.Repeat && unique.Checked)continue;
                    bool closed=line.Closed || (gaps.Checked && plan.CanJoin(line,canvasMM,.2));
                    Pen pen=line.Repeat?repeat:closed?normal:open;
                    if(closed)g.DrawPolygon(pen,line.Points);else g.DrawLines(pen,line.Points);
                }
            };
            AddLabel(body,plan.Lines.Count+" "+T("contornos")+"   ·   "+plan.Points+" "+T("vértices"),0,331,336,31,Theme.Small,Theme.Text);
            var openLabel=AddLabel(body,T("Abiertos")+"  "+plan.Open,345,95,252,29,Theme.BodyBold,Theme.AccentHover);
            AddLabel(body,T("Duplicados")+"  "+plan.Duplicates,345,126,252,29,Theme.BodyBold,Color.LightSteelBlue);
            AddLabel(body,T("Ancho del lienzo (mm)"),345,166,261,27,Theme.Body,Theme.Text);
            var width=new NumericUpDown{Minimum=1,Maximum=10000,DecimalPlaces=2,Value=200,Font=Theme.Title,
                BackColor=Theme.Panel2,ForeColor=Theme.Text,AccessibleName=T("Ancho del lienzo (mm)")};
            width.SetBounds(345,198,146,35);body.Controls.Add(width);
            EventHandler info=delegate{
                canvasMM=(double)width.Value;
                int left=0;
                foreach(var l in plan.Lines)if(!l.Closed && !(unique.Checked && l.Repeat) && !(gaps.Checked && plan.CanJoin(l,canvasMM,.2)))left++;
                openLabel.Text=T("Abiertos")+"  "+left;
                preview.Invalidate();
                feedback.Text=width.Value+" × "+((double)width.Value*plan.Height/plan.Width).ToString("0.##")+" mm   ·   "+T("Omitidos")+" "+plan.Skipped+"   ·   "+T("Comprueba la escala antes de cortar.");};
            width.ValueChanged+=info;unique.CheckedChanged+=info;gaps.CheckedChanged+=info;info(null,null);
            Btn(body,"Optimizar nodos…",0,377,206,false,delegate{RequestOptimize=true;Close();});
            Btn(body,"Exportar DXF",390,377,215,true,delegate{
                using(var dlg=new SaveFileDialog{FileName="VectorKai.dxf",DefaultExt="dxf",Filter="DXF (*.dxf)|*.dxf",OverwritePrompt=true}){
                    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                    VectorKaiController.PublishExport(dlg.FileName,".dxf",p=>plan.Write(p,(double)width.Value,unique.Checked,gaps.Checked,.2));
                    feedback.Text=T("Listo")+" · "+dlg.FileName;
                }
            });
        }
        CheckBox Check(string text,int top,bool enabled){
            var c=new CheckBox{Text=T(text),Enabled=enabled,ForeColor=Theme.Text,Font=Theme.Body};
            c.SetBounds(345,top,261,34);body.Controls.Add(c);
            if(!enabled){c.Visible=false;AddLabel(body,"—  "+T(text),345,top,261,34,Theme.Body,Theme.Muted);}
            return c;
        }
        void Colors(){
            Header("Separar por color","Crea un ZIP de PNG transparentes al tamaño original, uno por color RGB visible.");
            var art=host.ActiveArtwork;
            if(art==null){feedback.Text=T("Primero abre una imagen o un proyecto.");return;}
            var palette=art.Inks();
            int idx=0;
            foreach(string key in palette){
                if(idx>=32)break;
                var swatch=new Panel{BackColor=key=="Gradients"?Theme.Selected:ColorTranslator.FromHtml("#"+key.Substring(4)),AccessibleName=key};
                swatch.SetBounds((idx%8)*75,100+(idx/8)*54,67,29);
                if(key=="Gradients")swatch.Paint+=delegate(object sender,PaintEventArgs args){
                    using(var brush=new LinearGradientBrush(swatch.ClientRectangle,Theme.Accent,Theme.Panel,0f))
                        args.Graphics.FillRectangle(brush,swatch.ClientRectangle);
                };
                AddLabel(body,key=="Gradients"?"GRAD.":"#"+key.Substring(4),(idx%8)*75,129+(idx/8)*54,75,21,Theme.Small,Theme.Text);
                swatch.Cursor=Cursors.Hand;
                string ink=key;
                swatch.MouseEnter+=delegate{feedback.Text=ink;};
                swatch.Click+=delegate{feedback.Text=ink;};
                body.Controls.Add(swatch);idx++;
            }
            AddLabel(body,T("Se conservan los solapamientos. Los degradados se agrupan en un PNG aparte."),0,316,603,53,Theme.Body,Theme.Muted);
            var export=Btn(body,"Exportar ZIP",387,379,218,true,delegate{
                using(var d=new SaveFileDialog{DefaultExt="zip",FileName="VectorKai-colores.zip",Filter="ZIP|*.zip"}){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    UseWaitCursor=true;
                    try{VectorKaiController.PublishExport(d.FileName,".zip",p=>art.InkExport(p));feedback.Text=T("Listo")+" · "+d.FileName;}
                    finally{UseWaitCursor=false;}
                }
            });
            export.Enabled=palette.Count>0 && palette.Count<=32;
            feedback.Text=export.Enabled?palette.Count+" PNG   /   "+art.Width+" × "+art.Height+" px":T("Usa entre 1 y 32 grupos de color visibles.");
        }
        void Personal(){
            Header("Mi espacio","Recupera el último estado de cada sesión y lleva tus ajustes de vectorización a otros proyectos.");
            var auto=new CheckBox{Text=T("Crear copia local cada minuto si hay cambios"),Checked=host.AutoEnabled};
            auto.SetBounds(0,95,600,36);body.Controls.Add(auto);
            auto.Click+=delegate{Guard(delegate{host.AutoEnabled=auto.Checked;});auto.Checked=host.AutoEnabled;};
            Btn(body,"Copia local",0,145,190,false,delegate{feedback.Text=host.Backup(true)??T("Primero abre una imagen o un proyecto.");});
            Btn(body,"Recuperar VKP",204,145,198,false,delegate{
                Directory.CreateDirectory(host.RecoveryFolder);
                using(var d=new OpenFileDialog{InitialDirectory=host.RecoveryFolder,Filter="VectorKai|*.vkp",RestoreDirectory=true}){
                    if(d.ShowDialog(this)==DialogResult.OK){RestorePath=d.FileName;Close();}
                }
            });
            AddLabel(body,T("Perfiles"),0,209,500,31,Theme.Title,Theme.Text);
            Btn(body,"Guardar perfil",0,250,190,false,delegate{
                using(var d=new SaveFileDialog{Filter="VectorKai|*.xml",DefaultExt="xml",FileName="VectorKai.xml"}){
                    if(d.ShowDialog(this)==DialogResult.OK){host.SaveProfile(d.FileName);feedback.Text=T("Listo")+" · "+d.FileName;}
                }
            });
            Btn(body,"Aplicar perfil",204,250,198,false,delegate{
                using(var d=new OpenFileDialog{Filter="VectorKai|*.xml"}){
                    if(d.ShowDialog(this)==DialogResult.OK){host.ApplyProfile(d.FileName);Close();}
                }
            });
            AddLabel(body,T("Atajo de producción"),0,316,400,32,Theme.Title,Theme.Text);
            var keys=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=T("Atajo de producción")};
            keys.Items.AddRange(new[]{"Ctrl + Shift + B","Ctrl + Shift + D","Ctrl + Shift + K"});
            Keys key=host.Shell.StudioTools.ShortcutKeys&Keys.KeyCode;
            keys.SelectedIndex=key==Keys.D?1:key==Keys.K?2:0;
            keys.SetBounds(0,361,204,35);body.Controls.Add(keys);
            keys.SelectedIndexChanged+=delegate{Guard(delegate{host.SetToolKey(keys.SelectedIndex,true);});};
            feedback.Text=host.RecoveryFolder;
        }
    }
}
