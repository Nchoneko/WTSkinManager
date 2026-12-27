using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using MethodInvoker = System.Windows.Forms.MethodInvoker;

namespace WtSkin
{
    /// <summary>无边框对话框基类：自带标题栏、拖动、关闭按钮、淡入。</summary>
    internal class ModalForm : Form
    {
        private readonly Tween _headingLight;
        private readonly Tween _closeLight;
        protected string Heading = "";
        protected int ContentTop = 58;
        protected Panel Content;
        protected bool ShowGear;
        protected bool ChromeHidden;

        public ModalForm(string heading, int width, int height)
        {
            _headingLight = new Tween(this, 0);
            _closeLight = new Tween(this, 0);
            Heading = heading;
            Text = heading;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Ui.S(width), Ui.S(height));
            BackColor = Ui.Panel;
            KeyPreview = true;
            DoubleBuffered = true;
            ShowInTaskbar = false;
            Font = Ui.Body;

            ContentTop = Ui.S(58);
            Content = new BufferedPanel();
            Content.Left = Ui.S(1);
            Content.Top = ContentTop;
            Content.Width = ClientSize.Width - Ui.S(2);
            Content.Height = ClientSize.Height - ContentTop - Ui.S(1);
            Content.BackColor = Ui.Panel;
            Content.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            Controls.Add(Content);

            Load += delegate
            {
                if (!ChromeHidden) FitWorkArea(Screen.FromControl(Owner ?? this).WorkingArea.Size);
            };
            Shown += delegate
            {
                CenterOnScreenIfNeeded();
                KeepOnScreen();
                Native.ThemeScrollbars(this);
                if (!ChromeHidden) _headingLight.To(1, Tok.PanelMotionMs);
            };
        }

        // 先压缩批量列表，只有极小工作区才滚动表单其余内容。
        protected virtual void FitWorkArea(Size area)
        {
            int margin = Ui.S(12);
            int width = Math.Min(ClientSize.Width, Math.Max(1, area.Width - margin * 2));
            int height = Math.Min(ClientSize.Height, Math.Max(1, area.Height - margin * 2));
            if (width == ClientSize.Width && height == ClientSize.Height) return;
            Size design = Content.Size;
            List<Control> actions = new List<Control>();
            foreach (Control child in Content.Controls)
            {
                if (child is FlatButton && child.Bottom >= design.Height - Ui.S(24))
                    actions.Add(child);
            }
            int footer = 0;
            if (actions.Count > 0)
            {
                int x = width - margin;
                int rowHeight = 0;
                actions.Sort(delegate(Control a, Control b) { return b.Left.CompareTo(a.Left); });
                foreach (Control action in actions)
                {
                    if (x - action.Width < margin && rowHeight > 0)
                    {
                        footer += rowHeight + Ui.Sp8;
                        x = width - margin;
                        rowHeight = 0;
                    }
                    action.Parent = this;
                    action.Location = new Point(x - action.Width, height - margin - footer - action.Height);
                    rowHeight = Math.Max(rowHeight, action.Height);
                    x = action.Left - Ui.Sp8;
                }
                footer += rowHeight + margin * 2;
            }
            Content.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            ClientSize = new Size(width, height);
            Content.Size = new Size(width - Ui.S(2), Math.Max(1, height - footer - ContentTop - Ui.S(1)));
            Content.AutoScroll = true;
            // 给纵向滚动条预留边距，避免仅因高度不足多出横滚条。
            int scrollWidth = design.Width <= Content.Width ? 0 : design.Width;
            Content.AutoScrollMinSize = new Size(scrollWidth, Math.Max(0, design.Height - footer));
        }

        private void CenterOnScreenIfNeeded()
        {
            if (Owner != null)
            {
                return;
            }
            Rectangle area = Screen.FromControl(this).WorkingArea;
            Location = new Point(area.Left + (area.Width - Width) / 2,
                                 area.Top + (area.Height - Height) / 2);
        }

