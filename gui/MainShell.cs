// Ventana de trabajo de VectorKai.
// Compatible con C# 5. Expone controles y eventos; la lógica (CLI, ComfyUI, render SVG) se conecta desde fuera.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    public partial class MainShell : Form
    {
        internal Func<Keys,bool> EditKey;
        protected override bool ProcessCmdKey(ref Message msg, Keys key){
            if(!Home && EditKey!=null){
                Control focus=ActiveControl;
                if(!(focus is TextBoxBase) && EditKey(key))return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        // Eventos hacia el controlador.
        public event EventHandler OpenImageRequested, SaveSvgRequested, ParamsChanged, ResetRequested, CheckServerRequested;
        public event Action<string> ImageDropped;      // ruta de la imagen soltada en el lienzo
        public event Action<string> SketchDropped;     // ruta del boceto de ComfyUI
        public event Action<string> ExportRequested;   // copy, png, ai, ai7, ai-settings
        public event Action<string> RunRequested;      // "vector" | "genai"

        // ---- Pestaña Vector ----
        public DarkSelect PresetSel;
        public SegmentedControl ModeSeg, OutputSeg;
        private Label _groupLabel;
        internal ToolStripMenuItem LearningItem, ClearLearningItem;
        internal FlatButton LearnButton;
        internal Label MemoryLabel;
        public bool Automatic { get { return ModeSeg.SelectedIndex == 0; } }
        private SectionStack _vectorSettings;
        private CollapsibleSection _modeSection, _advanced;
        private Panel _automaticReport;
        private string _autoStatus = "Abre una imagen para elegir el perfil.";
        private Control _fitLabel;
        private Label _summary;
        private FlatButton _edit;
        public SegmentedControl LayoutSeg, FitSeg, SchemeSeg, PaletteSeg, BackgroundSeg;
        public SliderRow BinaryRow, LevelsRow;
        private CollapsibleSection _colorSection, _pathSection;
        private FlatButton _save, _history;
        private ToolStripItem _saveItem, _copyItem, _aiItem, _classicItem;
        private readonly ContextMenuStrip _rounds = Theme.NewMenu();
        private bool _loaded, _busy, _recorded;
        private Panel _footer;
        public bool AutoPalette { get { return PaletteSeg.SelectedIndex == 0; } }
        public SliderRow ColorsRow, ThresholdRow, SpeckleRow, EpsilonRow, SmoothRow, PrecisionRow;

        // ComfyUI opcional.
        public DarkSelect WorkflowSel, StyleSel;
        public SegmentedControl PromptModeSeg;
        public DarkInput SubjectIn, DetailsIn, DescIn, RawIn;

        private static readonly string[] StyleHints =
        {
            "",
            "flat vector illustration",
            "pixel art, crisp square pixels, limited palette",
            "clean line art, bold black outlines"
        };

        public const string NegativePrompt = "blurry, gradient, photo, noise, jpeg artifacts, text, watermark";

        private SegmentedControl _tabs;
        private readonly Control[] _pages = new Control[3];
        internal readonly WelcomePage Welcome=new WelcomePage {Dock=DockStyle.Fill};
        internal readonly LayerPane Layers=new LayerPane();
        internal readonly SwatchBar Swatches=new SwatchBar();
        internal readonly Label Status=new LocalLabel {Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft,
            ForeColor=Theme.Muted, Font=Theme.Small, AutoEllipsis=true, UseMnemonic=false};
        internal SegmentedControl Views;
        private Panel _right, _statusHost;
        private FlatButton _back, _open;
        internal FlatButton AiButton;
        private BrandButton _signature;
        private Control _workspace;
        private bool _home=true, _comfy;
        private CollapsibleSection _comfyLink;
        public bool Home {get{return _home;}}
        public const string Release="Studio Beta 0.5.2";
        private FlatButton _run;
        private Panel _canvasHost;
        private Label _serverStatus, _detailsLabel, _workflowHelp;
        private SectionStack _comfySettings;
        private CollapsibleSection _promptSection;
        private bool _online;
        public void DescribeWorkflow(string help,bool acceptsPrompt)
        {
            _workflowHelp.Text=help;
            _comfySettings.SetSectionVisible(_promptSection,acceptsPrompt);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public MainShell()
        {
            Text = "VectorKai";
            ClientSize = new Size(Math.Min(Screen.PrimaryScreen.WorkingArea.Width - 40,1504), Math.Min(Screen.PrimaryScreen.WorkingArea.Height - 70,946));
            MinimumSize = new Size(940, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ToolStripManager.Renderer = new DarkRenderer();

            // Orden de adición: Fill primero, bordes después (el último añadido se acopla primero).
            Controls.Add(BuildCenter());
            _right=BuildRight();
            Controls.Add(_right);
            Controls.Add(BuildTopBar());
            Controls.Add(BuildStatus());
            _save.Enabled=false;
            UpdateLanguage();
            ShowTab(0);
            ShowHome(true);
            Resize+=delegate { ArrangeSide(); };
            AllowDrop=true;
            DragEnter+=delegate(object sender,DragEventArgs args) {
                if(args.Data.GetDataPresent(DataFormats.FileDrop))args.Effect=DragDropEffects.Copy;
            };
            DragDrop+=delegate(object sender,DragEventArgs args) {
                var files=args.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null && files.Length>0 && ImageDropped!=null)ImageDropped(files[0]);
            };
        }

        private Panel BuildStatus()
        {
            var strip=new Panel{Dock=DockStyle.Bottom,Height=36,Padding=new Padding(143,1,148,0),BackColor=Color.FromArgb(22,23,25)};
            _statusHost=strip;
            strip.Resize+=delegate{strip.Invalidate();};
            strip.Controls.Add(Status);
            strip.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var line=new Pen(Theme.Border)) {
                    g.DrawLine(line,0,0,strip.Width,0);
                    if(!_home)g.DrawLine(line,128,10,128,26);
                }
                using(var dot=new SolidBrush(Theme.Accent))g.FillEllipse(dot,22,15,7,7);
                Gfx.Text(g,"Motor local",Theme.Caption,new Rectangle(38,0,93,36),Theme.Text,0);
                Gfx.Text(g,Release,Theme.Small,new Rectangle(strip.Width-146,0,124,36),Theme.Muted,TextFormatFlags.Right);
            };
            return strip;
        }

        internal void ShowHome(bool home)
        {
            _home=home || _workspace==null;
            SuspendLayout();
            _right.Visible=!_home;
            _aiItem.Enabled=_classicItem.Enabled=_copyItem.Enabled=_saveItem.Enabled=!_home && _save.Enabled;
            _save.Visible=!_home;
            _language.Visible=_home;
            _language.Left=_language.Parent.Width-(_workspace==null?160:322);
            PlaceProduction();
            _closeImage.Enabled=_workspace!=null;
            _history.Visible=!_home;
            _open.Visible=!_home || _workspace!=null;
            _open.Text=_home?"Volver al editor":"Abrir imagen";
            _open.IconName=_home?"back":"folder";
            _open.Left=_home ? _open.Parent.Width-182 : _history.Left-164;
            SetProjectState(_loaded,_busy);
            Status.Visible=!_home;
            _statusHost.Invalidate();
            if(_workspace!=null)_workspace.Visible=!_home;
            Welcome.Visible=_home;
            if(_home)Welcome.BringToFront();
            ResumeLayout(true);
            ArrangeSide();
        }

        // ---- API pública ----

        public Control CanvasHost { get { return _canvasHost; } }

        public void ShowCanvas(Control c)
        {
            if(_workspace==null){
                _workspace=c;
                c.Dock=DockStyle.Fill;
                _canvasHost.Controls.Add(c);
            }
            ShowHome(false);
            ShowTab(0);
        }

        public event Action<object> RoundSelected;
        public void AddRound(string title, string subtitle, object payload)
        {
            var item = new ToolStripMenuItem(Idioma.Display(title)+"    "+Idioma.Display(subtitle)) { Name=title+"\n"+subtitle,Tag = payload, Padding = new Padding(8) };
            item.Click += delegate { if (RoundSelected != null) RoundSelected(item.Tag); };
            _rounds.Items.Insert(0, item);
            if (_rounds.Items.Count > 12) _rounds.Items[12].Dispose();
            _history.Text = "Versiones  " + _rounds.Items.Count;
            _history.Enabled = true;
        }
        public void ClearRounds()
        {
            while (_rounds.Items.Count > 0) _rounds.Items[0].Dispose();
            _history.Text = "Versiones";
            _history.Enabled = false;
        }
        public void SetState(bool loaded, bool busy, bool canSave, bool recorded=false)
        {
            _recorded=recorded;
            if(!canSave) LearnButton.Enabled=false;
            _busy=busy; _loaded=loaded;
            _save.Enabled=canSave;
            SetProjectState(loaded,busy);
            _aiItem.Enabled=_classicItem.Enabled=_copyItem.Enabled=_saveItem.Enabled=canSave && !_home;
            Layers.Enabled=!busy && loaded;
            _run.Enabled=!busy && (_comfy ? _online : !recorded);
            _run.Text=busy ? "Procesando…" : _comfy ? (_online ? "Procesar con ComfyUI" : "ComfyUI sin conexión") :
                !loaded ? "Abrir imagen" : canSave ? "Añadir versión" : "Vectorizar";
            ArrangeSide();
        }
        private void ArrangeSide()
        {
            if(_right==null)return;
            _vectorSettings.Compact(ClientSize.Height<790);
            _right.Width=ClientSize.Width<1140?300:ClientSize.Width<1320?322:346;
            bool showRun=_comfy || (_loaded && !_recorded);
            bool signature=!showRun && ClientSize.Height>=842;
            _footer.Visible=showRun || signature;
            _footer.Height=showRun?69:(_right.Height>=800?120:101);
            _run.Visible=showRun;
            _signature.Visible=signature;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) {_languageMenu.Dispose();_rounds.Dispose();}
            base.Dispose(disposing);
        }

        public void SetServerStatus(bool ok, string text)
        {
            _online = ok;
            if(_comfy) SetState(_loaded,_busy,_save.Enabled,_recorded);
            _serverStatus.Text = text;
            _serverStatus.ForeColor = ok ? Color.FromArgb(86, 211, 100) : Theme.Muted;
        }

        public string BuildPrompt()
        {
            if (PromptModeSeg.SelectedIndex == 1) return RawIn.Text.Trim();
            var parts = new List<string>();
            if (SubjectIn.Text.Trim().Length > 0) parts.Add(SubjectIn.Text.Trim());
            if (DetailsIn.Text.Trim().Length > 0) parts.Add(DetailsIn.Text.Trim());
            if (DescIn.Text.Trim().Length > 0) parts.Add(DescIn.Text.Trim());
            string hint = StyleHints[StyleSel.SelectedIndex];
            if (hint.Length > 0) parts.Add(hint);
            parts.Add("flat colors, clean outlines, solid plain background, no gradients, no text");
            return string.Join(", ", parts.ToArray());
        }

        // ---- Construcción ----

        private Panel BuildTopBar()
        {
            var bar=new Panel{Dock=DockStyle.Top,Height=72,BackColor=Theme.Header};
            bar.Paint+=delegate(object sender,PaintEventArgs e) {
                using(var p=new Pen(Theme.Border)){
                    e.Graphics.DrawLine(p,0,bar.Height-1,bar.Width,bar.Height-1);
                    e.Graphics.DrawLine(p,232,23,232,49);
                }
            };
            var logo=new BrandButton(false){Location=new Point(22,4),Size=new Size(207,63)};
            logo.Click+=delegate {ShowHome(!_home);};
            var menu=BuildMenu();
            MainMenuStrip=menu;
            menu.Dock=DockStyle.None;
            menu.AutoSize=false;
            menu.SetBounds(243,18,246,36);
            menu.Padding=new Padding(0);
            var open=_open=new FlatButton("Abrir imagen",false){IconName="folder",Size=new Size(154,42)};
            open.Click+=delegate { if(_home && _workspace!=null)ShowHome(false);else Raise(OpenImageRequested); };
            _history=new FlatButton("Versiones",false){IconName="history",Ghost=true,Size=new Size(139,42),Enabled=false};
            _history.Click+=delegate { _rounds.Show(_history,new Point(0,45)); };
            _save=new FlatButton("Guardar SVG",true){Size=new Size(191,42),IconName="save",Menu=Theme.NewMenu()};
            _save.Menu.Items.Add("Guardar proyecto…",null,delegate{RequestProjectSave();});
            _save.Menu.Items.Add("Guardar SVG…", null, (s, e) => Raise(SaveSvgRequested));
            _save.Menu.Items.Add("Exportar a Illustrator (.ai)…",null,delegate{Export("ai");});
            _save.Menu.Items.Add("Exportar AI 7 clásico…",null,delegate{Export("ai7");});
            _save.Menu.Items.Add("Producción",null,delegate{OpenProduction();});
            _save.Menu.Items.Add("Copiar SVG", null, (s, e) => Export("copy"));
            _save.Menu.Items.Add("Exportar vista en PNG…", null, (s, e) => Export("png"));
            _save.Menu.Items.Add("Exportar PNG a 2×…",null,delegate{Export("png2");});
            _save.Click += (s, e) => Raise(SaveSvgRequested);
            _language=new FlatButton("Español",false){Size=new Size(137,41),IconName="globe",Top=15};
            _language.Click+=delegate{LanguagePopup();};
            _projectButton=new FlatButton("Guardar VKP",false){IconName="project",Size=new Size(149,42),Top=15,AccessibleName="Guardar proyecto…"};
            _projectButton.Click+=delegate{RequestProjectSave();};
            AiButton=new FlatButton("Exportar AI",false){IconName="nib",Size=new Size(134,42),Top=15,AccessibleName="Exportar a Illustrator (.ai)…"};
            AiButton.Click+=delegate{Export("ai");};
            _production=new FlatButton("Producción",false){Size=new Size(158,42),Top=15,IconName="duplicate"};
            _production.Click+=delegate{OpenProduction();};
            bar.Controls.AddRange(new Control[]{_production,logo,menu,open,_history,_save,_language,_projectButton,AiButton});
            bar.Resize+=delegate {
                _language.Left=bar.Width-(_workspace==null?160:322);
                PlaceProduction();
                int pad=bar.Width<1100?12:24;
                _save.Location=new Point(bar.Width-pad-_save.Width,15);
                _history.Width=bar.Width<1000?113:139;
                AiButton.Left=_save.Left-10-AiButton.Width;
                _history.Location=new Point((bar.Width>=1340?AiButton.Left:_save.Left)-10-_history.Width,15);
                open.Location=new Point(_home?bar.Width-182:_history.Left-164,15);
                PlaceProjectButton();
                menu.Width=Math.Min(255,Math.Max(50,_history.Left-164-menu.Left-6));
                menu.Font=bar.Width<1020 ? Theme.Small : Theme.Body;
            };
            return bar;
        }

        internal readonly ToolStripMenuItem RecognizeItem=new ToolStripMenuItem("Reconocer objetos y texto al vectorizar"){CheckOnClick=true,Checked=true};
        private MenuStrip BuildMenu()
        {
            var ms = new MenuStrip {BackColor=Theme.Header,ForeColor=Theme.Text,Font=Theme.Body,GripStyle=ToolStripGripStyle.Hidden};
            var file = new ToolStripMenuItem("Archivo");
            var open = new ToolStripMenuItem("Abrir imagen…", null, (s,e)=>Raise(OpenImageRequested), Keys.Control | Keys.O);
            _saveItem = new ToolStripMenuItem("Guardar SVG…", null, (s,e)=>Raise(SaveSvgRequested), Keys.Control | Keys.S);
            _copyItem = new ToolStripMenuItem("Copiar SVG", null, (s,e)=>Export("copy"), Keys.Control | Keys.Shift | Keys.C);
            _aiItem=new ToolStripMenuItem("Exportar a Illustrator (.ai)…",null,delegate{Export("ai");},Keys.Control|Keys.Shift|Keys.A);
            _classicItem=new ToolStripMenuItem("Exportar AI 7 clásico…",null,delegate{Export("ai7");});
            file.DropDownItems.Add("Inicio",null,delegate{ShowHome(true);});
            _closeImage=new ToolStripMenuItem("Quitar imagen",null,delegate{AskClose();},Keys.Control|Keys.W);
            file.DropDownItems.AddRange(new ToolStripItem[]{open,_closeImage,_saveItem,_aiItem,_classicItem,_copyItem,new ToolStripSeparator()});
            
            ProjectMenu(file);
            var settings = new ToolStripMenuItem("Ajustes");
            LanguageOptions(settings);
            settings.DropDownItems.Add(RecognizeItem);
            settings.DropDownItems.Add("Elegir conversor AI…",null,delegate{Export("ai-settings");});
            LearningItem=new ToolStripMenuItem("Aprendizaje local activo");
            ClearLearningItem=new ToolStripMenuItem("Borrar aprendizaje…");
            settings.DropDownItems.AddRange(new ToolStripItem[]{LearningItem,ClearLearningItem,new ToolStripSeparator()});
            settings.DropDownItems.Add("Restablecer perfil",null,(s,e)=>Raise(ResetRequested));
            settings.DropDownItems.Add("Vectorizar",null,delegate {ShowHome(false); ShowTab(0);});
            settings.DropDownItems.Add("ComfyUI local",null,delegate {if(_workspace==null)Raise(OpenImageRequested);if(_workspace!=null){ShowHome(false);ShowTab(2);}});
            var help = new ToolStripMenuItem("Ayuda");
            help.DropDownItems.Add("Cómo usar VectorKai", null, (s,e)=> MessageBox.Show(this,
                Idioma.T(Idioma.Guide)+"\n\nVectorKai "+Release+"   ·   "+Idioma.T("Creado por")+" jhonX-tech","VectorKai"));
            help.DropDownItems.Add("Motor gráfico",null,delegate{
                MessageBox.Show(this,KaiEngire_for_vector.EngineInfo.Name+"   ·   "+KaiEngire_for_vector.EngineInfo.Version+"   ·   CLI 0.14.0"+
                    "\n\n"+Idioma.T("Dibujo local de curvas, degradados y capas. Selección espacial y exportación PNG.")+
                    "\n\nVectorKai "+Release+"   ·   jhonX-tech",Idioma.T("Motor gráfico"));
            });
            help.DropDownItems.Add("Licencias",null,delegate{
                using(var dialog=new LicenseDialog())dialog.ShowDialog(this);
            });
            ms.Items.AddRange(new ToolStripItem[]{file,settings,help});
            return ms;
        }

        private Panel BuildCenter()
        {
            _canvasHost=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Bg};
            Welcome.Open+=delegate(string path) {
                if(path==null)Raise(OpenImageRequested);
                else if(ImageDropped!=null)ImageDropped(path);
            };
            _canvasHost.Controls.Add(Welcome);
            return _canvasHost;
        }

        private Panel BuildRight()
        {
            var right=new Panel{Dock=DockStyle.Right,Width=346,BackColor=Theme.Panel,Padding=new Padding(1,0,0,0)};
            right.Paint+=(s,e)=>{using(var pen=new Pen(Theme.Border))e.Graphics.DrawLine(pen,0,0,0,right.Height);};
            var host=new Panel{Dock=DockStyle.Fill};
            _pages[0]=BuildVectorPage(); _pages[1]=Layers; _pages[2]=BuildGenPage();
            foreach(var page in _pages){page.Dock=DockStyle.Fill;host.Controls.Add(page);}
            var top=new Panel{Dock=DockStyle.Top,Height=63};
            _tabs=new SegmentedControl("Vectorizar","Capas"){Dock=DockStyle.Fill,Tabs=true,Font=Theme.Section,Icons=new[]{"sliders","stack"}};
            _tabs.SelectedIndexChanged+=delegate {ShowTab(_tabs.SelectedIndex);};
            _back=new FlatButton("Volver a Vectorizar",false){Ghost=true,IconName="back",Dock=DockStyle.Fill};
            _back.Click+=delegate {ShowTab(0);};
            top.Controls.Add(_tabs);top.Controls.Add(_back);
            _footer=new Panel{Dock=DockStyle.Bottom,Height=70,Padding=new Padding(22,13,22,15)};
            _signature=new BrandButton(true){Dock=DockStyle.Fill};
            _signature.Click+=delegate {ShowHome(true);};
            _run=new FlatButton("Abrir imagen",false){Dock=DockStyle.Fill};
            _run.Click+=delegate {
                if(!_loaded){Raise(OpenImageRequested);return;}
                if(RunRequested!=null)RunRequested(_comfy?"genai":"vector");
            };
            _footer.Controls.Add(_run);_footer.Controls.Add(_signature);
            right.Controls.Add(host);right.Controls.Add(_footer);right.Controls.Add(top);
            return right;
        }

        private SectionStack BuildVectorPage()
        {
            var st = new SectionStack();
            PresetSel = new DarkSelect("Logotipo", "Póster", "Fotografía", "Píxel art", "Blanco y negro");
            _vectorSettings = st;
            ModeSeg = new SegmentedControl("Automático", "Manual"){Icons=new[]{"spark","adjust"}};
            _modeSection = new CollapsibleSection("Modo de trazado");
            _modeSection.AddRow(ModeSeg);
            OutputSeg=new SegmentedControl("SVG clásico","Illustrator") {SelectedIndex=1,Icons=new[]{"code","ai"}};
            var output=new CollapsibleSection("Formato de salida");
            output.AddRow(OutputSeg);
            _modeSection.AddRow(PresetSel);
            _automaticReport = new Panel { Height=54, BackColor=Theme.Panel };
            _automaticReport.Paint += DrawReport;
            _modeSection.AddRow(_automaticReport);
            MemoryLabel=FieldLabel("Aprende al guardar en Manual");
            MemoryLabel.Font=Theme.Small;
            MemoryLabel.ForeColor=Theme.AccentHover;
            MemoryLabel.TextAlign=ContentAlignment.MiddleLeft;
            MemoryLabel.AutoEllipsis=true;
            _modeSection.AddRow(MemoryLabel);
            LearnButton=new FlatButton("Aprender estos ajustes",false) { Enabled=false, Height=36 };
            _modeSection.AddRow(LearnButton);
            PaletteSeg = new SegmentedControl("Automática","Manual");
            BackgroundSeg = new SegmentedControl("Conservar","Quitar fondo"){Toggle=true,Height=31,AccessibleName="Quitar fondo"};
            ColorsRow = new SliderRow("Máximo de colores",0,64,16,0,"") { ZeroText="sin límite" };
            ThresholdRow = new SliderRow("Tolerancia de color",0.005,0.30,0.045,3,"");
            BinaryRow = new SliderRow("Umbral de luz",0,255,128,0,"");
            _colorSection = new CollapsibleSection("Color y fondo");
            _colorSection.AddRow(PaletteSeg);
            _colorSection.AddRow(ColorsRow);
            _colorSection.AddRow(ThresholdRow);
            _colorSection.AddRow(BinaryRow);
            _colorSection.AddRow(Swatches);
            _colorSection.AddRow(BackgroundSeg);
            LayoutSeg = new SegmentedControl("Mosaico","Apilado");
            LevelsRow = new SliderRow("Niveles",1,6,3,0,"");
            FitSeg = new SegmentedControl("Píxel","Polígono","Bézier"){ SelectedIndex=2 };
            SchemeSeg = new SegmentedControl("Color","Forma","Sin capas");
            _pathSection = new CollapsibleSection("Ajustes de trazado") {Expanded=false,IconName="curve"};
            _summary=FieldLabel("");
            _summary.Height=44;
            _summary.ForeColor=Theme.Muted;
            _summary.TextAlign=ContentAlignment.MiddleLeft;
            _pathSection.AddRow(_summary);
            _edit=new FlatButton("Ajustar en Manual",false){IconName="adjust",Height=36};
            _edit.Click+=delegate{ModeSeg.SelectedIndex=1;};
            _pathSection.AddRow(_edit);
            _pathSection.AddRow(LayoutSeg);
            _pathSection.AddRow(LevelsRow);
            _fitLabel = FieldLabel("Contornos");
            _pathSection.AddRow(_fitLabel,4); _pathSection.AddRow(FitSeg);
            _groupLabel=FieldLabel("Agrupar capas por");
            _pathSection.AddRow(_groupLabel,4); _pathSection.AddRow(SchemeSeg);
            SpeckleRow = new SliderRow("Filtrar motas",0,64,6,0," px");
            EpsilonRow = new SliderRow("Simplificar",0,5,1.05,2," px");
            SmoothRow = new SliderRow("Suavizar",0,4,1,0,"");
            PrecisionRow = new SliderRow("Decimales del SVG",0,6,2,0,"");
            var details = _advanced = new CollapsibleSection("Detalle avanzado") { Expanded=false };
            details.AddRow(SpeckleRow); details.AddRow(EpsilonRow); details.AddRow(SmoothRow); details.AddRow(PrecisionRow);
            var reset = new FlatButton("Restablecer perfil",false);
            reset.Click += (s,e)=>Raise(ResetRequested);
            details.AddRow(reset);
            _comfyLink=new CollapsibleSection("ComfyUI"){Expanded=false,IconName="nodes",Action=delegate{ShowTab(2);}};
            foreach(var section in new[]{_modeSection,output,_colorSection,_pathSection,details,_comfyLink}) st.AddSection(section);
            ModeSeg.SelectedIndexChanged += FireParams;
            OutputSeg.SelectedIndexChanged += FireParams;
            PresetSel.SelectedIndexChanged += FireParams;
            foreach(var seg in new[]{PaletteSeg,BackgroundSeg,LayoutSeg,FitSeg,SchemeSeg}) seg.SelectedIndexChanged += FireParams;
            foreach(var row in new[]{ColorsRow,ThresholdRow,BinaryRow,LevelsRow,SpeckleRow,EpsilonRow,SmoothRow,PrecisionRow}) row.ValueChanged += FireParams;
            UpdateFields();
            return st;
        }
        public void SetAutoStatus(string message)
        {
            _autoStatus=message;
            string colors=PresetSel.SelectedIndex==4?"Umbral "+BinaryRow.Value:
                AutoPalette?"Automática":ColorsRow.Value==0?"Sin límite":"Hasta "+ColorsRow.Value+" colores";
            _summary.Text=message ?? "Paleta    "+colors+"\nSimplificar    "+EpsilonRow.Value.ToString("0.00")+" px";
            _automaticReport.Height = message == null ? 66 : 54;
            _modeSection.Relayout();
            _automaticReport.Invalidate();
        }

        private void DrawReport(object sender, PaintEventArgs e)
        {
            int w = _automaticReport.Width;
            var g = e.Graphics;
            if (_autoStatus != null)
            {
                Gfx.Text(g,_autoStatus,Theme.Body,new Rectangle(0,0,w,26),Theme.Text,0);
                Gfx.Text(g,"El análisis se hace en este equipo.",Theme.Small,new Rectangle(0,26,w,24),Theme.Muted,0);
                return;
            }
            string fit=new[]{"Píxel","Polígono","Bézier"}[FitSeg.SelectedIndex];
            string[] names={"Perfil detectado","Contornos"};
            string[] values={PresetSel.SelectedText,fit};
            for(int i=0;i<2;i++) {
                Gfx.Text(g,names[i],Theme.Body,new Rectangle(0,i*33,119,33),Theme.Muted,0);
                Gfx.Text(g,values[i],Theme.BodyBold,new Rectangle(119,i*33,Math.Max(1,w-119),33),Theme.Text,TextFormatFlags.Right);
            }
        }

        internal void UpdateInspector(SvgPreview svg)
        {
            Layers.Set(svg);
            Swatches.Set(svg==null?null:svg.Palette);
            _tabs.Badge=svg==null?0:svg.Layers.Count;
            _tabs.Invalidate();
            int n=svg==null?0:svg.Palette.Count;
            _colorSection.Hint=n==0?"":n==1?"1 color":n+" colores";
            _colorSection.RefreshHeader();
            _colorSection.SetRowVisible(Swatches,n>0);
        }

        internal void MemoryInfo(bool show)
        {
            _modeSection.SetRowVisible(MemoryLabel,show || !Automatic);
        }
        private void UpdateFields()
        {
            bool manual = !Automatic;
            bool binary = PresetSel.SelectedIndex == 4;
            _modeSection.SetRowVisible(PresetSel,manual);
            _modeSection.SetRowVisible(LearnButton,manual);
            _modeSection.SetRowVisible(_automaticReport,!manual);
            _colorSection.SetRowVisible(PaletteSeg,manual && !binary);
            _colorSection.SetRowVisible(ColorsRow,manual && !binary && !AutoPalette);
            _colorSection.SetRowVisible(ThresholdRow,manual && !binary);
            _colorSection.SetRowVisible(BinaryRow,manual && binary);
            _pathSection.SetRowVisible(LayoutSeg,manual && !binary);
            _pathSection.SetRowVisible(LevelsRow,manual && !binary && LayoutSeg.SelectedIndex == 1);
            _pathSection.SetRowVisible(_fitLabel,manual);
            _pathSection.SetRowVisible(_summary,!manual);
            _pathSection.SetRowVisible(_edit,!manual);
            _pathSection.SetRowVisible(FitSeg,manual);
            _pathSection.SetRowVisible(_groupLabel,OutputSeg.SelectedIndex==0);
            _pathSection.SetRowVisible(SchemeSeg,OutputSeg.SelectedIndex==0);
            _vectorSettings.SetSectionVisible(_advanced,manual);
            SpeckleRow.Enabled = !binary;
            EpsilonRow.Enabled = FitSeg.SelectedIndex != 0;
            SmoothRow.Enabled = FitSeg.SelectedIndex == 2;
        }

        private SectionStack BuildGenPage()
        {
            var st = new SectionStack();

            _comfySettings=st;
            // Modelo / workflow
            WorkflowSel = new DarkSelect("Preproceso 2x (Lanczos)", "Modelo de escalado (UpscaleModel)");
            // Publica items dinámicamente cuando VectorKaiHost lee workflows/*.json
            var gear = new FlatButton("↻", false) { Font = Theme.Title };
            gear.Click += (s,e)=>Raise(CheckServerRequested);
            var row = new Panel { Height = 40, BackColor = Theme.Panel };
            row.Controls.Add(WorkflowSel);
            row.Controls.Add(gear);
            row.Resize += (s, e) =>
            {
                WorkflowSel.SetBounds(0, 0, Math.Max(10, row.Width - 50), 40);
                gear.SetBounds(row.Width - 40, 0, 40, 40);
            };
            _serverStatus = new LocalLabel
            {
                Text = "ComfyUI: sin comprobar", AutoSize = false, Height = 22,
                ForeColor = Theme.Muted, BackColor = Theme.Panel, Font = Theme.Body
            };
            var s1 = new CollapsibleSection("Preproceso opcional");
            _workflowHelp=FieldLabel("");
            _workflowHelp.TextAlign=ContentAlignment.MiddleLeft;
            _workflowHelp.Height=74;
            var tip=FieldLabel("Inicia ComfyUI en este equipo y pulsa ↻. El resultado se añadirá a Versiones.");
            tip.Height=52; tip.TextAlign=ContentAlignment.MiddleLeft;
            tip.ForeColor=Theme.Muted;
            s1.AddRow(row, 6); s1.AddRow(_serverStatus,4);
            s1.AddRow(_workflowHelp,2); s1.AddRow(tip);

            // Boceto
            var sketch = new DropZone { Compact = true, Title = "Suelta un boceto aquí.", Height = 76 };
            sketch.BrowseRequested += (s,e) => Raise(OpenImageRequested);
            sketch.FileDropped += p => { var h = SketchDropped; if (h != null) h(p); };
            var s2 = new CollapsibleSection("Boceto opcional") {Expanded=false};
            s2.AddRow(sketch);

            // Prompt
            PromptModeSeg = new SegmentedControl("Guiado", "Crudo");
            SubjectIn = new DarkInput("un zorro rojo", false);
            DetailsIn = new DarkInput("naranja, cola frondosa", false);
            DescIn = new DarkInput("sentado, mirando a la izquierda", true);
            StyleSel = new DarkSelect("Ninguno", "Ilustración plana", "Pixel art", "Línea");
            RawIn = new DarkInput("Escribe el prompt completo", true) { Height = 140 };

            var lSubject = FieldLabel("Sujeto");
            _detailsLabel = FieldLabel("Detalles (0/3)");
            var lDesc = FieldLabel("Descripción (opcional)");
            var lStyle = FieldLabel("Estilo de arte");

            var s3 = _promptSection = new CollapsibleSection("Texto para modelos compatibles") { Expanded = false };
            s3.AddRow(PromptModeSeg);
            var guided = new Control[] { lSubject, SubjectIn, _detailsLabel, DetailsIn, lDesc, DescIn, lStyle, StyleSel };
            foreach (var c in guided) s3.AddRow(c, (c is Label) ? 4 : 12);
            s3.AddRow(RawIn);
            s3.SetRowVisible(RawIn, false);

            PromptModeSeg.SelectedIndexChanged += (s, e) =>
            {
                bool raw = PromptModeSeg.SelectedIndex == 1;
                foreach (var c in guided) s3.SetRowVisible(c, !raw);
                s3.SetRowVisible(RawIn, raw);
            };
            DetailsIn.TextChanged += (s, e) =>
            {
                int n = 0;
                foreach (var part in DetailsIn.Text.Split(','))
                    if (part.Trim().Length > 0) n++;
                _detailsLabel.Text = "Detalles (" + n + "/3)";
            };

            st.AddSection(s1); st.AddSection(s2); st.AddSection(s3);
            return st;
        }

        // ---- Utilidades ----

        private static Label FieldLabel(string text)
        {
            return new LocalLabel
            {
                Text = text, AutoSize = false, Height = 24, ForeColor = Theme.Text, BackColor = Theme.Panel,
                Font = Theme.Body, TextAlign = ContentAlignment.BottomLeft
            };
        }

        internal void ShowTab(int i)
        {
            _comfy=i==2;
            if(!_comfy && _tabs.SelectedIndex!=i){_tabs.SelectedIndex=i;return;}
            _tabs.Visible=!_comfy;
            _back.Visible=_comfy;
            for(int k=0;k<_pages.Length;k++)_pages[k].Visible=k==i;
            SetState(_loaded,_busy,_save.Enabled,_recorded);
            if(_comfy) {SetServerStatus(false,"Comprobando ComfyUI…");Raise(CheckServerRequested);}
        }

        private void FireParams(object sender, EventArgs e) { if (!(sender is SliderRow)) UpdateFields(); Raise(ParamsChanged); }
        private void Raise(EventHandler h) { if (h != null) h(this, EventArgs.Empty); }
        private void Export(string kind) { var h = ExportRequested; if (h != null) h(kind); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            var stack = _pages[_comfy?2:_tabs.SelectedIndex] as SectionStack;
            if (stack != null && stack.RectangleToScreen(stack.ClientRectangle).Contains(Cursor.Position))
                stack.ScrollBy(-e.Delta / 2);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int on = 1;   // barra de título oscura en Windows 10/11
                if (DwmSetWindowAttribute(Handle, 20, ref on, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref on, 4);
            }
            catch (Exception) { }
        }
    }

#if UI_PREVIEW
    internal static class UiPreview
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainShell());
        }
    }
#endif
}
