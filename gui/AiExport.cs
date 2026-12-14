using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace VectorKai.Ui
{
    internal sealed partial class VectorKaiController
    {
        string _aiConfig;
        static string Fingerprint(string path){
            using(var sha=SHA256.Create())
            using(var stream=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
        }
        internal void SetAiConverter(string path){
            if(!File.Exists(path) || !IsAiConverter(path))throw new InvalidDataException("vectorcraft-cli.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(_aiConfig));
            File.WriteAllLines(_aiConfig,new[]{Path.GetFullPath(path),Fingerprint(path)},new UTF8Encoding(false));
        }
        static bool IsAiConverter(string path){
            return Path.IsPathRooted(path) && !path.StartsWith(@"\\") &&
                string.Equals(Path.GetFileName(path),"vectorcraft-cli.exe",StringComparison.OrdinalIgnoreCase);
        }
        bool ChooseConverter(){
            using(var d=new OpenFileDialog{Title=Idioma.T("Elegir conversor AI…"),CheckFileExists=true,
                Filter="VectorCraft CLI (vectorcraft-cli.exe)|vectorcraft-cli.exe",RestoreDirectory=true}){
                if(d.ShowDialog(Shell)!=DialogResult.OK)return false;
                SetAiConverter(d.FileName);return true;
            }
        }
        internal string ConverterPath(){
            if(!File.Exists(_aiConfig))return null;
            var pair=File.ReadAllLines(_aiConfig);
            if(pair.Length!=2 || !IsAiConverter(pair[0]) || !File.Exists(pair[0]) ||
                !string.Equals(pair[1],Fingerprint(pair[0]),StringComparison.OrdinalIgnoreCase))return null;
            return pair[0];
        }
        // AI compatible con PDF incluye datos editables específicos de Illustrator.
        // Rechazar una salida PDF genérica aunque tenga la extensión correcta.
        internal static void VerifyAi(string path,bool classic){
            using(var f=File.OpenRead(path)){
                if(f.Length<100)throw new InvalidDataException(Idioma.T("Archivo AI incompleto."));
                byte[] chunk=new byte[65536];
                int read;string tail="";
                bool header=false,privateData=false,format=false;
                while((read=f.Read(chunk,0,chunk.Length))>0){
                    var section=tail+Encoding.ASCII.GetString(chunk,0,read);
                    if(!header){
                        if(!section.StartsWith(classic?"%!PS-Adobe-":"%PDF-",StringComparison.Ordinal))
                            throw new InvalidDataException(Idioma.T("Archivo AI incompleto."));
                        header=true;
                    }
                    privateData|=section.Contains(classic?"%AI5_BeginLayer":"/AIPrivateData");
                    format|=section.Contains(classic?"%AI5_FileFormat 3":"/Illustrator");
                    tail=section.Substring(Math.Max(0,section.Length-128));
                }
                if(!privateData || !format || !tail.TrimEnd().EndsWith("%%EOF",StringComparison.Ordinal))
                    throw new InvalidDataException(Idioma.T("Archivo AI incompleto."));
            }
        }
        static string SvgForAi(string xml){
            var doc=new XmlDocument{XmlResolver=null};
            using(var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))doc.Load(reader);
            // El indicador interno data-name="1" de Studio sería un nombre literal al convertir.
            foreach(XmlElement group in doc.GetElementsByTagName("g")){
                string label=group.GetAttribute("inkscape:label");
                if(label.Length>0)group.SetAttribute("data-name",label);
            }
            return doc.OuterXml;
        }
        string ConvertAi(string source,string dest){
            string converter=ConverterPath();
            if(converter==null)throw new InvalidOperationException(Idioma.T("Configura VectorCraft en Ajustes para exportar AI moderno."));
            var psi=new ProcessStartInfo(converter,"--safe-mode convert "+QuoteArg(source)+" "+QuoteArg(dest)+" --ai-version pdf"){
                WorkingDirectory=Path.GetDirectoryName(converter),UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            psi.EnvironmentVariables["VECTORCRAFT_NO_PREFS"]="1";
            using(var process=Process.Start(psi)){
                var errors=process.StandardError.ReadToEndAsync();
                var output=process.StandardOutput.ReadToEndAsync();
                if(!process.WaitForExit(120000)){
                    try{process.Kill();}catch(InvalidOperationException){}
                    throw new TimeoutException(Idioma.T("Se agotó el tiempo de exportación AI."));
                }
                string message=output.Result.Trim(),error=errors.Result.Trim();
                if(process.ExitCode!=0)throw new IOException(Idioma.T("No se pudo generar el AI.")+"\n"+error+" "+message);
                if(message.Contains("\"importWarnings\":[\"") || message.Contains("\"warnings\":[\""))
                    return message;
                return "";
            }
        }
        // Se convierte una instantánea de lo visible. No se sobrescribe un AI previo si falla la escritura.
        internal string WriteAi(string path,string visible,bool classic){
            string full=Path.GetFullPath(path);
            if(!string.Equals(Path.GetExtension(full),".ai",StringComparison.OrdinalIgnoreCase) ||
                string.Equals(full,_currentInputPath,StringComparison.OrdinalIgnoreCase) ||
                string.Equals(full,_projectPath,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("*.ai");
            string key=Guid.NewGuid().ToString("N");
            string tmp=Path.Combine(Path.GetDirectoryName(full),".vk-"+key+".ai");
            string svg=Path.Combine(_sessionTempDir,key+".svg");
            string warnings="";
            try{
                if(classic){
                    using(var drawing=SvgPreview.Read(svg,()=>false,visible))drawing.WriteClassicAi(tmp);
                }else{
                    File.WriteAllText(svg,SvgForAi(visible),new UTF8Encoding(false));
                    warnings=ConvertAi(svg,tmp);
                }
                VerifyAi(tmp,classic);
                if(File.Exists(full))File.Replace(tmp,full,null);
                else File.Move(tmp,full);
                return warnings;
            }finally{DeleteTemp(svg);DeleteTemp(tmp);}
        }
        void ExportAi(RoundState round,bool classic,string editable=null){
            if(!classic && ConverterPath()==null){
                var choice=MessageBox.Show(Shell,Idioma.T("Elige vectorcraft-cli.exe para AI moderno. También puedes exportar AI 7 clásico desde Archivo. ¿Buscar el conversor?"),
                    "VectorKai Studio",MessageBoxButtons.YesNo,MessageBoxIcon.Information);
                if(choice!=DialogResult.Yes || !ChooseConverter())return;
            }
            if(classic && _canvas.Vector.NeedsMatte() && MessageBox.Show(Shell,
                Idioma.T("AI 7 aproxima las transparencias sobre blanco. Para conservarlas usa AI moderno. ¿Continuar con AI 7?"),
                "VectorKai Studio",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            using(var d=new SaveFileDialog{
                Title=Idioma.T(classic?"Exportar AI 7 clásico…":"Exportar a Illustrator (.ai)…"),
                Filter=classic?"Illustrator 7 (*.ai)|*.ai":"Adobe Illustrator (*.ai)|*.ai",
                FileName=Path.GetFileNameWithoutExtension(_projectPath??_currentInputPath)+(editable!=null?"_texto.ai":classic?"_AI7.ai":".ai"),
                RestoreDirectory=true,DefaultExt="ai",AddExtension=true,OverwritePrompt=true}){
                if(d.ShowDialog(Shell)!=DialogResult.OK || _ready!=round)return;
                string path=d.FileName;
                string xml=editable??_canvas.Vector.VisibleSvg(round.SvgPath);
                string warnings="";Exception failure=null;
                using(var progress=new Form{Width=380,Height=118,BackColor=Theme.Panel,Text="VectorKai Studio",Font=Theme.Body,
                    FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
                    ControlBox=false,ShowInTaskbar=false,UseWaitCursor=true}){
                    progress.Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Theme.Text,Text=Idioma.T("Exportando a Illustrator…")});
                    progress.Controls.Add(new ProgressBar{Dock=DockStyle.Bottom,Height=6,Style=ProgressBarStyle.Marquee});
                    progress.Shown+=async delegate{
                        try{warnings=await Task.Run(()=>WriteAi(path,xml,classic));}
                        catch(Exception ex){failure=ex;}
                        finally{progress.Close();}
                    };
                    progress.ShowDialog(Shell);
                }
                if(failure!=null)throw failure;
                _status.Text="Guardado en "+Path.GetFileName(path);
                if(warnings.Length>0)MessageBox.Show(Shell,Idioma.T("Revisa la exportación AI.")+"\n"+warnings,
                    "VectorKai Studio",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
        }
    }
}