        private void KeepOnScreen()
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int x = Left;
            int y = Top;
            if (Right > area.Right)
            {
                x = area.Right - Width - Ui.S(8);
            }
            if (Bottom > area.Bottom)
            {
                y = area.Bottom - Height - Ui.S(8);
            }
            if (x < area.Left)
            {
                x = area.Left + Ui.S(8);
            }
            if (y < area.Top)
            {
                y = area.Top + Ui.S(8);
            }
            Location = new Point(x, y);
        }

        protected void ResizeToDesign(int width, int height)
        {
            ClientSize = new Size(Ui.S(width), Ui.S(height));
            Content.Width = ClientSize.Width - Ui.S(2);
            Content.Height = ClientSize.Height - ContentTop - Ui.S(1);
        }

        /// <summary>嵌入主窗口作为分页时调用：隐藏自带标题栏/关闭按钮，内容铺满。</summary>
        protected void SetEmbedded()
        {
            ChromeHidden = true;
            Heading = "";
            ContentTop = 0;
            Content.SetBounds(Ui.S(1), Ui.S(1), ClientSize.Width - Ui.S(2), ClientSize.Height - Ui.S(2));
            Content.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            using (SolidBrush brush = new SolidBrush(Ui.Panel))
            {
                g.FillRectangle(brush, ClientRectangle);
            }
            using (Pen pen = new Pen(Ui.Line, 1f))
            {
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
            if (ChromeHidden)
            {
                return;
            }
            int headingX = Ui.S(22);
            if (ShowGear)
            {
                Rectangle gearRect = new Rectangle(Ui.S(22), (ContentTop - Ui.S(22)) / 2, Ui.S(22), Ui.S(22));
                Ui.FillRound(g, gearRect, Ui.S(6), Ui.PanelActive);
                using (Pen pen = new Pen(Ui.Accent, Math.Max(1.4f, Ui.Scale * 1.6f)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    int y1 = gearRect.Top + gearRect.Height * 3 / 10;
                    int y2 = gearRect.Top + gearRect.Height / 2;
                    int y3 = gearRect.Top + gearRect.Height * 7 / 10;
                    int left = gearRect.Left + Ui.S(5);
                    int right = gearRect.Right - Ui.S(5);
                    g.DrawLine(pen, left, y1, right, y1);
                    g.DrawLine(pen, left, y2, right, y2);
                    g.DrawLine(pen, left, y3, right, y3);
                    using (SolidBrush dot = new SolidBrush(Ui.Text))
                    {
                        int d = Ui.S(4);
                        g.FillEllipse(dot, left + (right - left) / 3 - d / 2, y1 - d / 2, d, d);
                        g.FillEllipse(dot, right - (right - left) / 3 - d / 2, y2 - d / 2, d, d);
                        g.FillEllipse(dot, left + (right - left) / 2 - d / 2, y3 - d / 2, d, d);
                    }
                }
                headingX = gearRect.Right + Ui.S(10);
            }
            Ui.DrawText(g, Heading, Ui.H1, Ui.Mix(Ui.TextDim, Ui.Text, _headingLight.Value),
                    new Rectangle(headingX, 0, Width - headingX - Ui.S(50), ContentTop),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            Rectangle close = CloseRect();
            float hot = _closeLight.Value;
            if (hot > 0) Ui.FillRound(g, close, Ui.S(6), Ui.Mix(Ui.Panel, Ui.T.CloseHoverBg, hot));
            using (Pen pen = new Pen(Ui.Mix(Ui.TextDim, Ui.T.CloseHoverFg, hot), 1.6f))
            {
                int pad = Ui.S(9);
                g.DrawLine(pen, close.Left + pad, close.Top + pad, close.Right - pad, close.Bottom - pad);
                g.DrawLine(pen, close.Right - pad, close.Top + pad, close.Left + pad, close.Bottom - pad);
            }
            using (Pen pen = new Pen(Ui.LineSoft, 1f))
            {
                g.DrawLine(pen, Ui.S(22), ContentTop - 1, Width - Ui.S(22), ContentTop - 1);
            }
        }

        private Rectangle CloseRect()
        {
            int size = Ui.S(30);
            return new Rectangle(Width - size - Ui.S(14), (ContentTop - size) / 2, size, size);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (ChromeHidden)
            {
                base.OnMouseDown(e);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                if (CloseRect().Contains(e.Location))
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                    return;
                }
                if (e.Y < ContentTop)
                {
                    Native.DragWindow(this, this);
                    return;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (ChromeHidden)
            {
                base.OnMouseMove(e);
                return;
            }
            _closeLight.To(CloseRect().Contains(e.Location) ? 1 : 0, Tok.MotionMs);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _closeLight.To(0, Tok.MotionMs);
            base.OnMouseLeave(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!ChromeHidden && e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
            base.OnKeyDown(e);
        }

        protected FlatButton MakeButton(string text, int x, int y, int width, bool primary)
        {
            FlatButton button = new FlatButton();
            button.Text = text;
            button.Left = Ui.S(x);
            button.Top = Ui.S(y);
            button.Width = Ui.S(width);
            button.Height = Ui.S(38);
            button.Primary = primary;
            Content.Controls.Add(button);
            return button;
        }

        protected Label MakeLabel(string text, int x, int y, int width, int height, Font font, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.Left = Ui.S(x);
            label.Top = Ui.S(y);
            label.Width = Ui.S(width);
            label.Height = Ui.S(height);
            label.Font = font;
            label.ForeColor = color;
            label.BackColor = Ui.Panel;
            label.AutoSize = false;
            Content.Controls.Add(label);
            return label;
        }

        protected Panel MakeField(int x, int y, int width, int height, out TextBox box)
        {
            Panel panel = new Panel();
            panel.Left = Ui.S(x);
            panel.Top = Ui.S(y);
            panel.Width = Ui.S(width);
            panel.Height = Ui.S(height);
            panel.BackColor = Ui.PanelActive;
            panel.Paint += delegate(object sender, PaintEventArgs e)
            {
                Ui.DrawRound(e.Graphics, new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), Ui.S(7), Ui.Line, 1f);
            };
            Content.Controls.Add(panel);

            TextBox tb = new TextBox();
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = Ui.PanelActive;
            tb.ForeColor = Ui.Text;
            tb.Font = Ui.Body;
            tb.Left = Ui.S(10);
            tb.Top = (panel.Height - tb.PreferredHeight) / 2;
            tb.Width = panel.Width - Ui.S(20);
            tb.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            panel.Controls.Add(tb);
            box = tb;
            return panel;
        }
    }

    /// <summary>主题色块。</summary>
    internal class ThemeChip : ChoiceControl
    {
        public int Index;

        public ThemeChip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            Palette p = Palettes.All[Index];
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Ui.FillRound(g, r, Ui.S(9), p.Bg);
            Ui.DrawRound(g, r, Ui.S(9), Ui.Mix(Ui.Mix(Ui.LineSoft, Ui.Line, HoverAmount), Ui.Accent, SelectionAmount), 1f + SelectionAmount);

            int dot = Ui.S(12);
            int x = Ui.S(12);
            int y = Ui.S(12);
            Color[] dots = new Color[] { p.Accent, p.PanelActive, p.Text };
            for (int i = 0; i < dots.Length; i++)
            {
                using (SolidBrush brush = new SolidBrush(dots[i]))
                {
                    g.FillEllipse(brush, x + i * (dot + Ui.S(5)), y, dot, dot);
                }
            }
            Ui.DrawText(g, p.Name, Ui.SmallBold, p.Text,
                    new Rectangle(Ui.S(12), Ui.S(34), Width - Ui.S(24), Ui.S(20)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            if (Selected)
            {
                Ui.DrawText(g, "✓", Ui.SmallBold, p.Accent,
                        new Rectangle(Width - Ui.S(26), Ui.S(8), Ui.S(16), Ui.S(16)),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

    }

    /// <summary>设置页左侧的分页按钮。</summary>
    internal class SideTab : ChoiceControl
    {

        public SideTab()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            Cursor = Cursors.Hand;
            TabStop = false;
            Height = Ui.S(42);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = Ui.Mix(SurfaceColor(Ui.Panel), Ui.PanelActive, SelectionAmount);
            Ui.FillRound(g, r, Ui.S(8), bg);
            if (SelectionAmount > 0)
                Ui.FillRound(g, new Rectangle(r.X, r.Y + Ui.S(8), Ui.S(3), r.Height - Ui.S(16)), Ui.S(2), Ui.Mix(bg, Ui.Accent, SelectionAmount));
            Ui.DrawText(g, Text, Ui.BodyBold, Ui.Mix(Ui.TextDim, Ui.Text, SelectionAmount),
                    new Rectangle(Ui.S(16), 0, Width - Ui.S(20), Height),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

    }

    /// <summary>网盘下载按钮：左侧单色图标底（与页面背景区分），右侧文字。</summary>
    internal class DownloadLinkButton : MotionControl
    {
        public event EventHandler Open;
        private string _badge = "";
        private string _title = "";

        public string Badge
        {
            get { return _badge; }
            set { _badge = value ?? ""; Invalidate(); }
        }

        public string Title
        {
            get { return _title; }
            set { _title = value ?? ""; Invalidate(); }
        }

        public DownloadLinkButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location) && Open != null)
            {
                Open(this, EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = SurfaceColor(Ui.BgSoft);
            Ui.FillRound(g, r, Ui.S(10), fill);
            Ui.DrawRound(g, r, Ui.S(10), Ui.Mix(Ui.LineSoft, Ui.Accent, HoverAmount), Ui.BorderWidth);
            int box = Ui.S(30);
            Rectangle icon = new Rectangle(Ui.S(12), (Height - box) / 2, box, box);
            Ui.FillRound(g, icon, Ui.S(8), Ui.PanelActive);
            Ui.DrawText(g, _badge, Ui.SmallBold, Ui.Accent, icon,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            Rectangle text = new Rectangle(icon.Right + Ui.S(10), 0,
                    Math.Max(Ui.S(20), Width - icon.Right - Ui.S(20)), Height);
            Ui.DrawText(g, _title, Ui.BodyBold, Ui.Text, text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>删除图标包确认：深色弹窗，默认焦点在取消上。</summary>
    internal class DeleteIconsConfirmForm : ModalForm
    {
        public DeleteIconsConfirmForm(string path)
            : base(Lang.T("删除图标包", "Delete icon pack"), 560, 280)
        {
            MakeLabel(Lang.T("确定删除图标包？", "Delete the icon pack?"), 24, 16, 512, 26, Ui.BodyBold, Ui.Text);
            Label pathLabel = MakeLabel(path, 24, 48, 512, 22, Ui.Mono, Ui.TextDim);
            pathLabel.AutoEllipsis = true;
            MakeLabel(Lang.T("删除并重启后，载具图标会显示为占位图；之后可以重新拖入或从网盘下载。", "Vehicle icons will show as placeholders after deleting and restarting. You can drag in the pack again or download it later."),
                      24, 84, 512, 40, Ui.Small, Ui.TextDim);

            FlatButton cancel = MakeButton(Lang.T(Lang.T("取消", "Cancel"), "Cancel"), 300, 190, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton delete = MakeButton(Lang.T("删除", "Delete"), 408, 190, 120, false);
            delete.Danger = true;
            delete.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Shown += delegate
            {
                int y = Content.Height - Ui.S(18) - Ui.S(38);
                delete.SetBounds(Content.Width - Ui.S(24) - Ui.S(120), y, Ui.S(120), Ui.S(38));
                cancel.SetBounds(delete.Left - Ui.S(10) - Ui.S(96), y, Ui.S(96), Ui.S(38));
                cancel.Focus();
            };
        }
    }

    /// <summary>深色信息提示：单一「确定」按钮。</summary>
    internal class InfoDialog : ModalForm
    {
        public InfoDialog(string title, string message)
            : base(title, 560, 260)
        {
            Label text = MakeLabel(message, 24, 16, 512, 120, Ui.Body, Ui.Text);
            text.AutoEllipsis = true;
            FlatButton ok = MakeButton(Lang.T("确定", "OK"), 440, 180, 96, true);
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Shown += delegate
            {
                int y = Content.Height - Ui.S(18) - Ui.S(38);
                ok.SetBounds(Content.Width - Ui.S(24) - Ui.S(96), y, Ui.S(96), Ui.S(38));
                ok.Focus();
            };
        }
    }

    /// <summary>需要重启时的二选一：稍后重启（默认）或立刻重启。</summary>
    internal class RestartChoiceDialog : ModalForm
    {
        public RestartChoiceDialog(string message)
            : base(Lang.T("需要重启", "Restart required"), 520, 250)
        {
            Label text = MakeLabel(message, 24, 16, 472, 88, Ui.Body, Ui.Text);
            text.AutoEllipsis = true;
            MakeLabel(Lang.T("选择「立刻重启」后约 2 秒自动重新打开程序。", "The program will reopen automatically about 2 seconds after choosing Restart now."),
                      24, 112, 472, 20, Ui.Small, Ui.TextFaint);

            FlatButton later = MakeButton(Lang.T("稍后重启", "Restart later"), 278, 160, 100, false);
            later.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton now = MakeButton(Lang.T("立刻重启", "Restart now"), 390, 160, 100, true);
            now.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Shown += delegate
            {
                int y = Content.Height - Ui.S(18) - Ui.S(38);
                now.SetBounds(Content.Width - Ui.S(24) - Ui.S(100), y, Ui.S(100), Ui.S(38));
                later.SetBounds(now.Left - Ui.S(10) - Ui.S(100), y, Ui.S(100), Ui.S(38));
                later.Focus();
            };
        }
    }

    internal class SettingsForm : ModalForm
    {
        private TextBox _dirBox;
        private CheckRow _animRow;
        private CheckRow _voiceCheck;
        private bool _resetVoicePrompt;
        private CheckRow _backupRow;
        private Label _zoomLabel;
        private Label _keepLabel;
        private readonly List<ThemeChip> _chips = new List<ThemeChip>();
        private Panel _pageUi;
        private Panel _pagePrefs;
        private Panel _pageCert;
        private Panel _pageUpdate;
        private SideTab _tabUi;
        private SideTab _tabPrefs;
        private SideTab _tabCert;
        private SideTab _tabUpdate;
        private Panel _pageDonate;
        private SideTab _tabDonate;
        private Image _donateAlipay;
        private Image _donateWechat;
        private Label _certState;
        private Label _certDetail;
        private FlatButton _certAdd;
        private FlatButton _certRemove;
        private UpdateCheckSection _updateSection;
        private Panel _logScroll;
        private SettingsLogView _logView;
        private Label _logTitle;
        private Label _logHint;
        private Label _logCount;
        private Panel _logDivider;
        private FlatButton _logMore;
        private RemoteUpdate _remoteUpdate;
        private int _shownVersions = 5;
        private int _startPage;
        private int _theme;
        private int _zoom;
        private int _keepValue;
        private int _missingPolicy;
        private FlatButton _policyAsk;
        private FlatButton _policyAuto;
        private FlatButton _policyOff;
        private BufferedPanel _pageIcons;
        private SideTab _tabIcons;

        public bool NeedRestart;

        public SettingsForm()
            : this(0)
        {
        }

        public SettingsForm(int startPage)
            : base(Lang.T("设置", "Settings"), 840, 640)
        {
            ShowGear = true;
            _theme = Config.ThemeIndex;
            _zoom = Config.ZoomPercent;
            _keepValue = Config.KeepBackups;
            _missingPolicy = Config.MissingFolderPolicy;

            int pageWidth = 608;
            int pageHeight = 512;

            _pageUi = new BufferedPanel();
            _pageUi.BackColor = Ui.Panel;
            _pageUi.SetBounds(Ui.S(200), Ui.S(12), Ui.S(pageWidth), Ui.S(pageHeight));
            Content.Controls.Add(_pageUi);

            _pagePrefs = new BufferedPanel();
            _pagePrefs.BackColor = Ui.Panel;
            _pagePrefs.SetBounds(Ui.S(200), Ui.S(12), Ui.S(pageWidth), Ui.S(pageHeight));
            _pagePrefs.Visible = false;
            Content.Controls.Add(_pagePrefs);

            _pageCert = new BufferedPanel();
            _pageCert.BackColor = Ui.Panel;
            _pageCert.SetBounds(Ui.S(200), Ui.S(12), Ui.S(pageWidth), Ui.S(pageHeight));
            _pageCert.Visible = false;
            Content.Controls.Add(_pageCert);

            _pageUpdate = new BufferedPanel();
            _pageUpdate.BackColor = Ui.Panel;
            _pageUpdate.SetBounds(Ui.S(200), Ui.S(12), Ui.S(pageWidth), Ui.S(pageHeight));
            _pageUpdate.Visible = false;
            Content.Controls.Add(_pageUpdate);

            _pageIcons = new BufferedPanel();
            _pageIcons.BackColor = Ui.Panel;
            _pageIcons.SetBounds(Ui.S(200), Ui.S(12), Ui.S(pageWidth), Ui.S(pageHeight));
            _pageIcons.Visible = false;
            Content.Controls.Add(_pageIcons);

            _pageDonate = new BufferedPanel();
            _pageDonate.BackColor = Ui.Panel;
            _pageDonate.SetBounds(Ui.S(200), Ui.S(12), Ui.S(pageWidth), Ui.S(pageHeight));
            _pageDonate.Visible = false;
            Content.Controls.Add(_pageDonate);

            _tabUi = new SideTab();
            _tabUi.Text = Lang.T("界面设置", "Appearance");
            _tabUi.Selected = true;
            _tabUi.SetBounds(Ui.S(16), Ui.S(16), Ui.S(168), Ui.S(42));
            _tabUi.Click += delegate { SelectPage(0); };
            Content.Controls.Add(_tabUi);

            _tabPrefs = new SideTab();
            _tabPrefs.Text = Lang.T("使用偏好", "Preferences");
            _tabPrefs.SetBounds(Ui.S(16), Ui.S(64), Ui.S(168), Ui.S(42));
            _tabPrefs.Click += delegate { SelectPage(1); };
            Content.Controls.Add(_tabPrefs);

            _tabCert = new SideTab();
            _tabCert.Text = Lang.T(Lang.T("发布者签名", "Publisher signature"), "Publisher");
            _tabCert.SetBounds(Ui.S(16), Ui.S(112), Ui.S(168), Ui.S(42));
            _tabCert.Click += delegate { SelectPage(2); };
            Content.Controls.Add(_tabCert);

            _tabIcons = new SideTab();
            _tabIcons.Text = Lang.T("涂装包", "Icon pack");
            _tabIcons.SetBounds(Ui.S(16), Ui.S(208), Ui.S(168), Ui.S(42));
            _tabIcons.Click += delegate { SelectPage(5); };
            Content.Controls.Add(_tabIcons);

            _tabUpdate = new SideTab();
            _tabUpdate.Text = Lang.T("更新与日志", "Updates");
            _tabUpdate.SetBounds(Ui.S(16), Ui.S(160), Ui.S(168), Ui.S(42));
            _tabUpdate.Click += delegate { SelectPage(3); };
            Content.Controls.Add(_tabUpdate);

            _tabDonate = new SideTab();
            _tabDonate.Text = Lang.T(Lang.T("关于", "About"), "About");
            _tabDonate.SetBounds(Ui.S(16), Content.Height - Ui.S(58), Ui.S(168), Ui.S(42));
            _tabDonate.Click += delegate { SelectPage(4); };
            Content.Controls.Add(_tabDonate);

            BuildUiPage();
            BuildPrefsPage();
            BuildCertPage();
            BuildUpdatePage();
            BuildDonatePage();
            BuildIconsPage();

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 610, 536, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton save = MakeButton(Lang.T("保存", "Save"), 718, 536, 98, true);
            save.Click += delegate { SaveSettings(); };

            // 分页切换放到 OnShown：此时句柄/滚动容器都已创建，避免在构造函数里提前布局。
            _startPage = startPage;
        }

        private void SelectPage(int page)
        {
            _pageUi.Visible = page == 0;
            _pagePrefs.Visible = page == 1;
            _pageCert.Visible = page == 2;
            _pageUpdate.Visible = page == 3;
            _pageDonate.Visible = page == 4;
            _pageIcons.Visible = page == 5;
            _tabUi.Selected = page == 0;
            _tabPrefs.Selected = page == 1;
            _tabCert.Selected = page == 2;
            _tabUpdate.Selected = page == 3;
            _tabDonate.Selected = page == 4;
            _tabIcons.Selected = page == 5;
            _tabUi.Invalidate();
            _tabPrefs.Invalidate();
            _tabCert.Invalidate();
            _tabUpdate.Invalidate();
            _tabDonate.Invalidate();
            _tabIcons.Invalidate();
            if (page == 2)
            {
                RefreshCert();
            }
            else if (page == 3)
            {
                if (_updateSection != null)
                {
                    _updateSection.Activate();
                }
                LayoutUpdatePage();
                if (_logScroll != null)
                {
                    Native.ThemeScrollbars(_logScroll);
                    _logScroll.AutoScrollPosition = new Point(0, 0);
                }
            }
        }

        private Label PageLabel(Control page, string text, int x, int y, int w, int h, Font font, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.Left = Ui.S(x);
            label.Top = Ui.S(y);
            label.Width = Ui.S(w);
            label.Height = Ui.S(h);
            label.Font = font;
            label.ForeColor = color;
            label.BackColor = Ui.Panel;
            label.AutoSize = false;
            page.Controls.Add(label);
            return label;
        }

        private FlatButton PageButton(Control page, string text, int x, int y, int w, bool primary)
        {
            FlatButton button = new FlatButton();
            button.Text = text;
            button.Left = Ui.S(x);
            button.Top = Ui.S(y);
            button.Width = Ui.S(w);
            button.Height = Ui.S(38);
            button.Primary = primary;
            button.BackColor = Ui.Panel;
            page.Controls.Add(button);
            return button;
        }

        private TextBox PageField(Control page, int x, int y, int w, int h)
        {
            Panel panel = new Panel();
            panel.Left = Ui.S(x);
            panel.Top = Ui.S(y);
            panel.Width = Ui.S(w);
            panel.Height = Ui.S(h);
            panel.BackColor = Ui.PanelActive;
            panel.Paint += delegate(object sender, PaintEventArgs e)
            {
                Ui.DrawRound(e.Graphics, new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), Ui.S(7), Ui.Line, 1f);
            };
            page.Controls.Add(panel);

            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Ui.PanelActive;
            box.ForeColor = Ui.Text;
            box.Font = Ui.Body;
            box.Left = Ui.S(10);
            box.Top = (panel.Height - box.PreferredHeight) / 2;
            box.Width = panel.Width - Ui.S(20);
            box.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            panel.Controls.Add(box);
            return box;
        }

        private void BuildUiPage()
        {
            PageLabel(_pageUi, Lang.T("主题", "Theme"), 8, 6, 120, 22, Ui.SmallBold, Ui.TextDim);
            int chipCount = Palettes.All.Length;
            int chipMargin = Ui.S(8);
            int chipGap = Ui.S(10);
            int chipWidth = Math.Max(Ui.S(96),
                (_pageUi.Width - chipMargin * 2 - chipGap * (chipCount - 1)) / Math.Max(1, chipCount));
            for (int i = 0; i < chipCount; i++)
            {
                ThemeChip chip = new ThemeChip();
                chip.Index = i;
                chip.Selected = i == _theme;
                chip.Left = chipMargin + i * (chipWidth + chipGap);
                chip.Top = Ui.S(32);
                chip.Width = chipWidth;
                chip.Height = Ui.S(62);
                chip.BackColor = Ui.Panel;
                chip.Click += delegate(object sender, EventArgs args)
                {
                    ThemeChip clicked = (ThemeChip)sender;
                    _theme = clicked.Index;
                    for (int c = 0; c < _chips.Count; c++)
                    {
                        _chips[c].Selected = _chips[c].Index == _theme;
                        _chips[c].Invalidate();
                    }
                };
                _chips.Add(chip);
                _pageUi.Controls.Add(chip);
            }

            PageLabel(_pageUi, Lang.T("缩放", "Zoom"), 8, 118, 60, 20, Ui.SmallBold, Ui.TextDim);
            int zoomValueWidth = Math.Max(Ui.S(70), TextRenderer.MeasureText("150%", Ui.BodyBold).Width + Ui.S(24));
            int zoomButtonWidth = Ui.S(38);
            // “缩放”标签宽 60，按钮从 72 开始，避免标签的实底盖住按钮左边缘。
            int zoomX = Ui.S(72);
            FlatButton zoomOut = PageButton(_pageUi, "－", 72, 112, 38, false);
            zoomOut.Click += delegate { ChangeZoom(-5); };
            zoomX += zoomButtonWidth + Ui.S(4);
            _zoomLabel = PageLabel(_pageUi, _zoom + "%", 0, 112, 70, 38, Ui.BodyBold, Ui.Text);
            _zoomLabel.Left = zoomX;
            _zoomLabel.Width = zoomValueWidth;
            _zoomLabel.TextAlign = ContentAlignment.MiddleCenter;
            zoomX += zoomValueWidth + Ui.S(4);
            FlatButton zoomIn = PageButton(_pageUi, "＋", 0, 112, 38, false);
            zoomIn.Left = zoomX;
            zoomIn.Click += delegate { ChangeZoom(5); };
            zoomX += zoomButtonWidth + Ui.S(12);
            // 这里传入的是已缩放的物理坐标，直接设 Left/Width，不能再经 PageLabel 二次 Ui.S。
            Label zoomHint = PageLabel(_pageUi, Lang.T("75% – 150%，修改后需要重启程序生效。", "75% – 150%; restart the program to apply."),
                      0, 120, 10, 20, Ui.Small, Ui.TextFaint);
            zoomHint.Left = zoomX;
            zoomHint.Width = Math.Max(Ui.S(120), _pageUi.Width - zoomX - Ui.S(8));

            _animRow = new CheckRow();
            _animRow.Title = Lang.T("界面动画", "UI animations");
            _animRow.Subtitle = Lang.T("按钮、分页和卡片过渡，跟随系统动画偏好", "Buttons, tabs and cards follow system motion settings");
            _animRow.Checked = Config.Animations;
            _animRow.AccessibleName = _animRow.Title;
            _animRow.AccessibleRole = AccessibleRole.CheckButton;
            _animRow.Left = Ui.S(4);
            _animRow.Top = Ui.S(166);
            _animRow.Width = Ui.S(600);
            _animRow.Height = Ui.S(48);
            _animRow.BackColor = Ui.Panel;
            _pageUi.Controls.Add(_animRow);

            PageLabel(_pageUi, Lang.T("当前的界面缩放会按显示器 DPI 自动适配，高分屏觉得字发虚时可以在这里调大。", "UI scale follows the display DPI automatically; increase it if text looks blurry on high-DPI screens."),
                      8, 226, 590, 40, Ui.Small, Ui.TextFaint);
            PageLabel(_pageUi, Lang.T("主题和缩放修改后需要重启程序才会完全生效。", "Theme and zoom changes take full effect after restarting the program."),
                      8, 266, 590, 20, Ui.Small, Ui.Accent);

            PageLabel(_pageUi, Lang.T("语音包", "Voice packs"), 8, 314, 350, 24, Ui.BodyBold, Ui.Text);
            _voiceCheck = new CheckRow
            {
                Title = Lang.T("打开语音包页面时检测 config.blk", "Check config.blk when opening Voice packs"),
                Subtitle = Lang.T("关闭后仍可查看和导入语音包", "Listing and importing remain available"),
                Checked = Config.CheckVoiceConfig,
                AccessibleRole = AccessibleRole.CheckButton
            };
            _voiceCheck.AccessibleName = _voiceCheck.Title;
            _voiceCheck.SetBounds(Ui.S(4), Ui.S(346), Ui.S(600), Ui.S(48));
            _pageUi.Controls.Add(_voiceCheck);
            FlatButton reset = PageButton(_pageUi, Lang.T("重置提示", "Reset prompt"), 8, 406, 146, false);
            reset.Click += delegate
            {
                _resetVoicePrompt = true;
                reset.Text = Lang.T("保存后重置", "Reset on save");
                reset.Enabled = false;
            };
        }

        private void BuildPrefsPage()
        {
            PageLabel(_pagePrefs, Lang.T("游戏目录", "Game folder"), 8, 6, 200, 22, Ui.SmallBold, Ui.TextDim);
            _dirBox = PageField(_pagePrefs, 8, 30, 592, 40);
            _dirBox.Text = Config.GameDir;

            PageButton(_pagePrefs, Lang.T("自动检测", "Auto-detect"), 500, 78, 90, false).Click += delegate
            {
                string best = GameLocator.FindBest();
                if (string.IsNullOrEmpty(best))
                {
                    MessageBox.Show(this, Lang.T("没有找到战雷安装目录，请手动选择。", "War Thunder installation not found. Please select it manually."), Lang.T("自动检测", "Auto-detect"),
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                _dirBox.Text = best;
            };
            PageButton(_pagePrefs, Lang.T("浏览…", "Browse…"), 402, 78, 90, false).Click += delegate
            {
                using (FolderBrowserDialog dialog = new FolderBrowserDialog())
                {
                    dialog.Description = Lang.T("选择 War Thunder 安装目录", "Select the War Thunder install folder");
                    dialog.SelectedPath = _dirBox.Text;
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        _dirBox.Text = dialog.SelectedPath;
                    }
                }
            };

            PageLabel(_pagePrefs, Lang.T("导入", "Import"), 8, 136, 100, 22, Ui.SmallBold, Ui.TextDim);
            _backupRow = new CheckRow();
            _backupRow.Title = Lang.T("导入前备份旧文件夹", "Back up old folders before import");
            _backupRow.Subtitle = Lang.T("旧内容会复制到安装目录的 backups 里，不会写进战雷目录", "Old content is copied to backups in the install folder, never into the game folder");
            _backupRow.Checked = Config.Backup;
            _backupRow.Left = Ui.S(4);
            _backupRow.Top = Ui.S(160);
            _backupRow.Width = Ui.S(600);
            _backupRow.Height = Ui.S(48);
            _backupRow.BackColor = Ui.Panel;
            _pagePrefs.Controls.Add(_backupRow);

            PageLabel(_pagePrefs, Lang.T("保留最近几份", "Keep latest"), 8, 220, 110, 20, Ui.Small, Ui.TextFaint);
            FlatButton keepMinus = PageButton(_pagePrefs, "－", 116, 214, 34, false);
            keepMinus.Click += delegate { ChangeKeep(-1); };
            _keepLabel = PageLabel(_pagePrefs, _keepValue.ToString(), 156, 214, 54, 38, Ui.BodyBold, Ui.Text);
            _keepLabel.TextAlign = ContentAlignment.MiddleCenter;
            FlatButton keepPlus = PageButton(_pagePrefs, "＋", 216, 214, 34, false);
            keepPlus.Click += delegate { ChangeKeep(1); };
            PageLabel(_pagePrefs, Lang.T("份（1–50），旧备份会被自动清理", "copies (1–50); older backups are cleaned up automatically"), 264, 222, 300, 20, Ui.Small, Ui.TextFaint);

            PageLabel(_pagePrefs, Lang.T("安装目录", "Install folder"), 8, 276, 120, 20, Ui.SmallBold, Ui.TextDim);
            PageLabel(_pagePrefs, Config.InstallDir, 8, 298, 420, 20, Ui.Small, Ui.TextDim);
            PageButton(_pagePrefs, Lang.T("打开", "Open"), 440, 288, 70, false).Click += delegate { OpenFolder(Config.InstallDir); };
            PageButton(_pagePrefs, Lang.T("备份", "Back up"), 518, 288, 70, false).Click += delegate { OpenFolder(Config.BackupDir); };
            PageLabel(_pagePrefs, Lang.T("备份、日志、缓存都在安装目录里，不会写进战雷目录。", "Backups, logs and cache live in the install folder, never in the game folder."),
                      8, 330, 590, 20, Ui.Small, Ui.TextFaint);
            PageLabel(_pagePrefs, Lang.T("程序 v", "App v") + AppInfo.VersionText + Lang.T(" · 数据 ", " · data ") + AppInfo.DataVersionText,
                      8, 346, 260, 18, Ui.Small, Ui.TextFaint);

            PageButton(_pagePrefs, Lang.T("查看导入日志", "View import log"), 8, 366, 130, false).Click += delegate
            {
                OpenFolder(Config.LogDir);
            };
            PageButton(_pagePrefs, Lang.T("打开安装目录", "Open install folder"), 148, 366, 130, false).Click += delegate
            {
                OpenFolder(Config.InstallDir);
            };
            // 与「安装/更新完成」窗口共用同一份更新日志数据（ReleaseLog），不另写文案。
            PageButton(_pagePrefs, Lang.T("历史版本", "Version history"), 288, 366, 110, false).Click += delegate
            {
                using (UpdateNotesForm form = UpdateNotesForm.History())
                {
                    form.ShowDialog(this);
                }
            };

            PageLabel(_pagePrefs, Lang.T("缺少涂装目录时", "When a skin folder is missing"), 8, 406, 180, 20, Ui.SmallBold, Ui.TextDim);
            _policyAsk = PageButton(_pagePrefs, Lang.T("每次询问", "Ask every time"), 8, 428, 124, false);
            _policyAsk.Click += delegate { SetMissingPolicy(0); };
            _policyAuto = PageButton(_pagePrefs, Lang.T("自动创建", "Create automatically"), 140, 428, 124, false);
            _policyAuto.Click += delegate { SetMissingPolicy(1); };
            _policyOff = PageButton(_pagePrefs, Lang.T("关闭", "Off"), 272, 428, 90, false);
            _policyOff.Click += delegate { SetMissingPolicy(2); };
            RefreshPolicyButtons();
        }

        private void SetMissingPolicy(int policy)
        {
            _missingPolicy = Math.Max(0, Math.Min(2, policy));
            RefreshPolicyButtons();
        }

        private void RefreshPolicyButtons()
        {
            if (_policyAsk == null)
            {
                return;
            }
            _policyAsk.Primary = _missingPolicy == 0;
            _policyAuto.Primary = _missingPolicy == 1;
            _policyOff.Primary = _missingPolicy == 2;
            _policyAsk.Invalidate();
            _policyAuto.Invalidate();
            _policyOff.Invalidate();
        }

        /// <summary>
        /// 「更新与日志」页：上方检查更新，下方平铺更新日志。日志与安装完成窗口同源
        /// （assets\data\updates.dat → ReleaseLog），界面不另写版本文案。
        /// </summary>
        private void BuildDonatePage()
        {
            _donateAlipay = LoadDonateImage("donate_alipay.jpg");
            _donateWechat = LoadDonateImage("donate_wechat.png");
            PageLabel(_pageDonate, Lang.T("关于", "About"), 8, 4, 240, 30, Ui.H1, Ui.Text);
            PageLabel(_pageDonate, Lang.T("战雷涂装管理器  ", "WTSkinManager  ") + BuildInfo.HeaderText, 8, 40, 580, 22, Ui.Small, Ui.TextDim);
            PageLabel(_pageDonate, Lang.T("War Thunder 自定义涂装的识别、导入与管理工具。个人开发，与 Gaijin Entertainment 无关联。", "A tool to detect, import and manage War Thunder custom skins. Individually developed; not affiliated with Gaijin Entertainment."),
                      8, 64, 580, 40, Ui.Small, Ui.TextDim);
            PageButton(_pageDonate, Lang.T("GitHub 仓库", "GitHub"), 8, 106, 118, true).Click += delegate { OpenUrl(Config.RepoUrl); };
            PageButton(_pageDonate, Lang.T("问题反馈", "Issues"), 134, 106, 92, false).Click += delegate { OpenUrl(Config.RepoUrl + "/issues"); };
            PageButton(_pageDonate, Lang.T("开源协议", "License"), 234, 106, 92, false).Click += delegate { OpenUrl(Config.RepoUrl + "/blob/main/LICENSE"); };
            PageLabel(_pageDonate, Lang.T("赞助我", "Support me"), 8, 152, 200, 24, Ui.BodyBold, Ui.Text);
            PageLabel(_pageDonate, Lang.T("如果这个工具帮到了你，可以扫码支持一下；完全自愿，不影响任何功能。", "If this tool helps you, you can scan to support it. Completely optional and does not affect any feature."),
                      8, 176, 580, 20, Ui.Small, Ui.TextDim);
            AddDonateCard(_pageDonate, _donateAlipay, Lang.T("支付宝", "Alipay"), 24, 204);
            AddDonateCard(_pageDonate, _donateWechat, Lang.T("微信支付", "WeChat Pay"), 320, 204);
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
            }
        }

        private void AddDonateCard(Panel page, Image image, string caption, int x, int y)
        {
            Panel card = new Panel();
            card.BackColor = Ui.Panel;
            card.SetBounds(Ui.S(x), Ui.S(y), Ui.S(252), Ui.S(276));
            card.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Ui.Smooth(g);
                Rectangle r = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                Ui.FillRound(g, r, Ui.S(10), Ui.BgSoft);
                Ui.DrawRound(g, r, Ui.S(10), Ui.LineSoft, 1f);
                if (image != null)
                {
                    Rectangle area = new Rectangle(Ui.S(12), Ui.S(12), card.Width - Ui.S(24), card.Height - Ui.S(68));
                    float scale = Math.Min((float)area.Width / image.Width, (float)area.Height / image.Height);
                    int w = Math.Max(1, (int)(image.Width * scale));
                    int h = Math.Max(1, (int)(image.Height * scale));
                    Rectangle target = new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
                    System.Drawing.Drawing2D.InterpolationMode old = g.InterpolationMode;
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(image, target);
                    g.InterpolationMode = old;
                }
                Ui.DrawText(g, caption, Ui.BodyBold, Ui.Text,
                        new Rectangle(0, card.Height - Ui.S(50), card.Width, Ui.S(24)), Ui.Center);
                Ui.DrawText(g, Lang.T("扫码赞助", "Scan to support"), Ui.Small, Ui.TextFaint,
                        new Rectangle(0, card.Height - Ui.S(26), card.Width, Ui.S(20)), Ui.Center);
            };
            page.Controls.Add(card);
        }

        private static Image LoadDonateImage(string resource)
        {
            try
            {
                using (Stream stream = typeof(SettingsForm).Assembly.GetManifestResourceStream(resource))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    using (MemoryStream ms = new MemoryStream())
                    {
                        stream.CopyTo(ms);
                        ms.Position = 0;
                        using (Bitmap bmp = new Bitmap(ms))
                        {
                            return new Bitmap(bmp);
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>「涂装包」页：三个网盘并排下载入口 + 拖入 vehicles.zip 一键导入。</summary>
        private void BuildIconsPage()
        {
            PageLabel(_pageIcons, Lang.T("涂装包下载", "Icon pack download"), 8, 2, 240, 30, Ui.H1, Ui.Text);
            PageLabel(_pageIcons, Lang.T("载具图标包属于第三方素材，不随软件、发行 zip 或 GitHub 提供，需要单独下载。", "Vehicle icons are third-party artwork and are not included in the app, release zip or GitHub. Download them separately."),
                      8, 36, 592, 22, Ui.Small, Ui.TextDim);
            PageLabel(_pageIcons, Lang.T("解压后把 vehicles.zip 拖到下方虚线区域，或放到程序目录后重启程序。", "Extract vehicles.zip below, or place it in the program folder and restart the app."),
                      8, 60, 592, 22, Ui.Small, Ui.TextDim);

            PageLabel(_pageIcons, Lang.T("下载地址", "Download links"), 8, 96, 140, 22, Ui.SmallBold, Ui.TextDim);
            DownloadLinkButton baidu = new DownloadLinkButton();
            baidu.Badge = Lang.T("百", "B");
            baidu.Title = Lang.T("百度网盘", "Baidu Pan");
            baidu.SetBounds(Ui.S(8), Ui.S(122), Ui.S(139), Ui.S(56));
            baidu.Open += delegate { OpenUrl("https://pan.baidu.com/s/1DMcRFAl16eaxmwVnKb-lEA?pwd=bedy"); };
            _pageIcons.Controls.Add(baidu);
            DownloadLinkButton quark = new DownloadLinkButton();
            quark.Badge = Lang.T("夸", "Q");
            quark.Title = Lang.T("夸克网盘", "Quark");
            quark.SetBounds(Ui.S(159), Ui.S(122), Ui.S(139), Ui.S(56));
            quark.Open += delegate { OpenUrl("https://pan.quark.cn/s/dad0fa59501a"); };
            _pageIcons.Controls.Add(quark);
            DownloadLinkButton pan123 = new DownloadLinkButton();
            pan123.Badge = "123";
            pan123.Title = Lang.T("123 云盘", "123 Pan");
            pan123.SetBounds(Ui.S(310), Ui.S(122), Ui.S(139), Ui.S(56));
            pan123.Open += delegate { OpenUrl("https://1816316610.share.123pan.cn/123pan/mqhqVv-QiRG3?pwd=ilAq#"); };
            _pageIcons.Controls.Add(pan123);
            DownloadLinkButton google = new DownloadLinkButton();
            google.Badge = "G";
            google.Title = Lang.T("谷歌云盘", "Google Drive");
            google.SetBounds(Ui.S(461), Ui.S(122), Ui.S(139), Ui.S(56));
            google.Open += delegate { OpenUrl("https://drive.google.com/file/d/1Xgo_oAew1j6c37l1pP0UnnIR8sXJ6fiU/view?usp=sharing"); };
            _pageIcons.Controls.Add(google);

            PageLabel(_pageIcons, Lang.T("图标包约 291 MB（单文件，非分卷）：下载后解压得到 vehicles.zip，可放到程序目录或直接拖入下方区域。", "The icon pack is about 291 MB as a single archive: extract it to get vehicles.zip, then place it in the program folder or drop it below."),
                      8, 190, 592, 22, Ui.Small, Ui.TextFaint);

            Panel drop = new Panel();
            drop.BackColor = Ui.Panel;
            drop.SetBounds(Ui.S(8), Ui.S(226), Ui.S(592), Ui.S(116));
            drop.AllowDrop = true;
            drop.Cursor = Cursors.Hand;
            bool hot = false;
            drop.Paint += delegate(object sender, PaintEventArgs e)
            {
                Ui.Smooth(e.Graphics);
                Rectangle r = new Rectangle(0, 0, drop.Width - 1, drop.Height - 1);
                Ui.FillRound(e.Graphics, r, Ui.S(10), hot ? Ui.PanelHover : Ui.BgSoft);
                using (Pen pen = new Pen(hot ? Ui.Accent : Ui.Stroke, Math.Max(1f, Ui.BorderWidth)))
                {
                    pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                    Ui.DrawRound(e.Graphics, r, Ui.S(10), pen.Color, (int)pen.Width);
                }
                Ui.DrawText(e.Graphics, Lang.T("把 vehicles.zip 拖到这里导入", "Drop vehicles.zip here to import"), Ui.BodyBold,
                        Ui.Text, new Rectangle(Ui.S(12), Ui.S(20), drop.Width - Ui.S(24), Ui.S(24)),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                Ui.DrawText(e.Graphics, Lang.T("会自动复制到程序目录；旧图标包会保留为 .bak 备份。", "It is copied to the program folder; the old pack is kept as a .bak backup."),
                        Ui.Small, Ui.TextFaint,
                        new Rectangle(Ui.S(12), Ui.S(52), drop.Width - Ui.S(24), Ui.S(20)),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                Ui.DrawText(e.Graphics, Lang.T("也可以直接点击这里选择文件。", "You can also click here to choose a file."),
                        Ui.Small, Ui.TextFaint,
                        new Rectangle(Ui.S(12), Ui.S(76), drop.Width - Ui.S(24), Ui.S(20)),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            };
            drop.DragEnter += delegate(object sender, DragEventArgs e)
            {
                hot = e.Data.GetDataPresent(DataFormats.FileDrop);
                e.Effect = hot ? DragDropEffects.Copy : DragDropEffects.None;
                drop.Invalidate();
            };
            drop.DragLeave += delegate { hot = false; drop.Invalidate(); };
            drop.DragDrop += delegate(object sender, DragEventArgs e)
            {
                hot = false;
                drop.Invalidate();
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0)
                {
                    ImportIconPackage(files[0]);
                }
            };
            drop.Click += delegate
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = Lang.T("选择涂装包 vehicles.zip", "Select icon pack vehicles.zip");
                    dialog.Filter = Lang.T("图标包 (*.zip)|*.zip|所有文件 (*.*)|*.*", "Icon pack (*.zip)|*.zip|All files (*.*)|*.*");
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        ImportIconPackage(dialog.FileName);
                    }
                }
            };
            _pageIcons.Controls.Add(drop);

            PageLabel(_pageIcons, Lang.T("缺少图标包时程序仍可正常使用，只是显示占位图；导入后重启程序生效。", "The app still works without the icon pack and shows placeholders; restart after importing."),
                      8, 354, 592, 20, Ui.Small, Ui.TextFaint);
            PageButton(_pageIcons, Lang.T("打开程序目录", "Open program folder"), 8, 380, 140, false).Click += delegate
            {
                OpenFolder(Config.InstallDir);
            };
            FlatButton deleteIcons = PageButton(_pageIcons, Lang.T("删除图标包", "Delete icon pack"), 160, 380, 140, false);
            deleteIcons.Danger = true;
            deleteIcons.Click += delegate
            {
                string target = Path.Combine(Config.ExeDir, "vehicles.zip");
                if (!File.Exists(target))
                {
                    MessageBox.Show(this, Lang.T("程序目录下没有 vehicles.zip。", "vehicles.zip was not found in the program folder."), Lang.T("删除图标包", "Delete icon pack"),
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                bool confirmed;
                using (DeleteIconsConfirmForm form = new DeleteIconsConfirmForm(target))
                {
                    confirmed = form.ShowDialog(this) == DialogResult.OK;
                }
                if (!confirmed)
                {
                    return;
                }
                try
                {
                    VehicleIcons.CloseCache();
                    File.Delete(target);
                    Config.Log("删除图标包：" + target);
                    using (InfoDialog info = new InfoDialog(Lang.T("删除图标包", "Delete icon pack"),
                        Lang.T("已删除：", "Deleted: ") + target + Lang.T("\r\n\r\n重启程序后图标会变为占位图，可随时重新拖入或从网盘下载。", "\r\n\r\nIcons will show placeholders after restart; you can drag the pack in again or download it later.")))
                    {
                        info.ShowDialog(this);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Lang.T("删除失败：", "Delete failed: ") + ex.Message, Lang.T("删除图标包", "Delete icon pack"),
                                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
        }

        /// <summary>校验并导入拖入的 vehicles.zip：必须是合法图标包，复制到程序目录并备份旧包。</summary>
        private void ImportIconPackage(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return;
            }
            if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, Lang.T("请拖入解压后的 vehicles.zip；.7z 等压缩包需要先用 7-Zip 解压。", "Drop the extracted vehicles.zip; other archives such as .7z must be extracted with 7-Zip first."),
                                Lang.T("导入图标包", "Import icon pack"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                using (System.IO.Compression.ZipArchive zip =
                       System.IO.Compression.ZipFile.OpenRead(path))
                {
                    bool manifest = false;
                    int icons = 0;
                    for (int i = 0; i < zip.Entries.Count; i++)
                    {
                        string name = zip.Entries[i].FullName;
                        if (string.Equals(name, "manifest.json", StringComparison.OrdinalIgnoreCase))
                        {
                            manifest = true;
                        }
                        else if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        {
                            icons++;
                        }
                    }
                    if (!manifest || icons == 0)
                    {
                        MessageBox.Show(this, Lang.T("这不是有效的涂装包：缺少 manifest.json 或图标文件。", "This is not a valid icon pack: manifest.json or icons are missing."),
                                        Lang.T("导入图标包", "Import icon pack"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, Lang.T("无法读取该 zip：", "Cannot read this zip: ") + ex.Message, Lang.T("导入图标包", "Import icon pack"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            string target = Path.Combine(Config.ExeDir, "vehicles.zip");
            try
            {
                if (File.Exists(target))
                {
                    string backup = target + ".bak";
                    try
                    {
                        if (File.Exists(backup))
                        {
                            File.Delete(backup);
                        }
                        File.Copy(target, backup, true);
                    }
                    catch
                    {
                    }
                }
                string temp = target + ".new";
                File.Copy(path, temp, true);
                if (File.Exists(target))
                {
                    File.Delete(target);
                }
                File.Move(temp, target);
                Config.Log("导入图标包：" + path + " → " + target);
                bool restart;
                using (RestartChoiceDialog dialog = new RestartChoiceDialog(
                    Lang.T("图标包已导入到：\r\n", "Icon pack imported to:\r\n") + target + Lang.T("\r\n\r\n重启程序后图标才会生效。", "\r\n\r\nRestart the app for icons to appear.")))
                {
                    restart = dialog.ShowDialog(this) == DialogResult.OK;
                }
                if (restart)
                {
                    // 延迟 2 秒再启动新进程，先让当前进程完全退出，避免单实例检查拦截。
                    AppRestart.Restart();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, Lang.T("导入失败：", "Import failed: ") + ex.Message, Lang.T("导入图标包", "Import icon pack"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BuildUpdatePage()
        {
            _updateSection = new UpdateCheckSection();
            _updateSection.Left = 0;
            _updateSection.Top = 0;
            _updateSection.Width = Ui.S(608);
            _pageUpdate.Controls.Add(_updateSection);
            _updateSection.SendToBack();

            _logDivider = new Panel();
            _logDivider.BackColor = Ui.LineSoft;
            _logDivider.Left = Ui.S(8);
            _logDivider.Top = Ui.S(146);
            _logDivider.Width = Ui.S(592);
            _logDivider.Height = 1;
            _pageUpdate.Controls.Add(_logDivider);

            _logTitle = PageLabel(_pageUpdate, Lang.T("更新日志", "Update log"), 8, 154, 200, 20, Ui.SmallBold, Ui.TextDim);
            _logHint = PageLabel(_pageUpdate, Lang.T("updates.dat · 与安装完成窗口同源", "updates.dat · shared with the install-finished window"), 292, 156, 300, 18,
                                 Ui.Small, Ui.TextFaint);
            _logHint.TextAlign = ContentAlignment.MiddleRight;

            _logScroll = new BufferedPanel();
            _logScroll.Left = Ui.S(8);
            _logScroll.Top = Ui.S(176);
            _logScroll.Width = Ui.S(592);
            _logScroll.Height = Ui.S(294);
            _logScroll.BackColor = Ui.Panel;
            _logScroll.AutoScroll = true;
            _pageUpdate.Controls.Add(_logScroll);

            _logView = new SettingsLogView();
            _logView.Left = 0;
            _logView.Top = 0;
            _logView.Width = _logScroll.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Ui.S(4);
            _logScroll.Controls.Add(_logView);

            _logMore = PageButton(_pageUpdate, Lang.T("加载更早的版本", "Load older versions"), 8, 474, 160, false);
            _logMore.Height = Ui.S(30);
            _logMore.Click += delegate
            {
                List<ReleaseNote> all = ReleaseLog.All;
                _shownVersions = Math.Min(_shownVersions + 5, Math.Max(all.Count, 5));
                RefreshLog();
            };

            _logCount = PageLabel(_pageUpdate, "", 300, 480, 292, 18, Ui.Small, Ui.TextFaint);
            _logCount.TextAlign = ContentAlignment.MiddleRight;

            _updateSection.HeightChanged += delegate { LayoutUpdatePage(); };
            _updateSection.ResultChanged += OnUpdateResult;
            RefreshLog();
            _updateSection.Activate();
            LayoutUpdatePage();
        }

        private void OnUpdateResult(UpdateCheckResult result)
        {
            if (result != null && result.State == UpdateState.NewVersion)
            {
                RemoteUpdate remote = new RemoteUpdate();
                remote.Version = result.Latest;
                remote.DateText = result.DateText;
                remote.Body = result.Body;
                _remoteUpdate = remote;
            }
            else
            {
                _remoteUpdate = null;
            }
            RefreshLog();
        }

        private void RefreshLog()
        {
            List<ReleaseNote> all = ReleaseLog.All;
            if (_shownVersions < 5)
            {
                _shownVersions = 5;
            }
            int keepScroll = 0;
            try
            {
                keepScroll = _logScroll.VerticalScroll.Value;
                // 重建前先把滚动位置归零：否则 FitLogView 里的 Top=0 会把
                // 已滚动的偏移叠加到新布局上，表现为可以无限往上滑。
                _logScroll.AutoScrollPosition = new Point(0, 0);
            }
            catch
            {
            }
            _logView.SetContent(all, Math.Min(_shownVersions, all.Count), _remoteUpdate);
            int remaining = all.Count - Math.Min(_shownVersions, all.Count);
            _logMore.Visible = remaining > 0;
            _logCount.Visible = all.Count > 0;
            if (all.Count == 0)
            {
                _logCount.Text = "";
            }
            else if (remaining > 0)
            {
                _logCount.Text = Lang.T("已显示 ", "Showing ") + Math.Min(_shownVersions, all.Count) + Lang.T(" / ", " / ") + all.Count + Lang.T(" 个版本", " versions");
            }
            else
            {
                _logCount.Text = Lang.T("已显示全部 ", "Showing all ") + all.Count + Lang.T(" 个版本", " versions");
            }
            FitLogView();
            LayoutUpdatePage();
            try
            {
                int maxScroll = Math.Max(0, _logView.Height - _logScroll.ClientSize.Height);
                _logScroll.AutoScrollPosition = new Point(0, Math.Min(keepScroll, maxScroll));
            }
            catch
            {
            }
        }

        private void FitLogView()
        {
            if (_logScroll == null || _logView == null)
            {
                return;
            }
            // 固定用滚动容器的 Width（不是 ClientSize）：滚动条出现/消失不会反过来改视图宽度，
            // 否则宽度→高度→滚动条可能形成反复布局。
            int width = _logScroll.Width - SystemInformation.VerticalScrollBarWidth - Ui.S(6);
            if (width > Ui.S(200) && _logView.Width != width)
            {
                _logView.Width = width;
            }
            _logView.Left = 0;
            _logView.Top = 0;
        }

        private void LayoutUpdatePage()
        {
            if (_updateSection == null || _logScroll == null)
            {
                return;
            }
            int divider = _updateSection.Height + Ui.S(10);
            _logDivider.Top = divider;
            _logTitle.Top = divider + Ui.S(8);
            _logHint.Top = divider + Ui.S(10);
            _logScroll.Top = divider + Ui.S(30);
            _logScroll.Height = Math.Max(Ui.S(80), Ui.S(470) - _logScroll.Top);
            _logMore.Top = Ui.S(474);
            _logCount.Top = Ui.S(480);
            FitLogView();
        }

        /// <summary>发布者签名页：显示当前状态，提供「补装」与「移除」（移除前二次确认）。</summary>
        private void BuildCertPage()
        {
            PageLabel(_pageCert, Lang.T("发布者签名", "Publisher signature"), 8, 6, 200, 22, Ui.SmallBold, Ui.TextDim);
            _certState = PageLabel(_pageCert, "", 8, 30, 580, 26, Ui.BodyBold, Ui.TextFaint);

            PageLabel(_pageCert, Lang.T("签名用来告诉 Windows 这个软件是谁发布的，减少「未知发布者」的安全提示。", "A signature tells Windows who published this app and reduces unknown-publisher warnings."),
                      8, 62, 590, 20, Ui.Small, Ui.TextDim);
            PageLabel(_pageCert, Lang.T("签名只装到当前用户的受信任发布者列表，不需要管理员权限；移除后程序照常运行。", "The signature is installed for the current user only and needs no admin rights; the app still runs if removed."),
                      8, 84, 590, 20, Ui.Small, Ui.TextDim);

            _certAdd = PageButton(_pageCert, Lang.T("补装发布者签名", "Install signature"), 8, 118, 150, true);
            _certAdd.Click += delegate { AddCert(); };
            _certRemove = PageButton(_pageCert, Lang.T("移除发布者签名", "Remove signature"), 172, 118, 150, false);
            _certRemove.Danger = true;
            _certRemove.Click += delegate { RemoveCert(); };

            _certDetail = PageLabel(_pageCert, "", 8, 176, 590, 110, Ui.Small, Ui.TextFaint);
            PageLabel(_pageCert, Lang.T("证书随程序内嵌分发（publisher.cer，只含公钥），导入前会校验 SHA-256。", "The certificate is embedded (publisher.cer, public key only); SHA-256 is verified before installing."),
                      8, 300, 590, 20, Ui.Small, Ui.TextFaint);
            PageLabel(_pageCert, Lang.T("移除后 Windows 可能重新显示「未知发布者」，不影响导入涂装等功能；之后可随时补装。", "Windows may show unknown publisher again after removal; this does not affect skin importing, and you can reinstall it anytime."),
                      8, 322, 590, 20, Ui.Small, Ui.TextFaint);
            RefreshCert();
        }

        private void RefreshCert()
        {
            if (_certState == null)
            {
                return;
            }
            X509Certificate2 found;
            bool installed = PublisherCert.TryFindInstalled(out found);
            _certState.Text = installed ? Lang.T("已安装 · ", "Installed · ") + PublisherCert.PublisherName : Lang.T("未安装", "Not installed");
            _certState.ForeColor = installed ? Ui.Good : Ui.Warn;

            byte[] bytes;
            string source;
            CertResult load = PublisherCert.LoadPackage(out bytes, out source);
            string text = Lang.T("主体：", "Subject: ") + PublisherCert.ExpectedSubject;
            text += Lang.T("\n指纹：", "\nThumbprint: ") + PublisherCert.ExpectedThumbprint;
            text += "\nSHA-256：" + PublisherCert.ExpectedSha256;
            text += Lang.T("\n证书来源：", "\nCertificate source: ") + (load.Ok ? source : Lang.T("不可用（", "unavailable (") + load.Message + "）");
            if (installed && found != null)
            {
                try
                {
                    text += Lang.T("\n有效期至：", "\nValid until: ") + found.NotAfter.ToString("yyyy-MM-dd");
                }
                catch
                {
                }
            }
            _certDetail.Text = text;
            _certAdd.Enabled = !installed;
            _certRemove.Enabled = installed;
        }

        private void AddCert()
        {
            InstallLog.Ensure(Config.InstallDir);
            InstallLog.Write("设置页：点击「补装发布者签名」；指纹 " + PublisherCert.ExpectedThumbprint);
            if (PublisherCert.IsInstalled())
            {
                InstallLog.Write("发布者签名：已存在，无需补装");
                MessageBox.Show(this, Lang.T("发布者签名已经安装过了。", "The publisher signature is already installed."), Lang.T("发布者签名", "Publisher signature"),
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshCert();
                return;
            }

            bool installed;
            CertResult result;
            using (PublisherCertForm form = new PublisherCertForm())
            {
                form.ShowDialog(this);
                installed = form.Installed;
                result = form.Result;
            }
            if (installed && result != null)
            {
                InstallLog.Write("发布者签名：设置页补装成功 → " + result.Detail);
                MessageBox.Show(this, result.Message, Lang.T("发布者签名", "Publisher signature"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (result != null && !result.Ok)
            {
                InstallLog.Write("发布者签名：设置页补装失败 → " + result.Detail);
                MessageBox.Show(this, result.Message, Lang.T("发布者签名", "Publisher signature"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                InstallLog.Write("发布者签名：设置页补装被取消，证书未导入；指纹 " + PublisherCert.ExpectedThumbprint);
            }
            RefreshCert();
        }

        private void RemoveCert()
        {
            InstallLog.Ensure(Config.InstallDir);
            if (!PublisherCert.IsInstalled())
            {
                InstallLog.Write("发布者签名：设置页移除时发现未安装，无需移除");
                MessageBox.Show(this, Lang.T("当前用户的受信任发布者里没有这个签名。", "This signature is not in the current user's trusted publishers."), Lang.T("发布者签名", "Publisher signature"),
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshCert();
                return;
            }
            DialogResult answer = MessageBox.Show(this,
                Lang.T("要从当前用户的受信任发布者里移除「", "Remove the current user's trusted publisher \"") + PublisherCert.PublisherName + Lang.T("」签名吗？\n\n", "\"?\n\n") +
                Lang.T("移除后 Windows 可能重新显示「未知发布者」的安全提示；程序本身的功能不受影响，之后也可以随时补装。", "Windows may show unknown-publisher warnings again; app features are unaffected and you can reinstall it anytime."),
                Lang.T("移除发布者签名 · 请确认", "Remove publisher signature · confirm"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes)
            {
                InstallLog.Write("发布者签名：设置页移除被取消；指纹 " + PublisherCert.ExpectedThumbprint);
                return;
            }
            CertResult result = PublisherCert.Remove();
            InstallLog.Write("发布者签名：设置页移除" + (result.Ok ? "成功" : "失败") + " → " + result.Detail);
            MessageBox.Show(this, result.Message, Lang.T("发布者签名", "Publisher signature"),
                            MessageBoxButtons.OK, result.Ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            RefreshCert();
        }

        private void ChangeKeep(int delta)
        {
            _keepValue += delta;
            if (_keepValue < 1)
            {
                _keepValue = 1;
            }
            if (_keepValue > 50)
            {
                _keepValue = 50;
            }
            _keepLabel.Text = _keepValue.ToString();
        }

        private void ChangeZoom(int delta)
        {
            _zoom += delta;
            if (_zoom < 75)
            {
                _zoom = 75;
            }
            if (_zoom > 150)
            {
                _zoom = 150;
            }
            _zoomLabel.Text = _zoom + "%";
        }

        private void SaveSettings()
        {
            string dir = _dirBox.Text.Trim();
            if (!Config.GameDirLooksValid(dir))
            {
                MessageBox.Show(this, Lang.T("这个目录不是有效的战雷安装目录。", "This is not a valid War Thunder install folder."), Lang.T("无法保存", "Cannot save"),
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            bool zoomChanged = _zoom != Config.ZoomPercent;
            bool themeChanged = _theme != Config.ThemeIndex;

            Config.GameDir = dir;
            Config.Backup = _backupRow.Checked;
            Config.KeepBackups = _keepValue;
            Config.MissingFolderPolicy = _missingPolicy;
            Config.ThemeIndex = _theme;
            Config.ZoomPercent = _zoom;
            Config.Animations = _animRow.Checked;
            Config.CheckVoiceConfig = _voiceCheck.Checked;
            if (_resetVoicePrompt) Config.VoicePromptedFor = "";
            Config.Save();
            Ui.RefreshMotion();

            if (zoomChanged || themeChanged)
            {
                bool restart;
                using (RestartChoiceDialog dialog = new RestartChoiceDialog(
                    Lang.T("界面设置已保存，主题和缩放需要重启程序才能完全生效。", "Settings saved. Theme and zoom take full effect after restarting.")))
                {
                    restart = dialog.ShowDialog(this) == DialogResult.OK;
                }
                if (restart)
                {
                    NeedRestart = true;
                }
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OpenFolder(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
                }
            }
            catch
            {
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            bool updateStart = _startPage != 0;
            if (updateStart)
            {
                int page = _startPage;
                _startPage = 0;
                // 等窗口真正显示完再切页：效果与用户点击左侧分页一致。
                BeginInvoke((MethodInvoker)delegate { SelectPage(page); });
            }
            if (!updateStart)
            {
                // 保持原行为：普通打开设置页时聚焦游戏目录输入框。
                _dirBox.Select(0, 0);
            }
        }
    }

    /// <summary>安装目录写不进去时的三选一：换默认目录 / 管理员重试 / 取消。</summary>
    internal class InstallFailForm : ModalForm
    {
        public int Choice; // 1=默认目录 2=管理员重试 0=取消

        public InstallFailForm(string path, string reason)
            : base(Lang.T("目录不可写", "Folder not writable"), 660, 400)
        {
            MakeLabel(Lang.T("这个目录写不进去", "Cannot write to this folder"), 24, 14, 300, 24, Ui.H1, Ui.Warn);
            MakeLabel(path, 24, 46, 610, 22, Ui.Mono, Ui.Text);

            Label reasonLabel = MakeLabel(Lang.T("原因：", "Reason: ") + reason, 24, 76, 610, 40, Ui.Small, Ui.TextDim);
            reasonLabel.AutoEllipsis = true;

            MakeLabel(Lang.T("可能的原因：", "Possible reasons:"), 24, 126, 300, 20, Ui.SmallBold, Ui.TextDim);
            MakeLabel(Lang.T("· 桌面 / 文档等文件夹被安全软件（火绒、360 等）保护，未知程序不能写入\n", "· Desktop/Documents are protected by security software and block unknown programs\n") +
                      Lang.T("· 该文件夹的 Windows 权限不允许当前用户修改", "· Windows permissions do not allow the current user to modify this folder"),
                      24, 148, 610, 44, Ui.Small, Ui.TextFaint);

            MakeLabel(Lang.T("建议改用默认目录，或者自己在 D 盘里新建一个普通文件夹。", "Use the default folder, or create a normal folder on another drive."),
                      24, 200, 610, 20, Ui.Small, Ui.Accent);

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 388, 288, 84, false);
            cancel.Click += delegate { Choice = 0; DialogResult = DialogResult.Cancel; Close(); };
            FlatButton admin = MakeButton(Lang.T("以管理员身份重试", "Retry as admin"), 480, 288, 154, false);
            admin.Click += delegate { Choice = 2; DialogResult = DialogResult.OK; Close(); };
            FlatButton useDefault = MakeButton(Lang.T("改用默认目录", "Use default folder"), 24, 288, 150, true);
            useDefault.Click += delegate { Choice = 1; DialogResult = DialogResult.OK; Close(); };
        }
    }

    internal class VehiclePickerForm : ModalForm
    {
        private readonly TextBox _search;
        private readonly ListBox _list;
        private readonly TextBox _manual;
        private List<Vehicle> _results = new List<Vehicle>();

        public Vehicle SelectedVehicle;
        public string ManualUnitId = "";

        public VehiclePickerForm(string suggestedId)
            : base(Lang.T("选择载具", "Select vehicle"), 660, 640)
        {
            MakeLabel(Lang.T("这台涂装属于哪个载具？", "Which vehicle is this skin for?"), 24, 12, 400, 24, Ui.H1, Ui.Text);
            MakeLabel(Lang.T("搜索中文名、英文名或载具 ID，也可以直接在下面输入 ID。", "Search by Chinese/English name or vehicle ID, or enter an ID below."), 24, 38, 600, 22, Ui.Small, Ui.TextDim);

            TextBox searchField;
            MakeField(24, 68, 610, 38, out searchField);
            _search = searchField;
            Native.SetCue(_search, Lang.T("搜索载具，例如：直-10ME / Z-10ME / z_10me", "Search vehicles, e.g. Z-10ME / z_10me"));

            _list = new ListBox();
            _list.Left = Ui.S(24);
            _list.Top = Ui.S(116);
            _list.Width = Ui.S(610);
            _list.Height = Ui.S(392);
            _list.BackColor = Ui.BgSoft;
            _list.ForeColor = Ui.Text;
            _list.BorderStyle = BorderStyle.None;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = Ui.S(46);
            _list.Font = Ui.Body;
            _list.IntegralHeight = false;
            _list.DrawItem += DrawVehicleItem;
            _list.DoubleClick += delegate { Accept(); };
            Content.Controls.Add(_list);

            Label manualTitle = MakeLabel(Lang.T("手动输入载具 ID（列表里找不到时用）", "Enter vehicle ID manually (if not in the list)"), 24, 518, 600, 20, Ui.SmallBold, Ui.TextDim);
            TextBox manualField;
            MakeField(24, 540, 300, 36, out manualField);
            _manual = manualField;
            Label manualHint = MakeLabel(Lang.T("ID 就是 .blk 文件的名字，例如 z_10me", "The ID is the .blk filename, e.g. z_10me"), 24, 500, 600, 20, Ui.Small, Ui.TextFaint);

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 402, 540, 92, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton ok = MakeButton(Lang.T("使用所选载具", "Use selected vehicle"), 502, 540, 132, true);
            ok.Click += delegate { Accept(); };

            _search.TextChanged += delegate { RefreshList(_search.Text); };
            RefreshList("");
            Shown += delegate
            {
                Native.ThemeScrollbars(this);
                // 底部一行按容器宽度动态排：输入框可收缩、说明独占一行、按钮完整贴右。
                int pad = Ui.S(24);
                int by = Content.Height - Ui.S(18) - Ui.S(38);
                int okW = Math.Max(Ui.S(132),
                    TextRenderer.MeasureText(ok.Text, ok.Font).Width + Ui.S(28));
                int cancelW = Math.Max(Ui.S(92),
                    TextRenderer.MeasureText(cancel.Text, cancel.Font).Width + Ui.S(24));
                ok.SetBounds(Content.Width - pad - okW, by, okW, Ui.S(38));
                cancel.SetBounds(ok.Left - Ui.S(10) - cancelW, by, cancelW, Ui.S(38));
                int fieldW = Math.Max(Ui.S(160), cancel.Left - Ui.S(12) - pad);
                _manual.SetBounds(pad, by, fieldW, Ui.S(36));
                manualTitle.SetBounds(pad, by - Ui.S(50), Math.Max(Ui.S(120), Content.Width - pad * 2), Ui.S(20));
                manualHint.SetBounds(pad, by - Ui.S(26), Math.Max(Ui.S(120), Content.Width - pad * 2), Ui.S(20));
                _list.Height = Math.Max(Ui.S(80), manualTitle.Top - Ui.S(8) - _list.Top);
                _list.Width = Math.Max(Ui.S(160), Content.Width - pad * 2);
                _search.Width = Math.Max(Ui.S(160), Content.Width - pad * 2);
            };
            Native.SetCue(_manual, string.IsNullOrEmpty(suggestedId) ? Lang.T("例如 z_10me", "e.g. z_10me") : Lang.T("例如 ", "e.g. ") + suggestedId);
        }

        private void Accept()
        {
            string manual = _manual.Text.Trim();
            if (manual.Length > 0)
            {
                SelectedVehicle = VehicleDb.Find(manual);
                ManualUnitId = manual.ToLowerInvariant();
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            Vehicle selected = _list.SelectedItem as Vehicle;
            if (selected == null)
            {
                MessageBox.Show(this, Lang.T("请先选择一个载具，或者在下面输入载具 ID。", "Select a vehicle or enter a vehicle ID below."), Lang.T("还没有选择", "No selection"),
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SelectedVehicle = selected;
            ManualUnitId = selected.Id;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void RefreshList(string query)
        {
            _results = VehicleDb.Search(query, 400);
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = 0; i < _results.Count; i++)
            {
                _list.Items.Add(_results[i]);
            }
            _list.EndUpdate();
            if (_list.Items.Count > 0)
            {
                _list.SelectedIndex = 0;
            }
        }

        private void DrawVehicleItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count)
            {
                return;
            }
            Vehicle v = (Vehicle)_list.Items[e.Index];
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Rectangle r = new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
            if (selected)
            {
                Ui.FillRound(g, r, Ui.S(7), Ui.PanelActive);
                Ui.FillRound(g, new Rectangle(r.X, r.Y + Ui.S(8), Ui.S(3), r.Height - Ui.S(16)), Ui.S(2), Ui.Accent);
            }
            Rectangle titleRect = new Rectangle(r.X + Ui.S(12), r.Y + Ui.S(5), r.Width - Ui.S(20), Ui.S(20));
            Ui.DrawText(g, v.Zh, Ui.BodyBold, Ui.Text, titleRect, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            Rectangle subRect = new Rectangle(r.X + Ui.S(12), r.Y + Ui.S(24), r.Width - Ui.S(20), Ui.S(17));
            Ui.DrawText(g, v.En + "   ·   " + v.Id, Ui.Small, Ui.TextFaint, subRect, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>提示用户还没在游戏里创建载具文件夹，并提供“重新检查”。</summary>
    internal class MissingFoldersForm : ModalForm
    {
        private readonly List<DetectedUnit> _missing;
        private readonly ListBox _list;
        private readonly Label _hint;
        public bool AllFound;

        public MissingFoldersForm(List<DetectedUnit> missing)
            : base(Lang.T("还没有载具文件夹", "Missing vehicle folders"), 640, 470)
        {
            _missing = new List<DetectedUnit>(missing);
            _hint = MakeLabel(Lang.T("下面这些载具在 UserSkins 里还没有文件夹，游戏不会读取它们的涂装。", "These vehicles have no folder under UserSkins, so the game cannot read their skins."),
                     24, 14, 592, 24, Ui.Body, Ui.Text);
            MakeLabel(Lang.T("先在游戏里打开该载具的「外观 → 涂装」，点一次「创建涂装示例」，游戏会生成 template_<载具ID> 文件夹；然后回来点「重新检查」。", "In game, open Appearance → Skins for this vehicle and create a skin sample so the game creates template_<vehicle ID>; then click Recheck."),
                     24, 40, 592, 44, Ui.Small, Ui.TextDim);

            _list = new ListBox();
            _list.Left = Ui.S(24);
            _list.Top = Ui.S(96);
            _list.Width = Ui.S(592);
            _list.Height = Ui.S(232);
            _list.BackColor = Ui.BgSoft;
            _list.ForeColor = Ui.Text;
            _list.BorderStyle = BorderStyle.None;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = Ui.S(44);
            _list.Font = Ui.Body;
            _list.IntegralHeight = false;
            _list.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= _list.Items.Count)
                {
                    return;
                }
                DetectedUnit unit = (DetectedUnit)_list.Items[e.Index];
                Ui.Smooth(e.Graphics);
                Rectangle r = new Rectangle(e.Bounds.X + Ui.S(10), e.Bounds.Y, e.Bounds.Width - Ui.S(20), e.Bounds.Height);
                Ui.DrawText(e.Graphics, unit.Title, Ui.BodyBold, Ui.Text,
                        new Rectangle(r.X, r.Y + Ui.S(4), r.Width, Ui.S(20)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                Ui.DrawText(e.Graphics, unit.UnitId + Lang.T("  ·  需要一个 template_", "  ·  needs a template_") + unit.UnitId + Lang.T(" 或包含 ", " or a folder containing ") + unit.UnitId + Lang.T(".blk 的文件夹", ".blk"),
                        Ui.Small, Ui.TextFaint,
                        new Rectangle(r.X, r.Y + Ui.S(22), r.Width, Ui.S(18)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            };
            Content.Controls.Add(_list);
            RefreshItems();
            Shown += delegate { Native.ThemeScrollbars(this); };

            MakeLabel(Lang.T("提示：在游戏里创建模板后不需要重启游戏，回到这里点重新检查即可。", "Creating the template in game does not require a restart; return here and click Recheck."),
                     24, 340, 592, 20, Ui.Small, Ui.TextFaint);

            FlatButton open = MakeButton(Lang.T("打开 UserSkins", "Open UserSkins"), 24, 380, 130, false);
            open.Click += delegate
            {
                string dir = Config.UserSkinsDir;
                if (Directory.Exists(dir))
                {
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                }
            };
            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 408, 380, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton recheck = MakeButton(Lang.T("重新检查", "Recheck"), 514, 380, 102, true);
            recheck.Click += delegate
            {
                for (int i = _missing.Count - 1; i >= 0; i--)
                {
                    if (Importer.FindExistingFolder(Config.UserSkinsDir, _missing[i].UnitId) != null)
                    {
                        _missing.RemoveAt(i);
                    }
                }
                RefreshItems();
                if (_missing.Count == 0)
                {
                    AllFound = true;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    _hint.Text = Lang.T("还有 ", "Still ") + _missing.Count + Lang.T(" 个载具没有文件夹，请先在游戏里创建模板。", " vehicles have no folder. Create templates in game first.");
                }
            };
        }

        private void RefreshItems()
        {
            _list.Items.Clear();
            for (int i = 0; i < _missing.Count; i++)
            {
                _list.Items.Add(_missing[i]);
            }
        }
    }

    /// <summary>缺少 template_&lt;代号&gt; 目录时的创建确认窗口。</summary>
    internal class CreateFoldersForm : ModalForm
    {
        public bool Created;
        private readonly List<DetectedUnit> _units;
        private readonly bool _simple;
        private readonly ListBox _list;
        private readonly Label _hint;
        private readonly FlatButton _expand;
        private readonly Label _bottomHint;
        private FlatButton _cancel;
        private FlatButton _create;

        public CreateFoldersForm(List<DetectedUnit> units, bool simple)
            : base(Lang.T("创建涂装目录", "Create skin folder"), 640, 500)
        {
            _units = new List<DetectedUnit>(units);
            _simple = simple;

            string path = Config.UserSkinsDir;
            string first = _units.Count > 0 ? _units[0].Title : "";
            _hint = MakeLabel(simple
                    ? Lang.T("载具「", "Vehicle \"") + first + Lang.T("」缺少涂装目录，是否创建？", "\" is missing a skin folder. Create it?")
                    : Lang.T("检测到 ", "Detected ") + _units.Count + Lang.T(" 台载具缺少涂装目录，是否创建？", " vehicles missing skin folders. Create them?"),
                24, 14, 592, 26, Ui.Body, Ui.Text);
            MakeLabel(simple
                    ? Lang.T("只会创建一个空目录，不写任何文件；取消不会改动 UserSkins。", "Only an empty folder is created; cancel leaves UserSkins untouched.")
                    : Lang.T("将创建以下空目录（与现有涂装同级），不会覆盖或删除任何已有内容。", "These empty folders will be created next to existing skins; nothing is overwritten or deleted."),
                24, 42, 592, 22, Ui.Small, Ui.TextDim);

            int listTop = 72;
            if (!simple)
            {
                MakeLabel(Lang.T("目标位置：", "Target: ") + path, 24, 66, 592, 22, Ui.Small, Ui.TextFaint);
                listTop = 94;
            }

            _list = new ListBox();
            _list.Left = Ui.S(24);
            _list.Top = Ui.S(listTop);
            _list.Width = Ui.S(592);
            _list.Height = Ui.S(258);
            _list.BackColor = Ui.BgSoft;
            _list.ForeColor = Ui.Text;
            _list.BorderStyle = BorderStyle.None;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = Ui.S(40);
            _list.Font = Ui.Body;
            _list.IntegralHeight = false;
            _list.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= _list.Items.Count)
                {
                    return;
                }
                DetectedUnit unit = (DetectedUnit)_list.Items[e.Index];
                Ui.Smooth(e.Graphics);
                Rectangle r = new Rectangle(e.Bounds.X + Ui.S(10), e.Bounds.Y, e.Bounds.Width - Ui.S(20), e.Bounds.Height);
                Ui.DrawText(e.Graphics, unit.Title, Ui.BodyBold, Ui.Text,
                        new Rectangle(r.X, r.Y + Ui.S(3), r.Width, Ui.S(19)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                string dir = TemplateFolders.TargetName(unit.UnitId);
                Ui.DrawText(e.Graphics, dir, Ui.Small, Ui.TextFaint,
                        new Rectangle(r.X, r.Y + Ui.S(20), r.Width, Ui.S(17)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            };
            Content.Controls.Add(_list);

            _expand = MakeButton(Lang.T("展开全部", "Show all"), 24, listTop + 266, 110, false);
            _expand.Click += delegate
            {
                for (int i = _list.Items.Count; i < _units.Count; i++)
                {
                    _list.Items.Add(_units[i]);
                }
                _expand.Visible = false;
            };
            for (int i = 0; i < _units.Count && i < 10; i++)
            {
                _list.Items.Add(_units[i]);
            }
            _expand.Visible = _units.Count > 10;

            _bottomHint = MakeLabel(Lang.T("创建目录后，需要在游戏内重新打开该载具的涂装界面才会出现。", "Reopen the vehicle's skin menu in game for the folder to appear."),
                      24, 372, 592, 20, Ui.Small, Ui.TextDim);

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 398, 394, 96, false);
            _cancel = cancel;
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton create = MakeButton(Lang.T("创建", "Create"), 504, 394, 112, true);
            _create = create;
            create.Click += delegate
            {
                Created = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            Shown += delegate
            {
                Native.ThemeScrollbars(this);
                // 底部控件按 Content 实际高度倒排，避免 DPI/缩放后按钮被裁切或互相重叠。
                int buttonH = Ui.S(38);
                int buttonY = Math.Max(Ui.S(220), Content.Height - Ui.S(18) - buttonH);
                _create.SetBounds(Content.Width - Ui.S(24) - Ui.S(112), buttonY, Ui.S(112), buttonH);
                _cancel.SetBounds(_create.Left - Ui.S(12) - Ui.S(96), buttonY, Ui.S(96), buttonH);
                _bottomHint.Top = buttonY - Ui.S(26);
                _bottomHint.Left = Ui.S(24);
                _bottomHint.Width = Math.Max(Ui.S(120), Content.Width - Ui.S(48));
                int expandY = _bottomHint.Top - Ui.S(40);
                _expand.Top = expandY;
                int listH = Math.Max(Ui.S(80), expandY - _list.Top - Ui.S(8));
                _list.Height = listH;
                cancel.Focus();
            };
        }
    }

    internal class ImportPlanForm : ModalForm
    {
        private readonly ImportPlan _plan;
        private readonly CheckRow _backupRow;
        private readonly Panel _scroll;
        private readonly List<ImportRowControl> _rows = new List<ImportRowControl>();
        private readonly List<RowState> _states = new List<RowState>();
        private readonly Label _summaryLabel;
        private readonly Label _countsLabel;
        private readonly Label _errorLabel;
        private readonly FlatButton _ok;
        private bool _updating;
        public bool Confirmed;

        public ImportPlanForm(ImportPlan plan)
            : base(Lang.T("确认导入", "Confirm import"), 840, 700)
        {
            _plan = plan;

            string warnings = "";
            for (int i = 0; i < plan.Warnings.Count && i < 3; i++)
            {
                warnings += "· " + plan.Warnings[i] + Environment.NewLine;
            }
            if (plan.Warnings.Count > 3)
            {
                warnings += Lang.T("· 还有 ", "· ") + (plan.Warnings.Count - 3) + Lang.T(" 条提示", " more notices");
            }

            int totalRows = plan.Targets.Count + plan.Missing.Count;
            int visibleRows = Math.Min(5, Math.Max(1, totalRows));
            int listTop = 106;
            int listHeight = visibleRows * 80;
            int optionsTop = listTop + listHeight + 8;
            int warnTop = optionsTop + 46 + 8;
            int warnHeight = warnings.Length > 0 ? 72 : 0;
            int errorTop = warnTop + warnHeight + 6;
            int buttonsTop = errorTop + 18 + 8;
            int height = Math.Max(400, 58 + buttonsTop + 38 + 16);
            ResizeToDesign(840, height);

            _summaryLabel = MakeLabel("", 24, 8, 792, 26, Ui.H1, Ui.Text);
            _countsLabel = MakeLabel("", 24, 38, 792, 18, Ui.SmallBold, Ui.TextDim);
            MakeLabel(Lang.T("每行独立命名；同名冲突按行单独选择改名 / 覆盖 / 跳过。", "Each row is named independently; choose rename / overwrite / skip per row."),
                      24, 59, 792, 18, Ui.Small, Ui.TextDim);
            MakeLabel(Lang.T("涂装文件夹名", "Skin folder name"), 24, 82, 400, 16, Ui.SmallBold, Ui.TextDim);
            FlatButton resetAll = new FlatButton();
            resetAll.Text = Lang.T("全部使用原名", "Use all original names");
            resetAll.Left = Ui.S(646);
            resetAll.Top = Ui.S(74);
            resetAll.Width = Ui.S(154);
            resetAll.Height = Ui.S(28);
            resetAll.Font = Ui.Small;
            resetAll.Radius = 6;
            resetAll.TabStop = false;
            resetAll.Click += delegate
            {
                if (_updating)
                {
                    return;
                }
                for (int i = 0; i < _rows.Count; i++)
                {
                    ImportRowControl row = _rows[i];
                    if (row.Target != null)
                    {
                        row.SetNameSilently(row.Target.DefaultSkinName);
                    }
                }
                RefreshState();
            };
            Content.Controls.Add(resetAll);

            _scroll = new BufferedPanel();
            _scroll.Left = Ui.S(20);
            _scroll.Top = Ui.S(listTop);
            _scroll.Width = Ui.S(780);
            _scroll.Height = Ui.S(listHeight);
            _scroll.BackColor = Ui.Panel;
            _scroll.AutoScroll = true;
            _scroll.TabStop = false;
            Content.Controls.Add(_scroll);

            _updating = true;
            for (int i = 0; i < plan.Targets.Count; i++)
            {
                ImportRowControl row = new ImportRowControl(this, plan.Targets[i], plan.Targets[i].Unit, false);
                row.Top = Ui.S(i * 80);
                _rows.Add(row);
                _scroll.Controls.Add(row);
            }
            for (int i = 0; i < plan.Missing.Count; i++)
            {
                ImportRowControl row = new ImportRowControl(this, null, plan.Missing[i], true);
                row.Top = Ui.S((plan.Targets.Count + i) * 80);
                _rows.Add(row);
                _scroll.Controls.Add(row);
            }

            _backupRow = new CheckRow();
            _backupRow.Title = Lang.T("覆盖前备份旧涂装", "Back up old skins before overwriting");
            _backupRow.Subtitle = Lang.T("复制到安装目录 backups 下，按 载具文件夹 / 涂装名 保留两级结构",
                                         "Copied to backups in the install folder, keeping vehicle folder / skin name");
            _backupRow.Highlight = true;
            _backupRow.Checked = Config.Backup;
            _backupRow.Left = Ui.S(20);
            _backupRow.Top = Ui.S(optionsTop);
            _backupRow.Width = Ui.S(780);
            _backupRow.Height = Ui.S(46);
            _backupRow.Click += delegate
            {
                if (_updating)
                {
                    return;
                }
                if (!_backupRow.Checked)
                {
                    for (int i = 0; i < _plan.Targets.Count; i++)
                    {
                        if (_plan.Targets[i].Policy == SkinConflictPolicy.Overwrite)
                        {
                            _plan.Targets[i].Policy = SkinConflictPolicy.Rename;
                        }
                    }
                }
                RefreshState();
            };
            Content.Controls.Add(_backupRow);

            if (warnings.Length > 0)
            {
                MakeLabel(warnings.TrimEnd(), 24, warnTop, 792, warnHeight, Ui.Small, Ui.TextDim);
            }

            _errorLabel = MakeLabel("", 24, errorTop, 792, 18, Ui.Small, Ui.TextFaint);

            _ok = MakeButton(Lang.T("开始导入", "Start import"), 666, buttonsTop, 150, true);
            _ok.Click += delegate
            {
                if (!_ok.Enabled)
                {
                    return;
                }
                Confirm();
            };
            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 556, buttonsTop, 100, false);
            cancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            _updating = false;
            RefreshState();
            Shown += delegate { Native.ThemeScrollbars(this); };
        }

        protected override void FitWorkArea(Size area)
        {
            int excess = ClientSize.Height - (area.Height - Ui.S(24));
            int shrink = Math.Min(excess, _scroll.Height - Ui.S(84));
            if (shrink > 0)
            {
                int bottom = _scroll.Bottom;
                foreach (Control child in Content.Controls)
                    if (child.Top >= bottom) child.Top -= shrink;
                _scroll.Height -= shrink;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height - shrink);
            }
            base.FitWorkArea(area);
        }

        private void OnRowNameChanged(ImportRowControl row)
        {
            if (_updating)
            {
                return;
            }
            RefreshState();
        }

        private void OnRowReset(ImportRowControl row)
        {
            if (row.Target == null)
            {
                return;
            }
            row.SetNameSilently(row.Target.DefaultSkinName);
            RefreshState();
            row.FocusInput();
        }

        private void OnRowPolicy(ImportRowControl row, SkinConflictPolicy policy)
        {
            if (row.Target == null)
            {
                return;
            }
            if (policy == SkinConflictPolicy.Overwrite && !_backupRow.Checked)
            {
                return;
            }
            row.Target.Policy = policy;
            RefreshState();
        }

        private void EnsureRowVisible(int index)
        {
            if (index < 0 || index >= _rows.Count || !_scroll.IsHandleCreated || _scroll.ClientSize.Height <= 0)
            {
                return;
            }
            ImportRowControl row = _rows[index];
            if (row.Top < 0 || row.Bottom > _scroll.ClientSize.Height)
                _scroll.ScrollControlIntoView(row);
        }

        private void RefreshState()
        {
            if (_updating)
            {
                return;
            }
            int n = _rows.Count;
            RowState[] states = new RowState[n];
            for (int i = 0; i < n; i++)
            {
                ImportRowControl row = _rows[i];
                RowState st = new RowState();
                st.Unit = row.Unit;
                st.Missing = row.IsMissing;
                states[i] = st;
                if (row.IsMissing)
                {
                    st.StatusText = Lang.T("— 未识别：未找到载具目录，无法导入", "— Unrecognized: vehicle folder not found; cannot import");
                    st.StatusColor = Ui.TextDim;
                    continue;
                }
                ImportTarget target = row.Target;
                st.Target = target;
                string name = row.NameText ?? "";
                st.Input = name;
                target.SkinName = name;
                st.Policy = target.Policy;
                string err = SkinNameRules.Validate(name);
                if (err.Length == 0)
                {
                    string dir;
                    if (!Importer.TryTargetDir(target, out dir))
                    {
                        err = Lang.T("涂装文件夹名不安全（不允许 ..、绝对路径或跳出模板文件夹）", "Unsafe folder name (no .., absolute path, or leaving the template folder)");
                    }
                    else
                    {
                        st.RawDir = dir;
                        st.Exists = Directory.Exists(dir) || File.Exists(dir);
                    }
                }
                st.Error = err;
            }

            // 1) 同一载具下原始名重复（大小写不敏感）。
            Dictionary<string, int> rawGroups = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < n; i++)
            {
                RowState st = states[i];
                if (st.Missing || st.Error.Length > 0 || st.Target == null)
                {
                    continue;
                }
                string key = st.Target.Folder + "\u0001" + st.Input.Trim();
                int count;
                rawGroups.TryGetValue(key, out count);
                rawGroups[key] = count + 1;
            }
            for (int i = 0; i < n; i++)
            {
                RowState st = states[i];
                if (st.Missing || st.Error.Length > 0 || st.Target == null)
                {
                    continue;
                }
                string key = st.Target.Folder + "\u0001" + st.Input.Trim();
                int count;
                rawGroups.TryGetValue(key, out count);
                if (count > 1)
                {
                    st.Duplicate = true;
                    st.Error = Lang.T("同一载具下涂装文件夹名重复，请修改", "Duplicate skin folder name for this vehicle; please rename");
                }
            }

            // 2) 每行独立算最终目录名（改名时避开同载具其他行占用的名字）。
            Dictionary<string, List<string>> reserved = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < n; i++)
            {
                RowState st = states[i];
                if (st.Missing || st.Error.Length > 0 || st.Target == null)
                {
                    continue;
                }
                List<string> list;
                if (!reserved.TryGetValue(st.Target.Folder, out list))
                {
                    list = new List<string>();
                    reserved[st.Target.Folder] = list;
                }
                list.Add(st.Input);
            }
            for (int i = 0; i < n; i++)
            {
                RowState st = states[i];
                if (st.Missing || st.Error.Length > 0 || st.Target == null)
                {
                    continue;
                }
                ImportTarget target = st.Target;
                List<string> list;
                if (!reserved.TryGetValue(target.Folder, out list))
                {
                    list = new List<string>();
                    reserved[target.Folder] = list;
                }
                SkinConflictPolicy policy = target.Policy;
                if (st.Exists && policy == SkinConflictPolicy.Overwrite && !_backupRow.Checked)
                {
                    policy = SkinConflictPolicy.Rename;
                    target.Policy = policy;
                }
                st.Policy = policy;
                if (st.Exists)
                {
                    if (policy == SkinConflictPolicy.Skip)
                    {
                        st.Skipped = true;
                        st.Effective = st.Input;
                    }
                    else if (policy == SkinConflictPolicy.Overwrite)
                    {
                        st.Effective = st.Input;
                    }
                    else
                    {
                        string effective = Importer.UniqueSkinName(target.Folder, st.Input, list);
                        st.AutoRenamed = !string.Equals(effective, st.Input, StringComparison.OrdinalIgnoreCase);
                        st.Effective = effective;
                    }
                }
                else
                {
                    st.Effective = st.Input;
                }
                st.TemplateName = Path.GetFileName(target.Folder);
                list.Add(st.Effective);
            }

            // 3) 最终目标名重复（例如两行最终都落到同一个目录）。
            Dictionary<string, int> effGroups = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < n; i++)
            {
                RowState st = states[i];
                if (st.Missing || st.Error.Length > 0 || st.Target == null)
                {
                    continue;
                }
                string key = st.Target.Folder + "\u0001" + st.Effective;
                int count;
                effGroups.TryGetValue(key, out count);
                effGroups[key] = count + 1;
            }
            for (int i = 0; i < n; i++)
            {
                RowState st = states[i];
                if (st.Missing || st.Error.Length > 0 || st.Target == null)
                {
                    continue;
                }
                string key = st.Target.Folder + "\u0001" + st.Effective;
                int count;
                effGroups.TryGetValue(key, out count);
                if (count > 1)
                {
                    st.Duplicate = true;
                    st.Error = Lang.T("同一载具下最终文件夹名重复，请修改", "Final folder names duplicate for this vehicle; please rename");
                }
            }

            // 4) 逐行状态与顶部计数。
            int importable = 0;
            int conflicts = 0;
            int missingCount = 0;
            string firstError = "";
            for (int i = 0; i < n; i++)
            {
                RowState st = states[i];
                if (st.Missing)
                {
                    missingCount++;
                    continue;
                }
                if (st.Duplicate || st.Exists)
                {
                    conflicts++;
                }
                if (st.Error.Length > 0)
                {
                    if (firstError.Length == 0)
                    {
                        firstError = Lang.T("第 ", "Row ") + (i + 1) + Lang.T(" 项：", ": ") + st.Error;
                    }
                    st.StatusText = "✗ " + st.Error;
                    st.StatusColor = Ui.Bad;
                    continue;
                }
                if (st.Skipped)
                {
                    st.StatusText = Lang.T("— 同名文件夹已存在，将跳过", "— Same-name folder exists; will skip");
                    st.StatusColor = Ui.TextDim;
                    continue;
                }
                importable++;
                if (st.Exists && st.Policy == SkinConflictPolicy.Overwrite)
                {
                    st.StatusText = Lang.T("⚠ 同名文件夹已存在，将先备份再覆盖", "⚠ Same-name folder exists; back up, then overwrite");
                    st.StatusColor = Ui.Warn;
                }
                else if (st.AutoRenamed)
                {
                    st.StatusText = Lang.T("⚠ 同名文件夹已存在，将自动改名为「", "⚠ Same-name folder exists; auto-renamed to \"") + st.Effective + Lang.T("」", "\"");
                    st.StatusColor = Ui.Warn;
                }
                else
                {
                    st.StatusText = Lang.T("✓ 可导入 → ", "✓ Ready → ") + st.TemplateName + "\\" + st.Effective;
                    st.StatusColor = Ui.Good;
                }
            }

            // 5) 汇总与实时体积估算。
            long estimate = 0;
            for (int i = 0; i < _plan.Targets.Count; i++)
            {
                if (!states[i].Skipped && _plan.Targets[i].Package != null)
                {
                    estimate += _plan.Targets[i].Package.TotalBytes;
                }
            }
            for (int i = 0; i < n; i++)
            {
                RowState st = states[i];
                if (st.Target == null || !st.Exists || st.Policy != SkinConflictPolicy.Overwrite || !_backupRow.Checked || st.RawDir.Length == 0)
                {
                    continue;
                }
                if (Directory.Exists(st.RawDir))
                {
                    estimate += Util.DirectorySize(st.RawDir);
                }
            }
            _plan.TotalBytes = estimate;

            _summaryLabel.Text = planVehicleCount().ToString(CultureInfo.InvariantCulture) +
                                 Lang.T(" 个载具 · ", " vehicles · ") +
                                 planTargets().ToString(CultureInfo.InvariantCulture) +
                                 Lang.T(" 个涂装子文件夹 · 约 ", " skin subfolders · about ") +
                                 Util.HumanSize(estimate);
            _countsLabel.Text = Lang.T("可导入 ", "Importable ") + importable.ToString(CultureInfo.InvariantCulture) +
                                Lang.T(" · 冲突 ", " · Conflicts ") + conflicts.ToString(CultureInfo.InvariantCulture) +
                                Lang.T(" · 未识别 ", " · Unrecognized ") + missingCount.ToString(CultureInfo.InvariantCulture);
            _countsLabel.ForeColor = firstError.Length > 0 ? Ui.Bad : Ui.Text;

            if (firstError.Length > 0)
            {
                _errorLabel.Text = "✗ " + firstError;
                _errorLabel.ForeColor = Ui.Bad;
            }
            else if (importable == 0)
            {
                _errorLabel.Text = Lang.T("没有可导入的条目", "No importable items");
                _errorLabel.ForeColor = Ui.Warn;
            }
            else
            {
                _errorLabel.Text = Lang.T("✓ 可以开始导入（逐条写入，每行一个文件夹）", "✓ Ready to import (each row writes one folder)");
                _errorLabel.ForeColor = Ui.TextFaint;
            }
            _ok.Enabled = firstError.Length == 0 && importable > 0;

            _states.Clear();
            _states.AddRange(states);
            for (int i = 0; i < n; i++)
            {
                _rows[i].ApplyState(states[i], _backupRow.Checked);
            }

            if (firstError.Length > 0)
            {
                for (int i = 0; i < n; i++)
                {
                    if (states[i].Error.Length > 0)
                    {
                        EnsureRowVisible(i);
                        break;
                    }
                }
            }
        }

        private int planTargets()
        {
            return _plan.Targets.Count;
        }

        private int planVehicleCount()
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _plan.Targets.Count; i++)
            {
                ImportTarget t = _plan.Targets[i];
                if (t.Unit != null && !string.IsNullOrEmpty(t.Unit.UnitId))
                {
                    seen.Add(t.Unit.UnitId);
                }
            }
            for (int i = 0; i < _plan.Missing.Count; i++)
            {
                DetectedUnit u = _plan.Missing[i];
                if (u != null && !string.IsNullOrEmpty(u.UnitId))
                {
                    seen.Add(u.UnitId);
                }
            }
            return seen.Count;
        }

        private void Confirm()
        {
            RefreshState();
            if (!_ok.Enabled)
            {
                return;
            }
            Config.Backup = _backupRow.Checked;
            Config.Save();
            for (int i = 0; i < _states.Count && i < _plan.Targets.Count; i++)
            {
                RowState st = _states[i];
                if (st.Target == null || st.Error.Length > 0)
                {
                    continue;
                }
                st.Target.SkinName = st.Effective;
                st.Target.Policy = st.Policy;
            }
            _plan.TotalBytes = Importer.EstimateBytes(_plan);
            Confirmed = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        private class RowState
        {
            public ImportTarget Target;
            public DetectedUnit Unit;
            public bool Missing;
            public string Input = "";
            public string RawDir = "";
            public string Error = "";
            public bool Duplicate;
            public bool Exists;
            public bool Skipped;
            public bool AutoRenamed;
            public string Effective = "";
            public string TemplateName = "";
            public SkinConflictPolicy Policy = SkinConflictPolicy.Rename;
            public string StatusText = "";
            public Color StatusColor = Ui.TextDim;
        }

        private class ImportRowControl : Panel
        {
            private readonly ImportPlanForm _form;
            private readonly ImportTarget _target;
            private readonly DetectedUnit _unit;
            private readonly bool _missing;
            private Panel _field;
            private TextBox _nameBox;
            private FlatButton _resetButton;
            private FlatButton _renameButton;
            private FlatButton _overwriteButton;
            private FlatButton _skipButton;
            private RowState _state;
            private bool _fieldError;
            private bool _fieldFocused;
            private bool _suppress;

            public ImportRowControl(ImportPlanForm form, ImportTarget target, DetectedUnit unit, bool missing)
            {
                _form = form;
                _target = target;
                _unit = unit;
                _missing = missing;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Ui.Panel;
                Width = Ui.S(756);
                Height = Ui.S(76);

                if (missing || target == null)
                {
                    return;
                }

                _field = new Panel();
                _field.Left = Ui.S(12);
                _field.Top = Ui.S(25);
                _field.Width = Ui.S(250);
                _field.Height = Ui.S(30);
                _field.BackColor = Ui.BgSoft;
                _field.Paint += delegate(object sender, PaintEventArgs pe)
                {
                    Ui.Smooth(pe.Graphics);
                    Rectangle fr = new Rectangle(0, 0, _field.Width - 1, _field.Height - 1);
                    Ui.FillRound(pe.Graphics, fr, Ui.S(7), Ui.PanelActive);
                    Color border = _fieldError ? Ui.Bad : (_fieldFocused ? Ui.Accent : Ui.Line);
                    Ui.DrawRound(pe.Graphics, fr, Ui.S(7), border, _fieldError ? 2f : 1f);
                };
                Controls.Add(_field);

                _nameBox = new TextBox();
                _nameBox.BorderStyle = BorderStyle.None;
                _nameBox.BackColor = Ui.PanelActive;
                _nameBox.ForeColor = Ui.Text;
                _nameBox.Font = Ui.Body;
                _nameBox.Left = Ui.S(9);
                _nameBox.Top = Math.Max(0, (_field.Height - _nameBox.PreferredHeight) / 2);
                _nameBox.Width = _field.Width - Ui.S(18);
                _nameBox.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                _nameBox.Text = target.SkinName ?? "";
                _nameBox.TextChanged += delegate
                {
                    if (!_suppress)
                    {
                        _form.OnRowNameChanged(this);
                    }
                };
                _nameBox.Enter += delegate { _fieldFocused = true; _field.Invalidate(); };
                _nameBox.Leave += delegate { _fieldFocused = false; _field.Invalidate(); };
                _field.Controls.Add(_nameBox);

                _resetButton = MakeRowButton(Lang.T("使用原文件夹名", "Use original name"), 268, 126);
                _resetButton.Click += delegate { _form.OnRowReset(this); };
                Controls.Add(_resetButton);

                _renameButton = MakeRowButton(Lang.T("改名", "Rename"), 532, 64);
                _renameButton.Click += delegate { _form.OnRowPolicy(this, SkinConflictPolicy.Rename); };
                Controls.Add(_renameButton);

                _overwriteButton = MakeRowButton(Lang.T("覆盖", "Overwrite"), 602, 76);
                _overwriteButton.Click += delegate { _form.OnRowPolicy(this, SkinConflictPolicy.Overwrite); };
                Controls.Add(_overwriteButton);

                _skipButton = MakeRowButton(Lang.T("跳过", "Skip"), 684, 60);
                _skipButton.Click += delegate { _form.OnRowPolicy(this, SkinConflictPolicy.Skip); };
                Controls.Add(_skipButton);

                _renameButton.Visible = false;
                _overwriteButton.Visible = false;
                _skipButton.Visible = false;
            }

            private FlatButton MakeRowButton(string text, int x, int width)
            {
                FlatButton button = new FlatButton();
                button.Text = text;
                button.Left = Ui.S(x);
                button.Top = Ui.S(25);
                button.Width = Ui.S(width);
                button.Height = Ui.S(30);
                button.Font = Ui.Small;
                button.Radius = 6;
                button.TabStop = false;
                return button;
            }

            public ImportTarget Target
            {
                get { return _target; }
            }

            public DetectedUnit Unit
            {
                get { return _unit; }
            }

            public bool IsMissing
            {
                get { return _missing; }
            }

            public string NameText
            {
                get { return _nameBox != null ? _nameBox.Text : ""; }
            }

            public void SetNameSilently(string text)
            {
                if (_nameBox == null)
                {
                    return;
                }
                _suppress = true;
                _nameBox.Text = text ?? "";
                _suppress = false;
            }

            public void FocusInput()
            {
                if (_nameBox == null)
                {
                    return;
                }
                _nameBox.Focus();
                _nameBox.SelectAll();
            }

            public void ApplyState(RowState state, bool backupEnabled)
            {
                _state = state;
                if (_missing || _target == null)
                {
                    Invalidate();
                    return;
                }
                _fieldError = state != null && state.Error.Length > 0;
                _field.Invalidate();
                bool showPolicy = state != null && state.Exists;
                _renameButton.Visible = showPolicy;
                _overwriteButton.Visible = showPolicy;
                _skipButton.Visible = showPolicy;
                if (showPolicy)
                {
                    SkinConflictPolicy policy = state.Policy;
                    _renameButton.Primary = policy == SkinConflictPolicy.Rename;
                    _overwriteButton.Primary = policy == SkinConflictPolicy.Overwrite;
                    _skipButton.Primary = policy == SkinConflictPolicy.Skip;
                    _overwriteButton.Enabled = backupEnabled;
                }
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Ui.Smooth(g);
                Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
                Color fill = Ui.BgSoft;
                Color border = Ui.LineSoft;
                float borderWidth = 1f;
                if (_state != null)
                {
                    if (_state.Error.Length > 0 || _state.Duplicate)
                    {
                        border = Ui.Bad;
                        fill = Ui.Mix(Ui.BgSoft, Ui.Bad, 0.07f);
                        borderWidth = Math.Max(1.5f, Ui.Scale * 1.5f);
                    }
                    else if (_state.Exists && !_state.Skipped)
                    {
                        border = Ui.Warn;
                        fill = Ui.Mix(Ui.BgSoft, Ui.Warn, 0.05f);
                    }
                }
                Ui.FillRound(g, r, Ui.S(8), fill);
                Ui.DrawRound(g, r, Ui.S(8), border, borderWidth);

                string title = _unit != null ? _unit.ShortTitle : "";
                string nationCode = _unit != null && _unit.Vehicle != null ? _unit.Vehicle.Nation : "";
                int left = Ui.S(12);
                if (nationCode.Length > 0)
                {
                    Rectangle flagRect = new Rectangle(left, Ui.S(4), Ui.S(24), Ui.S(16));
                    NationInfo.Draw(g, flagRect, nationCode);
                    left = flagRect.Right + Ui.S(8);
                }
                if (_missing)
                {
                    Ui.DrawText(g, title, Ui.BodyBold, Ui.TextDim,
                                new Rectangle(left, Ui.S(8), Math.Max(Ui.S(60), Width - left - Ui.S(12)), Ui.S(24)),
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    if (_state != null && _state.StatusText.Length > 0)
                    {
                        Ui.DrawText(g, _state.StatusText, Ui.Small, _state.StatusColor,
                                    new Rectangle(Ui.S(12), Ui.S(40), Width - Ui.S(24), Ui.S(24)),
                                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    }
                    return;
                }

                int pkgW = Ui.S(220);
                Rectangle titleRect = new Rectangle(left, Ui.S(2), Math.Max(Ui.S(80), Width - left - pkgW - Ui.S(12)), Ui.S(22));
                Ui.DrawText(g, title, Ui.BodyBold, Ui.Text, titleRect,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                if (_target != null && _target.Package != null)
                {
                    string pkg = "← " + _target.Package.Name;
                    Ui.DrawText(g, pkg, Ui.Small, Ui.TextDim,
                                new Rectangle(Width - pkgW - Ui.S(12), Ui.S(2), pkgW, Ui.S(22)),
                                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
                if (_state != null && _state.StatusText.Length > 0)
                {
                    Ui.DrawText(g, _state.StatusText, Ui.Small, _state.StatusColor,
                                new Rectangle(Ui.S(12), Ui.S(57), Width - Ui.S(24), Ui.S(17)),
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }

    internal class ProgressForm : ModalForm
    {
        private readonly Label _currentLabel;
        private readonly Label _percentLabel;
        private readonly Panel _bar;
        private readonly FlatButton _cancel;
        private long _done;
        private long _total;
        private volatile bool _cancelRequested;
        private bool _finished;

        public ImportResult Result;

        public ProgressForm(ImportPlan plan)
            : base(Lang.T("正在导入涂装", "Importing skins"), 580, 276)
        {
            _currentLabel = MakeLabel(Lang.T("准备中…", "Preparing…"), 24, 14, 520, 24, Ui.Body, Ui.Text);
            _percentLabel = MakeLabel("0%", 24, 68, 520, 22, Ui.SmallBold, Ui.TextDim);

            _bar = new Panel();
            _bar.Left = Ui.S(24);
            _bar.Top = Ui.S(96);
            _bar.Width = Ui.S(520);
            _bar.Height = Ui.S(10);
            _bar.BackColor = Color.Transparent;
            _bar.Paint += delegate(object sender, PaintEventArgs e)
            {
                Ui.Smooth(e.Graphics);
                Rectangle track = new Rectangle(0, 0, _bar.Width, _bar.Height);
                Ui.FillRound(e.Graphics, track, _bar.Height / 2, Ui.PanelActive);
                double ratio = _total <= 0 ? 0 : Math.Min(1.0, (double)_done / _total);
                int w = (int)(_bar.Width * ratio);
                if (w > 2)
                {
                    Ui.FillRound(e.Graphics, new Rectangle(0, 0, w, _bar.Height), _bar.Height / 2, Ui.Accent);
                }
            };
            Content.Controls.Add(_bar);

            MakeLabel(Lang.T("导入过程中请不要关闭游戏目录里的文件夹。", "Do not close folders in the game directory during import."), 24, 118, 500, 20, Ui.Small, Ui.TextFaint);
            _cancel = MakeButton(Lang.T("取消", "Cancel"), 434, 150, 104, false);
            _cancel.Click += delegate { RequestCancel(); };
            Shown += delegate { Start(plan); };
        }

        private void RequestCancel()
        {
            _cancelRequested = true;
            _cancel.Enabled = false;
            _cancel.Text = Lang.T("正在停止…", "Stopping…");
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!_finished && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                RequestCancel();
            }
        }

        private void Start(ImportPlan plan)
        {
            Thread thread = new Thread(delegate()
            {
                ImportResult result = null;
                try
                {
                    result = Importer.Execute(plan, delegate(long done, long total, string current)
                    {
                        Report(done, total, current);
                    }, delegate { return _cancelRequested; });
                }
                catch (Exception ex)
                {
                    result = new ImportResult();
                    result.Failed.Add(Lang.T("导入失败：", "Import failed: ") + ex.Message);
                    ImportOutcome outcome = new ImportOutcome();
                    outcome.Kind = ImportOutcomeKind.Failed;
                    outcome.Title = Lang.T("导入", "Import");
                    outcome.Message = ex.Message;
                    result.Outcomes.Add(outcome);
                }
                Final(result);
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void Report(long done, long total, string current)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    _done = done;
                    _total = total;
                    if (current != null && current.Length > 0)
                    {
                        _currentLabel.Text = current;
                    }
                    double ratio = total <= 0 ? 0 : Math.Min(1.0, (double)done / total);
                    _percentLabel.Text = ((int)(ratio * 100)).ToString(CultureInfo.InvariantCulture) + "%   " +
                                         Util.HumanSize(done) + Lang.T(" / ", " / ") + Util.HumanSize(total);
                    _bar.Invalidate();
                });
            }
            catch
            {
            }
        }

        private void Final(ImportResult result)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    _finished = true;
                    Result = result;
                    DialogResult = DialogResult.OK;
                    Close();
                });
            }
            catch
            {
            }
        }
    }

    internal class ResultForm : ModalForm
    {
        public ResultForm(ImportResult result, string title, string subtitle)
            : base(title, 680, 460)
        {
            List<ImportOutcome> outcomes = new List<ImportOutcome>(result.Outcomes);
            if (outcomes.Count == 0)
            {
                for (int i = 0; i < result.Done.Count; i++)
                {
                    ImportOutcome o = new ImportOutcome();
                    o.Kind = ImportOutcomeKind.Imported;
                    o.Title = result.Done[i];
                    outcomes.Add(o);
                }
                for (int i = 0; i < result.Failed.Count; i++)
                {
                    ImportOutcome o = new ImportOutcome();
                    o.Kind = ImportOutcomeKind.Failed;
                    o.Title = result.Failed[i];
                    outcomes.Add(o);
                }
            }
            int failed = 0;
            int skipped = 0;
            for (int i = 0; i < outcomes.Count; i++)
            {
                if (outcomes[i].Kind == ImportOutcomeKind.Failed)
                {
                    failed++;
                }
                else if (outcomes[i].Kind == ImportOutcomeKind.Skipped)
                {
                    skipped++;
                }
            }

            int itemH = 54;
            int listHeight = Math.Min(300, Math.Max(70, outcomes.Count * itemH));
            int listTop = 68;
            int buttonsTop = listTop + listHeight + 16;
            ResizeToDesign(680, Math.Max(360, 58 + buttonsTop + 38 + 16));

            Label subtitleLabel = MakeLabel(subtitle, 24, 10, 632, 28, Ui.BodyBold,
                                           failed > 0 ? Ui.Warn : (skipped > 0 ? Ui.Text : Ui.Good));
            subtitleLabel.AutoEllipsis = true;

            ListBox list = new ListBox();
            list.Left = Ui.S(24);
            list.Top = Ui.S(listTop);
            list.Width = Ui.S(632);
            list.Height = Ui.S(listHeight);
            list.BackColor = Ui.BgSoft;
            list.ForeColor = Ui.Text;
            list.BorderStyle = BorderStyle.None;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = Ui.S(itemH);
            list.Font = Ui.Body;
            list.IntegralHeight = false;
            list.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= list.Items.Count)
                {
                    return;
                }
                ImportOutcome o = (ImportOutcome)list.Items[e.Index];
                Graphics g = e.Graphics;
                Ui.Smooth(g);
                Color kindColor = o.Kind == ImportOutcomeKind.Failed ? Ui.Bad :
                                  (o.Kind == ImportOutcomeKind.Skipped ? Ui.TextDim :
                                  (o.Kind == ImportOutcomeKind.Overwritten ? Ui.Warn : Ui.Good));
                string icon = o.Kind == ImportOutcomeKind.Failed ? "✕" :
                              (o.Kind == ImportOutcomeKind.Skipped ? "—" :
                              (o.Kind == ImportOutcomeKind.Overwritten ? "↻" : "✓"));
                string kindLabel = o.Kind == ImportOutcomeKind.Failed ? Lang.T("失败", "Failed") :
                                   (o.Kind == ImportOutcomeKind.Skipped ? Lang.T("已跳过", "Skipped") :
                                   (o.Kind == ImportOutcomeKind.Overwritten ? Lang.T("已覆盖", "Overwritten") : Lang.T("已导入", "Imported")));
                int pad = Ui.S(8);
                Rectangle r1 = new Rectangle(e.Bounds.X + pad, e.Bounds.Y + Ui.S(3), e.Bounds.Width - pad * 2, Ui.S(23));
                int targetW = Math.Min(Ui.S(250), Math.Max(Ui.S(60), e.Bounds.Width / 2));
                string target = o.TemplateName.Length > 0 ? o.TemplateName + "\\" + o.FolderName : "";
                Rectangle r1Text = r1;
                if (target.Length > 0)
                {
                    r1Text.Width = Math.Max(Ui.S(40), r1.Width - targetW - Ui.S(8));
                    Ui.DrawText(g, "→ " + target, Ui.Small, Ui.TextDim,
                                new Rectangle(r1.Right - targetW, r1.Y, targetW, r1.Height),
                                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
                Ui.DrawText(g, icon + "  " + o.Title, Ui.BodyBold, Ui.Text, r1Text,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                string line2 = kindLabel + (o.Message.Length > 0 ? " · " + o.Message : "");
                Ui.DrawText(g, line2, Ui.Small, o.Kind == ImportOutcomeKind.Failed ? Ui.Bad : Ui.TextDim,
                            new Rectangle(e.Bounds.X + pad, e.Bounds.Y + Ui.S(27), e.Bounds.Width - pad * 2, Ui.S(20)),
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            };
            for (int i = 0; i < outcomes.Count; i++)
            {
                list.Items.Add(outcomes[i]);
            }
            Content.Controls.Add(list);
            Shown += delegate { Native.ThemeScrollbars(this); };

            FlatButton open = MakeButton(Lang.T("打开 UserSkins", "Open UserSkins"), 24, buttonsTop, 150, false);
            open.Click += delegate
            {
                string dir = Config.UserSkinsDir;
                if (Directory.Exists(dir))
                {
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                }
            };
            FlatButton close = MakeButton(Lang.T("完成", "Done"), 548, buttonsTop, 108, true);
            close.Click += delegate { DialogResult = DialogResult.OK; Close(); };
        }
    }
}
