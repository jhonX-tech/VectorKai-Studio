using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Xml;

namespace VectorKai.Ui
{
    internal sealed partial class SvgPreview
    {
        // Guardar únicamente los puntos movidos o los colores de una capa.
        // Las operaciones estructurales usan una instantánea comprimida por cambio.
        internal sealed class Change {
            internal byte[] Snapshot;
            internal string[] RemovedHidden;
            internal int Shape=-1,Group=-1;
            internal bool IsTransform;
            internal PathData OldPath,NewPath;
            internal float OldStroke,NewStroke;
            internal float[] From,To;
            internal int[] Indices;
            internal PointF[] Before,After;
            internal Color[] OldColors,NewColors;
        }
        internal sealed class Journal {
            internal readonly List<Change> Entries=new List<Change>();
            internal int Position;
            internal bool CanRedo {get{return Position<Entries.Count;}}
        }
        internal Journal History=new Journal();
        internal bool Edited {get{return History.Position>0;}}
        internal static string Hex(Color c){return "#"+(c.ToArgb()&0xffffff).ToString("X6");}
        internal bool Visible(int index) {
            return index>=0 && index<Count && (_shapes[index].Group==null || (!_shapes[index].Group.Locked && !Hidden.Contains(_shapes[index].Group.Id)));
        }
        internal int FirstShape(Layer group){return _shapes.FindIndex(s=>s.Group==group);}
        internal Layer GroupOf(int index){return index<0?null:_shapes[index].Group;}
        internal int Hit(PointF p,float margin) {
            return Engine.Hit(p,margin,Visible);
        }
        internal PathData Geometry(int index){
            var shape=_shapes[index];var d=shape.Path.PathData;
            if(shape.World!=null)using(var m=MatrixOf(shape.World))m.TransformPoints(d.Points);
            return d;
        }
        internal void SetGeometry(int index,PathData data) {
            var s=_shapes[index];
            var path=new GraphicsPath(data.Points,data.Types,FillMode.Alternate);
            if(s.World!=null)using(var m=MatrixOf(s.World)){m.Invert();path.Transform(m);}
            s.Path.Dispose();s.Path=path;Rebound(s);if(_renderer!=null)_renderer.Refit(index);
        }
        internal void Attach(Journal history) {
            History=history;
            if(History.Position>0)RestoreStructure();
            if(Edited)RefreshPalette();
        }
        static string ColorName(Color c) {
            float h=c.GetHue();
            if(c.GetBrightness()>.96f)return "Blanco";
            if(c.GetBrightness()<.11f)return "Negro";
            if(c.GetSaturation()<.12f)return "Gris";
            if(h<14 || h>345)return "Rojo";
            if(h<38)return "Naranja";
            if(h<68)return "Amarillo";
            if(h<160)return "Verde";
            if(h<195)return "Turquesa";
            if(h<255)return "Azul";
            if(h<310)return "Violeta";
            return "Rosa";
        }
        private void Apply(Change change,bool forward) {
            if(change.IsTransform){
                TransformTo(change.Shape,forward?change.To:change.From);return;
            }
            if(change.Shape>=0) {
                if(change.NewStroke>0){
                    var shape=_shapes[change.Shape];
                    shape.Stroke=forward?change.NewStroke:change.OldStroke;
                    Rebound(shape);
                    if(_renderer!=null)_renderer.Refit(change.Shape);
                    return;
                }
                if(change.NewPath!=null){
                    SetGeometry(change.Shape,forward?change.NewPath:change.OldPath);
                    _shapes[change.Shape].Edits+=forward?1:-1;
                    return;
                }
                var data=Geometry(change.Shape);
                var pts=forward?change.After:change.Before;
                for(int i=0;i<pts.Length;i++)data.Points[change.Indices[i]]=pts[i];
                SetGeometry(change.Shape,data);
                _shapes[change.Shape].Edits+=forward?1:-1;
                return;
            }
            var layer=Layers[change.Group];
            layer.Changes+=forward?1:-1;
            var colors=forward?change.NewColors:change.OldColors;
            layer.Colors=colors;
            layer.First=colors[0];layer.Last=colors[colors.Length-1];
            layer.Hex=layer.Changes==0?layer.SourceHex:Hex(layer.First);
            layer.Name=layer.SourceName;
            int label=layer.Name.IndexOf(" (#",StringComparison.Ordinal);
            if(!layer.Custom && layer.Changes!=0 && label>=0){
                int sep=layer.Name.IndexOf(" - ",StringComparison.Ordinal);
                layer.Name=layer.Name.Substring(0,sep>=0?sep:label)+" - "+ColorName(layer.First)+" ("+layer.Hex+")";
            }
            foreach(var s in _shapes)if(s.Group==layer) {
                s.Fill=layer.Changes==0?s.SourceFill:layer.First;
                if(s.Paint!=null)for(int k=0;k<colors.Length;k++)s.Paint.Stops[k]=colors[k];
            }
        }
        private void RefreshPalette() {
            var seen=new HashSet<int>();
            Palette.Clear();
            foreach(var s in _shapes) {
                if(s.Paint!=null){
                    foreach(var c in s.Paint.Stops)if(c.A>0 && seen.Add(c.ToArgb()))Palette.Add(c);
                } else if(seen.Add(s.Fill.ToArgb()))Palette.Add(s.Fill);
            }
        }
        internal bool Step(bool redo) {
            if(redo?!History.CanRedo:!Edited)return false;
            int index=redo?History.Position++:--History.Position;
            var change=History.Entries[index];
            if(change.Snapshot!=null){
                RestoreStructure();
                if(redo)Hidden.ExceptWith(change.RemovedHidden);
                else Hidden.UnionWith(change.RemovedHidden);
                var ids=new HashSet<string>();
                foreach(var layer in Layers)ids.Add(layer.Id);
                Hidden.IntersectWith(ids);
            }else Apply(change,redo);
            if(change.Group>=0)RefreshPalette();
            return true;
        }
        private void Commit(Change change) {
            if(History.CanRedo)History.Entries.RemoveRange(History.Position,History.Entries.Count-History.Position);
            History.Entries.Add(change);
            Step(true);
        }
        internal bool Recolor(Layer layer,Color[] colors) {
            int index=Layers.IndexOf(layer);
            if(index<0 || layer.Mixed || layer.Locked || colors.Length!=layer.Colors.Length)return false;
            bool changed=false;
            var next=new Color[colors.Length];
            for(int i=0;i<colors.Length;i++){
                next[i]=Color.FromArgb(layer.Colors[i].A,colors[i]);
                changed|=next[i].ToArgb()!=layer.Colors[i].ToArgb();
            }
            if(!changed)return false;
            Commit(new Change{Group=index,OldColors=layer.Colors,NewColors=next});
            return true;
        }
        internal bool CommitMove(int index,int[] indices,PointF[] before,PointF[] after){
            if(indices.Length==0 || before[0]==after[0])return false;
            Commit(new Change{Shape=index,Indices=indices,Before=before,After=after});
            return true;
        }

