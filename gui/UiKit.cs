// VectorKai UI kit: controles oscuros dibujados a mano para WinForms.
// Compatible con C# 5 (csc.exe de .NET Framework 4.x). Sin dependencias externas.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    public static class Theme
    {
        public static readonly Color Ink = Color.FromArgb(8, 9, 9);
        public static readonly Color Header = Color.FromArgb(16, 17, 18);
        public static readonly Color Bg = Color.FromArgb(17, 18, 20);
        public static readonly Color Panel = Color.FromArgb(24, 25, 27);
        public static readonly Color Panel2 = Color.FromArgb(34, 35, 37);
        public static readonly Color Border = Color.FromArgb(49, 50, 54);
        public static readonly Color Text = Color.FromArgb(246, 246, 246);
        public static readonly Color Muted = Color.FromArgb(177, 178, 186);
        public static readonly Color Dim = Color.FromArgb(143, 144, 151);
        public static readonly Color Accent = Color.FromArgb(253, 119, 27);
        public static readonly Color AccentHover = Color.FromArgb(255, 140, 62);
        public static readonly Color Selected = Color.FromArgb(50, 51, 55);
        public static readonly Color Red = Color.FromArgb(253, 36, 47);
        public static readonly Color Gold = Color.FromArgb(255, 193, 67);
        public static readonly Font Small = new Font("Segoe UI", 9f);
        public static readonly Font Caption = new Font("Segoe UI", 9f, FontStyle.Bold);
        public static readonly Font Body = new Font("Segoe UI", 10.5f);
        public static readonly Font BodyBold = new Font("Segoe UI Semibold", 10.75f);
        public static readonly Font Title = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        public static readonly Font Tab = new Font("Segoe UI", 12f, FontStyle.Bold);
        public static readonly Font Hero = new Font("Segoe UI", 19f, FontStyle.Bold);
        public static readonly Font Section = new Font("Segoe UI Semibold", 11.5f);

        // Un menú de un solo uso se libera en el siguiente turno del hilo de interfaz.
        // Closed ocurre antes de que Windows termine de cerrar la ventana.
        public static ContextMenuStrip TransientMenu(Control owner)
        {
            var menu=NewMenu();
            menu.Closed+=delegate{
                if(owner.IsHandleCreated && !owner.IsDisposed)
                    owner.BeginInvoke((Action)menu.Dispose);
            };
            return menu;
        }
        public static ContextMenuStrip NewMenu()
        {
            var m = new ContextMenuStrip();
            m.Renderer = new DarkRenderer();
            m.BackColor = Panel2;
            m.ForeColor = Text;
            m.Font = Body;
            m.ShowImageMargin = false;
            return m;
        }
    }

    public static class Gfx
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        // Barras de desplazamiento oscuras en Windows 10/11 (si no está disponible, no hace nada).
        public static void DarkScroll(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch (Exception) { }
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = radius * 2;
            if (radius <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Text(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags extra, bool translate=true)
        {
            TextRenderer.DrawText(g, translate?Idioma.T(s):s, f, r, c,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | extra);
        }

        public static void Chevron(Graphics g, Color c, float cx, float cy)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(c, 1.8f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[] { new PointF(cx - 4.5f, cy - 2.5f), new PointF(cx, cy + 2.5f), new PointF(cx + 4.5f, cy - 2.5f) });
            }
            g.SmoothingMode = old;
        }

        public static void Triangle(Graphics g, Color c, float cx, float cy, bool down)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PointF[] pts = down
                ? new[] { new PointF(cx - 5, cy - 3), new PointF(cx + 5, cy - 3), new PointF(cx, cy + 3) }
                : new[] { new PointF(cx - 3, cy - 5), new PointF(cx - 3, cy + 5), new PointF(cx + 3, cy) };
            using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
            g.SmoothingMode = old;
        }
    }

    // ---- Menús oscuros --------------------------------------------------------------------

    public class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Panel2; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Panel2; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Panel2; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Panel2; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Selected; } }
        public override Color MenuItemSelected { get { return Theme.Selected; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Selected; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Selected; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.Panel2; } }
        public override Color MenuItemPressedGradientMiddle { get { return Theme.Panel2; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.Panel2; } }
        public override Color MenuStripGradientBegin { get { return Theme.Header; } }
        public override Color MenuStripGradientEnd { get { return Theme.Header; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
        public override Color ToolStripBorder { get { return Theme.Panel; } }
    }

    public class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Dim;
            base.OnRenderItemText(e);
        }
    }

    // ---- Base ----------------------------------------------------------------------------------

    public abstract class DarkControl : Control
    {
        protected bool Hover;

        protected DarkControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            Font = Theme.Body;
        }

        protected void PaintBack(Graphics g)
        {
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) {
                OnClick(EventArgs.Empty); e.Handled = true;
            }
            base.OnKeyDown(e);
        }
        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    // ---- Pestañas / segmentado -----------------------------------------------------------------

    public class SegmentedControl : DarkControl
    {
        public string[] Icons;
        public bool Tabs,Toggle;
        public int Badge;
        private readonly List<string> _items = new List<string>();
        private readonly HashSet<int> _disabled = new HashSet<int>();
        private int _selected;
        public Color SelectedFill = Theme.Selected;
        public Color TrackFill = Theme.Bg;
        public event EventHandler SelectedIndexChanged;

        public SegmentedControl(params string[] items)
        {
            _items.AddRange(items);
            Font = Theme.BodyBold;
            Height = 44;
            Cursor = Cursors.Hand;
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                if (value == _selected) return;
                _selected = value;
                Invalidate();
                var h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public void SetDisabled(int index, bool disabled)
        {
            if (disabled) _disabled.Add(index); else _disabled.Remove(index);
            Invalidate();
        }

        protected override bool IsInputKey(Keys key) { return key == Keys.Left || key == Keys.Right || base.IsInputKey(key); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(Toggle && (e.KeyCode==Keys.Space || e.KeyCode==Keys.Enter)) SelectedIndex=1-SelectedIndex;
            int index = SelectedIndex + (e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0);
            if (index >= 0 && index < _items.Count && !_disabled.Contains(index)) SelectedIndex = index;
            base.OnKeyDown(e);
        }
        private int SegW() { return Math.Max(1, (Width - 4) / Math.Max(1, _items.Count)); }

        private Rectangle SegRect(int i)
        {
            int w = SegW();
            int x = 2 + i * w;
            int cw = (i == _items.Count - 1) ? Width - 2 - x : w;
            return new Rectangle(x, 2, cw, Height - 4);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left) return;
            if(Toggle) {SelectedIndex=1-SelectedIndex;return;}
            int idx = (e.X - 2) / SegW();
            if (idx < 0) idx = 0;
            if (idx >= _items.Count) idx = _items.Count - 1;
            if (_disabled.Contains(idx)) return;
            SelectedIndex = idx;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; PaintBack(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if(Toggle) {
                var track=new Rectangle(Width-43,(Height-23)/2,42,23);
                using(var shape=Gfx.RoundRect(track,11))
                using(var fill=new SolidBrush(_selected==1?Theme.Accent:Color.FromArgb(67,68,72)))
                    g.FillPath(fill,shape);
                g.FillEllipse(_selected==1 ? Brushes.Black : Brushes.WhiteSmoke,track.X+3+19*_selected,track.Y+3,17,17);
                Gfx.Text(g,_items[1],Theme.Body,new Rectangle(0,0,Width-50,Height),Focused && ShowFocusCues ? Theme.AccentHover : Theme.Text,0);
                return;
            }
            if(Tabs) {
                using(var p=new Pen(Theme.Border)) g.DrawLine(p,0,Height-1,Width,Height-1);
            } else
            using (var p = Gfx.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 9))
            using (var b = new SolidBrush(TrackFill))
            using (var pen = new Pen(Focused && ShowFocusCues ? Theme.AccentHover : Theme.Border))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            for (int i = 0; i < _items.Count; i++)
            {
                var r = SegRect(i);
                r.Inflate(-2,-2);
                if(Tabs && i==_selected){
                    using(var ink=new SolidBrush(Theme.Accent))g.FillRectangle(ink,r.X+14,Height-3,r.Width-28,3);
                }
                if (!Tabs && i == _selected)
                {
                    using (var sp = Gfx.RoundRect(r, 7))
                    using (var sb = new SolidBrush(SelectedFill))
                        g.FillPath(sb, sp);
                }
                Color c = _disabled.Contains(i) ? Theme.Dim : (i == _selected ? Color.White : Theme.Muted);
                string caption=Idioma.Display(_items[i]);
                if(Tabs && i==1 && Badge>0) caption+="  "+Badge;
                Glyph.Label(g,Icons==null ? null:Icons[i],caption,Font,r,c,i==_selected?Theme.AccentHover:c);
            }
        }
    }

    // ---- Botón (con menú desplegable opcional) -----------------------------------------------

    public class FlatButton : DarkControl
    {
        private const int ArrowW = 36;
        private bool _down, _arrowDown;
        public bool Primary, Ghost, Active;
        public string IconName;
        public ContextMenuStrip Menu;

        public FlatButton(string text, bool primary)
        {
            Text = text;
            Primary = primary;
            Font = Theme.BodyBold;
            Height = 40;
            Cursor = Cursors.Hand;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && Menu != null) Menu.Dispose();
            base.Dispose(disposing);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            _arrowDown = false;
            if (Menu != null && e.KeyCode == Keys.Down) Menu.Show(this, new Point(0, Height));
            base.OnKeyDown(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _down = true;
            _arrowDown = Menu != null && e.X >= Width - ArrowW;
            Invalidate();
            if (_arrowDown)
            {
                Menu.MinimumSize = new Size(Width, 0);
                Menu.Show(this, new Point(0, Height + 2));
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnClick(EventArgs e)
        {
            if (_arrowDown) return;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; PaintBack(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill;
            if (!Enabled) fill = Theme.Panel2;
            else if (Primary) fill = (Hover || _down) ? Theme.AccentHover : Theme.Accent;
            else fill = Hover ? Theme.Selected : Theme.Panel2;

            if(Active) fill=Color.FromArgb(62,43,30);
            if(!Ghost || Hover || Active || (Focused && ShowFocusCues))
            using (var path = Gfx.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (var b = new SolidBrush(fill))
            {
                g.FillPath(b, path);
                if (!Primary || !Enabled || (Focused && ShowFocusCues))
                    using (var pen = new Pen(Focused && ShowFocusCues ? Theme.AccentHover : Theme.Border)) g.DrawPath(pen, path);
            }

            Color tc = !Enabled ? Theme.Dim : (Primary ? Theme.Ink : Active ? Theme.AccentHover : Theme.Text);
            int textW = Menu != null ? Width - ArrowW : Width;
            Glyph.Label(g,IconName,IconName=="pic"?Text:Idioma.Display(Text),Font,new Rectangle(0,0,textW,Height),tc,tc);

            if (Menu != null)
            {
                Color dc = Primary ? Color.FromArgb(90, 28, 10, 0) : Theme.Border;
                using (var pen = new Pen(dc)) g.DrawLine(pen, Width - ArrowW, 9, Width - ArrowW, Height - 10);
                Gfx.Chevron(g, tc, Width - ArrowW / 2f, Height / 2f);
            }
        }
    }

    // ---- Selector desplegable (menú oscuro propio) ---------------------------------------------

    public class DarkSelect : DarkControl
    {
        private readonly List<string> _items = new List<string>();
        private int _selected;
        public event EventHandler SelectedIndexChanged;

        public DarkSelect(params string[] items)
        {
            _items.AddRange(items);
            Height = 40;
            Cursor = Cursors.Hand;
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                if (value == _selected || value < 0 || value >= _items.Count) return;
                _selected = value;
                Invalidate();
                var h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public string SelectedText { get { return _items.Count == 0 ? "" : _items[_selected]; } }

        public void SetItems(string[] items)
        {
            _items.Clear();
            if (items != null) _items.AddRange(items);
            _selected = 0;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            ShowItems();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down) {
                ShowItems(); e.Handled = true;
            } else base.OnKeyDown(e);
        }
        private void ShowItems()
        {
            var m = Theme.TransientMenu(this);
            m.MinimumSize = new Size(Width, 0);
            for (int i = 0; i < _items.Count; i++)
            {
                int idx = i;
                var mi = new ToolStripMenuItem(Idioma.T(_items[i]));
                mi.Padding = new Padding(6, 6, 6, 6);
                mi.Click += (s, a) => { SelectedIndex = idx; };
                m.Items.Add(mi);
            }
            m.Show(this, new Point(0, Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; PaintBack(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Gfx.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (var b = new SolidBrush((Hover || (Focused && ShowFocusCues)) && Enabled ? Theme.Selected : Theme.Panel2))
            using (var pen = new Pen(Theme.Border))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            Gfx.Text(g, SelectedText, Font, new Rectangle(12, 0, Width - 40, Height), Enabled ? Theme.Text : Theme.Dim, 0);
            Gfx.Chevron(g, Theme.Muted, Width - 20, Height / 2f);
        }
    }

    // ---- Campo de texto con placeholder ---------------------------------------------------------

    public class DarkInput : Panel
    {
        private readonly TextBox _tb = new TextBox();
        private readonly Label _hint = new LocalLabel();
        private bool _focus;

        public DarkInput(string placeholder, bool multiline)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel2;
            Height = multiline ? 92 : 40;

            _tb.BorderStyle = BorderStyle.None;
            _tb.BackColor = Theme.Panel2;
            _tb.ForeColor = Theme.Text;
            _tb.Font = Theme.Body;
            _tb.Multiline = multiline;
            _tb.AcceptsReturn = multiline;

            _hint.Text = placeholder;
            _hint.AutoSize = false;
            _hint.ForeColor = Theme.Dim;
            _hint.BackColor = Theme.Panel2;
            _hint.Font = Theme.Body;
            _hint.TextAlign = ContentAlignment.TopLeft;
            _hint.Click += (s, e) => _tb.Focus();

            Controls.Add(_tb);
            Controls.Add(_hint);
            _hint.BringToFront();

            _tb.TextChanged += (s, e) => { _hint.Visible = _tb.Text.Length == 0; OnTextChanged(EventArgs.Empty); };
            _tb.Enter += (s, e) => { _focus = true; Invalidate(); };
            _tb.Leave += (s, e) => { _focus = false; Invalidate(); };
            LayoutInner();
        }

        public override string Text
        {
            get { return _tb.Text; }
            set { _tb.Text = value; }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutInner(); }

        private void LayoutInner()
        {
            const int pad = 12;
            int w = Math.Max(10, Width - 2 * pad);
            if (_tb.Multiline)
            {
                _tb.SetBounds(pad, 10, w, Math.Max(10, Height - 20));
                _hint.SetBounds(pad, 10, w, 22);
            }
            else
            {
                _tb.Width = w;
                _tb.Left = pad;
                _tb.Top = Math.Max(0, (Height - _tb.Height) / 2);
                _hint.SetBounds(pad, _tb.Top, w, _tb.Height);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Gfx.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (var b = new SolidBrush(Theme.Panel2))
            using (var pen = new Pen(_focus ? Theme.Accent : Theme.Border))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // ---- Slider con etiqueta y valor ------------------------------------------------------------

    public class DarkSlider : DarkControl
    {
        private double _v;
        public double Min, Max;
        public int Decimals;
        public event EventHandler ValueChanged;

        public DarkSlider(double min, double max, double value, int decimals)
        {
            Min = min; Max = max; Decimals = decimals; _v = value;
            Height = 22;
            Cursor = Cursors.Hand;
        }

        public double Value
        {
            get { return _v; }
            set
            {
                double v = Math.Round(Math.Max(Min, Math.Min(Max, value)), Decimals);
                if (v == _v) return;
                _v = v;
                Invalidate();
                var h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys key) { return key == Keys.Left || key == Keys.Right || base.IsInputKey(key); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            double step = Math.Pow(10, -Decimals);
            if (e.KeyCode == Keys.Left) Value -= step;
            if (e.KeyCode == Keys.Right) Value += step;
            base.OnKeyDown(e);
        }
        private double FromX(int x)
        {
            double t = (x - 9.0) / Math.Max(1, Width - 18);
            t = Math.Max(0, Math.Min(1, t));
            return Min + t * (Max - Min);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { Capture = true; Value = FromX(e.X); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && e.Button == MouseButtons.Left) Value = FromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e) { Capture = false; base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; PaintBack(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            double t = Max > Min ? (_v - Min) / (Max - Min) : 0;
            float tx = 9 + (float)(t * (Width - 18));
            float cy = Height / 2f;
            Color fillC = Enabled ? Theme.Accent : Theme.Dim;
            using (var tb = new SolidBrush(Theme.Border))
            using (var fb = new SolidBrush(fillC))
            {
                g.FillRectangle(tb, 9, cy - 2, Width - 18, 4);
                g.FillRectangle(fb, 9, cy - 2, tx - 9, 4);
            }
            using (var thumb = new SolidBrush(Focused ? Theme.AccentHover : Enabled ? Theme.Text : Theme.Muted))
                g.FillEllipse(thumb, tx - 8, cy - 8, 16, 16);
        }
    }

    public class SliderRow : Control
    {
        private readonly Label _title = new LocalLabel();
        private readonly Label _value = new LocalLabel();
        private readonly string _unit;
        public readonly DarkSlider Slider;
        public string ZeroText;
        public event EventHandler ValueChanged;

        public SliderRow(string title, double min, double max, double value, int decimals, string unit)
        {
            _unit = unit;
            Height = 48;
            BackColor = Theme.Panel;
            Slider = new DarkSlider(min, max, value, decimals);
            Slider.AccessibleName = title;
            Slider.Location = new Point(0, 28);

            _title.Text = title;
            _title.AutoSize = false;
            _title.ForeColor = Theme.Text;
            _title.BackColor = Theme.Panel;
            _title.Font = Theme.Body;
            _value.AutoSize = false;
            _value.TextAlign = ContentAlignment.TopRight;
            _value.ForeColor = Theme.AccentHover;
            _value.BackColor = Theme.Panel;
            _value.Font = Theme.Body;

            Controls.Add(_title);
            Controls.Add(_value);
            Controls.Add(Slider);
            Slider.ValueChanged += (s, e) =>
            {
                UpdateText();
                var h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            UpdateText();
        }

        public double Value { get { return Slider.Value; } set { Slider.Value = value; } }

        private void UpdateText()
        {
            if (ZeroText != null && Slider.Value == 0) { _value.Text = ZeroText; return; }
            _value.Text = Slider.Value.ToString("F" + Slider.Decimals, System.Globalization.CultureInfo.InvariantCulture) + _unit;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Slider == null) return;   // el constructor fija Height antes de crear el slider
            _title.SetBounds(0, 0, Math.Max(10, Width - 90), 24);
            _value.SetBounds(Width - 90, 0, 90, 24);
            Slider.SetBounds(0, 22, Width, 22);
            UpdateText();
        }
    }

    // ---- Zona de arrastrar y soltar ---------------------------------------------------------------

    public class DropZone : DarkControl
    {
        private bool _over;
        public string Title = "Suelta una imagen aquí";
        public string Subtitle = "";
        public bool Compact;
        public event Action<string> FileDropped;
        public event EventHandler BrowseRequested;

        public DropZone()
        {
            AllowDrop = true;
            Cursor = Cursors.Hand;
            BackColor = Theme.Bg;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            var h = BrowseRequested;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effect = DragDropEffects.Copy; _over = true; Invalidate(); }
            else e.Effect = DragDropEffects.None;
        }

        protected override void OnDragLeave(EventArgs e) { _over = false; Invalidate(); }

        protected override void OnDragDrop(DragEventArgs e)
        {
            _over = false; Invalidate();
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            var h = FileDropped;
            if (files != null && files.Length > 0 && h != null) h(files[0]);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; PaintBack(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Gfx.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Compact ? 8 : 14))
            using (var fill = new SolidBrush(Theme.Bg))
            using (var pen = new Pen(_over || Hover || (Focused && ShowFocusCues) ? Theme.AccentHover : Theme.Selected))
            {
                pen.DashPattern = new float[] { 4f, 4f };
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            if (Compact)
            {
                Gfx.Text(g, Title, Theme.Body, new Rectangle(0, 0, Width, Height), Theme.Muted, TextFormatFlags.HorizontalCenter);
                return;
            }
            int mid = Height / 2;
            int cx = Width / 2;
            using (var dots = new SolidBrush(Theme.Border)) {
                for (int x = cx % 24; x < Width - 8; x += 24)
                    for (int y = mid % 24; y < Height - 8; y += 24)
                        if (x > 8 && y > 8 && (Math.Abs(x-cx)>202 || Math.Abs(y-mid)>160))
                            g.FillEllipse(dots,x,y,2,2);
            }
            // Un trazo de píxeles se convierte en una curva editable.
            var state = g.Save();
            g.TranslateTransform(cx, mid - 83);
            using (var pixel = new SolidBrush(Theme.AccentHover))
            using (var quiet = new SolidBrush(Theme.Selected))
            using (var curve = new Pen(Theme.AccentHover, 7))
            using (var line = new Pen(Theme.Gold, 1.5f))
            using (var node = new SolidBrush(Theme.Gold))
            {
                for(int j=0; j<7; j++) {
                    int x = -78+j*11, y = new int[]{-14,-14,-3,8,19,19,19}[j];
                    g.FillRectangle(pixel, x, y, 10,10);
                    if(j%2==0) g.FillRectangle(quiet, x, y-13, 10,10);
                }
                curve.StartCap = curve.EndCap = LineCap.Round;
                g.DrawBezier(curve, 0,24, 44,24, 24,-26, 72,-26);
                g.DrawLine(line,0,24,44,24); g.DrawLine(line,24,-26,72,-26);
                g.FillEllipse(node,40,20,8,8); g.FillEllipse(node,20,-30,8,8);
                foreach (var pt in new[] {new Point(0,24), new Point(72,-26)}) {
                    g.FillRectangle(Brushes.White,pt.X-5,pt.Y-5,10,10);
                    g.DrawRectangle(line,pt.X-5,pt.Y-5,10,10);
                }
            }
            g.Restore(state);
            Gfx.Text(g, Title, Theme.Hero, new Rectangle(8, mid-26, Width-16, 44), Theme.Text, TextFormatFlags.HorizontalCenter);
            Gfx.Text(g, Subtitle, Theme.Body, new Rectangle(12, mid+19, Width-24, 32), Theme.Muted, TextFormatFlags.HorizontalCenter);
            var btn = new Rectangle(cx-96, mid+69, 192, 43);
            using(var b = new SolidBrush(Hover ? Theme.AccentHover : Theme.Accent))
            using(var p = Gfx.RoundRect(btn,8)) g.FillPath(b,p);
            Gfx.Text(g,"Elegir imagen", Theme.BodyBold,btn,Color.White,TextFormatFlags.HorizontalCenter);
            Gfx.Text(g,"PNG   ·   JPG   ·   BMP   ·   WebP", Theme.Small,new Rectangle(0,mid+125,Width,24),Theme.Muted,TextFormatFlags.HorizontalCenter);
        }
    }

    // ---- Secciones plegables --------------------------------------------------------------------

    public class CollapsibleSection : Panel
    {
        public string IconName;
        public string Hint;
        public Action Action;
        public void RefreshHeader() { _header.Invalidate(); }
        private int HeaderH = 51, BottomPad=14;
        internal void Compact(bool compact)
        {
            int next=compact?40:51;
            if(HeaderH==next)return;
            HeaderH=next;BottomPad=compact?9:14;
            Relayout();
        }
        private readonly Header _header;
        private readonly Panel _body = new Panel();
        private readonly List<Control> _rows = new List<Control>();
        private readonly Dictionary<Control, int> _gaps = new Dictionary<Control, int>();
        private readonly HashSet<Control> _hidden = new HashSet<Control>();
        private bool _expanded = true;

        public CollapsibleSection(string title)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            Margin = new Padding(0);
            _header = new Header(title, this);
            _body.BackColor = Theme.Panel;
            Controls.Add(_body);
            Controls.Add(_header);
            Relayout();
        }

        public bool Expanded
        {
            get { return _expanded; }
            set { _expanded = value; _header.Invalidate(); Relayout(); }
        }

        public void AddRow(Control c) { AddRow(c, 12); }

        public void AddRow(Control c, int gapAfter)
        {
            _rows.Add(c);
            _gaps[c] = gapAfter;
            _body.Controls.Add(c);
            Relayout();
        }

        public void SetRowVisible(Control c, bool visible)
        {
            if (visible) _hidden.Remove(c); else _hidden.Add(c);
            c.Visible = visible;
            Relayout();
        }

        public void Relayout()
        {
            int y = 0;
            int w = Math.Max(10, Width);
            foreach (var c in _rows)
            {
                if (_hidden.Contains(c)) continue;
                c.SetBounds(0, y, w, c.Height);
                y += c.Height + _gaps[c];
            }
            int bodyH = Math.Max(0, y - 12);
            _header.SetBounds(0, 0, w, HeaderH);
            _body.SetBounds(0, HeaderH, w, bodyH);
            _body.Visible = _expanded;
            int total = HeaderH + (_expanded ? bodyH + BottomPad : 0) + 1;
            if (Height != total) Height = total;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            using (var p = new Pen(Theme.Border))
                e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }

        private class Header : DarkControl
        {
            private readonly string _title;
            private readonly CollapsibleSection _owner;

            public Header(string title, CollapsibleSection owner)
            {
                _title = title; _owner = owner;
                Cursor = Cursors.Hand;
            }

            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                if(_owner.Action!=null) _owner.Action();
                else _owner.Expanded = !_owner.Expanded;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; PaintBack(g);
                Color ink=Hover || (Focused && ShowFocusCues) ? Theme.AccentHover : Theme.Muted;
                if(_owner.Action!=null) Glyph.Draw(g,"right",Width-19,Height/2-9,18,ink);
                else if(!string.IsNullOrEmpty(_owner.Hint)) Gfx.Text(g,Idioma.Display(_owner.Hint),Theme.Small,ClientRectangle,ink,TextFormatFlags.Right);
                else if(_owner.Expanded) Gfx.Chevron(g,ink,Width-10,Height/2f);
                else Glyph.Draw(g,"right",Width-19,Height/2-9,18,ink);
                int x=0;
                if(_owner.IconName!=null){Glyph.Draw(g,_owner.IconName,0,Height/2-10,19,ink);x=29;}
                Gfx.Text(g,_title, x==0?Theme.Section:Theme.BodyBold,new Rectangle(x,0,Width-28-x,Height),Theme.Text,0);
            }
        }
    }

    public class SectionStack : Panel
    {
        private const int SideMargin = 22, TopMargin = 6, BottomMargin = 16;
        private readonly List<CollapsibleSection> _sections = new List<CollapsibleSection>();
        private readonly HashSet<CollapsibleSection> _hidden = new HashSet<CollapsibleSection>();

        public void SetSectionVisible(CollapsibleSection section, bool visible)
        {
            if (!(visible ? _hidden.Remove(section) : _hidden.Add(section))) return;
            section.Visible = visible;
            Relayout();
        }
        private bool _busy;

        public SectionStack()
        {
            AutoScroll = true;
            AutoScrollMargin = new Size(0,BottomMargin);
            BackColor = Theme.Panel;
        }

        internal void Compact(bool compact)
        {
            foreach(var section in _sections)section.Compact(compact);
        }
        public void AddSection(CollapsibleSection s)
        {
            _sections.Add(s);
            s.SizeChanged += (a, b) => Relayout();
            Controls.Add(s);
            Relayout();
        }

        // Desplazamiento vertical en píxeles (positivo = hacia abajo). Lo usa MainShell para la rueda del ratón.
        public void ScrollBy(int dy)
        {
            AutoScrollPosition = new Point(0, -AutoScrollPosition.Y + dy);
        }

        public void Relayout()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    int w = Math.Max(100, ClientSize.Width - 2 * SideMargin);
                    int off = AutoScrollPosition.Y;
                    int y = TopMargin;
                    foreach (var s in _sections)
                    {
                        if (_hidden.Contains(s)) continue;
                        s.SetBounds(SideMargin, y + off, w, s.Height);
                        y += s.Height;
                    }
                    PerformLayout();
                    if (Math.Max(100, ClientSize.Width - 2 * SideMargin) == w) break;   // la barra vertical pudo cambiar el ancho
                }
            }
            finally { _busy = false; }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Gfx.DarkScroll(this);
        }
    }

}
