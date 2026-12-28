using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Linq;
using System.Diagnostics;
using System.Text;

namespace VectorKai.Ui {
    public partial class MainShell {
        internal bool ProductionBusy{get{return _busy;}}
        FlatButton _production;
        internal ToolStripMenuItem StudioTools;
        internal event Action ProductionRequested;
        void OpenProduction(){if(ProductionRequested!=null)ProductionRequested();}
        void PlaceProduction(){
            if(_production==null || _language==null)return;
            _production.Left=_language.Left-170;
            _production.Visible=_home && _production.Left>=500;
            _production.Text=Idioma.T("Producción");
            _production.AccessibleName=_production.Text;
        }
    }

    internal sealed partial class VectorKaiController {
        string _studioDir,_backupFile,_backupStamp;
        readonly Timer _autosave=new Timer{Interval=60000};
        internal string StudioDir{get{return _studioDir;}}
        internal string RecoveryFolder{get{return Path.Combine(_studioDir,"Recovery");}}
        internal SvgPreview ActiveArtwork{get{return _ready!=null && !_canvas.PenPending?_canvas.Vector:null;}}
        internal void BindProduction(string local,bool normal){
            _studioDir=Path.Combine(local,"Studio05");
            Shell.ProductionRequested+=delegate{
                if(Shell.ProductionBusy || _active!=null || _debounce.Enabled || _canvas.PenPending){
                    MessageBox.Show(Shell,Idioma.T("Termina la edición antes de continuar."));return;
                }
                _canvas.EndDrag(true);
                using(var tools=new ProductionWindow(this)){
                    tools.ShowDialog(Shell);
                    if(tools.AxisFile!=null){try{UseAxis(tools.AxisFile);}catch(Exception e){MessageBox.Show(Shell,e.Message);}}
                    else if(tools.RestorePath!=null)OpenProjectDialog(tools.RestorePath);
                    else if(tools.RequestOptimize){Shell.ShowHome(false);LayerCommand("all",new string[0],-1);}
                }
            };
            string config=Path.Combine(_studioDir,"key.txt");
            try{if(File.Exists(config))SetToolKey(int.Parse(File.ReadAllText(config)),false);}catch(Exception){}
            if(normal && !File.Exists(Path.Combine(_studioDir,"pause"))) _autosave.Start();
            _autosave.Tick+=delegate{
                if(!Shell.Enabled || Shell.Home || _canvas.Capture || Control.MouseButtons!=MouseButtons.None)return;
                try{Backup(false);}catch(Exception e){_status.Text=Idioma.T("Error de recuperación")+" · "+e.Message;}
            };
            Shell.FormClosed+=delegate{_autosave.Dispose();};
        }
        internal void SetToolKey(int i,bool persist){
            if(i<0 || i>2)return;
            if(persist){Directory.CreateDirectory(_studioDir);File.WriteAllText(Path.Combine(_studioDir,"key.txt"),i.ToString());}
            Shell.StudioTools.ShortcutKeys=Keys.Control|Keys.Shift|(new[]{Keys.B,Keys.D,Keys.K})[i];
        }
        internal bool AutoEnabled{get{return _autosave.Enabled;}set{
            Directory.CreateDirectory(_studioDir);string path=Path.Combine(_studioDir,"pause");
            if(value)File.Delete(path);else File.WriteAllText(path,"1");
            _autosave.Enabled=value;
        }}
        internal string Backup(bool manual){
            if(ActiveArtwork==null || _canvas.Original==null || _active!=null || _debounce.Enabled)return null;
            if(!manual && !Shell.HasPendingEdits())return null;
            var versions=Shell.Versions();
            if(!versions.Contains(_ready)){versions.Add(_ready);if(versions.Count>12)versions.RemoveAt(0);}
            var stamp=new StringBuilder();
            foreach(var v in versions){
                stamp.Append(v.SvgPath).Append('|').Append(v.Edits.Position).Append('|');
                if(v.Latest!=null)stamp.Append(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(v.Latest));
                foreach(string h in v.Hidden)stamp.Append(':').Append(h);
            }
            if(!manual && stamp.ToString()==_backupStamp && File.Exists(_backupFile))return null;
            Directory.CreateDirectory(RecoveryFolder);
            if(_backupFile==null || string.Equals(_backupFile,_projectPath,StringComparison.OrdinalIgnoreCase)){
                string title=Path.GetFileNameWithoutExtension(_projectPath??_currentInputPath);
                if(title.Length>45)title=title.Substring(0,45);
                _backupFile=Path.Combine(RecoveryFolder,title+" - "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".vkp");
            }
            ProjectFile.Write(_backupFile,versions,_ready,_canvas);
            _backupStamp=stamp.ToString();
            _status.Text=Idioma.T("Copia local")+" · "+DateTime.Now.ToString("HH:mm:ss");
            return _backupFile;
        }
        internal void SaveProfile(string path){
            var r=new RoundState(Shell);
            var node=ProjectFile.Settings(r);
            ProjectFile.Parse(node);
            PublishExport(path,".xml",p=>node.Save(p));
        }
        internal void ApplyProfile(string path){
            if(new FileInfo(path).Length>8192)throw new InvalidDataException("XML");
            var xml=XElement.Parse(File.ReadAllText(path));
            var r=ProjectFile.Parse(xml);
            _suppressParams=true;
            try{r.Apply(Shell);}finally{_suppressParams=false;}
            if(_currentInputPath!=null)Schedule();
        }
        internal void BatchOne(string input,string directory,RoundState profile){
            string name=Path.Combine(directory,Path.GetFileNameWithoutExtension(input)+".svg");
            if(File.Exists(name))throw new IOException(Idioma.T("Ya existe el SVG"));
            string tmp=Path.Combine(directory,".vk-"+Guid.NewGuid().ToString("N")+".svg");
            try{
                profile.SvgPath=tmp;
                var info=new ProcessStartInfo(_coreExePath,EngineArgs(profile,input,null)){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,
                    StandardErrorEncoding=Encoding.UTF8,StandardOutputEncoding=Encoding.UTF8};
                using(var p=new Process{StartInfo=info}){
                    p.OutputDataReceived+=delegate{};
                    p.Start();p.BeginOutputReadLine();
                    string message=p.StandardError.ReadToEnd();p.WaitForExit();
                    if(p.ExitCode!=0 || !File.Exists(tmp) || new FileInfo(tmp).Length==0)
                        throw new IOException(message.Length>0?message.Trim():"SVG");
                }
                File.Move(tmp,name);
            }finally{DeleteTemp(tmp);}
        }
    }
}
