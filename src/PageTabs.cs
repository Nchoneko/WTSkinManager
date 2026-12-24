using System;
using System.Drawing;
using System.Windows.Forms;

namespace WtSkin
{
    /// <summary>标题栏下方的分页：导入 / 涂装管理 / 语音包。</summary>
    internal class PageTabs : Control
    {
        private readonly Tween _position;
        private int _active;
        public int Active
        {
            get { return _active; }
            set
            {
                if (_active == value) return;
                _active = value;
                _position.To(value, Tok.PanelMotionMs);
                Invalidate();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _position.Dispose();
            base.Dispose(disposing);
        }
        public event EventHandler PageChanged;
        private int _hover = -1;
        private readonly Tween[] _glow;
        private readonly string[] _labels = new string[] { Lang.T("导入", "Import"), Lang.T("涂装管理", "Skins"), Lang.T("语音包", "Voice packs") };

        public PageTabs()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            _position = new Tween(this, 0f);
            _glow = new Tween[_labels.Length];
            for (int i = 0; i < _glow.Length; i++) _glow[i] = new Tween(this, 0);
            BackColor = Ui.Page;
            Height = Ui.S(44);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        private Rectangle TabRect(int index)
        {
            int width = Ui.S(96);
            return new Rectangle(Ui.Sp24 + index * (width + Ui.Sp8), Ui.S(2), width, Height - Ui.S(4));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            using (SolidBrush brush = new SolidBrush(Ui.Page))
            {
                g.FillRectangle(brush, ClientRectangle);
            }
            using (Pen pen = new Pen(Ui.StrokeSoft, Ui.BorderWidth))
            {
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            }
            for (int i = 0; i < _labels.Length; i++)
            {
                Rectangle r = TabRect(i);
                bool active = i == Active;
                float selected = Math.Max(0, 1 - Math.Abs(i - _position.Value));
                Color bg = Ui.Mix(Ui.Mix(Ui.Page, Ui.PanelHover, _glow[i].Value), Ui.Surface, selected);
                Ui.FillRound(g, r, Ui.RButton, bg);
                if (selected > 0) Ui.DrawRound(g, r, Ui.RButton, Ui.Mix(bg, Ui.Stroke, selected), Ui.BorderWidth);
                Ui.DrawText(g, _labels[i], active ? Ui.BodyBold : Ui.Body,
                        Ui.Mix(Ui.TextSecondary, Ui.TextPrimary, selected), r, Ui.Center);
                if (active && Focused)
                {
                    Ui.DrawFocus(g, r, Ui.RButton, Ui.TextSecondary);
                }
            }
            Rectangle first = TabRect(0);
            int indicator = first.Left + (int)Math.Round((TabRect(1).Left - first.Left) * _position.Value);
            Ui.FillRound(g, new Rectangle(indicator + Ui.Sp12, first.Bottom - Ui.S(3), first.Width - Ui.Sp24, Ui.S(2)), Ui.S(1), Ui.Accent);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Space || key == Keys.Enter)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                int next = e.KeyCode == Keys.Left ? Math.Max(0, Active - 1) : Math.Min(_labels.Length - 1, Active + 1);
                if (next != Active)
                {
                    Active = next;
                    Invalidate();
                    if (PageChanged != null)
                    {
                        PageChanged(this, EventArgs.Empty);
                    }
                }
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                if (PageChanged != null)
                {
                    PageChanged(this, EventArgs.Empty);
                }
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hover = -1;
            for (int i = 0; i < _labels.Length; i++)
            {
                if (TabRect(i).Contains(e.Location))
                {
                    hover = i;
                }
            }
            if (hover != _hover)
            {
                _hover = hover;
                for (int i = 0; i < _glow.Length; i++) _glow[i].To(i == hover ? 1 : 0, Tok.MotionMs);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            foreach (Tween glow in _glow) glow.To(0, Tok.MotionMs);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < _labels.Length; i++)
            {
                if (TabRect(i).Contains(e.Location) && i != Active)
                {
                    Active = i;
                    Invalidate();
                    if (PageChanged != null)
                    {
                        PageChanged(this, EventArgs.Empty);
                    }
                    return;
                }
            }
            base.OnMouseDown(e);
        }
    }
}
