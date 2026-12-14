using System;
using System.Collections.Generic;
using System.Drawing;

namespace KaiEngire_for_vector
{
    // Jerarquía de rectángulos. Las hojas contienen índices del orden original
    // de dibujo. Una edición local sólo recalcula la hoja y sus antecesores.
    internal sealed class SpatialIndex
    {
        sealed class Node {
            internal RectangleF Box;
            internal Node Parent,Left,Right;
            internal int Start,End;
        }
        readonly Func<int,RectangleF> _bounds;
        readonly Node _root;
        readonly Node[] _leaves;
        readonly int[] _order;
        internal SpatialIndex(int count,Func<int,RectangleF> bounds){
            _bounds=bounds;_leaves=new Node[count];_order=new int[count];
            for(int i=0;i<count;i++)_order[i]=i;
            _root=Build(0,count,null);
        }
        RectangleF Measure(int start,int end){
            var b=_bounds(_order[start]);
            for(int i=start+1;i<end;i++)b=RectangleF.Union(b,_bounds(_order[i]));
            return b;
        }
        Node Build(int start,int end,Node parent){
            var node=new Node{Parent=parent,Box=Measure(start,end),Start=start,End=end};
            if(end-start<=12){
                for(int i=start;i<end;i++)_leaves[_order[i]]=node;
                return node;
            }
            bool x=node.Box.Width>=node.Box.Height;
            float pivot=x?node.Box.Left+node.Box.Width*.5f:node.Box.Top+node.Box.Height*.5f;
            int mid=start;
            for(int i=start;i<end;i++){
                var r=_bounds(_order[i]);
                if((x?r.Left+r.Width*.5f:r.Top+r.Height*.5f)>=pivot)continue;
                int swap=_order[i];_order[i]=_order[mid];_order[mid++]=swap;
            }
            // Evitar ramas profundas en capas de fondo y trazos concéntricos.
            if(Math.Min(mid-start,end-mid)<(end-start)/6)mid=(start+end)/2;
            node.Left=Build(start,mid,node);node.Right=Build(mid,end,node);
            return node;
        }
        internal void Update(int index){
            var leaf=_leaves[index];
            leaf.Box=Measure(leaf.Start,leaf.End);
            for(var parent=leaf.Parent;parent!=null;parent=parent.Parent)
                parent.Box=RectangleF.Union(parent.Left.Box,parent.Right.Box);
        }
        void Collect(Node node,RectangleF region,List<int> items){
            if(!node.Box.IntersectsWith(region))return;
            if(node.Left!=null){
                Collect(node.Left,region,items);Collect(node.Right,region,items);
            }else for(int i=node.Start;i<node.End;i++){
                int index=_order[i];if(_bounds(index).IntersectsWith(region))items.Add(index);
            }
        }
        internal void Query(RectangleF region,List<int> result){
            result.Clear();Collect(_root,region,result);result.Sort();
        }
    }
}
