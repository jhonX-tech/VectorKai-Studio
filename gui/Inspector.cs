using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal sealed class SwatchBar : DarkControl
    {
        List<Color> _colors;
        public event Action<string> Pick;
        public SwatchBar() {Height=33;Cursor=Cursors.Hand;AccessibleName="Paleta · Copiar un color";}
        public void Set(List<Color> colors){_colors=colors;Invalidate();}
        int Slots {get{return Math.Max(1,Math.Min(_colors.Count,Math.Max(1,Width/28)));}}
        int Cell {get{return Math.Min(39,Width/Slots);}}
        static string Hex(Color color) {return "#"+(color.ToArgb() & 0xffffff).ToString("X6");}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;PaintBack(g);
            if(_colors==null || _colors.Count==0)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int w=Cell;
            for(int i=0;i<Slots;i++){
                bool more=i==Slots-1 && Slots<_colors.Count;
                int side=Math.Max(12,Math.Min(30,w-6));
                var rect=new Rectangle(i*w,(Height-side)/2,side,side);
                if(more)rect.Width+=4;
                using(var path=Gfx.RoundRect(rect,6))
                using(var fill=new SolidBrush(more?Theme.Selected:_colors[i]))g.FillPath(fill,path);
                if(more)Gfx.Text(g,"+"+(_colors.Count-i),Theme.Small,rect,Theme.Text,TextFormatFlags.HorizontalCenter);
            }
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if(_colors==null || _colors.Count==0 || Cell==0)return;
            int index=e.X/Cell;
            if(index>=Slots)return;
            if(index==Slots-1 && Slots<_colors.Count){
                var menu=Theme.TransientMenu(this);
                for(int i=index;i<_colors.Count;i++){
                    string hex=Hex(_colors[i]);
                    var item=menu.Items.Add(hex,null,delegate {if(Pick!=null)Pick(hex);});
                    item.ForeColor=_colors[i];
                }
                menu.Show(this,e.Location);
            } else if(Pick!=null)Pick(Hex(_colors[index]));
        }
    }

    internal sealed class LayerPane : Panel
    {
        internal readonly FlatButton EditLetters=new FlatButton("Editor de texto",false){Dock=DockStyle.Top,Height=38,IconName="type",Font=Theme.BodyBold};
        internal string SelectedId { get {var ids=_items.Selection();return ids.Length==1?ids[0]:null;} }
        internal readonly FlatButton Review=new FlatButton("Revisar texto",false){Dock=DockStyle.Top,Visible=false,Height=38,Font=Theme.BodyBold};
        private readonly Rows _items=new Rows {Dock=DockStyle.Fill};
        private readonly FlatButton _all=new FlatButton("Mostrar todas",false){Ghost=true,Width=112,Height=34,Font=Theme.Body};
        private readonly Label _summary=new LocalLabel {Font=Theme.BodyBold,ForeColor=Theme.Text,TextAlign=ContentAlignment.MiddleLeft};
        private readonly Label _notice=new LocalLabel {Dock=DockStyle.Bottom,Height=52,Font=Theme.Small,ForeColor=Theme.Muted,TextAlign=ContentAlignment.MiddleLeft};
        private SvgPreview _svg;
        internal event Action<string> CopyColor;
        internal event Action Changed;
        internal event Action<SvgPreview.Layer> ColorRequested,NodesRequested;
        internal void Highlight(SvgPreview.Layer layer){_items.Highlight(layer);}

        public LayerPane()
        {
            BackColor=Theme.Panel;Padding=new Padding(20,0,18,0);
            var bar=new Panel{Dock=DockStyle.Top,Height=57};
            bar.Controls.AddRange(new Control[]{_summary,_all});
            bar.Resize+=delegate{_all.Location=new Point(bar.Width-_all.Width,11);_summary.SetBounds(0,0,Math.Max(1,_all.Left),56);};
            _all.Click+=delegate { ShowAll(); };
            _items.Activate+=Toggle;
            _items.EditColor+=delegate(SvgPreview.Layer layer){if(ColorRequested!=null)ColorRequested(layer);};
            _items.EditNodes+=delegate(SvgPreview.Layer layer){if(NodesRequested!=null)NodesRequested(layer);};
            _items.Copy+=delegate(string hex){ if(CopyColor!=null)CopyColor(hex); };
            Controls.Add(_items);Controls.Add(Review);Controls.Add(EditLetters);Controls.Add(bar);Controls.Add(ToolBar());Controls.Add(_notice);
            _items.ActionRequested+=DoAction;
            _items.Popup+=ShowMenu;
        }
        internal event Action<string,string[],int> Command;
        internal void FocusLayer(string id){_items.FocusLayer(id);}
        readonly ToolTip _tip=new ToolTip();
        protected override void Dispose(bool disposing){if(disposing)_tip.Dispose();base.Dispose(disposing);}
        Panel ToolBar(){
            var panel=new Panel{Height=48,Dock=DockStyle.Bottom};
            string[] titles={"Subir capa","Bajar capa","Bloquear o desbloquear","Duplicar","Más"};
            string[] keys={"up","down","lock","duplicate","more"};
            for(int i=0;i<keys.Length;i++){
                string op=keys[i],title=titles[i];
                var b=new FlatButton(i==4?title:"",false){AccessibleName=title,IconName=i==4?null:op,Font=Theme.Body};
                b.MouseEnter+=delegate{_tip.SetToolTip(b,Idioma.T(title));};
                b.Click+=delegate{if(op=="more")ShowMenu(b,new Point(0,b.Height));else DoAction(op,-1);};
                panel.Controls.Add(b);
            }
            panel.Resize+=delegate{
                int w=(panel.Width-81)/4;
                for(int i=0;i<5;i++)panel.Controls[i].SetBounds(i*w,6,i==4?panel.Width-i*w:w-5,38);
            };
            return panel;
        }
        void DoAction(string op,int target){
            string[] ids=_items.Selection();
            if(ids.Length>0 && Command!=null)Command(op,ids,target);
        }
        void ShowMenu(Control owner,Point p){
            string[] ids=_items.Selection();
            if(ids.Length==0)return;
            var menu=Theme.TransientMenu(this);
            bool locked=_svg.Layers.Exists(l=>l.Locked && Array.IndexOf(ids,l.Id)>=0);
            string[] labels={"Renombrar…","Opacidad…",locked?"Desbloquear":"Bloquear","Duplicar","Combinar capas","Optimizar nodos…","Eliminar capa"};
            string[] keys={"rename","opacity","lock","duplicate","merge","simplify","delete"};
            for(int i=0;i<keys.Length;i++){
                string op=keys[i];
                if(i==1){
                    var text=menu.Items.Add(Idioma.T("Marcar como texto…"),null,delegate{DoAction("marktext",-1);});
                    text.Enabled=!locked && _svg.CanMarkText(ids);
                }
                if(i==3 || i==6)menu.Items.Add(new ToolStripSeparator());
                var item=menu.Items.Add(Idioma.T(labels[i]),null,delegate{DoAction(op,-1);});
                item.Enabled=op=="lock" || (!locked && (op!="rename" || ids.Length==1) && (op!="merge" || ids.Length>1) &&
                    (op!="delete" || ids.Length<_svg.Layers.Count));
            }
            menu.Show(owner,p);
        }
        internal void Set(SvgPreview svg)
        {
            if(!ReferenceEquals(_svg,svg))_items.Set(svg);else _items.Sync();
            _svg=svg;
            RefreshInfo();
        }
        void RefreshInfo()
        {
            int total=_svg==null?0:_svg.Layers.Count;
            int hidden=_svg==null?0:_svg.Hidden.Count;
            _items.Enabled=total>0;
            EditLetters.Enabled=_svg!=null;
            Review.Visible=_svg!=null && _svg.Layers.Exists(l=>!string.IsNullOrEmpty(l.Transcript));
            _summary.Text=hidden>0?(total-hidden)+" de "+total+" visibles":"Visibilidad";
            _all.Enabled=hidden>0;
            _notice.Text=total==0?"":hidden>0?"Solo se exportarán las capas visibles.":"Arrastra para ordenar. Ctrl + clic selecciona varias. Clic derecho para editar.";
            _items.Invalidate();
        }
        internal void ShowAll()
        {
            if(_svg==null)return;
            _svg.Hidden.Clear();
            RefreshInfo();if(Changed!=null)Changed();
        }
        internal void Toggle(int index)
        {
            if(!Enabled || _svg==null || index<0 || index>=_svg.Layers.Count)return;
            string id=_svg.Layers[_svg.Layers.Count-1-index].Id;
            if(!_svg.Hidden.Remove(id))_svg.Hidden.Add(id);
            RefreshInfo();if(Changed!=null)Changed();
        }
        private sealed class Rows : DarkControl
        {
            const int Row=57;
            public event Action<string,int> ActionRequested;
            public event Action<Control,Point> Popup;
            readonly HashSet<string> _marked=new HashSet<string>();
            int _dragIndex=-1;
            string IdAt(int i){return _svg.Layers[Count-1-i].Id;}
            public void Sync(){
                _selected=Math.Max(0,Math.Min(Count-1,_selected));
                if(_active!=null && !_svg.Layers.Contains(_active))_active=null;
                if(_marked.Count>0)_marked.RemoveWhere(id=>_svg.Layers.FindIndex(l=>l.Id==id)<0);
                Scroll(_first);
            }
            public void FocusLayer(string id){
                _marked.Clear();
                _active=_svg.Layers.Find(l=>l.Id==id);
                if(_active!=null)Highlight(_active);
                else Sync();
            }
            public string[] Selection(){
                if(Count==0)return new string[0];
                if(_marked.Count==0)return new[]{IdAt(_selected)};
                var ids=new string[_marked.Count];_marked.CopyTo(ids);return ids;
            }
            SvgPreview _svg;
            int _first,_selected,_hover=-1;
            public event Action<int> Activate;
            public event Action<SvgPreview.Layer> EditColor,EditNodes;
            SvgPreview.Layer _active;
            public void Highlight(SvgPreview.Layer layer) {
                _active=layer;
                if(layer!=null && _svg!=null) {
                    _marked.Clear();_selected=Count-1-_svg.Layers.IndexOf(layer);
                    Scroll(Math.Max(_selected-Page+1,Math.Min(_first,_selected)));
                }
                Invalidate();
            }
            public event Action<string> Copy;
            public Rows(){Cursor=Cursors.Hand;TabStop=true;AccessibleName="Capas del vector";}
            public void Set(SvgPreview svg){_active=null;_marked.Clear();_dragIndex=-1;_svg=svg;_first=_selected=0;Invalidate();}
            int Count{get{return _svg==null?0:_svg.Layers.Count;}}
            int Page{get{return Math.Max(1,Height/Row);}}
            int Max{get{return Math.Max(0,Count-Page);}}
            void Scroll(int first){_first=Math.Max(0,Math.Min(Max,first));Invalidate();}
            protected override void OnResize(EventArgs e){base.OnResize(e);Scroll(_first);}
            protected override void OnMouseWheel(MouseEventArgs e){Scroll(_first-e.Delta/40);}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);_hover=-1;}
            protected override void OnMouseMove(MouseEventArgs e)
            {
                if(Capture && e.Button==MouseButtons.Left && _sliding) {Scroll(Max*e.Y/Math.Max(1,Height));return;}
                int i=_first+e.Y/Row;
                if(i!=_hover){_hover=i;Invalidate();}
            }
            protected override bool IsInputKey(Keys k){return k==Keys.Up || k==Keys.Down || base.IsInputKey(k);}
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if(Count==0)return;
                switch(e.KeyCode){
                    case Keys.F2:if(_marked.Count<=1)ActionRequested("rename",-1);return;
                    case Keys.Delete:ActionRequested("delete",-1);return;
                    case Keys.Space:case Keys.Enter:Activate(_selected);break;
                    case Keys.C:if(!e.Control)EditColor(_svg.Layers[Count-1-_selected]);break;
                    case Keys.N:EditNodes(_svg.Layers[Count-1-_selected]);break;
                    case Keys.Up:_selected--;break;
                    case Keys.Down:_selected++;break;
                    case Keys.Home:_selected=0;break;
                    case Keys.End:_selected=Count-1;break;
                    case Keys.PageDown:_selected+=Page;break;
                    case Keys.PageUp:_selected-=Page;break;
                    default:base.OnKeyDown(e);return;
                }
                e.Handled=true;_active=null;_marked.Clear();_selected=Math.Max(0,Math.Min(Count-1,_selected));
                Scroll(Math.Max(_selected-Page+1,Math.Min(_first,_selected)));
            }
            bool _sliding;
            protected override void OnMouseDown(MouseEventArgs e)
            {
                if(e.Button==MouseButtons.Right){
                    int row=_first+e.Y/Row;
                    if(row<0 || row>=Count)return;
                    Focus();
                    if(!_marked.Contains(IdAt(row)))_marked.Clear();
                    _selected=row;_active=_svg.Layers[Count-1-row];Invalidate();Popup(this,e.Location);return;
                }
                if(e.Button!=MouseButtons.Left)return;
                Focus();_sliding=Max>0 && e.X>Width-10;
                if(_sliding){Capture=true;Scroll(Max*e.Y/Math.Max(1,Height));return;}
                int idx=_first+e.Y/Row;
                if(idx<0 || idx>=Count)return;
                if((ModifierKeys & Keys.Control)!=0){
                    if(_marked.Count==0 && _active!=null)_marked.Add(IdAt(_selected));
                    if(!_marked.Remove(IdAt(idx)))_marked.Add(IdAt(idx));
                    _selected=idx;_active=null;Invalidate();return;
                }
                _marked.Clear();_selected=idx;
                var item=_active=_svg.Layers[Count-1-idx];
                if(e.X<32)Activate(idx);
                else if(e.X<71 || (e.X>Width-88 && item.Gradient))EditColor(item);
                else if(e.X>Width-88){if(Copy!=null)Copy(item.Hex.ToUpperInvariant());}
                else {_dragIndex=idx;Capture=true;}
                Invalidate();
            }
            protected override void OnMouseUp(MouseEventArgs e){
                int start=_dragIndex;_dragIndex=-1;Capture=false;_sliding=false;
                int end=_first+e.Y/Row;
                if(e.Button!=MouseButtons.Left || start<0 || start>=Count || end>=Count || !ClientRectangle.Contains(e.Location))return;
                if(start!=end)ActionRequested("move",Count-1-end);
                else EditNodes(_svg.Layers[Count-1-start]);
            }
            protected override void OnMouseCaptureChanged(EventArgs e){
                base.OnMouseCaptureChanged(e);if(!Capture){_dragIndex=-1;_sliding=false;}
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;PaintBack(g);
                if(Count==0){
                    Gfx.Text(g,_svg==null?"Sin capas disponibles":"SVG sin agrupación",Theme.Body,ClientRectangle,Theme.Muted,TextFormatFlags.HorizontalCenter);
                    return;
                }
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var line=new Pen(Theme.Border))
                for(int i=_first;i<Count && i<=_first+Page;i++){
                    int y=(i-_first)*Row;
                    var item=_svg.Layers[Count-1-i];
                    bool off=_svg.Hidden.Contains(item.Id);
                    if(_marked.Count>0?_marked.Contains(item.Id):item==_active || (i==_selected && _active==null)){
                        using(var b=new SolidBrush(Color.FromArgb(61,42,30)))g.FillRectangle(b,0,y,Width,Row);
                        using(var b=new SolidBrush(Theme.Accent))g.FillRectangle(b,0,y+10,2,Row-20);
                    }else if(i==_hover || (Focused && _selected==i && ShowFocusCues))
                        using(var b=new SolidBrush(Theme.Panel2))g.FillRectangle(b,0,y,Width,Row);
                    g.DrawLine(line,0,y,Width,y);
                    Glyph.Draw(g,off?"hide":"eye",5,y+18,20,off?Theme.Dim:Theme.Text);
                    var swatch=new Rectangle(36,y+14,28,28);
                    using(var path=Gfx.RoundRect(swatch,6))
                    using(Brush fill=item.Gradient ? (Brush)new LinearGradientBrush(swatch,item.First,item.Last,45f) : new SolidBrush(item.First)){
                        if(item.Gradient){
                            g.FillPath(Brushes.WhiteSmoke,path);
                            ((LinearGradientBrush)fill).InterpolationColors=new ColorBlend(item.Colors.Length){Colors=item.Colors,Positions=item.Offsets};
                        }
                        g.FillPath(fill,path);
                    }
                    string name=item.Name.Replace(" ("+item.Hex+")","").Replace("Capa - ","").Replace("Detalles - ","Detalle ").Replace("Circulo","Círculo").Replace("Triangulo","Triángulo").Replace("Hexagono","Hexágono").Replace(" Degradado "," ");
                    string right=item.Gradient?Idioma.T(item.Radial?"Radial":"Lineal")+" · "+item.Colors.Length:item.Hex.ToUpperInvariant();
                    if(item.Percent!=100)right=item.Percent+" %";
                    if(item.Mixed && item.Percent==100)right=Idioma.T("Varios");
                    int shift=item.Locked?21:0;
                    if(item.Locked)Glyph.Draw(g,"lock",73,y+19,17,Theme.Accent);
                    Gfx.Text(g,item.Custom?item.Name:Idioma.Layer(name),Theme.BodyBold,new Rectangle(74+shift,y,Math.Max(15,Width-163-shift),Row),off?Theme.Dim:Theme.Text,TextFormatFlags.SingleLine,false);
                    Gfx.Text(g,right,Theme.Small,new Rectangle(Width-88,y,77,Row),off?Theme.Dim:Theme.Muted,TextFormatFlags.Right);
                }
                if(Max>0){
                    int thumb=Math.Max(24,Height*Page/Count);
                    using(var brush=new SolidBrush(Theme.Dim))g.FillRectangle(brush,Width-5,(Height-thumb)*_first/Max,4,thumb);
                }
            }
        }
    }
}
