using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    // La CLI produce una fila con la huella, medidas y parámetros. La interfaz
    // solo conserva los ejemplos aprobados y reemplaza el anterior al corregir.
    internal sealed class PreferenceStore
    {
        private readonly string _folder, _paused;
        public readonly string FileName;
        public bool Enabled { get; private set; }
        public int Count { get; private set; }

        public PreferenceStore(string folder)
        {
            _folder=folder;
            FileName=Path.Combine(folder,"ejemplos-v1.txt");
            _paused=Path.Combine(folder,"pausado");
            Enabled=!File.Exists(_paused);
            try { Count=Rows().Count; }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }
        private List<string> Rows()
        {
            if(!File.Exists(FileName)) return new List<string>();
            if(new FileInfo(FileName).Length>256*1024) throw new IOException("Memoria de ejemplos demasiado grande.");
            return new List<string>(File.ReadAllLines(FileName,Encoding.UTF8));
        }
        public void SetEnabled(bool enabled)
        {
            Directory.CreateDirectory(_folder);
            if(enabled) File.Delete(_paused); else File.WriteAllText(_paused,"1");
            Enabled=enabled;
        }
        public void Update(string example)
        {
            using(var gate=new Mutex(false,@"Local\VectorKai_Ejemplos_v1"))
            {
                try { if(!gate.WaitOne(1000)) throw new IOException("Otra ventana está guardando ejemplos."); }
                catch(AbandonedMutexException) { }
                try {
                    if(example==null) {
                        File.Delete(FileName);
                        Count=0;
                        return;
                    }
                    if(!Enabled || File.Exists(_paused)) throw new IOException("Aprendizaje en pausa.");
                    if(example.Length<18 || example[16]!=' ' || example.Length>600 || example.Contains("\n") || example.Contains("\r"))
                        throw new InvalidDataException("Ejemplo no válido.");
                    Directory.CreateDirectory(_folder);
                    var rows=Rows();
                    string key=example.Substring(0,17);
                    rows.RemoveAll(row=>row.StartsWith(key,StringComparison.Ordinal));
                    rows.Add(example);
                    if(rows.Count>256) rows.RemoveRange(0,rows.Count-256);
                    string temp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try {
                        File.WriteAllLines(temp,rows,new UTF8Encoding(false));
                        if(File.Exists(FileName)) File.Replace(temp,FileName,null);
                        else File.Move(temp,FileName);
                        Count=rows.Count;
                    } finally { if(File.Exists(temp)) File.Delete(temp); }
                } finally { gate.ReleaseMutex(); }
            }
        }
    }

    internal sealed partial class VectorKaiController
    {
        private readonly PreferenceStore _memory;

        private void UpdateLearning()
        {
            Shell.LearningItem.Text=Idioma.T(_memory.Enabled ? "Pausar aprendizaje local" : "Reanudar aprendizaje local");
            Shell.ClearLearningItem.Enabled=_memory.Count>0;
            string count=_memory.Count==1 ? "1 ejemplo" : _memory.Count+" ejemplos";
            string text="Aprende al guardar en Manual";
            if(!_memory.Enabled) text="Aprendizaje en pausa";
            else if(_ready!=null && _ready.Ai) text="ComfyUI · Sin aprendizaje";
            else if(_ready!=null && _ready.MemorySource=="exact") text="Tus ajustes · Misma imagen";
            else if(_ready!=null && _ready.MemorySource=="similar") text="Tus ajustes · Imagen similar";
            else if(!Shell.Automatic) text="Aprende al guardar SVG o PNG";
            else if(_memory.Count>0) text="Perfil de fábrica";
            Shell.MemoryLabel.Text=text+(_memory.Enabled && _memory.Count>0 ? "  ·  "+count : "");
            Shell.MemoryInfo(_memory.Count>0 || !_memory.Enabled || (_ready!=null && _ready.Ai));
            Shell.LearnButton.Enabled=_memory.Enabled && _ready!=null && !string.IsNullOrEmpty(_ready.Example);
        }
        private void ToggleLearning()
        {
            try {
                _memory.SetEnabled(!_memory.Enabled);
                UpdateLearning();
                if(_ready==null || !_ready.Ai) Schedule();
            } catch(Exception e) { _status.Text=e.Message; }
        }
        private void ClearLearning()
        {
            if(MessageBox.Show(Shell,Idioma.T("¿Borrar todos los ejemplos aprendidos en este equipo? Los archivos de imagen y SVG se conservarán."),
                Idioma.T("Borrar aprendizaje"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            try {
                _memory.Update(null);
                UpdateLearning();
                if(Shell.Automatic && (_ready==null || !_ready.Ai)) Schedule();
            } catch(Exception e) { _status.Text=e.Message; }
        }
        private void Remember(RoundState r, bool saved)
        {
            if(r==null || r.Automatic || r.Ai || !_memory.Enabled || string.IsNullOrEmpty(r.Example)) return;
            try {
                _memory.Update(r.Example);
                UpdateLearning();
                _status.Text=saved ? "Ajustes aprendidos   ·   "+((LocalLabel)_status).Source : "Ajustes aprendidos. Se aplicarán en Automático.";
                _status.ForeColor=Theme.AccentHover;
            } catch(Exception e) {
                _status.Text=(saved ? "Archivo guardado. " : "")+"No se guardó el ejemplo. "+e.Message;
                _status.ForeColor=Theme.Gold;
            }
        }
    }
}