        static void PointText(StringBuilder b,PointF p) {
            b.Append(p.X.ToString("0.#####",CultureInfo.InvariantCulture)).Append(' ')
             .Append(p.Y.ToString("0.#####",CultureInfo.InvariantCulture));
        }
        static string PathText(PathData data) {
            var b=new StringBuilder();
            for(int i=0;i<data.Points.Length;i++){
                int type=data.Types[i]&7;
                if(type==3) {
                    b.Append('C');PointText(b,data.Points[i++]);b.Append(' ');
                    PointText(b,data.Points[i++]);b.Append(' ');
                } else b.Append(type==0?'M':'L');
                PointText(b,data.Points[i]);
                if((data.Types[i]&128)!=0)b.Append('Z');
            }
            return b.ToString();
        }
        private void WriteChanges(XmlDocument doc) {
            var elements=new List<XmlElement>();
            var defs=new Dictionary<string,XmlElement>();
            foreach(XmlElement el in doc.GetElementsByTagName("*")){
                switch(el.LocalName){
                    case "linearGradient":case "radialGradient":defs.Add(el.GetAttribute("id"),el);break;
                    case "path":case "rect":case "polygon":case "circle":case "ellipse":elements.Add(el);break;
                }
            }
            if(elements.Count!=Count)throw new InvalidOperationException("El SVG de esta versión cambió.");
            for(int i=0;i<Count;i++){
                var s=_shapes[i];
                var el=elements[i];
                if(s.Edits>0){
                    // Conservar las primitivas nativas hasta que se mueva un nodo.
                    if(el.LocalName!="path"){
                        var path=doc.CreateElement("path",el.NamespaceURI);
                        foreach(string key in new[]{"id","fill","stroke","stroke-width","stroke-linejoin","opacity"})
                            if(el.HasAttribute(key))path.SetAttribute(key,el.GetAttribute(key));
                        el.ParentNode.ReplaceChild(path,el);el=path;
                    }
                    el.SetAttribute("fill-rule","evenodd");
                    el.SetAttribute("d",PathText(s.Path.PathData));
                }
                if(s.World!=null){
                    var prior=el.GetAttribute("transform");
                    ReadMatrix(ref prior);
                    el.SetAttribute("transform",MatrixText(s.World)+(string.IsNullOrEmpty(prior)?"":" "+prior));
                }
                if(s.StrokeOnly)el.SetAttribute("stroke-width",Coord(s.Stroke));
                var group=s.Group;
                if(group==null || group.Changes==0)continue;
                var parent=(XmlElement)el.ParentNode;
                parent.SetAttribute("data-color",group.Hex);
                parent.SetAttribute("inkscape:label",group.Name);
                if(s.Paint==null){
                    if(!s.StrokeOnly)el.SetAttribute("fill",Hex(s.Fill));
                    if(el.HasAttribute("stroke"))el.SetAttribute("stroke",Hex(s.Fill));
                }else{
                    int k=0;
                    foreach(XmlElement stop in defs[s.Paint.Id].GetElementsByTagName("stop"))
                        stop.SetAttribute("stop-color",Hex(s.Paint.Stops[k++]));
                }
            }
        }
    }
}
