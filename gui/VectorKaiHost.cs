using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("VectorKai Studio")]
[assembly: AssemblyDescription("Vectorización local de imágenes a SVG editable")]
[assembly: AssemblyProduct("VectorKai Studio")]
[assembly: AssemblyCompany("jhonX-tech")]
[assembly: AssemblyVersion("0.5.2.0")]
[assembly: AssemblyFileVersion("0.5.2.0")]
[assembly: AssemblyInformationalVersion("0.5.2-beta")]

namespace VectorKai.Ui
{
    internal static class VectorKaiHostProgram
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var host = new VectorKaiController(args.Length > 0 ? args[0] : null);
            Application.Run(host.Shell);
        }
    }

    internal sealed class RoundState
    {
        public string SvgPath, Summary, Example, MemorySource, MemoryFile;
        public SvgPreview.Change LastSaved;
        public SvgPreview.Change Latest {get{return Edits.Position==0?null:Edits.Entries[Edits.Position-1];}}
        public readonly SvgPreview.Journal Edits=new SvgPreview.Journal();
        public readonly HashSet<string> Hidden=new HashSet<string>();
        public int Preset, Layout, Fit, Scheme, Background, Palette;
        public double Colors, Threshold, Speckle, Epsilon, Smooth, Precision, Levels, Binary;
        public bool Ai, Automatic, Editable, PendingVersion;
        public readonly HashSet<string> SavedHidden=new HashSet<string>();
        public RoundState(){}
        public RoundState(MainShell s)
        {
            Automatic = s.Automatic; Editable=s.OutputSeg.SelectedIndex==1;
            Preset = s.PresetSel.SelectedIndex; Layout = s.LayoutSeg.SelectedIndex;
            Fit = s.FitSeg.SelectedIndex; Scheme = s.SchemeSeg.SelectedIndex;
            Background = s.BackgroundSeg.SelectedIndex; Palette = s.PaletteSeg.SelectedIndex;
            Colors = s.ColorsRow.Value; Threshold = s.ThresholdRow.Value; Speckle = s.SpeckleRow.Value;
            Epsilon = s.EpsilonRow.Value; Smooth = s.SmoothRow.Value; Precision = s.PrecisionRow.Value;
            Levels = s.LevelsRow.Value; Binary = s.BinaryRow.Value;
        }
        public void Apply(MainShell s)
        {
            s.ModeSeg.SelectedIndex=Automatic ? 0 : 1; s.OutputSeg.SelectedIndex=Editable ? 1 : 0;
            s.PresetSel.SelectedIndex=Preset; s.LayoutSeg.SelectedIndex=Layout;
            s.FitSeg.SelectedIndex=Fit; s.SchemeSeg.SelectedIndex=Scheme;
            s.BackgroundSeg.SelectedIndex=Background; s.PaletteSeg.SelectedIndex=Palette;
            s.ColorsRow.Value=Colors; s.ThresholdRow.Value=Threshold; s.SpeckleRow.Value=Speckle;
            s.EpsilonRow.Value=Epsilon; s.SmoothRow.Value=Smooth; s.PrecisionRow.Value=Precision;
            s.LevelsRow.Value=Levels; s.BinaryRow.Value=Binary;
        }
    }

    internal sealed partial class VectorKaiController
    {
        public readonly MainShell Shell;
        private readonly string _coreExePath, _aiScriptPath, _workflowsDir, _sessionTempDir;
        private readonly List<string> _workflowFiles = new List<string>();
        private readonly Queue<string> _rounds = new Queue<string>();
        private readonly object _procLock = new object();
        private readonly System.Windows.Forms.Timer _debounce = new System.Windows.Forms.Timer {Interval=275};
        private readonly VectorCanvas _canvas = new VectorCanvas { Dock=DockStyle.Fill };
        private readonly Panel _workspace = new Panel { Dock=DockStyle.Fill };
        private Label _status {get{return Shell.Status;}}
        private readonly FlatButton _file=new FlatButton("",false){Ghost=true,IconName="pic",AccessibleName="Abrir otra imagen"};
        private readonly Label _zoom = new Label { Width=60,Height=34,TextAlign=ContentAlignment.MiddleCenter,Font=Theme.Caption };
        private readonly ToolTip _tip = new ToolTip();
        private int _version, _counter;
        private Process _active;
        private volatile bool _closing;
        private bool _suppressParams, _shown;
        private string _currentInputPath, _sketchPath;
        private RoundState _ready;
        private static readonly string[] Presets={"logo","poster","photo","pixel","binary"};
        private static readonly string[] Fits={"pixel","polygon","spline"};
        private static readonly string[] Schemes={"color","shape","flat"};

        public VectorKaiController(string initialFile, string memoryFolder=null)
        {
            var local=memoryFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VectorKai Studio");
            Idioma.Load(local);
            _memory=new PreferenceStore(local);
            _coreExePath=FindCoreExe();
            string root=GuessProjectRoot(_coreExePath);
            _aiScriptPath=Path.Combine(root,@"scripts\vectorkai_ai.py");
            _workflowsDir=Path.Combine(root,"workflows");
            _sessionTempDir=Path.Combine(Path.GetTempPath(),"VectorKai_"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_sessionTempDir);
            Shell=new MainShell { Text="VectorKai "+MainShell.Release };
            Shell.Welcome.Examples(root);
            TrySetWindowIcon(root);
            BuildWorkspace();
            _aiConfig=Path.Combine(local,"ai-converter.txt");
            BindStudio();
            BindProduction(local,memoryFolder==null);
            Shell.Layers.Review.Click+=delegate{ReviewText();};
            Shell.Layers.EditLetters.Click+=delegate{EditText();};
            _canvas.TextRequested+=EditText;
            Shell.RecognizeItem.Click+=delegate{_status.Text=Shell.RecognizeItem.Checked?
                "Reconocimiento activo para la próxima vectorización.":"Reconocimiento desactivado para la próxima vectorización.";};
            PopulateWorkflows();
            Shell.LearningItem.Click += delegate { ToggleLearning(); };
            Shell.ClearLearningItem.Click += delegate { ClearLearning(); };
            Shell.LearnButton.Click += delegate { Remember(_ready,false); };
            BindHint(Shell.MemoryLabel,"Los ajustes se guardan en este equipo. Puedes pausar o borrar el aprendizaje desde Ajustes.");
            BindHint(Shell.OutputSeg,"Illustrator busca formas y degradados editables. En imágenes complejas mantiene el trazado clásico.");
            UpdateLearning();
            Shell.CloseImageRequested+=CloseImage;
            Shell.LanguageChanged+=delegate{
                UpdateLearning();
                foreach(var pair in _hints)_tip.SetToolTip(pair.Key,Idioma.Display(pair.Value));
                _canvas.BindTools(_tip);
                if(_workspace.Parent==null)Idioma.Refresh(_workspace);
            };
            Shell.OpenImageRequested += delegate { BrowseImage(); };
            Shell.ImageDropped += LoadInputImage;
            Shell.SketchDropped += delegate(string path) { _sketchPath=path; _status.Text="Boceto · "+Path.GetFileName(path); };
            Shell.PresetSel.SelectedIndexChanged += delegate { ApplyPresetDefaults(); };
            Shell.ParamsChanged += delegate { Schedule(); };
            Shell.ResetRequested += delegate { ApplyPresetDefaults(); };
            Shell.RunRequested += delegate(string kind) {
                if (kind=="genai") Start(null,true);
                else if (_ready != null) { Record(_ready); Shell.SetState(true,false,CanExport(),true); }
                else Start(null,false);
            };
            Shell.SaveSvgRequested += delegate { Export("svg"); };
            Shell.ExportRequested += Export;
            Shell.RoundSelected += delegate(object state) { Start((RoundState)state,false); };
            Shell.CheckServerRequested += delegate { CheckComfyAsync(); };
            Shell.FormClosed += delegate { Close(); };
            _debounce.Tick += delegate { Start(null,false); };
            if(!string.IsNullOrEmpty(initialFile)) Shell.Shown += delegate { LoadInputImage(initialFile); };
        }

        private readonly Dictionary<Control,string> _hints=new Dictionary<Control,string>();
        private void BindHint(Control target,string text){
            _hints[target]=text;
            _tip.SetToolTip(target,Idioma.Display(text));
        }
        private void CloseImage(){
            if(_currentInputPath==null)return;
            if((_canvas.PenPending || Shell.HasPendingEdits()) && MessageBox.Show(Shell,
                Idioma.T("Hay cambios sin guardar. ¿Quitar la imagen y descartar estos cambios? El archivo original se conservará."),
                Idioma.T("Quitar imagen"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            InvalidateJob();
            Shell.Welcome.Forget(_projectPath??_currentInputPath);
            _backupFile=null;_projectPath=null;ForgetSource();
            _lastScan=null;
            _currentInputPath=null;_sketchPath=null;_shown=false;
            _file.Text="";_tip.SetToolTip(_file,"");
            _canvas.SetOriginal(null);_canvas.SetVector(null);
            UpdateLayers();Shell.Views.SelectedIndex=2;
            Shell.ReturnHome();
            foreach(string path in _rounds)DeleteTemp(path);
            _rounds.Clear();_counter=0;
        }
        private void BuildWorkspace()
        {
            var head=new Panel{Dock=DockStyle.Top,Height=63,BackColor=Theme.Panel};
            var modes=Shell.Views=new SegmentedControl("Original","Comparar","Vector"){
                Size=new Size(343,43),SelectedIndex=2,Icons=new[]{"pic","compare","nib"}};
            modes.SelectedIndexChanged+=delegate {_canvas.Mode=modes.SelectedIndex;};
            _canvas.ShowVector+=delegate {modes.SelectedIndex=2;};
            _canvas.BindTools(_tip);
            _canvas.CanEdit=false;
            var remove=new FlatButton("",false){IconName="close",Ghost=true,AccessibleName="Quitar imagen"};
            remove.Click+=delegate{CloseImage();};
            BindHint(remove,"Quitar imagen · Ctrl + W");
            _canvas.Message+=delegate(string message){_status.Text=message;};
            _canvas.Selected+=Shell.Layers.Highlight;
            _canvas.Edited+=delegate {
                if(_ready==null)return;
                if(!_rounds.Contains(_ready.SvgPath))Record(_ready);
                UpdateLayers();
                _status.Text="Cambios en esta versión   ·   Ctrl + Z para deshacer   ·   Ctrl + Mayús + S para guardar el proyecto";
                Shell.SetState(true,false,CanExport(),true);
            };
            Shell.EditKey=delegate(Keys key){
                if(_ready==null || !_canvas.CanEdit)return false;
                if(_canvas.AdjustComparison(key))return true;
                if(_canvas.PenKey(key) || _canvas.MoveKey(key))return true;
                if(key==(Keys.Control|Keys.Z))_canvas.Undo(false);
                else if(key==(Keys.Control|Keys.Y) || key==(Keys.Control|Keys.Shift|Keys.Z))_canvas.Undo(true);
                else if(key==Keys.T)EditText();
                else if(key==Keys.N && !Shell.Layers.ContainsFocus)_canvas.Tool(5);
                else if(key==Keys.Escape)_canvas.EscapeEdit();
                else return false;
                return true;
            };
            Shell.Layers.NodesRequested+=_canvas.SelectLayer;
            Shell.Layers.ColorRequested+=delegate(SvgPreview.Layer layer){
                if(layer.Locked || layer.Mixed){_status.Text="Esta capa está bloqueada o contiene varios rellenos.";return;}
                var svg=_canvas.Vector;
                if(_ready==null || svg==null)return;
                using(var dialog=new ColorEditor(layer)) {
                    if(dialog.ShowDialog(Shell)!=DialogResult.OK || !ReferenceEquals(svg,_canvas.Vector) || _ready==null)return;
                    if(svg.Recolor(layer,dialog.Values)){
                        modes.SelectedIndex=2;
                        _canvas.FinishEdit();
                        if(svg.Hidden.Contains(layer.Id))_status.Text="Color actualizado. Activa el ojo para mostrar esta capa.";
                    }
                }
            };
            var less=new FlatButton("",false){IconName="minus",Ghost=true,AccessibleName="Reducir"};
            var more=new FlatButton("",false){IconName="plus",Ghost=true,AccessibleName="Ampliar"};
            var fit=new FlatButton("",false){IconName="fit",Ghost=true,AccessibleName="Encajar"};
            _zoom.Text="100%";
            _canvas.ZoomChanged+=delegate(string value){_zoom.Text=value;};
            _canvas.FileDropped+=LoadInputImage;
            less.Click+=delegate {_canvas.SetZoom(_canvas.Zoom/1.25f);};
            more.Click+=delegate {_canvas.SetZoom(_canvas.Zoom*1.25f);};
            fit.Click+=delegate {_canvas.ResetZoom();};
            _file.Click+=delegate {BrowseImage();};
            BindHint(less,"Reducir");BindHint(more,"Ampliar");BindHint(fit,"Encajar");
            BindHint(Shell.Swatches,"Haz clic en una muestra para copiar el color.");
            BindHint(modes,"En Comparar, arrastra la división entre el original y el SVG.");
            BindHint(Shell.Status,"Información del trazado actual.");
            Shell.Status.TextChanged+=delegate {_tip.SetToolTip(Shell.Status,Shell.Status.Text);};
            Shell.Swatches.Pick+=Copy;
            Shell.Layers.CopyColor+=Copy;
            Shell.Layers.Changed+=delegate {
                if(_ready==null)return;
                if(!_rounds.Contains(_ready.SvgPath))Record(_ready);
                if(modes.SelectedIndex==0)modes.SelectedIndex=2;
                _canvas.RefreshActions();
                int hidden=_ready.Hidden.Count, count=_canvas.Vector.Layers.Count;
                Shell.SetState(true,false,hidden<count || count==0,_rounds.Contains(_ready.SvgPath));
                if(hidden<count)UpdateLearning();
                _status.Text=hidden==0?_ready.Summary:hidden==count?"Todas las capas están ocultas. Muestra una para exportar.":
                    "Se exportarán "+(count-hidden)+" de "+count+" capas. El original se conserva.";
            };
            head.Controls.AddRange(new Control[]{_file,remove,modes,less,_zoom,more,fit});
            head.Paint+=delegate(object sender,PaintEventArgs e){
                using(var line=new Pen(Theme.Border)){
                    e.Graphics.DrawLine(line,0,head.Height-1,head.Width,head.Height-1);
                    if(fit.Visible)e.Graphics.DrawLine(line,fit.Left-8,21,fit.Left-8,42);
                }
            };
            head.Resize+=delegate {
                int w=head.Width;
                int size=w<735?261:w<820?305:343;
                modes.Icons=w<820?null:new[]{"pic","compare","nib"};
                modes.SetBounds((w-size)/2,10,size,43);
                _file.SetBounds(10,10,Math.Max(40,Math.Min(modes.Left-54,TextRenderer.MeasureText(_file.Text,_file.Font).Width+54)),43);
                remove.SetBounds(_file.Right+2,14,34,34);
                fit.Visible=w>=735;
                fit.SetBounds(w-54,13,36,36);
                more.SetBounds(w-(fit.Visible?106:45),13,34,36);
                _zoom.SetBounds(more.Left-59,13,59,36);
                less.SetBounds(_zoom.Left-34,13,34,36);
                head.Invalidate();
            };
            _file.TextChanged+=delegate {
                _file.Width=Math.Max(40,Math.Min(modes.Left-54,TextRenderer.MeasureText(_file.Text,_file.Font).Width+54));
                remove.Left=_file.Right+2;
            };
            _workspace.Controls.Add(_canvas);
            _workspace.Controls.Add(head);
        }

        private bool CanExport(){
            return _ready!=null && _canvas.Vector!=null &&
                (_ready.Hidden.Count==0 || _ready.Hidden.Count<_canvas.Vector.Layers.Count);
        }
        private void UpdateLayers(){Shell.UpdateInspector(_canvas.Vector);}

        private void LoadInputImage(string path)
        {
            if(!File.Exists(path)) { MessageBox.Show(Shell,Idioma.T("No se encuentra la imagen seleccionada."),"VectorKai"); return; }
            if(_shown && Shell.Home && string.Equals(Path.GetFullPath(path),_currentInputPath,StringComparison.OrdinalIgnoreCase) && _ready!=null) {
                Shell.ShowHome(false); return;
            }
            if(string.Equals(Path.GetExtension(path),".vkp",StringComparison.OrdinalIgnoreCase)){
                if(_ready!=null && Shell.Home && string.Equals(Path.GetFullPath(path),_projectPath,StringComparison.OrdinalIgnoreCase)){
                    Shell.ShowHome(false);return;
                }
                OpenProjectDialog(path);return;
            }
            if(!CanReplace())return;
            _backupFile=null;_projectPath=null;ForgetSource();
            Shell.ShowCanvas(_workspace);_shown=true;
            _file.Text=Path.GetFileName(path);
            _tip.SetToolTip(_file,path);
            InvalidateJob();
            _lastScan=null;
            _currentInputPath=Path.GetFullPath(path);
            _sketchPath=null;
            Shell.Text=Path.GetFileName(path)+"   ·   VectorKai "+MainShell.Release;
            Shell.ClearRounds();
            foreach(string file in _rounds) DeleteTemp(file);
            _rounds.Clear(); _counter=0;
            _canvas.SetOriginal(null); _canvas.SetVector(null);
            UpdateLayers();
            Start(null,false);
        }

        private void Schedule()
        {
            if(_suppressParams || _currentInputPath==null || !_canvas.PenReady()) return;
            InvalidateJob();
            if(Shell.Automatic) Shell.SetAutoStatus("Analizando la imagen…");
            _status.Text="Actualizando los ajustes…";
            Shell.SetState(true,true,false);
            _debounce.Start();
        }
        private void InvalidateJob()
        {
            _debounce.Stop();
            if(!_closing)_canvas.CanEdit=false;
            Interlocked.Increment(ref _version);
            lock(_procLock) {
                if(_active!=null) {
                    try { if(!_active.HasExited) _active.Kill(); } catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
                    _active=null;
                }
            }
            if(_ready!=null && !_rounds.Contains(_ready.SvgPath)) DeleteTemp(_ready.SvgPath);
            _ready=null;
            if(!_closing) UpdateLearning();
        }
        private void Record(RoundState r)
        {
            if(_rounds.Contains(r.SvgPath)) { _status.Text="Esta versión ya está en el historial. Cambia un ajuste para crear otra."; return; }
            if(_projectPath!=null)r.PendingVersion=true;
            string name=r.Summary!=null && r.Summary.StartsWith(Idioma.T("Línea central"),StringComparison.Ordinal)?Idioma.T("Línea central"):r.Ai ? "ComfyUI" : (r.Automatic ? "Auto · " : "")+new[]{"Logotipo","Póster","Fotografía","Píxel art","Blanco y negro"}[r.Preset];
            Shell.AddRound("Versión "+(++_counter)+" · "+name, r.Summary,r);
            _rounds.Enqueue(r.SvgPath);
            if(_rounds.Count>12) DeleteTemp(_rounds.Dequeue());
            _status.Text="Versión "+_counter+"   ·   "+r.Summary;
        }
        private string EngineArgs(RoundState r,string input,string reference)
        {
            string cmd;
            if(r.Automatic) {
                cmd=QuoteArg(input)+" "+QuoteArg(r.SvgPath)+" --preset auto --layers "+Schemes[r.Scheme];
            } else cmd=string.Format(CultureInfo.InvariantCulture,
                "{0} {1} --preset {2} --layout {3} --mode {4} --layers {5} --colors {6} --threshold {7:0.000} --speckle {8} --epsilon {9:0.00} --smooth {10} --precision {11} --levels {12} --binary-threshold {13}",
                QuoteArg(input),QuoteArg(r.SvgPath),Presets[r.Preset],r.Layout==0?"mosaic":"stacked",Fits[r.Fit],Schemes[r.Scheme],
                r.Palette==0 ? "auto" : r.Colors.ToString("0",CultureInfo.InvariantCulture),r.Threshold,r.Speckle,r.Epsilon,r.Smooth,r.Precision,r.Levels,r.Binary);
            if(r.Editable) cmd+=" --editable";
            if(!string.IsNullOrEmpty(r.MemoryFile)) cmd+=" --preferences "+QuoteArg(r.MemoryFile);
            if(r.Background==1) cmd+=" --remove-background";
            if(reference!=null) cmd+=" --source-preview "+QuoteArg(reference);
            return cmd;
        }

        private static void ReadRecommendation(RoundState r,string output)
        {
            var line=Regex.Match(output,@"(?m)^Auto \| [^\r\n]+");
            string[] fields=line.Value.Split(new[]{" | "},StringSplitOptions.None);
            if(fields.Length!=13) throw new InvalidDataException("Comprueba la versión de vectorkai-cli.exe para usar el modo automático.");
            r.Preset=Array.IndexOf(Presets,fields[1]);
            r.Layout=Array.IndexOf(new[]{"mosaic","stacked"},fields[2]);
            r.Fit=Array.IndexOf(Fits,fields[3]);
            if(r.Preset<0 || r.Layout<0 || r.Fit<0) throw new InvalidDataException("Perfil automático desconocido.");
            r.Palette=fields[4]=="1" ? 0 : 1;
            var ci=CultureInfo.InvariantCulture;
            r.Colors=double.Parse(fields[5],ci);
            r.Threshold=double.Parse(fields[6],ci);
            r.Speckle=double.Parse(fields[7],ci);
            r.Epsilon=double.Parse(fields[8],ci);
            r.Smooth=double.Parse(fields[9],ci);
            r.Precision=double.Parse(fields[10],ci);
            r.Levels=double.Parse(fields[11],ci);
            r.Binary=double.Parse(fields[12],ci);
        }

        private string AiArgs(RoundState r,string input)
        {
            if(!File.Exists(_aiScriptPath) || _workflowFiles.Count==0) throw new FileNotFoundException("Falta el puente de ComfyUI o el flujo local.");
            string wf=_workflowFiles[Shell.WorkflowSel.SelectedIndex];
            string cmd=QuoteArg(_aiScriptPath)+" "+QuoteArg(input)+" "+QuoteArg(r.SvgPath)
                +" --prepare-png "+QuoteArg(r.SvgPath+".comfy.png")+" --workflow "+QuoteArg(wf);
            if(File.Exists(_sketchPath)) cmd+=" --sketch "+QuoteArg(_sketchPath);
            if(File.ReadAllText(wf).Contains("CLIPTextEncode")) {
                var positive=r.SvgPath+".txt"; var negative=r.SvgPath+".neg.txt";
                File.WriteAllText(positive,Shell.BuildPrompt(),new UTF8Encoding(false));
                File.WriteAllText(negative,MainShell.NegativePrompt,new UTF8Encoding(false));
                cmd+=" --prompt-file "+QuoteArg(positive)+" --negative-file "+QuoteArg(negative);
            }
            return cmd;
        }
        private bool Stale(int id) { return _closing || Volatile.Read(ref _version)!=id; }
        private string RunProcess(int id,string executable,string args)
        {
            var psi=new ProcessStartInfo(executable,args) {
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8
            };
            psi.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
            using(var proc=new Process {StartInfo=psi}) {
                lock(_procLock) {
                    if(Stale(id)) throw new OperationCanceledException();
                    proc.Start(); _active=proc;
                }
                try {
                    var errors=proc.StandardError.ReadToEndAsync();
                    string output=proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit();
                    if(proc.ExitCode!=0) throw new InvalidOperationException((errors.Result+" "+output).Trim());
                    return output;
                } finally { lock(_procLock) { if(ReferenceEquals(proc,_active)) _active=null; } }
            }
        }

        private static Bitmap ReadBitmap(string path)
        {
            using(var src=Image.FromFile(path)) { ApplyExifOrientation(src); return new Bitmap(src); }
        }

        private void Start(RoundState restore,bool ai)
        {
            if(_currentInputPath==null || !_canvas.PenReady()) return;
            // Conservar la versión local si falla el preproceso opcional.
            var fallback=ai ? _ready : null;
            if(fallback!=null && !_rounds.Contains(fallback.SvgPath)) Record(fallback);
            InvalidateJob();
            int id=_version;
            bool load=_canvas.Original==null;
            string input=_currentInputPath;
            bool recognize=restore==null && Shell.RecognizeItem.Checked;
            int language=Idioma.Index;
            var r=restore ?? new RoundState(Shell) {SvgPath=Path.Combine(_sessionTempDir,id+".svg"),Ai=ai,MemoryFile=(!ai && _memory.Enabled) ? _memory.FileName : null};
            string args=null;
            try {
                if(restore==null && !File.Exists(_coreExePath)) throw new FileNotFoundException("Falta vectorkai-cli.exe en la carpeta de VectorKai.");
                if(ai) args=AiArgs(r,input);
            } catch(Exception ex) { Recover(fallback,ex.Message); return; }
            if(r.Automatic && restore==null) Shell.SetAutoStatus("Analizando la imagen…");
            _status.Text=restore!=null ? "Restaurando versión…" : ai ? "Procesando en ComfyUI local…" : "Vectorizando "+Path.GetFileName(input)+"…";
            _status.ForeColor=Theme.Muted;
            Shell.SetState(true,true,false);
            ThreadPool.QueueUserWorkItem(delegate {
                Bitmap original=null;
                SvgPreview svg=null;
                string error=null,reference=null;
                try {
                    if(load) {
                        try { original=ReadBitmap(input); }
                        catch(Exception) { reference=r.SvgPath+".source.png"; }
                    }
                    if(restore==null) {
                        if(ai) RunProcess(id,"python",args);
                        string output=RunProcess(id,_coreExePath,EngineArgs(r,ai ? r.SvgPath+".comfy.png" : input,reference));
                        if(r.Automatic) ReadRecommendation(r,output);
                        if(r.MemoryFile!=null) {
                            r.Example=Regex.Match(output,@"(?m)^VK_SAMPLE ([^\r\n]+)").Groups[1].Value;
                            r.MemorySource=Regex.Match(output,@"(?m)^VK_MEMORY (exact|similar)").Groups[1].Value;
                        }
                        if(reference!=null && File.Exists(reference)) original=ReadBitmap(reference);
                        var m=Regex.Match(output,@"(\d+)x(\d+) -> (\d+) formas en \d+ capas \| ([\d.]+) KB \| (\d+) ms");
                        r.Summary=m.Success ? m.Groups[1].Value+" × "+m.Groups[2].Value+"   ·   "+m.Groups[3].Value+" formas   ·   "+m.Groups[4].Value+" KB   ·   "+m.Groups[5].Value+" ms" : "SVG listo";
                        var layers=Regex.Match(output,@"(?m)^Editable \| (\d+|classic)");
                        if(layers.Success) {
                            string count=layers.Groups[1].Value;
                            r.Summary=(count=="classic" ? "Trazado clásico" : count=="0" ? "Objetos editables" : count=="1" ? "1 degradado" : count+" degradados")+"   ·   "+r.Summary;
                        }
                        if(output.Contains("Fondo conservado")) r.Summary+="   ·   Fondo conservado";
                        if(output.Contains("Fondo eliminado")) r.Summary+="   ·   Fondo eliminado";
                    }
                    if(!Stale(id)) svg=SvgPreview.Read(r.SvgPath,()=>Stale(id));
                    if(recognize && svg!=null && svg.Layers.Count>0){
                        RecognizeDrawing(r,ref svg,ai?r.SvgPath+".comfy.png":input,ai?null:original,id,language);
                    }
                } catch(Exception ex) { error=ex.Message; }
                finally {
                    DeleteTemp(reference);
                    if(ai) { DeleteTemp(r.SvgPath+".comfy.png"); DeleteTemp(r.SvgPath+".txt"); DeleteTemp(r.SvgPath+".neg.txt"); }
                }
                Action discard=delegate {
                    if(original!=null) original.Dispose();
                    if(svg!=null) svg.Dispose();
                    if(restore==null) DeleteTemp(r.SvgPath);
                };
                if(Stale(id)) { discard(); return; }
                try {
                    Shell.BeginInvoke((Action)delegate {
                        if(Stale(id)) { discard(); return; }
                        if(original!=null) _canvas.SetOriginal(original);
                        if(svg==null || error!=null) {
                            if(svg!=null) svg.Dispose();
                            if(restore==null) DeleteTemp(r.SvgPath);
                            Recover(fallback,error); return;
                        }
                        if(restore!=null || r.Automatic) {
                            _suppressParams=true;
                            try { r.Apply(Shell); } finally { _suppressParams=false; }
                        }
                        if(r.Automatic) Shell.SetAutoStatus(null);
                        svg.Hidden=r.Hidden;
                        svg.Attach(r.Edits);
                        _canvas.SetVector(svg);
                        if(load)Shell.Welcome.Remember(input,_canvas.Original);
                        UpdateLayers(); _ready=r;
                        UpdateLearning();
                        _status.ForeColor=Theme.Muted;
                        _status.Text=r.Summary;
                        if(restore==null && (_counter==0 || ai)) Record(r);
                        if(r.Hidden.Count!=0)_status.Text=((LocalLabel)_status).Source+"   ·   "+r.Hidden.Count+" ocultas";
                        Shell.SetState(true,false,CanExport(),_rounds.Contains(r.SvgPath));
                    });
                } catch(InvalidOperationException) { discard(); }
            });
        }

        private void Recover(RoundState fallback,string message)
        {
            if(fallback==null || !File.Exists(fallback.SvgPath)) { Fail(message); return; }
            _ready=fallback;
            _canvas.CanEdit=true;
            if(fallback.Automatic) Shell.SetAutoStatus(null);
            UpdateLearning();
            Shell.SetState(true,false,CanExport(),true);
            _status.ForeColor=Theme.Gold;
            _status.Text="Se conserva la versión anterior. "+(message ?? "ComfyUI no devolvió una imagen.").Replace("\r"," ").Replace("\n"," ");
            CheckComfyAsync();
        }

        private void Fail(string message)
        {
            if(Shell.Automatic) Shell.SetAutoStatus("No se pudo completar el análisis.");
            _ready=null; _canvas.SetVector(null); UpdateLayers();
            _status.ForeColor=Theme.Gold;
            _status.Text=string.IsNullOrWhiteSpace(message) ? "No se pudo procesar la imagen. Comprueba el formato." : message.Replace("\r"," ").Replace("\n"," ");
            Shell.SetState(true,false,false);
        }

        private void Export(string kind)
        {
            if(kind=="ai-settings"){
                try{if(ChooseConverter())_status.Text="Conversor AI configurado.";}
                catch(Exception ex){MessageBox.Show(Shell,ex.Message,"VectorKai Studio");}
                return;
            }
            if(!_canvas.PenReady())return;
            _canvas.EndDrag(true);
            var r=_ready;
            if(r==null || !File.Exists(r.SvgPath)) { Fail("El SVG no está disponible. Vuelve a vectorizar."); return; }
            if(!CanExport()){_status.Text="Muestra una capa para exportar.";return;}
            try {
                if(kind=="ai" || kind=="ai7"){ExportAi(r,kind=="ai7");return;}
                if(kind=="copy") { Copy(_canvas.Vector.VisibleSvg(r.SvgPath)); return; }
                bool png=kind=="png" || kind=="png2";
                bool twice=kind=="png2";
                if(twice && (Math.Max(_canvas.Vector.Width,_canvas.Vector.Height)>4096 ||
                    _canvas.Vector.Width*_canvas.Vector.Height>8000000)){
                    MessageBox.Show(Shell,Idioma.T("El PNG a 2× supera 8192 px o 32 MP. Usa la vista en PNG o el SVG."),"VectorKai Studio");return;
                }
                using(var dlg=new SaveFileDialog()) {
                    dlg.Filter=png?"PNG (*.png)|*.png":"SVG (*.svg)|*.svg";
                    dlg.FileName=Path.GetFileNameWithoutExtension(_projectPath??_currentInputPath)+(twice?"_2x.png":png?"_vista.png":".svg");
                    if(dlg.ShowDialog(Shell)!=DialogResult.OK || !ReferenceEquals(r,_ready)) return;
                    if(string.Equals(Path.GetFullPath(dlg.FileName),_currentInputPath,StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFullPath(dlg.FileName),_projectPath,StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Elige otro nombre para conservar la imagen original.");
                    if(twice){
                        PublishExport(dlg.FileName,".png",tmp=>_canvas.Vector.ExportPng(tmp,2));
                        _status.Text="Guardado en "+Path.GetFileName(dlg.FileName);
                    }else SaveResult(r,dlg.FileName,png);
                }
            } catch(Exception ex) { MessageBox.Show(Shell,Idioma.Display(ex.Message),Idioma.T("No se pudo guardar")); }
        }
        internal static void PublishExport(string path,string ext,Action<string> write)
        {
            if(!string.Equals(Path.GetExtension(path),ext,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("*"+ext);
            string tmp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), ".vk-"+Guid.NewGuid().ToString("N")+ext);
            try {
                write(tmp);
                if(new FileInfo(tmp).Length==0)throw new InvalidDataException("*"+ext);
                if(File.Exists(path)) File.Replace(tmp,path,null);
                else File.Move(tmp,path);
            } finally { DeleteTemp(tmp); }
        }
        private void SaveResult(RoundState r,string path,bool png)
        {
            if(!ReferenceEquals(r,_ready)) throw new InvalidOperationException("La versión cambió. Vuelve a guardar.");
            if(r.Hidden.Count>0 && r.Hidden.Count==_canvas.Vector.Layers.Count)
                throw new InvalidOperationException("Muestra al menos una capa antes de guardar.");
            PublishExport(path,png?".png":".svg",tmp=>{
                if(png)_canvas.Vector.ExportPng(tmp);
                else if(r.Hidden.Count==0 && !_canvas.Vector.Edited)File.Copy(r.SvgPath,tmp);
                else File.WriteAllText(tmp,_canvas.Vector.VisibleSvg(r.SvgPath),new UTF8Encoding(false));
            });
            if(!png && r.Hidden.Count==0 && _projectPath==null)r.LastSaved=r.Latest;
            _status.Text="Guardado en "+Path.GetFileName(path);
            Remember(r,true);
        }
        private void Copy(string value)
        {
            try { Clipboard.SetText(value); _status.Text="Copiado al portapapeles."; }
            catch(Exception ex) { _status.Text=ex.Message; }
        }
        private static void DeleteTemp(string file)
        {
            if(string.IsNullOrEmpty(file)) return;
            try { File.Delete(file); } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        private void Close()
        {
            _closing=true;
            InvalidateJob(); _debounce.Dispose(); _tip.Dispose();
            if(!_shown) _workspace.Dispose();
            try {Directory.Delete(_sessionTempDir,true);} catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
}
