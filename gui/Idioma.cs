using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    // El idioma solo afecta a la interfaz. La CLI, el SVG y los nombres de
    // archivo siguen usando el contrato original del motor.
    internal static class Idioma
    {
        internal static readonly string[] Names={"Español","English","简体中文","日本語"};
        static readonly string[] Codes={"es","en","zh-Hans","ja"};
        static readonly Dictionary<string,string[]> Table=new Dictionary<string,string[]>();
        internal static int Index {get;private set;}
        static string _file;
        internal static readonly string Guide;
        static Idioma(){
            using(var input=typeof(Idioma).Assembly.GetManifestResourceStream("VectorKai.Idiomas"))
            using(var reader=new StreamReader(input,Encoding.UTF8)){
                string line;
                while((line=reader.ReadLine())!=null){
                    if(line.Length==0)continue;
                    var fields=line.Replace("\\n","\n").Split('\t');
                    if(fields.Length!=4 || Array.Exists(fields,string.IsNullOrEmpty))throw new InvalidDataException("Idiomas.tsv");
                    if(fields[0].StartsWith("Abre o arrastra"))Guide=fields[0];
                    Table.Add(fields[0],fields);
                }
            }
        }
        internal static void Load(string folder){
            _file=Path.Combine(folder,"idioma.txt");Index=0;
            try{if(File.Exists(_file))Index=Math.Max(0,Array.IndexOf(Codes,File.ReadAllText(_file).Trim()));}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal static bool Choose(int id) {
            if(id<0 || id>=Names.Length)return false;
            Index=id;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(_file));
                File.WriteAllText(_file,Codes[id],new UTF8Encoding(false));
                return true;
            } catch(IOException){}catch(UnauthorizedAccessException){}
            return false;
        }
        internal static string T(string key){
            string[] words;
            return Index>0 && key!=null && Table.TryGetValue(key,out words)?words[Index]:key;
        }
        internal static string Format(string key,params object[] args){return string.Format(T(key),args);}
        static readonly Regex Words=new Regex(@"[\p{L}]+");
        internal static string Layer(string name){
            name=name.Replace("Triangulo","Triángulo").Replace("Rectangulo","Rectángulo").Replace("Marron","Marrón");
            if(Index==0)return name;
            if(name.Contains("Gris Oscuro"))name=name.Replace("Gris Oscuro",T("Gris Oscuro"));
            return Words.Replace(name,m=>T(m.Value));
        }
        static readonly Regex Count=new Regex(@"^(\d+) (colores|color|puntos|formas|ocultas|degradados?|ejemplos?)$");
        static readonly Regex Span=new Regex(@"^(Versiones|Versión|Detalles|Parada|Umbral|Hasta)( +)(.*)$");
        static readonly Regex Summary=new Regex(@"^Paleta    (.+)\nSimplificar    (.+)$");
        static readonly Regex Separate=new Regex(@"( +· +)");
        static readonly Regex Visible=new Regex(@"^(\d+) de (\d+) visibles$");
        static readonly Regex Subset=new Regex(@"^Se exportarán (\d+) de (\d+) capas\. El original se conserva\.$");
        internal static string Display(string text){
            if(Index==0 || string.IsNullOrEmpty(text))return text;
            string[] row;
            if(Table.TryGetValue(text,out row))return row[Index];
            foreach(var prefix in new[]{"Guardado en","Vectorizando","Boceto ·","Se conserva la versión anterior.","Archivo guardado.","No se guardó el ejemplo."}){
                if(!text.StartsWith(prefix+" ",StringComparison.Ordinal))continue;
                string rest=text.Substring(prefix.Length+1);
                if(prefix=="Boceto ·")return T("Boceto")+" · "+rest;
                return T(prefix)+" "+(prefix.EndsWith(".")?Display(rest):rest);
            }
            var m=Visible.Match(text);
            if(m.Success)return Format("{0} de {1} visibles",m.Groups[1].Value,m.Groups[2].Value);
            m=Subset.Match(text);
            if(m.Success)return Format("Se exportarán {0} de {1} capas. El original se conserva.",m.Groups[1].Value,m.Groups[2].Value);
            m=Summary.Match(text);
            if(m.Success)return T("Paleta")+"    "+Display(m.Groups[1].Value)+"\n"+T("Simplificar")+"    "+m.Groups[2].Value;
            if(text.Contains(" · ")){
                var parts=Separate.Split(text);
                for(int i=0;i<parts.Length;i+=2)parts[i]=Display(parts[i]);
                return string.Concat(parts);
            }
            m=Count.Match(text);
            if(m.Success)return m.Groups[1].Value+" "+T(m.Groups[2].Value);
            m=Span.Match(text);
            if(m.Success)return T(m.Groups[1].Value)+m.Groups[2].Value+Display(m.Groups[3].Value);
            return text;
        }
        internal static void Refresh(Control root) {
            var label=root as LocalLabel;
            if(label!=null)label.RefreshLanguage();
            foreach(Control child in root.Controls)Refresh(child);
            root.Invalidate();
        }
        internal static void Menu(ToolStripItemCollection items){
            foreach(ToolStripItem item in items){
                if(item is ToolStripSeparator || item.Tag is int)continue;
                if(item.Name.Length==0)item.Name=item.Text;
                item.Text=T(item.Name);
                var node=item as ToolStripMenuItem;
                if(node!=null && node.HasDropDownItems)Menu(node.DropDownItems);
            }
        }
    }

    internal sealed class LocalLabel : Label
    {
        internal string Source;
        public override string Text {
            get{return base.Text;}
            set{Source=value;base.Text=Idioma.Display(value);}
        }
        internal void RefreshLanguage(){base.Text=Idioma.Display(Source);}
    }

    public partial class MainShell
    {
        internal event Action LanguageChanged;
        internal event Action CloseImageRequested;
        readonly ToolStripMenuItem[] _languages=new ToolStripMenuItem[4];
        readonly ContextMenuStrip _languageMenu=Theme.NewMenu();
        FlatButton _language;
        ToolStripMenuItem _closeImage;

        internal void ChangeLanguage(int id) {
            bool saved=Idioma.Choose(id);
            UpdateLanguage();
            if(!saved)MessageBox.Show(this,Idioma.T("No se pudo guardar el idioma."),"VectorKai");
        }
        internal void UpdateLanguage(){
            _language.Text=Idioma.Names[Idioma.Index];PlaceProduction();
            for(int i=0;i<_languages.Length;i++){
                _languages[i].Checked=i==Idioma.Index;
                ((ToolStripMenuItem)_languageMenu.Items[i]).Checked=i==Idioma.Index;
            }
            Idioma.Menu(MainMenuStrip.Items);
            Idioma.Menu(_save.Menu.Items);
            foreach(ToolStripItem item in _rounds.Items){
                var captions=item.Name.Split('\n');
                item.Text=Idioma.Display(captions[0])+"    "+Idioma.Display(captions[1]);
            }
            if(LanguageChanged!=null)LanguageChanged();
            Idioma.Refresh(this);
        }
        void LanguageOptions(ToolStripMenuItem settings){
            var languages=new ToolStripMenuItem("Idioma");
            _languageMenu.ShowCheckMargin=true;
            for(int i=0;i<Idioma.Names.Length;i++){
                int index=i;
                var option=new ToolStripMenuItem(Idioma.Names[i],null,delegate{ChangeLanguage(index);}){Tag=i};
                _languages[i]=option;
                _languageMenu.Items.Add(new ToolStripMenuItem(Idioma.Names[i],null,delegate{ChangeLanguage(index);}));
                languages.DropDownItems.Add(option);
            }
            settings.DropDownItems.Add(languages);
            settings.DropDownItems.Add(new ToolStripSeparator());
        }
        void LanguagePopup(){
            // WinForms sigue usando el menú después de Closed, hasta entregar el clic.
            _languageMenu.Show(_language,0,_language.Height);
        }
        internal bool HasPendingEdits(){
            foreach(ToolStripItem item in _rounds.Items){
                var r=item.Tag as RoundState;
                if(r!=null && (r.PendingVersion || r.Latest!=r.LastSaved || !r.Hidden.SetEquals(r.SavedHidden)))return true;
            }
            return false;
        }
        internal void ReturnHome(){
            if(_workspace!=null){
                _canvasHost.Controls.Remove(_workspace);
                _workspace=null;
            }
            ShowTab(0);ClearRounds();SetState(false,false,false);
            Status.Text="";Text="VectorKai "+Release;ShowHome(true);
        }
        void AskClose(){if(_workspace!=null && CloseImageRequested!=null)CloseImageRequested();}
    }
}