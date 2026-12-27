using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WtSkin
{
    /// <summary>左侧的涂装包卡片：卡片 12 圆角、1px 描边，选中态用 Accent 描边。</summary>
    internal class PackageCard : Control
    {
        public SkinPackage Package;
        public bool Selected;
        public event EventHandler RemoveClicked;

        private readonly Tween _hoverT;
        private readonly Tween _selection;

        public void SetSelected(bool value)
        {
            Selected = value;
            _selection.To(value ? 1 : 0, 140);
        }
        private bool _closeHover;
        private bool _down;

        public PackageCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Height = Ui.S(76);
            Cursor = Cursors.Hand;
            BackColor = Ui.Page;
            TabStop = true;
            _hoverT = new Tween(this, 0f);
            _selection = new Tween(this, 0f);
        }

        private Rectangle CloseRect()
        {
            int size = Ui.S(26);
            return new Rectangle(Width - size - Ui.Sp12, Ui.S(10), size, size);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            float t = _hoverT.Value;
            Color baseFill = Ui.Mix(Ui.CardBg, Ui.CardSel, _selection.Value);
            Color fill = Ui.Mix(baseFill, Selected ? Ui.PanelActive : Ui.PanelHover, t);
            if (_down)
            {
                fill = Ui.Mix(fill, Ui.Page, 0.22f);
            }
            Color border = Selected ? Ui.Accent : Ui.Mix(Ui.Stroke, Ui.TextWeak, t * 0.35f);
            Ui.FillRound(g, r, Ui.RCard, fill);
            Ui.DrawRound(g, r, Ui.RCard, border, Ui.BorderWidth);

            int badge = Ui.S(40);
            Rectangle badgeRect = new Rectangle(Ui.Sp16, (Height - badge) / 2, badge, badge);
            Color badgeColor = Ui.PanelActive;
            if (Package != null && Package.Ready)
            {
                badgeColor = Package.Units.Count > 0 ? Ui.T.BadgeGoodBg : Ui.T.BadgeWarnBg;
            }
            else if (Package != null && Package.Error.Length > 0)
            {
                badgeColor = Ui.T.BadgeBadBg;
            }
            Ui.FillRound(g, badgeRect, Ui.RButton, badgeColor);

            string badgeText = "?";
            Color badgeTextColor = Ui.TextSecondary;
            if (Package != null)
            {
                if (Package.Error.Length > 0)
                {
                    badgeText = "!";
                    badgeTextColor = Ui.Bad;
                }
                else if (Package.Units.Count > 0)
                {
                    badgeText = Package.Units.Count.ToString(CultureInfo.InvariantCulture);
                    badgeTextColor = Ui.TextPrimary;
                }
                else
                {
                    badgeText = "?";
                    badgeTextColor = Ui.Warn;
                }
            }
            Ui.DrawText(g, badgeText, Ui.H1, badgeTextColor, badgeRect, Ui.Center);

            int textX = badgeRect.Right + Ui.Sp12;
            int rightReserve = Ui.S(88);
            Rectangle nameRect = new Rectangle(textX, Ui.Sp12, Math.Max(Ui.S(40), Width - textX - rightReserve), Ui.S(22));
            string name = Package == null ? "" : Package.Name;
            Ui.DrawText(g, name, Ui.BodyBold, Ui.TextPrimary, nameRect,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            string meta;
            Color metaColor = Ui.TextWeak;
            if (Package == null)
            {
                meta = "";
            }
            else if (Package.Error.Length > 0)
            {
                meta = Package.Error;
                metaColor = Ui.Bad;
            }
            else
            {
                meta = Package.FilesText + "  ·  " + Package.SizeText;
                if (Package.Units.Count == 0)
                {
                    meta += Lang.T("  ·  需要手动指定载具", "  ·  manual vehicle assignment required");
                    metaColor = Ui.Warn;
                }
                else if (Package.UnknownIds.Count > 0)
                {
                    meta += "  ·  " + Package.UnknownIds.Count + Lang.T(" 个未识别", " unrecognized");
                    metaColor = Ui.TextSecondary;
                }
            }
            Rectangle metaRect = new Rectangle(textX, Ui.S(38), Math.Max(Ui.S(40), Width - textX - rightReserve), Ui.S(20));
            Ui.DrawText(g, meta, Ui.Small, metaColor, metaRect,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            Rectangle close = CloseRect();
            if (_closeHover)
            {
                Ui.FillRound(g, close, Ui.RButton, Ui.T.CloseHoverBg);
            }
            using (Pen pen = new Pen(_closeHover ? Ui.T.CloseHoverFg : Ui.TextWeak, Math.Max(1.3f, Ui.Scale * 1.4f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                int pad = Ui.S(8);
                g.DrawLine(pen, close.Left + pad, close.Top + pad, close.Right - pad, close.Bottom - pad);
                g.DrawLine(pen, close.Right - pad, close.Top + pad, close.Left + pad, close.Bottom - pad);
            }

            if (Focused)
            {
                Ui.DrawFocus(g, r, Ui.RCard, Ui.TextSecondary);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool close = CloseRect().Contains(e.Location);
            if (close != _closeHover)
            {
                _closeHover = close;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hoverT.To(1f, Tok.MotionMs);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _closeHover = false;
            _down = false;
            _hoverT.To(0f, Tok.MotionMs);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _down = true;
            Focus();
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _down = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && CloseRect().Contains(e.Location))
            {
                if (RemoveClicked != null)
                {
                    RemoveClicked(this, EventArgs.Empty);
                }
                return;
            }
            base.OnMouseClick(e);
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
            if (key == Keys.Space || key == Keys.Enter)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hoverT.Dispose();
                _selection.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal class MainForm : Form
    {
        private readonly List<SkinPackage> _packages = new List<SkinPackage>();
        private readonly string[] _initialPaths;
        private SkinPackage _selected;
        private Panel _body;
        private Panel _header;
        private Panel _footer;
        private DropZone _drop;
        private FlowLayoutPanel _listPanel;
        private Panel _detail;
        private BufferedPanel _vehPanel;
        private ScrollCover _scrollCover;
        private PageTabs _tabs;
        private Panel _managerHost;
        private ManagerForm _manager;
        private VoicePage _voice;
        private int _page;
        private DetailCard _detailCard;
        private string _detailNameText = "";
        private string _detailMetaText = "";
        private Color _detailMetaColor = Ui.TextDim;
        private string _detailSectionText = "";
        private string _detailHintText = "";
        private Color _detailHintColor = Ui.TextFaint;
        private bool _detailRefreshVisible;
        private bool _detailManualVisible;
        private bool _detailGuide = true;
        private Tween _detailTransition;
        private FlatButton _clearPackages;
        private System.ComponentModel.BackgroundWorker _analysis;
        private bool _cancelAnalysis;
        private FlatButton _manualButton;
        private FlatButton _refreshButton;
        private Label _status;
        private FlatButton _importButton;
        private Bitmap _logo;

        private Rectangle _versionRect;
        private Rectangle _githubRect;
        private Bitmap _githubMark;
        private bool _githubHover;
        private SiteButton _liveButton;
        private SiteButton _wtButton;
        private LanguageToggle _langButton;
        private FlatButton _settingsButton;
        private PathChip _pathChip;
        private BuildInfoTip _buildTip;
        private int _winHover = -1;
        private readonly Tween[] _buttonGlow = new Tween[3];
        private Rectangle _normalBounds;
        private bool _maximizedByUser;
        private Control _edgeLeft;
        private Control _edgeRight;
        private Control _edgeTop;
        private Control _edgeBottom;
        private Control _cornerTL;
        private Control _cornerTR;
        private Control _cornerBL;
        private Control _cornerBR;
        private bool _openManagerPage;
        private UpdateBanner _updateBanner;
        private string _bannerPublishedAt;
        private bool _startupCheckStarted;

        public MainForm(string[] initialPaths)
        {
            _initialPaths = initialPaths;
            if (initialPaths != null && Array.IndexOf(initialPaths, "--manager") >= 0)
            {
                _openManagerPage = true;
            }
            Text = Lang.T("战雷涂装管理器", "WTSkinManager");
            FormBorderStyle = FormBorderStyle.None;
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int windowWidth = Math.Min(Ui.S(1180), (int)(workArea.Width * 0.95));
            int windowHeight = Math.Min(Ui.S(780), (int)(workArea.Height * 0.95));
            ClientSize = new Size(windowWidth, windowHeight);
            MinimumSize = new Size(Math.Min(Ui.S(850), windowWidth), Math.Min(Ui.S(620), windowHeight));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Ui.Bg;
            Font = Ui.Body;
            AllowDrop = true;
            KeyPreview = true;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.M)
                {
                    SwitchPage(1);
                }
            };
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;

            BuildHeader();
            BuildFooter();
            BuildBody();
            BuildPages();
            BuildUpdateBanner();
            BuildResizeEdges();
            _detailTransition = new Tween(_detail, 1f);

            DragEnter += OnDragEnter;
            DragOver += OnDragEnter;
            DragLeave += delegate { _drop.Hot = false; };
            DragDrop += OnDragDrop;
            RefreshPathChip();
            Shown += delegate
            {
                LayoutChrome();
                Native.ThemeScrollbars(this);
                // 主窗口不做透明度淡入：Opacity 会引入 WS_EX_LAYERED，无边框拖动会产生拖影。
                BeginInvoke((MethodInvoker)delegate
                {
                    Native.BringToFrontOnce(this);
                    // 启动时不把焦点停在任何按钮上：避免次级按钮出现焦点描边、看起来像主操作。
                    ActiveControl = null;
                    // 首屏渲染完成后再静默检查更新：后台线程请求，不阻塞窗口显示。
                    BeginStartupUpdateCheck();
                });
                if (_initialPaths != null && _initialPaths.Length > 0)
                {
                    List<string> paths = new List<string>();
                    for (int i = 0; i < _initialPaths.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(_initialPaths[i]) &&
                            !_initialPaths[i].StartsWith("--", StringComparison.Ordinal))
                        {
                            paths.Add(_initialPaths[i]);
                        }
                    }
                    if (paths.Count > 0)
                    {
                        AddPaths(paths.ToArray());
                    }
                }
                if (_openManagerPage)
                {
                    SwitchPage(1);
                }
            };
            LayoutChrome();
            UpdateStatus();
            UpdateDetail();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(this);
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                {
                    Icon = icon;
                }
            }
            catch
            {
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState != FormWindowState.Minimized) LayoutChrome();
        }

        private bool _wasMinimized;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x001A) Ui.RefreshMotion(); // WM_SETTINGCHANGE
            if (m.Msg != 0x0005 || !IsHandleCreated || IsDisposed) return;
            LogLayout("WM_SIZE");
            if (WindowState == FormWindowState.Minimized)
            {
                _wasMinimized = true;
            }
            else if (_wasMinimized)
            {
                _wasMinimized = false;
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed || !IsHandleCreated || WindowState == FormWindowState.Minimized) return;
                    if (_maximizedByUser) Bounds = Native.GetMonitorWorkArea(Handle);
                    LayoutChrome();
                    Invalidate(true);
                });
            }
        }

        private void LogLayout(string ev)
        {
            if (!Config.DebugLayout)
            {
                return;
            }
            try
            {
                Config.Log("LAYOUT " + ev +
                           " state=" + WindowState +
                           " client=" + ClientSize.Width + "x" + ClientSize.Height +
                           " bounds=" + Bounds.Width + "x" + Bounds.Height +
                           " dpi=" + Ui.Scale.ToString("0.00", CultureInfo.InvariantCulture));
            }
            catch
            {
            }
        }

        // ---------------- 自绘窗口按钮 / 拖动 / 缩放 ----------------

        private Rectangle WinButtonRect(int index)
        {
            int w = Ui.S(46);
            int h = Ui.S(ControlHeight38);
            int right = ClientSize.Width - Ui.S(8);
            int x = right - (3 - index) * w;
            int y = Ui.S(Row1Top) + (Ui.S(Row1Height) - h) / 2;
            return new Rectangle(x, y, w, h);
        }

        private bool HeaderHitClient(Point p)
        {
            for (int i = 0; i < 3; i++)
            {
                if (WinButtonRect(i).Contains(p))
                {
                    return true;
                }
            }
            return false;
        }

        private void BuildResizeEdges()
        {
            _edgeLeft = MakeEdge(Cursors.SizeWE, 1);
            _edgeRight = MakeEdge(Cursors.SizeWE, 2);
            _edgeTop = MakeEdge(Cursors.SizeNS, 3);
            _edgeBottom = MakeEdge(Cursors.SizeNS, 6);
            _cornerTL = MakeEdge(Cursors.SizeNWSE, 4);
            _cornerTR = MakeEdge(Cursors.SizeNESW, 5);
            _cornerBL = MakeEdge(Cursors.SizeNESW, 7);
            _cornerBR = MakeEdge(Cursors.SizeNWSE, 8);
        }

        private Control MakeEdge(Cursor cursor, int edge)
        {
            Panel panel = new Panel { BackColor = Ui.Bg, Cursor = cursor };
            Controls.Add(panel);
            panel.BringToFront();
            panel.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && !_maximizedByUser && WindowState == FormWindowState.Normal)
                    Native.DragWindow(this, panel, edge);
            };
            return panel;
        }

        private void LayoutResizeEdges()
        {
            if (_edgeLeft == null)
            {
                return;
            }
            int w = Ui.S(10);
            bool show = !_maximizedByUser && WindowState != FormWindowState.Maximized;
            _edgeLeft.Visible = show;
            _edgeRight.Visible = show;
            _edgeTop.Visible = show;
            _edgeBottom.Visible = show;
            _edgeLeft.SetBounds(0, 0, w, ClientSize.Height);
            _edgeRight.SetBounds(ClientSize.Width - w, 0, w, ClientSize.Height);
            _edgeTop.SetBounds(0, 0, ClientSize.Width, w);
            _edgeBottom.SetBounds(0, ClientSize.Height - w, ClientSize.Width, w);
            int c = Ui.S(16);
            _cornerTL.Visible = show;
            _cornerTR.Visible = show;
            _cornerBL.Visible = show;
            _cornerBR.Visible = show;
            _cornerTL.SetBounds(0, 0, c, c);
            _cornerTR.SetBounds(ClientSize.Width - c, 0, c, c);
            _cornerBL.SetBounds(0, ClientSize.Height - c, c, c);
            _cornerBR.SetBounds(ClientSize.Width - c, ClientSize.Height - c, c, c);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _analysis != null) _analysis.CancelAsync();
            if (disposing && _detailTransition != null) _detailTransition.Dispose();
            base.Dispose(disposing);
        }

        private void ToggleMaximize()
        {
            if (_maximizedByUser)
            {
                _maximizedByUser = false;
                if (_normalBounds.Width > 0)
                {
                    Bounds = _normalBounds;
                }
            }
            else
            {
                _normalBounds = Bounds;
                // 用原生监视器工作区：WinForms 的 WorkingArea 在 150% DPI/多屏下可能是虚拟坐标。
                Bounds = Native.GetMonitorWorkArea(Handle);
                _maximizedByUser = true;
            }
            LogLayout("ToggleMaximize");
            LayoutChrome();
            Invalidate(true);
            _header.Invalidate();
        }

        private void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || HeaderHitClient(e.Location) || _githubRect.Contains(e.Location))
            {
                return;
            }
            if (e.Clicks >= 2)
            {
                ToggleMaximize();
                return;
            }
            if (WindowState == FormWindowState.Maximized || _maximizedByUser)
            {
                return;
            }
            HideVersionTip();
            HideDetailCard();
            Native.DragWindow(this, _header);
        }

        private void HeaderMouseMove(object sender, MouseEventArgs e)
        {
            int hover = -1;
            for (int i = 0; i < 3; i++)
            {
                if (WinButtonRect(i).Contains(e.Location))
                {
                    hover = i;
                }
            }
            if (hover != _winHover)
            {
                SetWindowHover(hover);
            }
            bool ghHover = _githubRect.Width > 0 && _githubRect.Contains(e.Location);
            if (ghHover != _githubHover)
            {
                _githubHover = ghHover;
                _header.Invalidate();
            }
            _header.Cursor = ghHover ? Cursors.Hand : Cursors.Default;
            if (_versionRect.Width > 0 && _versionRect.Contains(e.Location))
            {
                ShowVersionTip();
            }
            else
            {
                HideVersionTip();
            }
        }

        private void ShowVersionTip()
        {
            if (_buildTip == null)
            {
                _buildTip = new BuildInfoTip();
            }
            List<string> lines = new List<string>();
            lines.Add(Lang.T("版本 ", "Version ") + BuildInfo.DisplayVersion + "（" + BuildInfo.FullVersion + "）");
            lines.Add(Lang.T("构建时间：", "Build time: ") + (string.IsNullOrEmpty(BuildInfo.BuildTime) ? Lang.T("未知", "unknown") : BuildInfo.BuildTime));
            lines.Add(Lang.T("数据版本：schema ", "Data version: schema ") + DataFiles.SchemaVersion + " · " + DataFiles.DataVersion);
            lines.Add(Lang.T("安装目录：", "Install folder: ") + Config.InstallDir);
            _buildTip.SetLines(lines);
            Point point = PointToScreen(new Point(_versionRect.X, _versionRect.Bottom + Ui.S(4)));
            _buildTip.Location = point;
            if (!_buildTip.Visible)
            {
                _buildTip.Show();
            }
            _buildTip.BringToFront();
        }

        private void HideVersionTip()
        {
            if (_buildTip != null && _buildTip.Visible)
            {
                _buildTip.Hide();
            }
        }

        private void HeaderMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            if (_githubRect.Width > 0 && _githubRect.Contains(e.Location))
            {
                OpenUrl(Config.RepoUrl);
                return;
            }
            if (WinButtonRect(0).Contains(e.Location))
            {
                WindowState = FormWindowState.Minimized;
                return;
            }
            if (WinButtonRect(1).Contains(e.Location))
            {
                ToggleMaximize();
                return;
            }
            if (WinButtonRect(2).Contains(e.Location))
            {
                Close();
                return;
            }
        }

        // 顶部/底部的设计栅格（设计像素，统一 8px 基准）
        private const int HeaderDesignHeight = 112;
        private const int TabsDesignHeight = 44;
        private const int Row1Top = 18;
        private const int Row1Height = 40;
        private const int Row2Top = 66;
        private const int Row2Height = 32;
        private const int ControlHeight38 = 38;

        private void LayoutChrome()
        {
            if (_header == null || _footer == null || _body == null)
            {
                return;
            }
            int headerHeight = Ui.S(HeaderDesignHeight);
            int tabHeight = Ui.S(TabsDesignHeight);
            int footerHeight = _footer.Visible ? Ui.S(76) : 0;
            int bannerHeight = _updateBanner != null && _updateBanner.Visible ? Ui.S(40) : 0;
            _header.SetBounds(0, 0, ClientSize.Width, headerHeight);
            Rectangle chip = GameChipRect();
            if (_pathChip != null)
            {
                _pathChip.Bounds = chip;
            }
            if (_liveButton != null)
            {
                // 第二行右侧：两个外链改为次级/幽灵按钮，不与第一行的主操作抢焦点。
                int pad = Ui.Sp24;
                int gap = Ui.Sp8;
                int wtW = Math.Max(Ui.S(156), TextRenderer.MeasureText(_wtButton.Text, _wtButton.Font).Width + Ui.S(56));
                int liveW = Math.Max(Ui.S(124), TextRenderer.MeasureText(_liveButton.Text, _liveButton.Font).Width + Ui.S(56));
                int row2Top = Ui.S(Row2Top);
                int row2H = Ui.S(Row2Height);
                // 语言按钮与「设置」左边缘对齐；两个站点按钮右对齐到窗口内容边距，避免顶到窗口右缘。
                int left = chip.Left - Ui.Sp8 - Ui.S(76);
                int right = ClientSize.Width - Ui.Sp12;
                int avail = right - left;
                int langW = _langButton.PreferredWidth(false);
                bool compact = false;
                if (langW + gap * 2 + liveW + wtW > avail)
                {
                    gap = Ui.S(4);
                    if (langW + gap * 2 + liveW + wtW > avail)
                    {
                        compact = true;
                        langW = _langButton.PreferredWidth(true);
                    }
                }
                _langButton.Compact = compact;
                _langButton.SetBounds(left, row2Top, langW, row2H);
                int wtX = right - wtW;
                int liveX = wtX - gap - liveW;
                if (liveX < left + langW + gap)
                {
                    liveX = left + langW + gap;
                }
                _liveButton.SetBounds(liveX, row2Top, liveW, row2H);
                _wtButton.SetBounds(wtX, row2Top, wtW, row2H);
            }
            if (_settingsButton != null)
            {
                _settingsButton.SetBounds(chip.Left - Ui.Sp8 - Ui.S(76), chip.Top, Ui.S(76), chip.Height);
            }
            if (_tabs != null)
            {
                _tabs.SetBounds(0, headerHeight, ClientSize.Width, tabHeight);
            }
            if (_updateBanner != null)
            {
                _updateBanner.SetBounds(0, headerHeight + tabHeight, ClientSize.Width, bannerHeight);
            }
            _footer.SetBounds(0, ClientSize.Height - footerHeight, ClientSize.Width, footerHeight);
            int bodyTop = headerHeight + tabHeight + bannerHeight;
            _body.SetBounds(0, bodyTop, ClientSize.Width, ClientSize.Height - bodyTop - footerHeight);
            _body.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            if (_managerHost != null)
            {
                _managerHost.Bounds = _body.Bounds;
                if (_voice != null) _voice.Bounds = _body.Bounds;
            }
            _header.Invalidate();
            _footer.Invalidate();
            LayoutFooter();
            LayoutBody();
            LayoutResizeEdges();
        }

        private void RefreshPathChip()
        {
            if (_pathChip == null)
            {
                return;
            }
            string dir = Config.GameDir;
            _pathChip.Valid = Config.GameDirLooksValid(dir);
            _pathChip.PathText = string.IsNullOrEmpty(dir) ? Lang.T("未设置游戏目录", "Game folder not set") : ShortPath(dir);
            _pathChip.Invalidate();
        }

        private void BuildHeader()
        {
            _header = new BufferedPanel();
            for (int i = 0; i < 3; i++) _buttonGlow[i] = new Tween(_header, 0);
            _header.BackColor = Ui.Bg;
            _header.Paint += PaintHeader;
            _header.Cursor = Cursors.Default;
            _header.MouseDown += HeaderMouseDown;
            _header.MouseMove += HeaderMouseMove;
            _header.MouseClick += HeaderMouseClick;
            _header.MouseLeave += delegate
            {
                HideVersionTip();
                SetWindowHover(-1);
            };
            Controls.Add(_header);

            _liveButton = new SiteButton();
            _liveButton.Text = Lang.T("官方涂装站", "Live");
            _liveButton.Icon = LoadSiteIcon("live.png");
            _liveButton.Click += delegate { OpenUrl("https://live.warthunder.com/feed/all/"); };
            _header.Controls.Add(_liveButton);

            _wtButton = new SiteButton();
            _wtButton.Text = Lang.T("战雷涂装中文网", "WTliker");
            _wtButton.Icon = LoadSiteIcon("wtliker.png");
            _wtButton.Click += delegate { OpenUrl("https://wtliker.com/"); };
            _header.Controls.Add(_wtButton);

            _langButton = new LanguageToggle();
            _langButton.Toggled += delegate
            {
                Lang.Toggle();
                bool restart;
                using (RestartChoiceDialog dialog = new RestartChoiceDialog(
                    Lang.T(Lang.T("语言已切换，需要重启程序才会完全生效。", "Language changed; restart the program to apply."),
                           "Language changed; restart the program to apply.")))
                {
                    restart = dialog.ShowDialog(this) == DialogResult.OK;
                }
                if (restart)
                {
                    AppRestart.Restart();
                }
            };
            _header.Controls.Add(_langButton);

            _settingsButton = new FlatButton();
            _settingsButton.Text = Lang.T("设置", "Settings");
            _settingsButton.Font = Ui.SmallBold;
            _settingsButton.BackColor = Ui.Page;
            _settingsButton.Click += delegate { OpenSettings(); };
            _header.Controls.Add(_settingsButton);

            _pathChip = new PathChip();
            _pathChip.Font = Ui.CardSub;
            _pathChip.Click += delegate { OpenSettings(1); };
            _header.Controls.Add(_pathChip);
        }

        private void SetWindowHover(int index)
        {
            if (_winHover == index) return;
            _winHover = index;
            for (int i = 0; i < 3; i++) _buttonGlow[i].To(i == index ? 1 : 0, Tok.MotionMs);
        }

        private void PaintWindowButtons(Graphics g)
        {
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = WinButtonRect(i);
                bool close = i == 2;
                float t = _buttonGlow[i].Value;
                if (t > 0) Ui.FillRound(g, r, Ui.RButton, Ui.Mix(Ui.Bg, close ? Ui.T.CloseHoverBg : Ui.PanelHover, t));
                Color color = close ? Ui.Mix(Ui.TextSecondary, Ui.T.CloseHoverFg, t) : Ui.TextSecondary;
                int cx = r.X + r.Width / 2;
                int cy = r.Y + r.Height / 2;
                float width = Math.Max(1.3f, Ui.Scale * 1.4f);
                if (i == 0)
                {
                    using (Pen pen = new Pen(color, width))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        g.DrawLine(pen, cx - Ui.S(6), cy, cx + Ui.S(6), cy);
                    }
                }
                else if (i == 1)
                {
                    using (Pen pen = new Pen(color, width))
                    {
                        if (_maximizedByUser || WindowState == FormWindowState.Maximized)
                        {
                            Rectangle back = new Rectangle(cx - Ui.S(5), cy - Ui.S(6), Ui.S(11), Ui.S(10));
                            Rectangle front = new Rectangle(cx - Ui.S(2), cy - Ui.S(3), Ui.S(11), Ui.S(10));
                            g.DrawRectangle(pen, back);
                            using (SolidBrush fill = new SolidBrush(Ui.Page))
                            {
                                g.FillRectangle(fill, new Rectangle(front.X, front.Y, front.Width - 1, front.Height - 1));
                            }
                            g.DrawRectangle(pen, front);
                        }
                        else
                        {
                            g.DrawRectangle(pen, cx - Ui.S(6), cy - Ui.S(5), Ui.S(12), Ui.S(10));
                        }
                    }
                }
                else
                {
                    using (Pen pen = new Pen(color, width))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        g.DrawLine(pen, cx - Ui.S(5), cy - Ui.S(5), cx + Ui.S(5), cy + Ui.S(5));
                        g.DrawLine(pen, cx + Ui.S(5), cy - Ui.S(5), cx - Ui.S(5), cy + Ui.S(5));
                    }
                }
            }
        }

        private static Bitmap LoadGithubMark()
        {
            try
            {
                using (Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream("github.png"))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    using (Bitmap bmp = new Bitmap(stream))
                    {
                        return new Bitmap(bmp);
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static Bitmap LoadSiteIcon(string resource)
        {
            try
            {
                using (Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream(resource))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    using (Bitmap bmp = new Bitmap(stream))
                    {
                        return new Bitmap(bmp);
                    }
                }
            }
            catch
            {
                return null;
            }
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

        private void PaintHeader(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            using (Pen pen = new Pen(Ui.StrokeSoft, Ui.BorderWidth))
            {
                g.DrawLine(pen, 0, _header.Height - 1, _header.Width, _header.Height - 1);
            }

            int row1Top = Ui.S(Row1Top);
            int row1H = Ui.S(Row1Height);
            int pad = Ui.Sp24;
            int iconSize = Ui.S(40);
            Rectangle iconRect = new Rectangle(pad, row1Top, iconSize, iconSize);
            Bitmap logo = LoadLogo();
            if (logo != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(logo, iconRect);
            }
            else
            {
                Ui.FillRound(g, iconRect, Ui.RCard, Ui.Accent);
            }

            // 第一行：图标 / 标题 / 版本号（11~12px 弱化色，与标题基线对齐）。
            int tx = iconRect.Right + Ui.Sp16;
            int titleLine = Ui.LineHeight(Ui.Title);
            int titleTop = row1Top + (row1H - titleLine) / 2;
            Ui.DrawText(g, Lang.T("战雷涂装管理器", "WTSkinManager"), Ui.Title, Ui.TextPrimary,
                    new Rectangle(tx, titleTop, Ui.S(340), titleLine),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);

            string versionText = BuildInfo.DisplayVersion;
            Size titleSize = TextRenderer.MeasureText(Lang.T("战雷涂装管理器", "WTSkinManager"), Ui.Title);
            int versionX = tx + titleSize.Width + Ui.Sp8;
            int versionLine = Ui.LineHeight(Ui.Small);
            int versionTop = titleTop + (int)((titleLine - versionLine) * 0.78f);
            Size versionSize = TextRenderer.MeasureText(versionText, Ui.Small);
            Rectangle chipBounds = GameChipRect();
            int settingsLeft = chipBounds.Left - Ui.Sp8 - Ui.S(76);
            int versionMaxRight = settingsLeft - Ui.Sp8;
            if (versionX + versionSize.Width <= versionMaxRight)
            {
                Rectangle vr = new Rectangle(versionX, versionTop, versionSize.Width + Ui.S(2), versionLine);
                Ui.DrawText(g, versionText, Ui.Small, Ui.TextWeak, vr,
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                _versionRect = vr;
            }
            else
            {
                _versionRect = Rectangle.Empty;
            }

            // 第二行：副标题（12px 次要色）+ GitHub 图标（弱化色，不抢焦点）。
            string subtitle = Lang.T(Lang.T("War Thunder 自定义涂装 · 识别 / 替换 / 备份", "War Thunder custom skins · detect / replace / back up"),
                                        "War Thunder custom skins · detect / replace / back up");
            int row2Top = Ui.S(Row2Top);
            int row2H = Ui.S(Row2Height);
            int subtitleMaxW = Math.Max(Ui.S(80), settingsLeft - tx - Ui.Sp8);
            Ui.DrawText(g, subtitle, Ui.CardSub, Ui.TextSecondary,
                    new Rectangle(tx, row2Top, subtitleMaxW, row2H),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis);

            if (_githubMark == null)
            {
                _githubMark = LoadGithubMark();
            }
            Size subtitleSize = TextRenderer.MeasureText(subtitle, Ui.CardSub);
            int ghSize = Ui.S(18);
            int ghX = tx + subtitleSize.Width + Ui.Sp8;
            int ghY = row2Top + (row2H - ghSize) / 2;
            if (_githubMark != null && ghX + ghSize + Ui.Sp4 <= settingsLeft)
            {
                Rectangle gh = new Rectangle(ghX, ghY, ghSize, ghSize);
                Ui.DrawIconTinted(g, _githubMark, gh, _githubHover ? Ui.TextSecondary : Ui.TextWeak);
                _githubRect = gh;
            }
            else
            {
                _githubRect = Rectangle.Empty;
            }

            PaintWindowButtons(g);
        }

        private Bitmap LoadLogo()
        {
            if (_logo != null)
            {
                return _logo;
            }
            try
            {
                using (Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream("app.png"))
                {
                    if (stream != null)
                    {
                        _logo = new Bitmap(stream);
                    }
                }
            }
            catch
            {
            }
            return _logo;
        }

        private Rectangle ManagerChipRect()
        {
            int width = Ui.S(92);
            int height = Ui.S(38);
            int x = GameChipRect().Left - width - Ui.S(10);
            return new Rectangle(x, (_header.Height - height) / 2 - Ui.S(2), width, height);
        }

        private void BuildPages()
        {
            _tabs = new PageTabs();
            _tabs.Left = 0;
            _tabs.Top = Ui.S(80);
            _tabs.Width = ClientSize.Width;
            _tabs.PageChanged += delegate { SwitchPage(_tabs.Active); };
            Controls.Add(_tabs);

            _managerHost = new BufferedPanel();
            _managerHost.BackColor = Ui.Bg;
            _managerHost.Visible = false;
            Controls.Add(_managerHost);
            _managerHost.BringToFront();
            _body.BringToFront();
            _tabs.BringToFront();
            _header.BringToFront();
            _footer.BringToFront();
        }

        private void BuildUpdateBanner()
        {
            _updateBanner = new UpdateBanner();
            _updateBanner.Visible = false;
            _updateBanner.ViewClicked += delegate
            {
                string published = _bannerPublishedAt;
                DismissUpdateBanner(published);
                OpenSettings(3);
            };
            _updateBanner.CloseClicked += delegate
            {
                DismissUpdateBanner(_bannerPublishedAt);
            };
            Controls.Add(_updateBanner);
        }

        /// <summary>启动时静默检查：首屏已渲染（BeginInvoke 之后）才调用，失败只写日志。</summary>
        private void BeginStartupUpdateCheck()
        {
            if (_startupCheckStarted)
            {
                return;
            }
            _startupCheckStarted = true;
            try
            {
                if (!Config.AutoCheckUpdate)
                {
                    Config.Log("自动检查更新：设置已关闭，本次启动不发起请求");
                    return;
                }
                Config.Log("自动检查更新：开始（静默；" + UpdateService.UserAgent + "）");
                UpdateService.CheckAsync(true, delegate(UpdateCheckResult result)
                {
                    if (IsDisposed || Disposing || !IsHandleCreated)
                    {
                        return;
                    }
                    if (result.State == UpdateState.NewVersion && result.Latest != null)
                    {
                        if (UpdateService.ShouldNotify(result.PublishedAt))
                        {
                            ShowUpdateBanner(result.Latest, result.PublishedAt);
                        }
                        else
                        {
                            Config.Log("自动检查更新：v" + result.Latest.ToDisplay() + " 已提示过，不重复弹提示条");
                        }
                    }
                    else if (result.State == UpdateState.Failed)
                    {
                        Config.Log("自动检查更新：失败（" + result.FailureText + "）→ " + result.ErrorDetail);
                    }
                    else
                    {
                        Config.Log("自动检查更新：当前已是最新版本 " + BuildInfo.DisplayVersion +
                                   (result.FromCache ? Lang.T("（" + UpdateService.CacheMinutes + " 分钟缓存）", " (" + UpdateService.CacheMinutes + "-minute cache)") : ""));
                    }
                });
            }
            catch (Exception ex)
            {
                Config.Log("自动检查更新：启动异常 → " + ex.Message);
            }
        }

        private void ShowUpdateBanner(SemVer version, string published)
        {
            if (_updateBanner == null || version == null)
            {
                return;
            }
            _bannerPublishedAt = published;
            UpdateService.MarkNotified(published);
            _updateBanner.SetVersion("v" + version.ToDisplay());
            _updateBanner.Visible = true;
            LayoutChrome();
            Config.Log("自动检查更新：发现新版本 v" + version.ToDisplay() + "，显示顶部提示条");
        }

        private void DismissUpdateBanner(string published)
        {
            if (published != null)
            {
                UpdateService.MarkNotified(published);
            }
            if (_updateBanner != null)
            {
                _updateBanner.Visible = false;
            }
            LayoutChrome();
        }

        private void EnsureManager()
        {
            if (_manager != null)
            {
                return;
            }
            _manager = new ManagerForm();
            _manager.TopLevel = false;
            _manager.FormBorderStyle = FormBorderStyle.None;
            _manager.Embed();
            _manager.Dock = DockStyle.Fill;
            _managerHost.Controls.Add(_manager);
            _manager.Show();
        }

        private void SwitchPage(int page)
        {
            if (_analysis != null || page < 0 || page > 2 || page == _page)
            {
                return;
            }
            if (page == 1)
            {
                EnsureManager();
            }
            if (page == 2 && _voice == null)
            {
                _voice = new VoicePage(OpenSettings);
                _voice.Visible = false;
                Controls.Add(_voice);
                _voice.BringToFront();
            }
            _footer.Visible = page == 0;
            LayoutChrome();
            _body.Visible = page == 0;
            _managerHost.Visible = page == 1;
            if (_voice != null) _voice.Visible = page == 2;

            _page = page;
            _tabs.Active = page;
            LayoutResizeEdges();
            if (page == 2) _voice.RefreshPage();
            if (page == 1) _manager.RefreshIfNeeded();
        }

        private Rectangle GameChipRect()
        {
            int height = Ui.S(ControlHeight38);
            int winWidth = Ui.S(46) * 3;
            int right = ClientSize.Width - Ui.S(8);
            int width = Ui.S(308);
            int x = right - winWidth - Ui.Sp16 - width;
            int y = Ui.S(Row1Top) + (Ui.S(Row1Height) - height) / 2;
            return new Rectangle(x, y, width, height);
        }

        private string ShortPath(string path)
        {
            try
            {
                string trimmed = path.TrimEnd('\\');
                string name = Path.GetFileName(trimmed);
                string parent = Path.GetFileName(Path.GetDirectoryName(trimmed));
                if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                {
                    if (string.Equals(parent, "common", StringComparison.OrdinalIgnoreCase))
                    {
                        return name;
                    }
                    return parent + "\\" + name;
                }
                return trimmed;
            }
            catch
            {
                return path;
            }
        }

        private void BuildBody()
        {
            _body = new BufferedPanel();
            _body.BackColor = Ui.Page;
            _body.Resize += delegate { LayoutBody(); };
            Controls.Add(_body);

            _drop = new DropZone();
            _drop.Main = Lang.T("把涂装包拖到这里", "Drop skin packages here");
            _drop.Sub = Lang.T("支持 .zip 压缩包或已解压的文件夹，可以一次拖入多个", "Supports .zip archives or extracted folders; multiple at once");
            _drop.Cursor = Cursors.Hand;
            _drop.Click += delegate { BrowseFiles(); };
            _drop.ChooseButton.Click += delegate { BrowseFiles(); };
            _drop.DragEnter += OnDragEnter;
            _drop.DragOver += OnDragEnter;
            _drop.DragLeave += delegate { _drop.Hot = false; };
            _drop.DragDrop += OnDragDrop;
            _body.Controls.Add(_drop);

            _detail = new BufferedPanel();
            _detail.BackColor = Ui.Page;
            _detail.Paint += PaintDetail;
            _detail.Resize += delegate { LayoutDetail(); };
            _detail.AllowDrop = true;
            _detail.DragEnter += OnDragEnter;
            _detail.DragOver += OnDragEnter;
            _detail.DragLeave += delegate { _drop.Hot = false; };
            _detail.DragDrop += OnDragDrop;
            _body.Controls.Add(_detail);
            BuildDetail();

            _listPanel = new SmoothFlowPanel();
            _listPanel.FlowDirection = FlowDirection.TopDown;
            _listPanel.WrapContents = false;
            _listPanel.AutoScroll = true;
            _listPanel.BackColor = Ui.Page;
            _listPanel.Padding = new Padding(0);
            _listPanel.Resize += delegate { ResizeCards(); };
            _listPanel.AllowDrop = true;
            _listPanel.DragEnter += OnDragEnter;
            _listPanel.DragOver += OnDragEnter;
            _listPanel.DragLeave += delegate { _drop.Hot = false; };
            _listPanel.DragDrop += OnDragDrop;
            _body.Controls.Add(_listPanel);
        }

        private void LayoutBody()
        {
            if (_body == null || _drop == null)
            {
                return;
            }
            // 两栏栅格：左右各占一半，容器内边距 24、卡片间距 16。
            int pad = Ui.Sp24;
            int gap = Ui.GapCard;
            int width = _body.ClientSize.Width;
            int height = _body.ClientSize.Height;
            int available = width - pad * 2 - gap;
            int rightWidth = Math.Max(Ui.S(360), available / 2);
            int leftWidth = available - rightWidth;
            if (leftWidth < Ui.S(320))
            {
                leftWidth = Ui.S(320);
                rightWidth = Math.Max(Ui.S(320), available - leftWidth);
            }
            int contentTop = pad;
            int contentHeight = Math.Max(Ui.S(200), height - pad * 2);
            bool empty = _packages.Count == 0;

            _detail.SetBounds(width - pad - rightWidth, contentTop, rightWidth, contentHeight);

            if (empty)
            {
                _drop.Empty = true;
                _drop.SetBounds(pad, contentTop, leftWidth, contentHeight);
                _listPanel.Visible = false;
            }
            else
            {
                _drop.Empty = false;
                int dropHeight = Ui.S(96);
                _drop.SetBounds(pad, contentTop, leftWidth, dropHeight);
                _listPanel.Visible = true;
                _listPanel.SetBounds(pad, contentTop + dropHeight + gap, leftWidth,
                                     Math.Max(Ui.S(80), contentHeight - dropHeight - gap));
            }
            _drop.Invalidate();
            _listPanel.Invalidate();
            _detail.Invalidate();
            LayoutDetail();
        }

        private void BuildDetail()
        {
            _vehPanel = new BufferedPanel();
            _vehPanel.AutoScroll = true;
            _vehPanel.Resize += delegate
            {
                _vehPanel.Invalidate();
                RelayoutRows();
            };
            _vehPanel.Scroll += delegate { HideDetailCard(); };
            _vehPanel.Scroll += delegate
            {
                if (_scrollCover != null)
                {
                    _scrollCover.Visible = _vehPanel.VerticalScroll.Visible;
                    _scrollCover.Invalidate();
                }
            };
            _vehPanel.BackColor = Ui.CardBg;
            _detail.Controls.Add(_vehPanel);

            _refreshButton = new FlatButton();
            _refreshButton.Text = Lang.T("刷新文件夹", "Refresh folders");
            _refreshButton.BackColor = Ui.CardBg;
            _refreshButton.Height = Ui.HSecondary;
            _refreshButton.Click += delegate { RefreshFolders(true); };
            _detail.Controls.Add(_refreshButton);
            // FlatButton 在 OnParentChanged 里会用父容器背景覆盖，Add 之后必须重新指定，
            // 否则卡片内按钮的圆角四角会露出页面底色（黑色）。
            _refreshButton.BackColor = Ui.CardBg;

            _manualButton = new FlatButton();
            _manualButton.Text = Lang.T("手动指定载具…", "Assign vehicle…");
            _manualButton.Primary = true;
            _manualButton.BackColor = Ui.CardBg;
            _manualButton.Visible = false;
            _manualButton.Click += delegate { ManualAssign(); };
            _detail.Controls.Add(_manualButton);
            _manualButton.BackColor = Ui.CardBg;
        }

        private void LayoutDetail()
        {
            if (_detail == null || _vehPanel == null)
            {
                return;
            }
            int width = _detail.ClientSize.Width;
            int height = _detail.ClientSize.Height;
            if (width <= 0 || height <= 0)
            {
                return;
            }
            int pad = Ui.Sp24;
            int buttonY = height - pad - Ui.HPrimary;
            // 按文字实际宽度给按钮留足空间，避免 125%/150% 字号放大后被裁切。
            int refreshWidth = Math.Max(Ui.S(120),
                TextRenderer.MeasureText(Lang.T("刷新文件夹", "Refresh folders"), Ui.BodyBold).Width + Ui.S(36));
            _refreshButton.SetBounds(pad, buttonY + (Ui.HPrimary - Ui.HSecondary) / 2,
                                     refreshWidth, Ui.HSecondary);
            _manualButton.SetBounds(pad + refreshWidth + Ui.Sp12, buttonY,
                                    Math.Max(Ui.S(120), width - pad * 2 - refreshWidth - Ui.Sp12),
                                    Ui.HPrimary);

            int hintHeight = Ui.S(48);
            int hintTop = buttonY - Ui.Sp12 - hintHeight;
            int vehTop = Ui.S(176);
            int vehHeight = Math.Max(Ui.S(60), hintTop - Ui.Sp12 - vehTop);
            _vehPanel.SetBounds(Ui.S(16), vehTop, width - Ui.S(32), vehHeight);
            if (_scrollCover == null)
            {
                _scrollCover = new ScrollCover(_vehPanel);
                _detail.Controls.Add(_scrollCover);
            }
            _scrollCover.SetBounds(_vehPanel.Right - Ui.S(14), vehTop, Ui.S(14), vehHeight);
            _scrollCover.Visible = _vehPanel.VerticalScroll.Visible;
            _scrollCover.BringToFront();
            ApplyDetailChildren();
        }

        private void PaintDetail(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            Rectangle r = new Rectangle(0, 0, _detail.Width - 1, _detail.Height - 1);
            Ui.FillRound(g, r, Ui.RCard, Ui.CardBg);
            Ui.DrawRound(g, r, Ui.RCard, Ui.Stroke, Ui.BorderWidth);

            // 标题位置在空态/内容态完全一致。
            Ui.DrawText(g, Lang.T("涂装包详情", "Package details"), Ui.SmallBold, Ui.TextSecondary,
                    new Rectangle(Ui.Sp24, Ui.Sp24, Ui.S(200), Ui.S(20)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            using (Pen pen = new Pen(Ui.StrokeSoft, Ui.BorderWidth))
            {
                g.DrawLine(pen, Ui.Sp24, Ui.S(56), _detail.Width - Ui.Sp24, Ui.S(56));
            }

            float alpha = _detailTransition == null ? 1f : _detailTransition.Value;
            if (_detailGuide)
            {
                string intro = Lang.T("添加涂装包后，可在这里核对载具和文件大小。",
                                      "Add a skin package to review vehicles and file sizes here.");
                int width = _detail.ClientSize.Width - Ui.Sp24 * 2;
                var lines = Ui.WrapLines(intro, Ui.Body, width);
                int line = Ui.LineHeight(Ui.Body) + Ui.Sp8;
                int y = Math.Max(Ui.S(72), (_detail.Height - lines.Count * line) / 2);
                foreach (string text in lines)
                {
                    DrawTextAlpha(g, text, Ui.Body, Ui.TextSecondary,
                        new Rectangle(Ui.Sp24, y, width, line), Ui.Center, alpha);
                    y += line;
                }
            }
            else DrawDetailText(g, alpha);
        }

        private void DrawTextAlpha(Graphics g, string text, Font font, Color color, Rectangle rect,
                                   TextFormatFlags flags, float alpha)
        {
            if (!string.IsNullOrEmpty(text))
                Ui.DrawText(g, text, font, Ui.Mix(Ui.CardBg, color, alpha), rect, flags);
        }

        private void DrawDetailText(Graphics g, float alpha)
        {
            if (!_detailHasSelection())
            {
                return;
            }
            int width = _detail.ClientSize.Width;
            int pad = Ui.Sp24;
            int textWidth = width - pad * 2;
            DrawTextAlpha(g, _detailNameText, Ui.H1, Ui.TextPrimary,
                    new Rectangle(pad, Ui.S(64), textWidth, Ui.S(30)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis, alpha);

            string[] metaLines = (_detailMetaText ?? "").Split(new char[] { '\n' });
            int metaY = Ui.S(100);
            int metaLine = Ui.S(18);
            for (int i = 0; i < metaLines.Length && i < 3; i++)
            {
                DrawTextAlpha(g, metaLines[i], Ui.Small, _detailMetaColor,
                        new Rectangle(pad, metaY + i * metaLine, textWidth, metaLine),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis, alpha);
            }

            DrawTextAlpha(g, _detailSectionText, Ui.SmallBold, Ui.TextSecondary,
                    new Rectangle(pad, Ui.S(150), textWidth, Ui.S(20)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis, alpha);

            int hintHeight = Ui.S(48);
            int hintTop = _detail.ClientSize.Height - Ui.Sp24 - Ui.HPrimary - Ui.Sp12 - hintHeight;
            string[] hintLines = (_detailHintText ?? "").Split(new char[] { '\n' });
            int hintLine = Ui.S(20);
            for (int i = 0; i < hintLines.Length && i < 2; i++)
            {
                DrawTextAlpha(g, hintLines[i], Ui.Small, _detailHintColor,
                        new Rectangle(pad, hintTop + i * hintLine, textWidth, hintLine),
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis, alpha);
            }
        }

        private bool _detailHasSelection()
        {
            return _selected != null;
        }

        private void ApplyDetailChildren()
        {
            if (_vehPanel == null)
            {
                return;
            }
            bool show = !_detailGuide;
            _vehPanel.Visible = show;
            _refreshButton.Visible = show && _detailRefreshVisible;
            _manualButton.Visible = show && _detailManualVisible;
        }

        private void SetDetailGuide(bool guide)
        {
            bool changed = _detailGuide != guide;
            _detailGuide = guide;
            ApplyDetailChildren();
            if (changed && Ui.Animations && _detail.IsHandleCreated)
            {
                _detailTransition.Snap(0.62f);
                _detailTransition.To(1f, Tok.PanelMotionMs);
            }
            _detail.Invalidate();
        }

        private void BuildFooter()
        {
            _footer = new BufferedPanel();
            _footer.BackColor = Ui.Page;
            _footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Ui.StrokeSoft, Ui.BorderWidth))
                {
                    e.Graphics.DrawLine(pen, 0, 0, _footer.Width, 0);
                }
            };
            Controls.Add(_footer);

            _status = new Label();
            _status.AutoEllipsis = true;
            _status.Font = Ui.Small;
            _status.ForeColor = Ui.TextWeak;
            _status.BackColor = Ui.Page;
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.Text = Lang.T("准备就绪", "Ready");
            _footer.Controls.Add(_status);

            // 最右：强调色实心主按钮，权重最高。
            _importButton = new FlatButton();
            _importButton.Text = Lang.T("导入选中", "Import selected");
            _importButton.Primary = true;
            _importButton.BackColor = Ui.Page;
            _importButton.Click += delegate { StartImport(); };
            _footer.Controls.Add(_importButton);

            FlatButton open = new FlatButton();
            open.Text = Lang.T("打开UserSkins文件夹", "Open UserSkins");
            open.Font = Ui.Body;
            open.BackColor = Ui.Page;
            open.Click += delegate { OpenUserSkins(); };
            _footer.Controls.Add(open);

            FlatButton clear = new FlatButton();
            _clearPackages = clear;
            clear.Text = Lang.T("清空列表", "Clear list");
            clear.Font = Ui.Body;
            clear.BackColor = Ui.Page;
            clear.Click += delegate
            {
                if (_analysis != null)
                {
                    _cancelAnalysis = true;
                    _analysis.CancelAsync();
                    _clearPackages.Enabled = false;
                    _status.Text = Lang.T("完成当前文件后停止…", "Stopping after the current file…");
                    return;
                }
                _packages.Clear();
                _selected = null;
                RefreshList();
            };
            _footer.Controls.Add(clear);

            _footer.Resize += delegate { LayoutFooter(); };
        }

        private void LayoutFooter()
        {
            if (_footer == null || _status == null)
            {
                return;
            }
            // 底部动作行：三个按钮同高（36），最右为主操作，左侧状态与按钮组留 32 间距。
            int width = _footer.ClientSize.Width;
            int pad = Ui.Sp24;
            int height = Ui.HPrimary;
            int gap = Ui.Sp12;
            int top = (_footer.Height - height) / 2;
            int right = width - pad;
            FlatButton open = FindButton(Lang.T("打开UserSkins文件夹", "Open UserSkins"));
            FlatButton clear = _clearPackages;
            int openWidth = open == null ? Ui.S(176) : Math.Max(Ui.S(176), ButtonTextWidth(open) + Ui.S(32));
            int clearWidth = clear == null ? Ui.S(96) : Math.Max(Ui.S(96), ButtonTextWidth(clear) + Ui.S(28));
            int importWidth = Math.Max(Ui.S(166), ButtonTextWidth(_importButton) + Ui.S(36));
            _importButton.SetBounds(right - importWidth, top, importWidth, height);
            int cursor = _importButton.Left;
            if (open != null)
            {
                cursor -= gap + openWidth;
                open.SetBounds(cursor, top, openWidth, height);
                cursor -= gap + clearWidth;
                if (clear != null)
                {
                    clear.SetBounds(cursor, top, clearWidth, height);
                }
            }
            int statusRight = (clear != null ? clear.Left : _importButton.Left) - Ui.Sp32;
            _status.SetBounds(pad, top, Math.Max(Ui.S(160), statusRight - pad), height);
        }

        private static int ButtonTextWidth(FlatButton button)
        {
            if (button == null)
            {
                return 0;
            }
            return TextRenderer.MeasureText(button.Text, button.Font).Width;
        }

        private FlatButton FindButton(string text)
        {
            for (int i = 0; i < _footer.Controls.Count; i++)
            {
                FlatButton button = _footer.Controls[i] as FlatButton;
                if (button != null && button.Text == text)
                {
                    return button;
                }
            }
            return null;
        }

        // ---------- 拖放与添加 ----------

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (_page == 2)
            {
                _voice.DragOverFiles(e);
                return;
            }
            if (_analysis == null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                _drop.Hot = true;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            _drop.Hot = false;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null)
            {
                return;
            }
            if (_page == 2) _voice.Import(paths);
            else AddPaths(paths);
        }

        private void AddPaths(string[] paths)
        {
            if (_analysis != null) return;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SkinPackage item in _packages) seen.Add(item.SourcePath);
            var pending = new List<string>();
            foreach (string path in paths)
                if (!string.IsNullOrEmpty(path) && seen.Add(path)) pending.Add(path);
            if (pending.Count == 0) return;
            if (_page != 0) SwitchPage(0);

            var worker = new System.ComponentModel.BackgroundWorker();
            worker.WorkerSupportsCancellation = true;
            worker.WorkerReportsProgress = true;
            _analysis = worker;
            _cancelAnalysis = false;
            _body.Enabled = _tabs.Enabled = _settingsButton.Enabled = _langButton.Enabled = false;
            _importButton.Enabled = false;
            _clearPackages.Text = Lang.T("取消识别", "Cancel scan");
            _clearPackages.Enabled = true;
            LayoutFooter();
            string progress = Lang.T("正在识别 ", "Scanning ");
            _status.Text = progress + "0 / " + pending.Count;
            var results = new List<SkinPackage>();
            string root = Config.UserSkinsDir;
            worker.DoWork += delegate(object sender, System.ComponentModel.DoWorkEventArgs e)
            {
                var folders = Importer.IndexFolders(root);
                var watch = Stopwatch.StartNew();
                for (int i = 0; i < pending.Count && !worker.CancellationPending; i++)
                {
                    SkinPackage package = SkinPackage.Analyze(pending[i]);
                    foreach (DetectedUnit unit in package.Units)
                        unit.Selected = Importer.LookupFolder(folders, unit.UnitId) != null;
                    results.Add(package);
                    if (watch.ElapsedMilliseconds >= 60)
                    {
                        worker.ReportProgress(0, i + 1);
                        watch.Restart();
                    }
                }
                e.Cancel = worker.CancellationPending;
            };
            worker.ProgressChanged += delegate(object sender, System.ComponentModel.ProgressChangedEventArgs e)
            {
                if (!IsDisposed && _analysis == worker && !worker.CancellationPending)
                    _status.Text = progress + e.UserState + " / " + pending.Count;
            };
            worker.RunWorkerCompleted += delegate(object sender, System.ComponentModel.RunWorkerCompletedEventArgs e)
            {
                // 工作线程返回到完成回调之间，用户仍可能点击取消。
                bool cancelled = _cancelAnalysis || e.Cancelled;
                _analysis = null;
                worker.Dispose();
                if (IsDisposed || Disposing) return;
                _body.Enabled = _tabs.Enabled = _settingsButton.Enabled = _langButton.Enabled = true;
                _clearPackages.Text = Lang.T("清空列表", "Clear list");
                if (e.Error != null || cancelled)
                {
                    UpdateStatus();
                    _status.Text = cancelled ? Lang.T("已取消识别，原列表已保留", "Scan cancelled. Original list retained.")
                                             : Lang.T("识别失败：", "Scan failed: ") + e.Error.Message;
                    return;
                }
                FinishAnalysis(results);
            };
            worker.RunWorkerAsync();
        }

        private void FinishAnalysis(List<SkinPackage> results)
        {
            List<string> errors = new List<string>();
            foreach (SkinPackage package in results)
            {
                if (!package.Ready && package.Error.Length > 0)
                    errors.Add(Path.GetFileName(package.SourcePath) + "：" + package.Error);
                _packages.Add(package);
                _selected = package;
            }
            RefreshList();
            if (errors.Count > 0)
            {
                string message = "";
                for (int i = 0; i < errors.Count && i < 6; i++)
                {
                    message += "· " + errors[i] + "\n";
                }
                MessageBox.Show(this, Lang.T("有些文件没能读取：\n\n", "Some files could not be read:\n\n") + message, Lang.T("提示", "Notice"),
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BrowseFiles()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = Lang.T("选择涂装包", "Select skin package");
                dialog.Filter = Lang.T("涂装包 (*.zip)|*.zip|所有文件 (*.*)|*.*", "Skin packages (*.zip)|*.zip|All files (*.*)|*.*");
                dialog.Multiselect = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    AddPaths(dialog.FileNames);
                }
            }
        }

        private void ResizeCards()
        {
            int width = _listPanel.ClientSize.Width - Ui.S(8);
            if (width < Ui.S(200))
            {
                width = Ui.S(200);
            }
            for (int i = 0; i < _listPanel.Controls.Count; i++)
            {
                PackageCard card = _listPanel.Controls[i] as PackageCard;
                if (card != null)
                {
                    card.Width = width;
                }
            }
            if (_listPanel.HorizontalScroll.Visible)
            {
                _listPanel.AutoScroll = false;
                _listPanel.AutoScroll = true;
            }
        }

        public void RefreshList()
        {
            _listPanel.SuspendLayout();
            List<Control> old = new List<Control>();
            for (int i = 0; i < _listPanel.Controls.Count; i++)
            {
                old.Add(_listPanel.Controls[i]);
            }
            for (int i = 0; i < old.Count; i++)
            {
                _listPanel.Controls.Remove(old[i]);
                old[i].Dispose();
            }

            for (int i = 0; i < _packages.Count; i++)
            {
                PackageCard card = new PackageCard();
                card.Package = _packages[i];
                card.SetSelected(_packages[i] == _selected);
                card.Margin = new Padding(0, 0, 0, Ui.GapCard);
                SkinPackage captured = _packages[i];
                card.Click += delegate
                {
                    if (_selected == captured) return;
                    _selected = captured;
                    foreach (Control child in _listPanel.Controls)
                    {
                        PackageCard item = child as PackageCard;
                        if (item != null) item.SetSelected(item.Package == captured);
                    }
                    UpdateDetail();
                    UpdateStatus();
                };
                card.RemoveClicked += delegate
                {
                    _packages.Remove(captured);
                    if (_selected == captured)
                    {
                        _selected = _packages.Count > 0 ? _packages[0] : null;
                    }
                    RefreshList();
                };
                card.MouseClick += delegate(object sender, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Right)
                    {
                        ShowCardMenu(captured);
                    }
                };
                _listPanel.Controls.Add(card);
            }
            _listPanel.ResumeLayout();
            ResizeCards();
            LayoutBody();
            UpdateDetail();
            UpdateStatus();
        }

        private void ShowCardMenu(SkinPackage package)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            SkinPackage captured = package;
            menu.Items.Add(Lang.T("指定载具…", "Assign vehicle…"), null, delegate
            {
                _selected = captured;
                RefreshList();
                ManualAssign();
            });
            menu.Items.Add(Lang.T("移除", "Remove"), null, delegate
            {
                _packages.Remove(captured);
                if (_selected == captured)
                {
                    _selected = _packages.Count > 0 ? _packages[0] : null;
                }
                RefreshList();
            });
            menu.Show(Cursor.Position);
        }

        private void UpdateDetail()
        {
            for (int i = _vehPanel.Controls.Count - 1; i >= 0; i--)
            {
                _vehPanel.Controls[i].Dispose();
            }

            if (_selected == null)
            {
                // 清空后回到右栏引导区，不残留上一份详情。
                _detailNameText = "";
                _detailMetaText = "";
                _detailMetaColor = Ui.TextDim;
                _detailSectionText = "";
                _detailHintText = "";
                _detailHintColor = Ui.TextFaint;
                _detailRefreshVisible = false;
                _detailManualVisible = false;
                SetDetailGuide(true);
                _detail.Invalidate();
                return;
            }

            SetDetailGuide(false);
            _detailNameText = _selected.Name;
            if (_selected.Error.Length > 0)
            {
                _detailMetaText = _selected.Error;
                _detailMetaColor = Ui.Bad;
            }
            else
            {
                string sourceName = _selected.SourcePath;
                try
                {
                    sourceName = Path.GetFileName(sourceName.TrimEnd('\\'));
                }
                catch
                {
                }
                _detailMetaText = _selected.FilesText + "  ·  " + _selected.SizeText + Lang.T("\n来源：", "\nSource: ") + sourceName;
                _detailMetaColor = Ui.TextDim;
            }

            var folders = Importer.IndexFolders(Config.UserSkinsDir);
            List<RowData> rows = new List<RowData>();
            for (int i = 0; i < _selected.Units.Count; i++)
            {
                DetectedUnit unit = _selected.Units[i];
                RowData data = new RowData();
                data.Unit = unit;
                data.Folder = Importer.LookupFolder(folders, unit.UnitId);
                data.History = ImportHistory.Lookup(_selected.Fingerprint, unit.UnitId);
                rows.Add(data);
            }
            rows.Sort(delegate(RowData a, RowData b)
            {
                int ra = a.Folder == null ? 1 : 0;
                int rb = b.Folder == null ? 1 : 0;
                if (ra != rb)
                {
                    return ra.CompareTo(rb);
                }
                return NationInfo.CompareUnits(a.Unit, b.Unit);
            });
            List<DetectedUnit> unitsForNames = new List<DetectedUnit>();
            for (int i = 0; i < rows.Count; i++)
            {
                unitsForNames.Add(rows[i].Unit);
            }
            NameMap.ApplyUniqueTitles(unitsForNames);

            int titleMax = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                int w = TextRenderer.MeasureText(rows[i].Unit.ShortTitle, Ui.BodyBold).Width;
                if (w > titleMax)
                {
                    titleMax = w;
                }
            }
            int rowWidth = _vehPanel.ClientSize.Width - Ui.S(18);
            int titleWidth = Math.Min(titleMax + Ui.S(8), (int)(rowWidth * 0.55));
            if (titleWidth < Ui.S(120))
            {
                titleWidth = Ui.S(120);
            }

            int found = 0;
            int total = rows.Count;
            int top = Ui.S(2);
            for (int i = 0; i < rows.Count; i++)
            {
                RowData data = rows[i];
                DetectedUnit unit = data.Unit;
                bool hasFolder = data.Folder != null;
                if (hasFolder)
                {
                    found++;
                }

                CheckRow row = new CheckRow();
                row.Width = _vehPanel.ClientSize.Width - Ui.S(18);
                row.Left = Ui.S(8);
                row.Top = top;
                row.BackColor = Ui.CardBg;
                row.Title = unit.ShortTitle;
                row.NationCode = unit.Vehicle != null ? unit.Vehicle.Nation : "";
                row.Country = NameMap.NationName(row.NationCode);
                row.Model = unit.UnitId;
                row.LevelWeight = VehicleMeta.Display(unit.UnitId);
                row.TitleWidth = titleWidth;
                row.Folder = hasFolder ? Path.GetFileName(data.Folder) : "";
                row.Height = Ui.S(46);
                if (!hasFolder)
                {
                    row.Badge = Lang.T("未识别到文件夹", "Folder not found");
                    row.BadgeKind = 2;
                    row.Highlight = false;
                }
                else
                {
                    row.Highlight = true;
                    if (data.History != null)
                    {
                        row.Badge = Lang.T("上次导入", "Last imported");
                        row.BadgeKind = 1;
                    }
                    else
                    {
                        row.Badge = Lang.T("准备就绪", "Ready");
                        row.BadgeKind = 3;
                    }
                }
                row.Checked = unit.Selected;
                DetectedUnit captured = unit;
                CheckRow capturedRow = row;
                row.Click += delegate
                {
                    captured.Selected = capturedRow.Checked;
                    UpdateStatus();
                };
                row.MouseEnter += delegate { ShowDetailCard(capturedRow); };
                row.MouseLeave += delegate { HideDetailCard(); };
                _vehPanel.Controls.Add(row);
                top += row.Height + Ui.S(4);
            }

            if (_selected.UnknownIds.Count > 0)
            {
                Label unknown = new Label();
                unknown.Left = Ui.S(10);
                unknown.Top = top + Ui.S(4);
                unknown.Width = _vehPanel.ClientSize.Width - Ui.S(18);
                unknown.Height = Ui.S(54);
                unknown.ForeColor = Ui.Warn;
                unknown.Font = Ui.Small;
                unknown.BackColor = Ui.CardBg;
                unknown.Text = Lang.T("还有 ", "Still ") + _selected.UnknownIds.Count + Lang.T(" 个 .blk 没认出来：", " .blk files unrecognized: ") +
                               JoinIds(_selected.UnknownIds) + Lang.T("\n可以手动指定载具。", "\nYou can assign vehicles manually.");
                _vehPanel.Controls.Add(unknown);
            }

            int selectedHere = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Unit.Selected)
                {
                    selectedHere++;
                }
            }
            _detailSectionText = total == 0
                ? Lang.T("该涂装包可导入的载具（0）", "Importable vehicles (0)")
                : Lang.T("该涂装包可导入的载具（", "Importable vehicles (") + total + Lang.T("） · 可导入 ", " ) · selected ") + selectedHere + "/" + total;

            bool missing = total > 0 && found < total;
            _detailManualVisible = total == 0 || _selected.UnknownIds.Count > 0;
            _detailRefreshVisible = true;
            _vehPanel.PerformLayout();
            if (_scrollCover != null)
            {
                _scrollCover.Visible = top > _vehPanel.ClientSize.Height ||
                                       _vehPanel.VerticalScroll.Visible;
                _scrollCover.BringToFront();
                _scrollCover.Invalidate();
            }
            Native.ThemeScrollbars(_vehPanel);
            Native.ThemeScrollbars(_listPanel);

            if (missing)
            {
                _detailHintText = Lang.T("黄色行是找到专属文件夹、可以直接导入的；黑色行是未识别，\n需要先在游戏里给该载具创建模板，再点「刷新文件夹」。", "Yellow rows have a matching folder and can be imported; dark rows are unrecognized.\nCreate a template for the vehicle in game, then click \"Refresh folders\".");
                _detailHintColor = Ui.Warn;
            }
            else
            {
                _detailHintText = Lang.T("黄色行是找到专属文件夹、可以直接导入的；\n导入前会把旧内容备份到安装目录。", "Yellow rows have a matching folder and can be imported.\nOld content is backed up before import.");
                _detailHintColor = Ui.TextFaint;
            }
            ApplyDetailChildren();
            _detail.Invalidate();
        }

        private void ShowDetailCard(CheckRow row)
        {
            if (row == null)
            {
                return;
            }
            if (_detailCard == null)
            {
                _detailCard = new DetailCard();
            }
            string folder = row.Folder;
            bool exists = folder.Length > 0;
            if (!exists && row.Model.Length > 0)
            {
                folder = "template_" + row.Model;
            }
            Vehicle vehicle = VehicleDb.Find(row.Model);
            DetailInfo info = new DetailInfo();
            info.ShortName = row.Title;
            info.FullName = vehicle != null ? vehicle.Zh : row.Title;
            info.NationCode = vehicle != null ? vehicle.Nation : row.NationCode;
            info.Country = NameMap.NationName(info.NationCode);
            info.Model = row.Model;
            info.Folder = folder;
            info.FolderExists = exists;
            info.LevelWeight = VehicleMeta.Display(row.Model);
            info.LevelWeightModes = VehicleMeta.ModesLine(row.Model);
            info.Status = string.IsNullOrEmpty(row.Badge) ? (exists ? Lang.T("已启用", "Enabled") : Lang.T("未识别", "Unrecognized")) : row.Badge;
            info.StatusKind = row.BadgeKind == 2 ? 2 : (row.BadgeKind == 1 ? 1 : (exists ? 1 : 3));
            _detailCard.UnitId = row.Model;
            _detailCard.SetData(info);
            // 只读随包资源；未知载具使用同一张占位图。
            _detailCard.SetIcon(VehicleIcons.Get(row.Model));
            Point p = row.PointToScreen(new Point(Ui.S(6), row.Height + Ui.S(6)));
            _detailCard.ShowAt(p, Bounds);
        }

        private void HideDetailCard()
        {
            if (_detailCard != null)
            {
                _detailCard.HideCard();
            }
        }

        private class RowData
        {
            public DetectedUnit Unit;
            public string Folder;
            public HistoryEntry History;
        }

        private void RelayoutRows()
        {
            if (_vehPanel == null)
            {
                return;
            }
            int width = _vehPanel.ClientSize.Width - Ui.S(26);
            int top = Ui.S(2);
            for (int i = 0; i < _vehPanel.Controls.Count; i++)
            {
                CheckRow row = _vehPanel.Controls[i] as CheckRow;
                if (row == null)
                {
                    continue;
                }
                row.Width = width;
                row.Height = Ui.S(46);
                row.Left = Ui.S(8);
                row.Top = top;
                top += row.Height + Ui.S(3);
            }
            if (_scrollCover != null)
            {
                _scrollCover.Visible = top > _vehPanel.ClientSize.Height ||
                                       _vehPanel.VerticalScroll.Visible;
                _scrollCover.BringToFront();
                _scrollCover.Invalidate();
            }
        }

        private static string JoinIds(List<string> ids)
        {
            string s = "";
            for (int i = 0; i < ids.Count && i < 4; i++)
            {
                if (i > 0)
                {
                    s += "、";
                }
                s += ids[i];
            }
            if (ids.Count > 4)
            {
                s += Lang.T(" 等", " etc.");
            }
            return s;
        }

        private void UpdateStatus()
        {
            if (_analysis != null) return;
            var folders = _packages.Count > 0 ? Importer.IndexFolders(Config.UserSkinsDir) : null;
            int selectedCount = 0;
            int missing = 0;
            for (int i = 0; i < _packages.Count; i++)
            {
                List<DetectedUnit> units = _packages[i].SelectedUnits();
                for (int u = 0; u < units.Count; u++)
                {
                    selectedCount++;
                    if (Importer.LookupFolder(folders, units[u].UnitId) == null)
                    {
                        missing++;
                    }
                }
            }
            if (_packages.Count == 0)
            {
                _status.Text = Lang.T("准备就绪 · 拖入涂装包开始", "Ready · drop a skin package to start");
            }
            else
            {
                _status.Text = Lang.T("已添加 ", "Added ") + _packages.Count + Lang.T(" 个包 · 可导入 ", " packages · importable ") + selectedCount + Lang.T(" 个载具", " vehicles");
                if (missing > 0)
                {
                    _status.Text += " · " + missing + Lang.T(" 个还没建文件夹", " vehicles still need folders");
                }
            }
            if (_selected != null)
            {
                int curTotal = _selected.Units.Count;
                int curSelected = 0;
                for (int i = 0; i < curTotal; i++)
                {
                    if (_selected.Units[i].Selected)
                    {
                        curSelected++;
                    }
                }
                _detailSectionText = curTotal == 0
                    ? Lang.T("该涂装包可导入的载具（0）", "Importable vehicles (0)")
                    : Lang.T("该涂装包可导入的载具（", "Importable vehicles (") + curTotal + Lang.T("） · 可导入 ", " ) · selected ") + curSelected + "/" + curTotal;
                _detail.Invalidate();
            }
            _importButton.Text = selectedCount > 0 ? Lang.T("导入选中（", "Import selected (") + selectedCount + "）" : Lang.T("导入选中", "Import selected");
            _clearPackages.Enabled = _packages.Count > 0;
            _importButton.Enabled = selectedCount > 0;
            if (_footer != null && _footer.Width > 0)
            {
                LayoutFooter();
            }
        }

        /// <summary>按设置处理缺失的 template_ 目录：询问/自动创建/关闭。返回是否全部可识别。</summary>
        private bool EnsureTemplateFolders(List<DetectedUnit> missing)
        {
            List<DetectedUnit> valid = new List<DetectedUnit>();
            for (int i = 0; i < missing.Count; i++)
            {
                if (TemplateFolders.IsValidUnitId(missing[i] != null ? missing[i].UnitId : ""))
                {
                    valid.Add(missing[i]);
                }
                else if (missing[i] != null)
                {
                    Config.Log("创建涂装目录 跳过：机型代号无效 " + missing[i].UnitId);
                }
            }
            if (valid.Count == 0)
            {
                return false;
            }
            if (Config.MissingFolderPolicy == 2)
            {
                return false;
            }
            if (Config.MissingFolderPolicy == 0)
            {
                using (CreateFoldersForm form = new CreateFoldersForm(valid, valid.Count == 1))
                {
                    if (form.ShowDialog(this) != DialogResult.OK)
                    {
                        for (int i = 0; i < valid.Count; i++)
                        {
                            Config.Log("创建涂装目录 用户取消：" + valid[i].UnitId +
                                       " → " + TemplateFolders.TargetName(valid[i].UnitId));
                        }
                        return false;
                    }
                }
            }

            List<FolderCreateOutcome> outcomes = TemplateFolders.CreateMany(valid);
            int created = 0;
            int existed = 0;
            int failed = 0;
            string detail = "";
            for (int i = 0; i < outcomes.Count; i++)
            {
                FolderCreateOutcome o = outcomes[i];
                if (o.Result == FolderCreateResult.Created)
                {
                    created++;
                }
                else if (o.Result == FolderCreateResult.Existed)
                {
                    existed++;
                }
                else if (o.Result == FolderCreateResult.Failed)
                {
                    failed++;
                    if (detail.Length < 240 && o.Unit != null)
                    {
                        detail += "· " + o.Unit.UnitId + "：" + o.Error + "\n";
                    }
                }
            }
            if (created > 0 || failed > 0)
            {
                string msg = Lang.T("已创建 ", "Created ") + created + Lang.T(" 个涂装目录", " skin folders");
                if (existed > 0)
                {
                    msg += Lang.T("，已存在 ", ", already existed ") + existed + Lang.T(" 个", "");
                }
                if (failed > 0)
                {
                    msg += Lang.T("，失败 ", ", failed ") + failed + Lang.T(" 个", "");
                }
                msg += "。";
                if (detail.Length > 0)
                {
                    msg += "\n\n" + detail;
                }
                msg += Lang.T("\n\n创建完成后，需要在游戏内重新打开该载具的涂装界面才会出现。", "\n\nReopen the vehicle's skin menu in game for the new folder to appear.");
                MessageBox.Show(this, msg, Lang.T("创建涂装目录", "Create skin folder"), MessageBoxButtons.OK,
                                failed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }
            if (_manager != null) _manager.MarkDirty();
            RefreshFolders(false);
            var folders = Importer.IndexFolders(Config.UserSkinsDir);
            for (int i = 0; i < valid.Count; i++)
            {
                if (Importer.LookupFolder(folders, valid[i].UnitId) == null)
                {
                    return false;
                }
            }
            return true;
        }

        private void RefreshFolders(bool notify)
        {
            UpdateDetail();
            UpdateStatus();
            if (notify)
            {
                var folders = Importer.IndexFolders(Config.UserSkinsDir);
                List<DetectedUnit> missing = new List<DetectedUnit>();
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < _packages.Count; i++)
                {
                    List<DetectedUnit> units = _packages[i].SelectedUnits();
                    for (int u = 0; u < units.Count; u++)
                    {
                        DetectedUnit unit = units[u];
                        if (seen.Add(unit.UnitId) &&
                            Importer.LookupFolder(folders, unit.UnitId) == null)
                        {
                            missing.Add(unit);
                        }
                    }
                }
                if (missing.Count > 0)
                {
                    EnsureTemplateFolders(missing);
                    folders = Importer.IndexFolders(Config.UserSkinsDir);
                    UpdateDetail();
                    UpdateStatus();
                }
                int found = 0;
                int total = 0;
                for (int i = 0; i < _packages.Count; i++)
                {
                    List<DetectedUnit> units = _packages[i].SelectedUnits();
                    for (int u = 0; u < units.Count; u++)
                    {
                        total++;
                        if (Importer.LookupFolder(folders, units[u].UnitId) != null)
                        {
                            found++;
                        }
                    }
                }
                _status.Text = Lang.T("已重新检查：", "Rechecked: ") + found + " / " + total + Lang.T(" 个载具已有文件夹", " vehicles already have folders");
            }
        }

        private void ManualAssign()
        {
            if (_selected == null)
            {
                return;
            }
            string suggested = _selected.UnknownIds.Count > 0 ? _selected.UnknownIds[0] : "";
            using (VehiclePickerForm picker = new VehiclePickerForm(suggested))
            {
                if (picker.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                Vehicle vehicle = picker.SelectedVehicle;
                string unitId = picker.ManualUnitId;
                if (string.IsNullOrEmpty(unitId))
                {
                    return;
                }
                for (int i = 0; i < _selected.Units.Count; i++)
                {
                    if (string.Equals(_selected.Units[i].UnitId, unitId, StringComparison.OrdinalIgnoreCase))
                    {
                        MessageBox.Show(this, Lang.T("这个载具已经在列表里了。", "This vehicle is already in the list."), Lang.T("提示", "Notice"),
                                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }
                DetectedUnit unit = new DetectedUnit();
                unit.UnitId = unitId;
                unit.Vehicle = vehicle;
                unit.Confidence = 100;
                unit.Manual = true;
                unit.Selected = true;
                unit.BlkRel = _selected.FirstBlkRel();
                _selected.Units.Add(unit);
                _selected.UnknownIds.RemoveAll(delegate(string id)
                {
                    return string.Equals(id, unitId, StringComparison.OrdinalIgnoreCase);
                });
                RefreshList();
            }
        }

        private void StartImport()
        {
            if (string.IsNullOrEmpty(Config.UserSkinsDir) || !Directory.Exists(Config.UserSkinsDir))
            {
                MessageBox.Show(this, Lang.T("还没有设置正确的游戏目录，请先在「设置」里选择 War Thunder 安装目录。", "No valid game folder is configured. Choose the War Thunder install folder in Settings first."),
                                Lang.T("找不到 UserSkins", "UserSkins not found"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                OpenSettings();
                return;
            }
            List<SkinPackage> selected = new List<SkinPackage>();
            for (int i = 0; i < _packages.Count; i++)
            {
                if (_packages[i].SelectedUnits().Count > 0)
                {
                    selected.Add(_packages[i]);
                }
            }
            if (selected.Count == 0)
            {
                MessageBox.Show(this, Lang.T("还没有可导入的涂装。先拖入涂装包，并勾选载具。", "Nothing to import. Drop a skin package and tick vehicles first."), Lang.T("没有可导入的内容", "Nothing to import"),
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ValidationResult validation = ImportValidation.ClassifyAll(selected);
            if (validation.HasIllegal)
            {
                using (AbnormalFilesForm abnormal = new AbnormalFilesForm(validation))
                {
                    if (abnormal.ShowDialog(this) != DialogResult.OK)
                    {
                        return;
                    }
                }
            }

            List<DetectedUnit> missing = CollectMissing(selected);
            if (missing.Count > 0)
            {
                // 按设置询问/自动创建/关闭；未创建的载具不会中止流程，而是在确认导入列表里显示为「未识别」。
                EnsureTemplateFolders(missing);
                RefreshFolders(false);
            }

            ImportPlan plan = Importer.Build(selected);
            if (plan.Targets.Count == 0 && plan.Missing.Count == 0)
            {
                MessageBox.Show(this, Lang.T("没有生成任何导入目标。", "No import targets were generated."), Lang.T("提示", "Notice"),
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (ImportPlanForm confirm = new ImportPlanForm(plan))
            {
                if (confirm.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
            }

            ImportResult result = null;
            using (ProgressForm progress = new ProgressForm(plan))
            {
                progress.ShowDialog(this);
                result = progress.Result;
            }
            if (result == null)
            {
                return;
            }

            // 只记录真正成功的目标，取消/跳过/失败的不写入导入记录。
            for (int i = 0; i < result.DoneTargets.Count; i++)
            {
                ImportTarget done = result.DoneTargets[i];
                ImportHistory.Record(done.Package.Fingerprint, done.Unit.UnitId, done.TargetDir);
            }
            int importedCount = 0;
            int overwrittenCount = 0;
            int skippedCount = 0;
            int failedCount = 0;
            if (result.Outcomes.Count == 0)
            {
                importedCount = result.Done.Count;
                failedCount = result.Failed.Count;
            }
            else
            {
                for (int i = 0; i < result.Outcomes.Count; i++)
                {
                    switch (result.Outcomes[i].Kind)
                    {
                        case ImportOutcomeKind.Imported: importedCount++; break;
                        case ImportOutcomeKind.Overwritten: overwrittenCount++; break;
                        case ImportOutcomeKind.Skipped: skippedCount++; break;
                        default: failedCount++; break;
                    }
                }
            }
            Config.Log("导入 " + plan.Targets.Count + " 个条目，成功 " + importedCount + "，覆盖 " + overwrittenCount +
                       "，跳过 " + skippedCount + "，失败 " + failedCount);
            for (int i = 0; i < result.Done.Count; i++)
            {
                Config.Log("  OK  " + result.Done[i]);
            }
            for (int i = 0; i < result.Skipped.Count; i++)
            {
                Config.Log("  SKIP  " + result.Skipped[i]);
            }
            for (int i = 0; i < result.Failed.Count; i++)
            {
                Config.Log("  FAIL  " + result.Failed[i]);
            }

            string subtitle = Lang.T("共 ", "Total ") + (importedCount + overwrittenCount + skippedCount + failedCount) +
                              Lang.T(" 项：导入 ", " items: imported ") + importedCount +
                              Lang.T(" · 覆盖 ", " · overwritten ") + overwrittenCount +
                              Lang.T(" · 跳过 ", " · skipped ") + skippedCount +
                              Lang.T(" · 失败 ", " · failed ") + failedCount;
            using (ResultForm done = new ResultForm(result, Lang.T("导入结果", "Import results"), subtitle))
            {
                done.ShowDialog(this);
            }

            if (validation.Warn.Count > 0 || validation.Illegal.Count > 0)
            {
                string note = "";
                if (validation.Warn.Count > 0)
                {
                    note += Lang.T("已忽略 ", "Ignored ") + validation.Warn.Count + Lang.T(" 个说明文件（不会安装）：\n", " readme files (not installed):\n") +
                            string.Join("\n", validation.Warn.ToArray()) + "\n\n";
                }
                if (validation.Illegal.Count > 0)
                {
                    note += Lang.T("本次包含 ", "This import contains ") + validation.Illegal.Count + Lang.T(" 个未通过校验的文件：\n", " files that failed validation:\n") +
                            string.Join("\n", validation.Illegal.ToArray());
                }
                MessageBox.Show(this, note.Trim(), Lang.T("导入提示", "Import notice"), MessageBoxButtons.OK,
                                validation.Illegal.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }
            if (_manager != null) _manager.MarkDirty();
            // 不清理列表：导入后立刻能看到“上次导入”标记和最新文件夹状态。
            RefreshList();
        }

        private static List<DetectedUnit> CollectMissing(List<SkinPackage> packages)
        {
            var folders = Importer.IndexFolders(Config.UserSkinsDir);
            List<DetectedUnit> missing = new List<DetectedUnit>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < packages.Count; i++)
            {
                List<DetectedUnit> units = packages[i].SelectedUnits();
                for (int u = 0; u < units.Count; u++)
                {
                    DetectedUnit unit = units[u];
                    if (seen.Contains(unit.UnitId))
                    {
                        continue;
                    }
                    seen.Add(unit.UnitId);
                    if (Importer.LookupFolder(folders, unit.UnitId) == null)
                    {
                        missing.Add(unit);
                    }
                }
            }
            return missing;
        }

        private void OpenSettings()
        {
            OpenSettings(0);
        }

        private void OpenSettings(int startPage)
        {
            string gameBefore = Config.GameDir;
            using (SettingsForm settings = new SettingsForm(startPage))
            {
                DialogResult result = settings.ShowDialog(this);
                if (result == DialogResult.OK)
                {
                    if (_manager != null && !string.Equals(gameBefore, Config.GameDir, StringComparison.OrdinalIgnoreCase))
                    {
                        _manager.MarkDirty();
                        if (_page == 1) _manager.RefreshIfNeeded();
                    }
                    if (_page == 2) _voice.SettingsChanged();
                    _header.Invalidate();
                    RefreshPathChip();
                    UpdateDetail();
                    UpdateStatus();
                    if (settings.NeedRestart)
                    {
                        AppRestart.Restart();
                        return;
                    }
                }
            }
        }

        private void OpenUserSkins()
        {
            string dir = Config.UserSkinsDir;
            if (!Directory.Exists(dir))
            {
                MessageBox.Show(this, Lang.T("UserSkins 文件夹不存在，请检查游戏目录设置。", "UserSkins folder does not exist; check the game folder setting."), Lang.T("提示", "Notice"),
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch
            {
            }
        }
    }
}
