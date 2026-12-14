using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace KaiEngire_for_vector
{
    internal static class EngineInfo
    {
        internal const string Name="KaiEngire_for_vector";
        internal const string Version="0.1";
    }

    // Las rutas pertenecen a la escena. El motor no las copia ni las libera.
    internal class Primitive
    {
        internal GraphicsPath Path;
        internal Color Fill;
        internal Gradient Paint;
        internal float Stroke,Opacity=1;
        internal bool StrokeOnly;
        internal RectangleF Bounds,WorldBounds,PaintBounds;
        internal float[] World;
        internal Matrix Matrix(){
            return new Matrix(World[0],World[1],World[2],World[3],World[4],World[5]);
        }
        internal void Measure(){
            Bounds=Path.GetBounds();
            WorldBounds=Bounds;
            float padding=Stroke*.5f;
            if(World!=null){
                using(var m=Matrix())WorldBounds=Path.GetBounds(m);
                padding*=Math.Max(Math.Abs(World[0])+Math.Abs(World[2]),Math.Abs(World[1])+Math.Abs(World[3]));
            }
            PaintBounds=RectangleF.Inflate(WorldBounds,padding,padding);
        }
    }

    internal sealed class Renderer<T> where T:Primitive
    {
        readonly IList<T> _items;
        readonly SizeF _size;
        readonly List<int> _near=new List<int>();
        SpatialIndex _index;
        internal int LastCandidates {get;private set;}
        internal Renderer(IList<T> items,SizeF size){_items=items;_size=size;}
        internal void Refit(int index){if(_index!=null)_index.Update(index);}
        RectangleF Extent(int i){return _items[i].PaintBounds;}

        // En una vista general es más barato recorrer en orden que ordenar
        // miles de coincidencias. Al acercarse se recorre el índice por zonas.
        bool Query(RectangleF area,bool allowIndex){
            if(!allowIndex || _items.Count<256 || area.Width*area.Height>=_size.Width*_size.Height*.60f){
                LastCandidates=_items.Count;return false;
            }
            if(_index==null)_index=new SpatialIndex(_items.Count,Extent);
            _index.Query(area,_near);
            LastCandidates=_near.Count;
            return true;
        }
        internal void Draw(Graphics g,RectangleF dest,Func<int,bool> visible,bool outline,bool indexed=true){
            if(dest.Width<=0 || dest.Height<=0)return;
            var state=g.Save();
            try{
                g.SetClip(dest,CombineMode.Intersect);
                g.TranslateTransform(dest.X,dest.Y);
                float sx=dest.Width/_size.Width,sy=dest.Height/_size.Height;
                g.ScaleTransform(sx,sy);g.SmoothingMode=SmoothingMode.AntiAlias;
                var area=g.VisibleClipBounds;
                if(area.IsEmpty)return;
                area.Inflate(Math.Max(1,2/sx),Math.Max(1,2/sy));
                bool spatial=Query(area,indexed);
                using(var fill=new SolidBrush(Color.Black))
                using(var edge=new Pen(Color.Black){LineJoin=LineJoin.Round}){
                    for(int k=0;k<LastCandidates;k++){
                        int i=spatial?_near[k]:k;
                        var p=_items[i];
                        if(!area.IntersectsWith(p.PaintBounds) || !visible(i))continue;
                        var local=p.World==null?null:g.Save();
                        try{
                            if(local!=null)using(var matrix=p.Matrix())g.MultiplyTransform(matrix);
                            if(outline){
                                edge.Color=Color.FromArgb(26,26,27);edge.Width=1/sx;
                                g.DrawPath(edge,p.Path);
                            }else if(p.Paint!=null)p.Paint.Draw(g,p);
                            else{
                                fill.Color=Color.FromArgb((int)Math.Round(p.Opacity*255),p.Fill);
                                if(!p.StrokeOnly)g.FillPath(fill,p.Path);
                                if(p.Stroke>0){
                                    edge.Width=p.Stroke;edge.Color=fill.Color;g.DrawPath(edge,p.Path);
                                }
                            }
                        }finally{if(local!=null)g.Restore(local);}
                    }
                }
            }finally{g.Restore(state);}
        }

        internal int Hit(PointF point,float margin,Func<int,bool> selectable){
            margin=Math.Max(.001f,margin);
            var area=new RectangleF(point.X-margin,point.Y-margin,2*margin,2*margin);
            bool spatial=Query(area,true);
            using(var edge=new Pen(Color.Black)){
                for(int k=LastCandidates-1;k>=0;k--){
                    int i=spatial?_near[k]:k;
                    var p=_items[i];if(!area.IntersectsWith(p.PaintBounds) || !selectable(i))continue;
                    edge.Width=2*margin+p.Stroke;
                    if(p.World==null){
                        if((!p.StrokeOnly && p.Path.IsVisible(point)) || p.Path.IsOutlineVisible(point,edge))return i;
                    }else using(var path=(GraphicsPath)p.Path.Clone())using(var matrix=p.Matrix()){
                        path.Transform(matrix);
                        if((!p.StrokeOnly && path.IsVisible(point)) || path.IsOutlineVisible(point,edge))return i;
                    }
                }
            }
            return -1;
        }

        internal void ExportPng(string path,Func<int,bool> visible,int multiplier){
            double scale=multiplier==0?1600d/Math.Max(_size.Width,_size.Height):multiplier;
            int w=Math.Max(1,(int)Math.Round(_size.Width*scale)),h=Math.Max(1,(int)Math.Round(_size.Height*scale));
            if(w>8192 || h>8192 || (long)w*h>32000000)throw new ArgumentOutOfRangeException("PNG","8192 px · 32 MP");
            using(var image=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
                using(var g=Graphics.FromImage(image))Draw(g,new RectangleF(0,0,w,h),visible,false);
                image.Save(path,ImageFormat.Png);
            }
        }
    }
}
