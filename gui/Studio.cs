using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    public partial class MainShell
    {
        FlatButton _projectButton;
        internal Control ProjectButton {get{return _projectButton;}}
        ToolStripMenuItem _saveProject,_optimize;
        internal event Action OpenProjectRequested,SaveProjectRequested,OptimizeRequested;
        void ProjectMenu(ToolStripMenuItem file){
            StudioTools=new ToolStripMenuItem("Producción",null,delegate{OpenProduction();},Keys.Control|Keys.Shift|Keys.B);
            file.DropDownItems.Add(StudioTools);
            _saveProject=new ToolStripMenuItem("Guardar proyecto…",null,delegate{RequestProjectSave();},Keys.Control|Keys.Shift|Keys.S);
            _optimize=new ToolStripMenuItem("Optimizar nodos…",null,delegate{if(OptimizeRequested!=null)OptimizeRequested();});
            file.DropDownItems.Add(new ToolStripMenuItem("Abrir proyecto…",null,delegate{if(OpenProjectRequested!=null)OpenProjectRequested();},Keys.Control|Keys.Shift|Keys.O));
            file.DropDownItems.AddRange(new ToolStripItem[]{_saveProject,_optimize,new ToolStripSeparator()});
            file.DropDownItems.Add("Salir",null,delegate{Close();});
        }
        void RequestProjectSave(){if(SaveProjectRequested!=null)SaveProjectRequested();}
        void SetProjectState(bool loaded,bool busy){
            _saveProject.Enabled=_optimize.Enabled=_projectButton.Enabled=loaded && !busy && !_home && (_recorded || _save.Enabled);
            PlaceProjectButton();
        }
        void PlaceProjectButton(){
            AiButton.Visible=!_home && AiButton.Parent.Width>=1340;
            AiButton.Enabled=_save.Enabled && !_home;
            _projectButton.Left=_open.Left-_projectButton.Width-10;
            _projectButton.Visible=!_home && _projectButton.Left>=502;
        }
        internal List<RoundState> Versions(){
            var list=new List<RoundState>();
            foreach(ToolStripItem item in _rounds.Items)list.Add((RoundState)item.Tag);
            list.Reverse();return list;
        }
    }

    internal sealed partial class VectorKaiController
    {
        string _projectPath,_projectSource;
        void BindStudio(){
            Shell.OpenProjectRequested+=BrowseProject;
            BindHint(Shell.AiButton,"Exportar a Illustrator (.ai)…   ·   Ctrl + Shift + A");
            BindHint(Shell.ProjectButton,"Guardar proyecto…   ·   Ctrl + Shift + S");
            Shell.Welcome.OpenProject+=BrowseProject;
            Shell.SaveProjectRequested+=SaveProjectDialog;
            Shell.Layers.Command+=LayerCommand;
            Shell.OptimizeRequested+=delegate{LayerCommand("all",new string[0],-1);};
            Shell.FormClosing+=delegate(object sender,FormClosingEventArgs e){
                if(e.CloseReason==CloseReason.UserClosing && !CanReplace())e.Cancel=true;
            };
        }
        bool CanReplace(){
            return (!_canvas.PenPending && !Shell.HasPendingEdits()) || MessageBox.Show(Shell,
                Idioma.T("Hay cambios sin guardar. ¿Continuar y descartarlos?"),"VectorKai Studio",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        }
        void BrowseProject(){
            using(var dlg=new OpenFileDialog{Filter="VectorKai Studio (*.vkp)|*.vkp",Title=Idioma.T("Abrir proyecto"),RestoreDirectory=true}){
                if(dlg.ShowDialog(Shell)==DialogResult.OK)LoadInputImage(dlg.FileName);
            }
        }
        void OpenProjectDialog(string path){
            if(!CanReplace())return;
            try{Shell.UseWaitCursor=true;OpenProject(path);}
            catch(Exception ex){MessageBox.Show(Shell,Idioma.T("No se pudo abrir el proyecto.")+"\n"+ex.Message,"VectorKai Studio",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally{Shell.UseWaitCursor=false;}
        }
        void SaveProjectDialog(){
            if(_ready==null || !_canvas.PenReady())return;
            using(var dlg=new SaveFileDialog{Filter="VectorKai Studio (*.vkp)|*.vkp",DefaultExt="vkp",OverwritePrompt=true,
                Title=Idioma.T("Guardar proyecto…"),RestoreDirectory=true,FileName=_projectPath??Path.GetFileNameWithoutExtension(_currentInputPath)+".vkp"}){
                if(dlg.ShowDialog(Shell)!=DialogResult.OK)return;
                try{Shell.UseWaitCursor=true;SaveProject(dlg.FileName);}
                catch(Exception ex){MessageBox.Show(Shell,Idioma.T("No se pudo guardar el proyecto.")+"\n"+ex.Message,"VectorKai Studio",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                finally{Shell.UseWaitCursor=false;}
            }
        }
        void ProjectTitle(string path){
            _projectPath=Path.GetFullPath(path);
            _file.Text=Path.GetFileName(path);_tip.SetToolTip(_file,_projectPath);
            Shell.Text=_file.Text+"   ·   VectorKai "+MainShell.Release;
            Shell.Welcome.Remember(_projectPath,_canvas.Original);
        }
        void ForgetSource(){
            if(_projectSource!=null)DeleteTemp(_projectSource);
            _projectSource=null;
        }
        internal void SaveProject(string path){
            if(_ready==null || _canvas.Original==null || _canvas.Vector==null)throw new InvalidOperationException();
            _canvas.EndDrag(true);
            path=Path.GetFullPath(path);
            if(!string.Equals(Path.GetExtension(path),".vkp",StringComparison.OrdinalIgnoreCase) ||
               string.Equals(path,_currentInputPath,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("*.vkp");
            var versions=Shell.Versions();
            bool add=!versions.Contains(_ready);
            if(add){versions.Add(_ready);if(versions.Count>12)versions.RemoveAt(0);}
            ProjectFile.Write(path,versions,_ready,_canvas);
            if(add)Record(_ready);
            foreach(var r in versions){r.PendingVersion=false;r.LastSaved=r.Latest;r.SavedHidden.Clear();r.SavedHidden.UnionWith(r.Hidden);}
            ProjectTitle(path);
            Shell.SetState(true,false,CanExport(),true);
            _status.Text="Guardado en "+path;
        }
        internal void OpenProject(string path){
            using(var file=ProjectFile.Read(path,_sessionTempDir)){
                _backupFile=null;InvalidateJob();
                Shell.ShowCanvas(_workspace);_shown=true;
                Shell.ClearRounds();
                foreach(var t in _rounds)DeleteTemp(t);
                _rounds.Clear();_counter=0;
                ForgetSource();_projectPath=null;
                _currentInputPath=_projectSource=file.Source;_sketchPath=null;
                _canvas.SetOriginal(null);_canvas.SetOriginal(file.Image);file.Image=null;
                _canvas.SetVector(file.Vector);file.Vector=null;
                foreach(var r in file.Rounds)Record(r);
                file.Keep=true;
                _ready=file.Rounds[file.Active];
                _suppressParams=true;
                try{_ready.Apply(Shell);}finally{_suppressParams=false;}
                if(_ready.Automatic)Shell.SetAutoStatus(null);
                Shell.Views.SelectedIndex=file.Mode;_canvas.SetZoom(file.Zoom);
                UpdateLayers();UpdateLearning();
                Shell.SetState(true,false,CanExport(),true);
                ProjectTitle(path);
                _status.ForeColor=Theme.Muted;_status.Text="Proyecto abierto   ·   "+_canvas.Vector.Count+" formas   ·   "+_canvas.Vector.Width+" × "+_canvas.Vector.Height;
            }
        }
    }
}