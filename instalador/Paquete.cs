using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:AssemblyTitle("Asistente de VectorKai Studio")]
[assembly:AssemblyProduct("VectorKai Studio Beta 0.4.2")]
[assembly:AssemblyCompany("jhonX-tech")]
[assembly:AssemblyVersion("0.4.2.0")]
[assembly:AssemblyFileVersion("0.4.2.0")]

namespace VectorKai.Ui
{
    internal sealed class Paquete
    {
        // Nombre estable de la carpeta y de los accesos para los parches 0.4.x.
        public const string Nombre="VectorKai Studio Beta 0.4";
        const string Registro=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\VectorKaiStudioBeta04";
        const string Quitar="Desinstalar.exe";
        public readonly string Carpeta;
        public string Programa { get {return Path.Combine(Carpeta,"VectorKai.exe");} }
        readonly bool prueba;
        readonly string[] accesos;
        public Paquete(string laboratorio=null)
        {
            prueba=laboratorio!=null;
            Carpeta=Path.Combine(laboratorio ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs",Nombre);
            accesos=new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.DesktopDirectory}
                .Select(f=>Path.Combine(prueba?Path.Combine(laboratorio,f.ToString()):Environment.GetFolderPath(f),Nombre+".lnk")).ToArray();
        }

        static byte[] Hash(Stream s){using(var h=SHA256.Create())return h.ComputeHash(s);}
        static byte[] Hash(string file){using(var s=File.OpenRead(file))return Hash(s);}
        static void Normal(string ruta)
        {
            if((Directory.Exists(ruta)||File.Exists(ruta)) && (File.GetAttributes(ruta)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Se encontró un enlace en la ruta de instalación. Se conserva sin cambios.");
        }
        string Ruta(string nombre)
        {
            string path=Path.GetFullPath(Path.Combine(Carpeta,nombre));
            if(!path.StartsWith(Carpeta+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) ||
                nombre.Contains(":") || Path.IsPathRooted(nombre))throw new InvalidDataException("Nombre de archivo inválido.");
            for(string p=path;p!=Carpeta;p=Path.GetDirectoryName(p)){
                if(p==null)throw new InvalidDataException();
                Normal(p);
            }
            Normal(Carpeta);
            return path;
        }
        static ZipArchive Archivos(){
            return new ZipArchive(typeof(Paquete).Assembly.GetManifestResourceStream("VectorKai.Package"),ZipArchiveMode.Read);
        }
        static dynamic Shell(){return Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));}
        void CrearAcceso(string ruta)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta));
            if(File.Exists(ruta))throw new IOException("Ya existe el acceso "+ruta);
            dynamic link=Shell().CreateShortcut(ruta);
            link.TargetPath=Programa;
            link.WorkingDirectory=Carpeta;
            link.Description=Nombre+" · "+StudioMark.Name;
            link.IconLocation=Programa+",0";
            link.Save();
        }
        void Registrar(){
            using(var key=Registry.CurrentUser.CreateSubKey(Registro)){
                key.SetValue("DisplayName",Nombre);
                key.SetValue("DisplayVersion","0.4.2");
                key.SetValue("Publisher",StudioMark.Name);
                key.SetValue("InstallLocation",Carpeta);
                key.SetValue("DisplayIcon","\""+Programa+"\",0");
                key.SetValue("NoModify",1);
                key.SetValue("NoRepair",1);
                key.SetValue("UninstallString","\""+Ruta(Quitar)+"\" /quitar");
            }
        }
        public void Instalar(bool inicio,bool escritorio,Action<int,string> paso)
        {
            var nuevos=new List<string>();
            bool registro=false;
            if(!prueba)using(var k=Registry.CurrentUser.OpenSubKey(Registro)){
                if(k!=null)throw new IOException("La beta 0.4 ya está instalada. Para reinstalarla, quítala desde Aplicaciones instaladas.");
            }
            using(var zip=Archivos()){
                var nombres=zip.Entries.Select(e=>e.FullName).Concat(new[]{Quitar}).ToArray();
                foreach(string name in nombres)
                    if(File.Exists(Ruta(name)))throw new IOException("Ya existe "+name+". No se sobrescribirá. Revisa la carpeta de destino.");
                try{
                    int i=0;
                    foreach(var entry in zip.Entries){
                        string file=Ruta(entry.FullName);
                        paso(++i*80/zip.Entries.Count,entry.Name);
                        Directory.CreateDirectory(Path.GetDirectoryName(file));
                        using(var input=entry.Open())
                        using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write)){
                            nuevos.Add(file); input.CopyTo(output);
                        }
                        using(var input=entry.Open())
                            if(!Hash(input).SequenceEqual(Hash(file)))throw new InvalidDataException(entry.Name);
                    }
                    paso(85,"Preparando la desinstalación");
                    string copia=Ruta(Quitar);
                    File.Copy(Application.ExecutablePath,copia,false);nuevos.Add(copia);
                    if(!Hash(copia).SequenceEqual(Hash(Application.ExecutablePath)))throw new InvalidDataException(Quitar);
                    paso(92,"Creando accesos");
                    for(int j=0;j<accesos.Length;j++)if(j==0?inicio:escritorio){
                        CrearAcceso(accesos[j]);nuevos.Add(accesos[j]);
                    }
                    if(!prueba){registro=true;Registrar();}
                    paso(100,"Instalación completa");
                }catch{
                    if(registro)Registry.CurrentUser.DeleteSubKey(Registro,false);
                    nuevos.Reverse();
                    foreach(string file in nuevos)try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
                    LimpiarCarpetas(nombres);throw;
                }
            }
        }
        void LimpiarCarpetas(IEnumerable<string> nombres)
        {
            foreach(string dir in nombres.Select(n=>Path.GetDirectoryName(Ruta(n))).Distinct().OrderByDescending(d=>d.Length)){
                if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
            }
        }
        public void Desinstalar()
        {
            string copia=Ruta(Quitar);
            if(!File.Exists(copia)||!Hash(copia).SequenceEqual(Hash(Application.ExecutablePath)))
                throw new IOException("El asistente no corresponde a esta instalación.");
            using(var zip=Archivos()){
                var borrar=new List<string>();
                foreach(var entry in zip.Entries){
                    string file=Ruta(entry.FullName);
                    if(!File.Exists(file))continue;
                    using(var input=entry.Open())
                    using(var f=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))
                        if(Hash(input).SequenceEqual(Hash(f)))borrar.Add(file);
                }
                foreach(string file in borrar)File.Delete(file);
                foreach(string ruta in accesos)if(File.Exists(ruta)){
                    dynamic link=Shell().CreateShortcut(ruta);
                    if(String.Equals((string)link.TargetPath,Programa,StringComparison.OrdinalIgnoreCase))File.Delete(ruta);
                }
                if(!prueba)Registry.CurrentUser.DeleteSubKey(Registro,false);
                File.Delete(copia);
                LimpiarCarpetas(zip.Entries.Select(e=>e.FullName));
            }
        }
        public void Probar(){
            if(!prueba)throw new InvalidOperationException();
            Instalar(true,true,delegate{});
            if(!File.Exists(Programa)||accesos.Any(a=>!File.Exists(a)))throw new IOException("Faltan accesos.");
            foreach(var nombre in new[]{"LICENSE-MIT","LICENSE-APACHE","THIRD-PARTY-NOTICES.txt"})
                if(new FileInfo(Ruta(nombre)).Length==0)throw new IOException("Licencia vacía: "+nombre);
            bool rechazo=false;
            try{Instalar(true,true,delegate{});}catch(IOException){rechazo=true;}
            if(!rechazo)throw new IOException("Se permitió sobrescribir.");
            string doc=Ruta("trabajo.vkp"),editado=Ruta("LEEME.txt");
            File.WriteAllText(doc,"mío");File.AppendAllText(editado,"mis notas");
            Desinstalar();
            if(File.Exists(Programa)||accesos.Any(File.Exists)||File.ReadAllText(doc)!="mío"||!File.ReadAllText(editado).EndsWith("mis notas"))
                throw new IOException("Desinstalación incompleta.");
            File.Delete(doc);File.Delete(editado);
            Directory.Delete(Carpeta,false);
            Instalar(false,false,delegate{});
            if(accesos.Any(File.Exists))throw new IOException("Accesos no solicitados.");
            Desinstalar();
            if(Directory.Exists(Carpeta))throw new IOException("Quedaron archivos inesperados.");
        }

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            bool test=args.Length==1&&args[0]=="--probar";
            try{
                if(test){
                    string dir=Path.Combine(Path.GetTempPath(),"VectorKaiQA-"+Guid.NewGuid().ToString("N"));
                    var qa=new Paquete(dir);
                    qa.Probar();
                    using(var ventana=new Asistente(new Paquete()))ventana.Capturas();
                    foreach(string sub in Directory.GetDirectories(dir))
                        if(!Directory.EnumerateFileSystemEntries(sub).Any())Directory.Delete(sub,false);
                    if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
                    return 0;
                }
                var paquete=new Paquete();
                if(args.Length==1 && args[0]=="/quitar"){
                    if(String.Equals(Application.ExecutablePath,paquete.Ruta(Quitar),StringComparison.OrdinalIgnoreCase)){
                        // El diálogo se muestra desde una copia temporal para poder retirar el original.
                        string temp=Path.Combine(Path.GetTempPath(),"VectorKai-"+Guid.NewGuid().ToString("N")+".exe");
                        File.Copy(Application.ExecutablePath,temp,false);
                        Process.Start(new ProcessStartInfo(temp,"/quitar"){UseShellExecute=false,WorkingDirectory=Path.GetTempPath()});
                        return 0;
                    }
                    if(MessageBox.Show("¿Quitar "+Nombre+" y sus accesos? Se conservarán tus proyectos, archivos modificados y preferencias.",
                        Nombre,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return 0;
                    paquete.Desinstalar();
                    MessageBox.Show("Se quitó "+Nombre+".",Nombre);
                }else if(args.Length==0)Application.Run(new Asistente(paquete));
                else return 2;
                return 0;
            }catch(Exception ex){
                if(test)File.WriteAllText("instalador-error.log",ex.ToString());
                else MessageBox.Show(ex.Message,Nombre,MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}