using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal sealed partial class VectorKaiController
    {
        private void TrySetWindowIcon(string projectRoot)
        {
            try
            {
                string ico = Path.Combine(projectRoot, @"assets\vectorkai.ico");
                if (File.Exists(ico))
                    Shell.Icon = new Icon(ico);
                else
                    Shell.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
        }

        private static bool IsSelf(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                return string.Equals(
                    Path.GetFullPath(path),
                    Path.GetFullPath(Application.ExecutablePath),
                    StringComparison.OrdinalIgnoreCase
                );
            }
            catch { return false; }
        }

        /// Busca la CLI Rust sin rutas personales fijas y sin llamarse nunca a sí misma:
        /// 1) vectorkai-cli.exe junto a la interfaz,
        /// 2) target\release\vectorkai-cli.exe relativo,
        /// 3) vectorkai.cfg (cli=... / root=...),
        /// 4) PATH.
        private static string FindCoreExe()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] locals =
            {
                Path.Combine(exeDir, "vectorkai-cli.exe"),
                Path.Combine(exeDir, @"target\release\vectorkai-cli.exe"),
                Path.Combine(exeDir, @"..\target\release\vectorkai-cli.exe")
            };
            foreach (string c in locals)
            {
                if (File.Exists(c) && !IsSelf(c)) return Path.GetFullPath(c);
            }

            string cfgPath = Path.Combine(exeDir, "vectorkai.cfg");
            if (File.Exists(cfgPath))
            {
                try
                {
                    foreach (string line in File.ReadAllLines(cfgPath))
                    {
                        string t = line.Trim();
                        if (t.StartsWith("cli=", StringComparison.OrdinalIgnoreCase))
                        {
                            string p = t.Substring(4).Trim().Trim('"');
                            if (File.Exists(p) && !IsSelf(p)) return Path.GetFullPath(p);
                        }
                        if (t.StartsWith("root=", StringComparison.OrdinalIgnoreCase))
                        {
                            string r = t.Substring(5).Trim().Trim('"');
                            string p = Path.Combine(r, @"target\release\vectorkai-cli.exe");
                            if (File.Exists(p) && !IsSelf(p)) return Path.GetFullPath(p);
                        }
                    }
                }
                catch { }
            }

            string envPath = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in envPath.Split(';'))
            {
                if (string.IsNullOrEmpty(dir)) continue;
                try
                {
                    string p1 = Path.Combine(dir.Trim(), "vectorkai-cli.exe");
                    if (File.Exists(p1) && !IsSelf(p1)) return Path.GetFullPath(p1);
                }
                catch { }
            }

            return "";
        }

        private static string GuessProjectRoot(string coreExe)
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            if (Directory.Exists(Path.Combine(exeDir, "scripts"))) return exeDir;
            string cfgPath = Path.Combine(exeDir, "vectorkai.cfg");
            if (File.Exists(cfgPath))
            {
                try
                {
                    foreach (string line in File.ReadAllLines(cfgPath))
                    {
                        string t = line.Trim();
                        if (t.StartsWith("root=", StringComparison.OrdinalIgnoreCase))
                        {
                            string r = t.Substring(5).Trim().Trim('"');
                            if (Directory.Exists(r)) return r;
                        }
                    }
                }
                catch { }
            }
            if (!string.IsNullOrEmpty(coreExe))
            {
                try
                {
                    DirectoryInfo d = new DirectoryInfo(Path.GetDirectoryName(coreExe));
                    if (d.Parent != null && d.Parent.Parent != null && Directory.Exists(Path.Combine(d.Parent.Parent.FullName, "scripts")))
                        return d.Parent.Parent.FullName;
                }
                catch { }
            }
            return exeDir;
        }

        private void PopulateWorkflows()
        {
            _workflowFiles.Clear();
            if (Directory.Exists(_workflowsDir))
            {
                string[] files = Directory.GetFiles(_workflowsDir, "*.json");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string f in files)
                    _workflowFiles.Add(f);
            }
            if (_workflowFiles.Count > 0)
            {
                var names = new string[_workflowFiles.Count];
                for (int i = 0; i < _workflowFiles.Count; i++)
                    names[i] = Path.GetFileName(_workflowFiles[i]);
                for(int i=0;i<names.Length;i++) {
                    if(names[i]=="vectorkai_ai_preprocess.json") names[i]="Ampliar 2× · Lanczos";
                    if(names[i]=="vectorkai_ai_upscale_model.json") names[i]="Ampliar 4× · UltraSharp";
                }
                Shell.WorkflowSel.SetItems(names);
                Shell.WorkflowSel.SelectedIndex = 0;
            } else Shell.WorkflowSel.SetItems(new[]{"Sin flujos disponibles"});
            Shell.WorkflowSel.SelectedIndexChanged += delegate { DescribeWorkflow(); };
            DescribeWorkflow();
        }

        private void DescribeWorkflow()
        {
            if(_workflowFiles.Count==0) {Shell.DescribeWorkflow("Falta la carpeta de flujos de VectorKai.",false); return;}
            string path=_workflowFiles[Shell.WorkflowSel.SelectedIndex];
            string name=Path.GetFileName(path);
            bool text=false;
            try { text=File.ReadAllText(path).Contains("CLIPTextEncode"); } catch(IOException) {} catch(UnauthorizedAccessException) {}
            string info=name=="vectorkai_ai_preprocess.json" ?
                "Duplica el tamaño antes de trazar. Prueba esta opción con dibujos pequeños. No necesita un modelo adicional." :
                name=="vectorkai_ai_upscale_model.json" ?
                "Requiere 4x-UltraSharp.pth en ComfyUI. Puede modificar líneas finas. Compara el SVG con la versión original." :
                "Usa únicamente flujos de confianza en formato API con una imagen de entrada y salida.";
            Shell.DescribeWorkflow(info,text);
        }

        private void ApplyPresetDefaults()
        {
            if (_suppressParams) return;
            _suppressParams = true;
            Shell.PaletteSeg.SelectedIndex = Shell.PresetSel.SelectedIndex == 0 ? 0 : 1;
            Shell.BackgroundSeg.SelectedIndex = 0;
            Shell.LevelsRow.Value = 3;
            Shell.BinaryRow.Value = 128;
            Shell.SchemeSeg.SelectedIndex = 0;
            int idx = Shell.PresetSel.SelectedIndex;
            if (idx == 0) // logo
            {
                Shell.LayoutSeg.SelectedIndex = 0; Shell.FitSeg.SelectedIndex = 2;
                Shell.ColorsRow.Value = 16; Shell.ThresholdRow.Value = 0.045;
                Shell.SpeckleRow.Value = 6; Shell.EpsilonRow.Value = 1.05; Shell.SmoothRow.Value = 1; Shell.PrecisionRow.Value = 2;
            }
            else if (idx == 1) // poster
            {
                Shell.LayoutSeg.SelectedIndex = 1; Shell.FitSeg.SelectedIndex = 2;
                Shell.ColorsRow.Value = 24; Shell.ThresholdRow.Value = 0.080;
                Shell.SpeckleRow.Value = 10; Shell.EpsilonRow.Value = 1.25; Shell.SmoothRow.Value = 1; Shell.PrecisionRow.Value = 2;
            }
            else if (idx == 2) // photo
            {
                Shell.LayoutSeg.SelectedIndex = 1; Shell.FitSeg.SelectedIndex = 2;
                Shell.ColorsRow.Value = 0; Shell.ThresholdRow.Value = 0.055;
                Shell.SpeckleRow.Value = 4; Shell.EpsilonRow.Value = 0.55; Shell.SmoothRow.Value = 1; Shell.PrecisionRow.Value = 2;
            }
            else if (idx == 3) // pixel
            {
                Shell.LayoutSeg.SelectedIndex = 0; Shell.FitSeg.SelectedIndex = 0;
                Shell.ColorsRow.Value = 0; Shell.ThresholdRow.Value = 0.015;
                Shell.SpeckleRow.Value = 0; Shell.EpsilonRow.Value = 0.0; Shell.SmoothRow.Value = 0; Shell.PrecisionRow.Value = 0;
            }
            else if (idx == 4) // binary
            {
                Shell.LayoutSeg.SelectedIndex = 0; Shell.FitSeg.SelectedIndex = 2;
                Shell.ColorsRow.Value = 0; Shell.ThresholdRow.Value = 0.045;
                Shell.SpeckleRow.Value = 4; Shell.EpsilonRow.Value = 0.90; Shell.SmoothRow.Value = 1; Shell.PrecisionRow.Value = 2;
            }
            _suppressParams = false;
            Schedule();
        }

        private void BrowseImage()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = Idioma.T("Abrir imagen o proyecto");
                dlg.Filter = Idioma.T("Imágenes y proyectos")+"|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.vkp|VectorKai Studio (*.vkp)|*.vkp|"+Idioma.T("Todos")+" (*.*)|*.*";
                if (dlg.ShowDialog(Shell) == DialogResult.OK)
                    LoadInputImage(dlg.FileName);
            }
        }

        private static void ApplyExifOrientation(Image img)
        {
            const int ExifOrientationId = 0x0112;
            try
            {
                if (Array.IndexOf(img.PropertyIdList, ExifOrientationId) < 0) return;
                var prop = img.GetPropertyItem(ExifOrientationId);
                if (prop == null || prop.Value == null || prop.Value.Length < 2) return;
                int val = BitConverter.ToUInt16(prop.Value, 0);
                RotateFlipType rot = RotateFlipType.RotateNoneFlipNone;
                switch (val)
                {
                    case 2: rot = RotateFlipType.RotateNoneFlipX; break;
                    case 3: rot = RotateFlipType.Rotate180FlipNone; break;
                    case 4: rot = RotateFlipType.Rotate180FlipX; break;
                    case 5: rot = RotateFlipType.Rotate90FlipX; break;
                    case 6: rot = RotateFlipType.Rotate90FlipNone; break;
                    case 7: rot = RotateFlipType.Rotate270FlipX; break;
                    case 8: rot = RotateFlipType.Rotate270FlipNone; break;
                }
                if (rot != RotateFlipType.RotateNoneFlipNone)
                {
                    img.RotateFlip(rot);
                    try { img.RemovePropertyItem(ExifOrientationId); } catch { }
                }
            }
            catch { }
        }

        private static string QuoteArg(string s)
        {
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in (s ?? ""))
            {
                if (c == '\\') bs++;
                else if (c == '"') { sb.Append('\\', bs * 2 + 1).Append('"'); bs = 0; }
                else { sb.Append('\\', bs).Append(c); bs = 0; }
            }
            return sb.Append('\\', bs * 2).Append('"').ToString();
        }

        private int _checkId;
        private void CheckComfyAsync()
        {
            int check=++_checkId;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool online = false;
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:8188/system_stats");
                    req.Timeout = 2500;
                    req.AllowAutoRedirect = false;
                    req.Proxy = null;
                    using (var r = req.GetResponse())
                    using (var reader = new StreamReader(r.GetResponseStream()))
                        online=reader.ReadToEnd().Contains("\"system\"");
                }
                catch { online = false; }

                try
                {
                    Shell.BeginInvoke((Action)delegate
                    {
                        if(_closing || check!=_checkId) return;
                        Shell.SetServerStatus(online && _workflowFiles.Count>0, online ? "● ComfyUI conectado (127.0.0.1:8188)" : "○ ComfyUI sin conexión (127.0.0.1:8188)");
                    });
                }
                catch { }
            });
        }

    }
}
