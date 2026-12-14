// Los índices de las piezas se consultan con "listar" sobre la salida del motor.
// Entrena con etiquetas locales y medidas normalizadas. No incorpora el SVG.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        static string Ratio(float value){return value.ToString("R",CultureInfo.InvariantCulture);}
        static void Main(string[] args){
            if(args.Length!=2)throw new ArgumentException("listar archivo.svg | ejemplos.tsv modelo.vkm");
            if(args[0]=="listar"){
                using(var drawing=Read(args[1],()=>false)){
                    var items=drawing.ReadPieces(new XmlDocument{XmlResolver=null},()=>false);
                    if(items==null)throw new InvalidDataException("SVG");
                    for(int i=0;i<items.Count;i++){
                        var p=items[i];Console.WriteLine("{0}\t{1}\t{2}",i,Hex(p.Color),p.Box);
                    }
                }
                return;
            }
            var model=new StringBuilder("VK-LAYERS-1\n");
            int symbols=0,labels=0,sheets=0;
            var inputs=new Dictionary<string,List<string[]>>();
            foreach(string line in File.ReadAllLines(args[0])){
                if(string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))continue;
                var fields=line.Split('\t');
                if(fields.Length!=4 || fields[2].Length>96 || string.IsNullOrWhiteSpace(fields[2]) ||
                    Array.IndexOf(new[]{"object","text","art"},fields[1])<0)throw new InvalidDataException(line);
                string path=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])),fields[0]);
                if(!inputs.ContainsKey(path))inputs.Add(path,new List<string[]>());
                inputs[path].Add(fields);
            }
            foreach(var input in inputs)using(var drawing=Read(input.Key,()=>false)){
                var items=drawing.ReadPieces(new XmlDocument{XmlResolver=null},()=>false);
                if(items==null)throw new InvalidDataException(input.Key);
                var seen=new HashSet<int>();model.AppendLine("*");sheets++;
                foreach(var fields in input.Value){
                    labels++;model.AppendLine(fields[1]+"\t"+XmlConvert.VerifyXmlChars(fields[2]));
                    foreach(string number in fields[3].Split(',')){
                        int i=int.Parse(number);
                        if(!seen.Add(i))throw new InvalidDataException("Pieza repetida "+number);
                        var p=items[i];var bits=Signature(p);var b=p.Box;
                        if(bits==null)throw new InvalidDataException("Contorno incompatible "+number);
                        model.AppendLine(string.Join("\t",Ratio(b.Left/drawing.Width),Ratio(b.Top/drawing.Height),
                            Ratio(b.Width/drawing.Width),Ratio(b.Height/drawing.Height),Hex(p.Color),Convert.ToBase64String(bits)));
                        symbols++;
                    }
                }
                if(seen.Count<3 || input.Value.Count<2)throw new InvalidDataException("Se requieren tres piezas y dos etiquetas por diseño.");
            }
            if(symbols==0 || symbols+labels+sheets>3000 || Encoding.UTF8.GetByteCount(model.ToString())>512000)
                throw new InvalidDataException("Tamaño del modelo no válido");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1])));
            File.WriteAllText(args[1],model.ToString(),new UTF8Encoding(false));
            Console.WriteLine("{0} diseños, {1} etiquetas y {2} siluetas",sheets,labels,symbols);
        }
    }
}