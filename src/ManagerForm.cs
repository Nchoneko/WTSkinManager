using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace WtSkin
{
    /// <summary>
    /// 涂装管理器：左侧国家筛选与涂装库统计 + 顶部工具条 + 载具卡片网格 + 右栏涂装列表。
    /// 只枚举 UserSkins 下的载具目录与涂装子目录；本页不提供目录改名，也不读写 .BAN，
    /// 已有的 .BAN 目录按普通涂装原样显示。
    /// </summary>
    internal class ManagerForm : ModalForm
    {
        private readonly List<InstalledSkin> _all = new List<InstalledSkin>();
        private readonly List<SkinCard> _cards = new List<SkinCard>();
        private readonly List<NationItem> _nationItems = new List<NationItem>();
        private HashSet<string> _selectedBases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private BufferedPanel _side;
        private BufferedPanel _nationPanel;
        private BufferedPanel _grid;
        private TextBox _search;
        private BufferedPanel _searchPanel;
        private FlatButton _sortButton;
        private FlatButton _selectAll;
        private FlatButton _clearButton;
        private FlatButton _openButton;
        private FlatButton _backupButton;
        private FlatButton _restoreButton;
        private FlatButton _refreshButton;
        private FlatButton _updateButton;
        private FlatButton _updateAllButton;
        private Label _stats;
        private Label _metaLabel;
        private Label _libStats;
        private string _nationFilter = "";
        private int _sortMode;
        private bool _rebuilding;
        private bool _updating;
        private int _lastGridWidth;
        private List<InstalledSkin> _filtered = new List<InstalledSkin>();
        private Label _empty;
        private bool _gridPending;
        private int _firstCard = -1;
        private int _columns;
        private int _cardWidth;
        private int _rowStep;
        private Tween _detailReveal;
        private bool _revealPending;
        private readonly System.Windows.Forms.Timer _resizeTimer = new System.Windows.Forms.Timer();

        // ---- 右栏：当前载具的已安装涂装列表 ----
        private BufferedPanel _detail;
        private BufferedPanel _detailList;
        private FlatButton _detailSelectAll;
        private FlatButton _detailBackup;
        private FlatButton _detailDelete;
        private FlatButton _detailRename;
        private FlatButton _detailClose;
        private FlatButton _detailSort;
        private FlatButton _detailRecalc;
        private Label _detailCount;
        private Label _detailEmpty;
        private bool _detailOpen;
        private string _detailFolder = "";
        private ManagerVehicleEntry _detailVehicle;
        private readonly List<ManagerSkinRow> _detailRows = new List<ManagerSkinRow>();
        private ManagerLibrary _library;
        private int _detailSortMode;
        private int _measureGeneration = -1;
        private readonly System.Windows.Forms.Timer _searchTimer = new System.Windows.Forms.Timer();
        private bool _dirty = true;
        private FlatButton _more;
        private readonly List<FlatButton> _overflow = new List<FlatButton>();

        public ManagerForm()
            : base(Lang.T("涂装管理", "Skin Manager"), 1320, 860)
        {
            Content.BackColor = Ui.Bg;
            BuildSidebar();
            BuildToolbar();
            BuildGrid();
            BuildDetailPanel();
            Shown += delegate { if (!ChromeHidden) RefreshIfNeeded(); };
            Resize += delegate { LayoutManager(); };
            _resizeTimer.Interval = 60;
            _resizeTimer.Tick += delegate { _resizeTimer.Stop(); LayoutGrid(); };
            _searchTimer.Interval = 120;
            _searchTimer.Tick += delegate { _searchTimer.Stop(); RebuildGrid(); };
            LayoutManager();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _searchTimer.Dispose();
                _resizeTimer.Dispose();
                if (_detailReveal != null) _detailReveal.Dispose();
            }
            base.Dispose(disposing);
        }

        public void MarkDirty() { _dirty = true; }

        public void RefreshIfNeeded()
        {
            if (_dirty) Reload();
        }

        /// <summary>嵌入主窗口作为分页时调用：去掉自己的标题栏。</summary>
        public void Embed()
        {
            SetEmbedded();
            LayoutManager();
        }

        // ---------------- 布局 ----------------

        private void BuildSidebar()
        {
            _side = new BufferedPanel();
            _side.BackColor = Ui.BgSoft;
            _side.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Ui.LineSoft, 1f))
                {
                    e.Graphics.DrawLine(pen, _side.Width - 1, 0, _side.Width - 1, _side.Height);
                }
            };
            Content.Controls.Add(_side);

            Label brand = new Label();
            brand.Text = Lang.T("涂装库", "Skin library");
            brand.Font = Ui.H1;
            brand.ForeColor = Ui.Text;
            brand.BackColor = Ui.BgSoft;
            brand.AutoSize = false;
            brand.SetBounds(Ui.S(20), Ui.S(16), Ui.S(150), Ui.S(26));
            _side.Controls.Add(brand);

            _libStats = new Label();
            _libStats.Text = Lang.T("已安装 0 个涂装 · 占用 计算中…", "No skins installed · size calculating…");
            _libStats.Font = Ui.Small;
            _libStats.ForeColor = Ui.TextFaint;
            _libStats.BackColor = Ui.BgSoft;
            _libStats.AutoSize = false;
            _libStats.AutoEllipsis = true;
            _libStats.TextAlign = ContentAlignment.MiddleLeft;
            _libStats.SetBounds(Ui.S(20), Ui.S(44), Ui.S(160), Ui.S(18));
            _side.Controls.Add(_libStats);

            Label tip = new Label();
            tip.Text = Lang.T("按国家筛选", "Filter by nation");
            tip.Font = Ui.Small;
            tip.ForeColor = Ui.TextFaint;
            tip.BackColor = Ui.BgSoft;
            tip.AutoSize = false;
            tip.SetBounds(Ui.S(20), Ui.S(72), Ui.S(150), Ui.S(18));
            _side.Controls.Add(tip);

            _nationPanel = new BufferedPanel();
            _nationPanel.BackColor = Ui.BgSoft;
            _nationPanel.AutoScroll = true;
            _side.Controls.Add(_nationPanel);
        }

        private FlatButton ToolButton(string text, bool danger)
        {
            FlatButton button = new FlatButton();
            button.Text = text;
            button.BackColor = Ui.Bg;
            button.Danger = danger;
            Content.Controls.Add(button);
            return button;
        }

        private void BuildToolbar()
        {
            _searchPanel = new BufferedPanel();
            _searchPanel.BackColor = Ui.Bg;
            _searchPanel.Paint += delegate(object sender, PaintEventArgs e)
            {
                Ui.Smooth(e.Graphics);
                Rectangle r = new Rectangle(0, 0, _searchPanel.Width - 1, _searchPanel.Height - 1);
                Ui.FillRound(e.Graphics, r, Ui.S(9), Ui.Panel);
                bool focus = _search != null && _search.Focused;
                Ui.DrawRound(e.Graphics, r, Ui.S(9), focus ? Ui.Accent : Ui.Stroke,
                             focus ? Math.Max(Ui.BorderWidth, (int)Math.Round(Ui.SF(1.4f))) : Ui.BorderWidth);
            };
            _search = new TextBox();
            _search.BorderStyle = BorderStyle.None;
            _search.BackColor = Ui.Panel;
            _search.ForeColor = Ui.Text;
            _search.Font = Ui.Body;
            Native.SetCue(_search, Lang.T("搜索涂装 / 载具 / 文件夹", "Search skins / vehicles / folders"));
            _search.TextChanged += delegate
            {
                _searchTimer.Stop();
                _searchTimer.Start();
                _selectAll.Enabled = false;
            };
            _search.GotFocus += delegate { _searchPanel.Invalidate(); };
            _search.LostFocus += delegate { _searchPanel.Invalidate(); };
            _searchPanel.Controls.Add(_search);
            _searchPanel.Resize += delegate
            {
                _search.SetBounds(Ui.S(12), Ui.S(7),
                                  Math.Max(Ui.S(40), _searchPanel.Width - Ui.S(24)), Ui.S(20));
            };
            Content.Controls.Add(_searchPanel);

            _sortButton = ToolButton(Lang.T("排序：文件夹", "Sort: folder"), false);
            _sortButton.Click += delegate
            {
                _sortMode = (_sortMode + 1) % 2;
                _sortButton.Text = _sortMode == 0 ? Lang.T("排序：文件夹", "Sort: folder") : Lang.T("排序：载具", "Sort: vehicle");
                RebuildGrid();
                UpdateButtons();
            };

            _selectAll = ToolButton(Lang.T("全选", "Select all"), false);
            _selectAll.Click += delegate { ToggleSelectAll(); };

            _clearButton = ToolButton(Lang.T("清空文件夹", "Clear folder"), true);
            _clearButton.Click += delegate { ClearSelected(); };
            _openButton = ToolButton(Lang.T("打开文件夹", "Open folder"), false);
            _openButton.Click += delegate { OpenSelected(); };
            _backupButton = ToolButton(Lang.T("备份", "Back up"), false);
            _backupButton.Click += delegate { BackupClicked(); };
            _restoreButton = ToolButton(Lang.T("还原备份", "Restore backup"), false);
            _restoreButton.Click += delegate { RestoreBackup(); };
            _refreshButton = ToolButton(Lang.T("刷新", "Refresh"), false);
            _refreshButton.Click += delegate { Reload(); };

            _updateButton = ToolButton(Lang.T("更新数据", "Update data"), false);
            _updateButton.Click += delegate { UpdateVehicleMeta(false); };

            _updateAllButton = ToolButton(Lang.T("更新全部数据", "Update all data"), false);
            _updateAllButton.Click += delegate { UpdateVehicleMeta(true); };

            _more = ToolButton(Lang.T("更多", "More") + " ▾", false);
            _more.Click += delegate
            {
                ContextMenuStrip menu = new ContextMenuStrip();
                foreach (FlatButton button in _overflow)
                {
                    FlatButton action = button;
                    ToolStripItem item = menu.Items.Add(action.Text);
                    item.Enabled = action.Enabled;
                    item.Click += delegate { action.InvokeAction(); };
                }
                if (_overflow.Count > 0) menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(Lang.T("数据详情", "Data details"), null, delegate { ShowMetaInfo(); });
                menu.Closed += delegate { if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { menu.Dispose(); }); else menu.Dispose(); };
                menu.Show(_more, new Point(0, _more.Height));
            };

            _metaLabel = new Label();
            _metaLabel.Font = Ui.Small;
            _metaLabel.ForeColor = Ui.TextFaint;
            _metaLabel.BackColor = Ui.Bg;
            _metaLabel.AutoSize = false;
            _metaLabel.AutoEllipsis = true;
            _metaLabel.UseMnemonic = false;
            _metaLabel.TextAlign = ContentAlignment.MiddleLeft;
            _metaLabel.Cursor = Cursors.Hand;
            _metaLabel.Text = VehicleMeta.StatusText() + " · " + VehicleCatalog.CoverageShort();
            _metaLabel.Click += delegate { ShowMetaInfo(); };
            Content.Controls.Add(_metaLabel);

            _stats = new Label();
            _stats.Font = Ui.Small;
            _stats.ForeColor = Ui.TextDim;
            _stats.BackColor = Ui.Bg;
            _stats.AutoSize = false;
            _stats.TextAlign = ContentAlignment.MiddleRight;
            _stats.AutoEllipsis = true;
            Content.Controls.Add(_stats);
        }

        private void BuildGrid()
        {
            _grid = new BufferedPanel();
            _grid.BackColor = Ui.Bg;
            _grid.AutoScroll = true;
            _grid.Resize += delegate
            {
                if (_rebuilding) return;
                if (_grid.ClientSize.Width != _lastGridWidth)
                {
                    _resizeTimer.Stop();
                    _resizeTimer.Start();
                }
                else QueueViewport();
            };
            _grid.Scroll += delegate
            {
                // 滚轮帧已设置当前位置，立即补齐新行。原生滚动条事件早于实际位置更新。
                if (!_grid.WheelFrame) QueueViewport();
                else if (_rowStep > 0) RenderViewport();
            };
            _empty = new Label();
            _empty.ForeColor = Ui.TextFaint;
            _empty.BackColor = Ui.Bg;
            _empty.Font = Ui.Body;
            _empty.Visible = false;
            _grid.Controls.Add(_empty);
            Content.Controls.Add(_grid);
        }

        /// <summary>右栏详情：当前载具的已安装涂装列表（与主窗口「涂装包详情」同一张卡片样式）。</summary>
        private void BuildDetailPanel()
        {
            _detail = new BufferedPanel();
            _detailReveal = new Tween(_detail, 1f);
            // 圆角外的四角要透出页面底色；若用 CardBg 会填满矩形，圆角看起来是断的/发黑。
            _detail.BackColor = Ui.Bg;
            _detail.Visible = false;
            _detail.Paint += delegate(object sender, PaintEventArgs e) { PaintDetail(e.Graphics); };
            Content.Controls.Add(_detail);

            _detailList = new BufferedPanel();
            _detailList.BackColor = Ui.CardBg;
            _detailList.AutoScroll = true;
            _detailList.Visible = false;
            _detailList.Resize += delegate { LayoutDetailRows(); };
            _detail.Controls.Add(_detailList);

            _detailSelectAll = new FlatButton();
            _detailSelectAll.Text = Lang.T("全选", "Select all");
            _detailSelectAll.Font = Ui.SmallBold;
            _detailSelectAll.Click += delegate { DetailSelectAll(); };
            _detail.Controls.Add(_detailSelectAll);

            _detailBackup = new FlatButton();
            _detailBackup.Text = Lang.T("备份所选", "Back up selected");
            _detailBackup.Font = Ui.SmallBold;
            _detailBackup.Click += delegate { DetailBackupClicked(); };
            _detail.Controls.Add(_detailBackup);

            _detailDelete = new FlatButton();
            _detailDelete.Text = Lang.T("删除所选", "Delete selected");
            _detailDelete.Font = Ui.SmallBold;
            _detailDelete.Danger = true;
            _detailDelete.Click += delegate { DetailDeleteClicked(); };
            _detail.Controls.Add(_detailDelete);

            _detailRename = new FlatButton();
            _detailRename.Text = Lang.T("重命名", "Rename");
            _detailRename.Font = Ui.SmallBold;
            _detailRename.Click += delegate { DetailRenameClicked(); };
            _detail.Controls.Add(_detailRename);

            _detailClose = new FlatButton();
            _detailClose.Text = "×";
            _detailClose.Font = Ui.H1;
            _detailClose.Click += delegate { CloseDetailPanel(); };
            _detail.Controls.Add(_detailClose);

            _detailSort = new FlatButton();
            _detailSort.Text = Lang.T("排序：名称", "Sort: name");
            _detailSort.Font = Ui.SmallBold;
            _detailSort.Click += delegate
            {
                _detailSortMode = (_detailSortMode + 1) % 2;
                RebuildDetailList();
            };
            _detail.Controls.Add(_detailSort);

            _detailRecalc = new FlatButton();
            _detailRecalc.Text = Lang.T("重新计算占用", "Recalculate size");
            _detailRecalc.Font = Ui.SmallBold;
            _detailRecalc.Click += delegate { RecalculateOccupancy(); };
            _detail.Controls.Add(_detailRecalc);

            _detailCount = new Label();
            _detailCount.Text = Lang.T("已选 0 个", "0 selected");
            _detailCount.Font = Ui.Small;
            _detailCount.ForeColor = Ui.TextDim;
            _detailCount.BackColor = Ui.CardBg;
            _detailCount.AutoSize = false;
            _detailCount.TextAlign = ContentAlignment.MiddleRight;
            _detailCount.AutoEllipsis = true;
            _detail.Controls.Add(_detailCount);

            _detailEmpty = new Label();
            _detailEmpty.Text = "";
            _detailEmpty.Font = Ui.Body;
            _detailEmpty.ForeColor = Ui.TextFaint;
            _detailEmpty.BackColor = Ui.CardBg;
            _detailEmpty.AutoSize = false;
            _detailEmpty.TextAlign = ContentAlignment.MiddleCenter;
            _detailEmpty.Visible = false;
            _detail.Controls.Add(_detailEmpty);

            // FlatButton 会继承父容器背景（详情卡现在是页面底色），
            // 圆角外的四角必须显式用卡片色，否则每个按钮四角都会发黑。
            FlatButton[] detailButtons = new FlatButton[]
            {
                _detailSelectAll, _detailBackup, _detailDelete, _detailRename,
                _detailSort, _detailRecalc, _detailClose
            };
            for (int i = 0; i < detailButtons.Length; i++)
            {
                if (detailButtons[i] != null)
                {
                    detailButtons[i].BackColor = Ui.CardBg;
                }
            }
            UpdateDetailButtons();
        }

        private void LayoutManager()
        {
            if (Content == null || _side == null || _grid == null)
            {
                return;
            }
            int width = Content.Width;
            int height = Content.Height;
            // 侧栏要放得下「已安装 N 个涂装 · 占用 X」这一整行（约 207px）。
            int sideW = Ui.S(242);
            _side.SetBounds(0, 0, sideW, height);
            _nationPanel.SetBounds(0, Ui.S(94), sideW, Math.Max(Ui.S(100), height - Ui.S(94)));
            if (_libStats != null)
            {
                _libStats.SetBounds(Ui.S(20), Ui.S(44), Math.Max(Ui.S(110), sideW - Ui.S(30)), Ui.S(18));
            }

            int mainLeft = sideW;
            int mainW = Math.Max(Ui.S(360), width - sideW);
            int pad = Ui.S(16);
            int gap = Ui.S(8);
            int sortW = Ui.S(116);
            int selW = Ui.S(96);
            int statsMin = Ui.S(170);
            int searchW = mainW - pad * 2 - sortW - selW - statsMin - gap * 2;
            if (searchW < Ui.S(150))
            {
                searchW = Ui.S(150);
            }
            if (searchW > Ui.S(340))
            {
                searchW = Ui.S(340);
            }
            int x = mainLeft + pad;
            _searchPanel.SetBounds(x, Ui.S(12), searchW, Ui.S(34));
            _search.SetBounds(Ui.S(12), Ui.S(7), Math.Max(Ui.S(40), searchW - Ui.S(24)), Ui.S(20));
            x += searchW + gap;
            _sortButton.SetBounds(x, Ui.S(12), sortW, Ui.S(34));
            x += sortW + gap;
            _selectAll.SetBounds(x, Ui.S(12), selW, Ui.S(34));
            x += selW + gap;
            _stats.SetBounds(x, Ui.S(12), Math.Max(Ui.S(80), mainLeft + mainW - pad - x), Ui.S(34));

            int y2 = Ui.S(54);
            int bx = mainLeft + pad;
            int right = width - pad;
            int bgap = Ui.S(7);
            int bh = Ui.S(33);
            FlatButton[] actions = { _clearButton, _openButton, _backupButton, _restoreButton,
                                     _refreshButton, _updateButton, _updateAllButton };
            int[] minimum = { 104, 104, 84, 104, 72, 92, 112 };
            int[] widths = new int[actions.Length];
            int needed = 0;
            for (int i = 0; i < actions.Length; i++)
            {
                widths[i] = Math.Max(Ui.S(minimum[i]),
                    TextRenderer.MeasureText(actions[i].Text, actions[i].Font).Width + Ui.S(18));
                needed += widths[i] + bgap;
            }
            bool compact = needed + Ui.S(86) > right - bx;
            int moreWidth = Math.Max(Ui.S(80), TextRenderer.MeasureText(_more.Text, _more.Font).Width + Ui.S(16));
            int limit = compact ? right - moreWidth - bgap : right;
            _overflow.Clear();
            for (int i = 0; i < actions.Length; i++)
            {
                bool fits = _overflow.Count == 0 && bx + widths[i] <= limit;
                actions[i].Visible = fits;
                if (!fits)
                {
                    _overflow.Add(actions[i]);
                    continue;
                }
                actions[i].SetBounds(bx, y2, widths[i], bh);
                bx += widths[i] + bgap;
            }
            _more.Visible = compact;
            if (compact) _more.SetBounds(right - moreWidth, y2, moreWidth, bh);
            _metaLabel.Visible = limit - bx >= Ui.S(80);
            _metaLabel.SetBounds(bx, y2, Math.Max(0, limit - bx), bh);

            int contentTop = Ui.S(96);
            int contentHeight = Math.Max(Ui.S(120), height - contentTop - Ui.S(10));
            int detailW = 0;
            if (_detailOpen && _detail != null)
            {
                // 右栏详情：约占主区 36%，保证列表行放得下勾选框/名称/大小/按钮。
                detailW = (int)Math.Round(mainW * 0.36);
                if (detailW < Ui.S(360))
                {
                    detailW = Ui.S(360);
                }
                if (detailW > Ui.S(430))
                {
                    detailW = Ui.S(430);
                }
                // 小窗口下先保证卡片网格至少 240，避免右栏压到卡片。
                int maxDetail = mainW - Ui.S(24) - Ui.S(240) - Ui.S(12);
                if (maxDetail < Ui.S(260))
                {
                    maxDetail = Ui.S(260);
                }
                if (detailW > maxDetail)
                {
                    detailW = maxDetail;
                }
            }
            int gridW = mainW - Ui.S(24) - (detailW > 0 ? detailW + Ui.S(12) : 0);
            _grid.SetBounds(mainLeft + Ui.S(12), contentTop,
                            Math.Max(Ui.S(240), gridW), contentHeight);
            if (_detail != null)
            {
                _detail.Visible = detailW > 0;
                if (detailW > 0)
                {
                    _detail.SetBounds(mainLeft + mainW - pad - detailW, contentTop, detailW, contentHeight);
                }
            }
            LayoutDetail();
            LayoutNationItems();
        }

        private void LayoutDetail()
        {
            if (_detail == null)
            {
                return;
            }
            bool show = _detailOpen;
            _detailList.Visible = show;
            _detailSelectAll.Visible = show;
            _detailBackup.Visible = show;
            _detailDelete.Visible = show;
            _detailRename.Visible = show;
            _detailClose.Visible = show;
            _detailSort.Visible = show;
            _detailRecalc.Visible = show;
            _detailCount.Visible = show;
            _detailEmpty.Visible = show && _detailVehicle != null && _detailVehicle.Items.Count == 0;
            if (!show)
            {
                return;
            }
            int w = _detail.ClientSize.Width;
            int h = _detail.ClientSize.Height;
            if (w <= 0 || h <= 0)
            {
                return;
            }
            int pad = Ui.S(14);
            int btnH = Ui.S(28);
            int gap = Ui.S(6);
            int top = Ui.S(52);
            int usable = w - 2 * pad;
            _detailClose.SetBounds(w - pad - Ui.S(26), Ui.S(12), Ui.S(26), Ui.S(26));
            int countW = TextRenderer.MeasureText(Lang.T("已选 999 个", "Selected 999"), Ui.Small).Width + gap;
            _detailCount.SetBounds(_detailClose.Left - gap - countW, Ui.S(12), countW, Ui.S(26));

            FlatButton[] buttons = { _detailSelectAll, _detailBackup, _detailRename, _detailDelete };
            int[] widths = new int[buttons.Length];
            int total = gap * (buttons.Length - 1);
            for (int i = 0; i < buttons.Length; i++)
            {
                string text = i == 0 ? Lang.T("取消勾选", "Deselect all") : buttons[i].Text;
                widths[i] = TextRenderer.MeasureText(text, Ui.SmallBold).Width + Ui.S(14);
                total += widths[i];
            }
            int columns = total <= usable ? 4 : 2;
            int x = pad;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (i == columns) { x = pad; top += btnH + gap; }
                int size = columns == 4 ? widths[i] + (usable - total) / 4 : (usable - gap) / 2;
                if (i % columns == columns - 1) size = w - pad - x;
                buttons[i].SetBounds(x, top, size, btnH);
                x += size + gap;
            }
            int rowTop = top + btnH + gap;
            int sortWidth = (usable - gap) / 2;
            _detailSort.SetBounds(pad, rowTop, sortWidth, btnH);
            _detailRecalc.SetBounds(pad + sortWidth + gap, rowTop, usable - sortWidth - gap, btnH);

            int listTop = rowTop + btnH + Ui.S(8);
            int listH = Math.Max(Ui.S(60), h - listTop - Ui.S(10));
            _detailList.SetBounds(pad, listTop, Math.Max(Ui.S(80), w - pad * 2), listH);
            int emptyH = Ui.S(56);
            _detailEmpty.SetBounds(pad, listTop + Math.Max(0, (listH - emptyH) / 2),
                                   Math.Max(Ui.S(80), w - pad * 2), emptyH);
            LayoutDetailRows();
        }

        /// <summary>重新按列表宽度摆放每一行（列表宽度变化时调用）。</summary>
        private void LayoutDetailRows()
        {
            if (_detailList == null)
            {
                return;
            }
            int reserve = SystemInformation.VerticalScrollBarWidth + Ui.S(4);
            int rowW = Math.Max(Ui.S(160), _detailList.ClientSize.Width - reserve);
            int top = 0;
            int gap = Ui.S(2);
            for (int i = 0; i < _detailRows.Count; i++)
            {
                ManagerSkinRow row = _detailRows[i];
                row.SetBounds(0, top, rowW, RowHeight(row));
                top += row.Height + gap;
            }
            try
            {
                _detailList.AutoScrollMinSize = new Size(0, top + Ui.S(4));
            }
            catch
            {
            }
        }

        private static int RowHeight(ManagerSkinRow row)
        {
            return row != null && row.Item != null && row.Item.Legacy ? Ui.S(50) : Ui.S(42);
        }

        private void PaintDetail(Graphics g)
        {
            if (_detail == null)
            {
                return;
            }
            Ui.Smooth(g);
            Rectangle r = new Rectangle(0, 0, _detail.Width - 1, _detail.Height - 1);
            Ui.FillRound(g, r, Ui.RCard, Ui.CardBg);
            Ui.DrawRound(g, r, Ui.RCard, Ui.Stroke, Ui.BorderWidth);
            string title = Lang.T("涂装列表", "Skins");
            if (_detailVehicle != null && !string.IsNullOrEmpty(_detailVehicle.Title))
            {
                title = Lang.T("涂装列表 · ", "Skins · ") + _detailVehicle.Title;
            }
            float reveal = _detailReveal.Value;
            Ui.DrawText(g, title, Ui.SmallBold, Ui.Mix(Ui.TextWeak, Ui.Text, reveal),
                    new Rectangle(Ui.S(14), Ui.S(14), Math.Max(Ui.S(48), _detailCount.Left - Ui.S(20)), Ui.S(20)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis);
            using (Pen pen = new Pen(Ui.LineSoft, Ui.BorderWidth))
            {
                g.DrawLine(pen, Ui.S(14), Ui.S(44), _detail.Width - Ui.S(14), Ui.S(44));
                if (reveal < 1)
                {
                    pen.Color = Ui.Mix(Ui.Accent, Ui.LineSoft, reveal);
                    g.DrawLine(pen, Ui.S(14), Ui.S(44), Ui.S(14) + (int)((_detail.Width - Ui.S(28)) * reveal), Ui.S(44));
                }
            }
        }

        private void LayoutNationItems()
        {
            if (_nationPanel == null)
            {
                return;
            }
            int width = Math.Max(Ui.S(100), _nationPanel.ClientSize.Width - Ui.S(20));
            for (int i = 0; i < _nationItems.Count; i++)
            {
                _nationItems[i].Width = width;
            }
        }

        // ---------------- 数据 ----------------

        private void Reload()
        {
            _dirty = false;
            string keepDetail = _detailOpen ? _detailFolder : "";
            _all.Clear();
            _all.AddRange(InstalledSkins.Scan(Config.UserSkinsDir));
            NameMap.ApplyUniqueTitles(_all);

            HashSet<string> stillSelected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _all.Count; i++)
            {
                string key = _all[i].Folder;
                if (_selectedBases.Contains(key))
                {
                    _all[i].Selected = true;
                    stillSelected.Add(key);
                }
            }
            _selectedBases = stillSelected;

            // 刷新/导入/删除后都重算占用：清空缓存，重新在后台统计。
            ManagerSkins.ClearSizeCache();
            _library = ManagerSkins.BuildLibrary(_all);

            _detailVehicle = null;
            _detailFolder = "";
            _detailOpen = false;
            if (keepDetail.Length > 0)
            {
                ManagerVehicleEntry entry = _library.Find(keepDetail);
                if (entry != null)
                {
                    _detailVehicle = entry;
                    _detailFolder = entry.Folder;
                    _detailOpen = true;
                }
            }

            BuildNationItems();
            RebuildGrid();
            RebuildDetailList();
            UpdateButtons();
            UpdateLibraryStats();
            StartMeasure();
        }

        private void BuildNationItems()
        {
            if (_nationPanel == null)
            {
                return;
            }
            _nationPanel.SuspendLayout();
            for (int i = _nationPanel.Controls.Count - 1; i >= 0; i--)
            {
                _nationPanel.Controls[i].Dispose();
            }
            _nationPanel.Controls.Clear();
            _nationItems.Clear();

            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _all.Count; i++)
            {
                string code = string.IsNullOrEmpty(_all[i].Nation) ? "__unknown" : _all[i].Nation;
                int n;
                counts.TryGetValue(code, out n);
                counts[code] = n + 1;
            }

            List<string> codes = new List<string>();
            foreach (KeyValuePair<string, int> pair in counts)
            {
                codes.Add(pair.Key);
            }
            codes.Sort(delegate(string a, string b)
            {
                int na;
                int nb;
                counts.TryGetValue(a, out na);
                counts.TryGetValue(b, out nb);
                if (na != nb)
                {
                    return nb.CompareTo(na);
                }
                int ra = a == "__unknown" ? 10 : NationInfo.Rank(a);
                int rb = b == "__unknown" ? 10 : NationInfo.Rank(b);
                if (ra != rb)
                {
                    return ra.CompareTo(rb);
                }
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });

            bool filterStillExists = _nationFilter.Length == 0;
            for (int i = 0; i < codes.Count; i++)
            {
                if (string.Equals(codes[i], _nationFilter, StringComparison.OrdinalIgnoreCase))
                {
                    filterStillExists = true;
                }
            }
            if (!filterStillExists)
            {
                _nationFilter = "";
            }

            int top = Ui.S(2);
            AddNationItem("", Lang.T("全部", "All"), _all.Count, top);
            top += Ui.S(36);
            for (int i = 0; i < codes.Count; i++)
            {
                string code = codes[i];
                int n;
                counts.TryGetValue(code, out n);
                string label = code == "__unknown" ? Lang.T("未知", "Unknown") : NameMap.NationName(code);
                AddNationItem(code, label, n, top);
                top += Ui.S(36);
            }
            _nationPanel.ResumeLayout();
            LayoutNationItems();
            _nationPanel.Invalidate();
        }

        private void AddNationItem(string code, string label, int count, int top)
        {
            NationItem item = new NationItem();
            item.Code = code;
            item.Label = label;
            item.Count = count;
            item.Selected = string.Equals(code, _nationFilter, StringComparison.OrdinalIgnoreCase);
            item.SetBounds(Ui.S(10), top, Math.Max(Ui.S(100), _nationPanel.ClientSize.Width - Ui.S(20)), Ui.S(32));
            item.Picked += delegate
            {
                _nationFilter = item.Code;
                for (int i = 0; i < _nationItems.Count; i++)
                {
                    _nationItems[i].Selected = string.Equals(_nationItems[i].Code, _nationFilter, StringComparison.OrdinalIgnoreCase);
                    _nationItems[i].Invalidate();
                }
                RebuildGrid();
                UpdateButtons();
            };
            _nationPanel.Controls.Add(item);
            _nationItems.Add(item);
        }

        private List<InstalledSkin> Filtered()
        {
            string query = _search == null ? "" : _search.Text.Trim();
            List<InstalledSkin> list = new List<InstalledSkin>();
            for (int i = 0; i < _all.Count; i++)
            {
                InstalledSkin skin = _all[i];
                if (_nationFilter == "__unknown")
                {
                    if (!string.IsNullOrEmpty(skin.Nation))
                    {
                        continue;
                    }
                }
                else if (_nationFilter.Length > 0 &&
                         !string.Equals(skin.Nation, _nationFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (query.Length > 0)
                {
                    string hay = skin.Folder + " " + skin.FullName + " " + skin.ShortName + " " +
                                 skin.UnitId + " " + skin.NationName;
                    if (hay.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0)
                    {
                        continue;
                    }
                }
                list.Add(skin);
            }
            list.Sort(delegate(InstalledSkin a, InstalledSkin b)
            {
                if (_sortMode == 1)
                {
                    int r = string.Compare(a.ShortName, b.ShortName, StringComparison.CurrentCulture);
                    if (r != 0)
                    {
                        return r;
                    }
                }
                return string.Compare(a.Folder, b.Folder, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private void RebuildGrid()
        {
            _searchTimer.Stop();
            _resizeTimer.Stop();
            _filtered = Filtered();
            LayoutGrid();
            UpdateButtons();
        }

        private void LayoutGrid()
        {
            if (_rebuilding || _grid == null || _grid.IsDisposed) return;
            int gap = Ui.S(12);
            int available = _grid.Width - Ui.S(20) - SystemInformation.VerticalScrollBarWidth - Ui.S(6);
            int oldColumns = _columns;
            _columns = Math.Max(1, Math.Min(3, (available + gap) / (Ui.S(320) + gap)));
            _cardWidth = Math.Max(1, (available - gap * (_columns - 1)) / _columns);
            // 大列表采用固定行高，滚动时只绑定视口及前后各一行，避免逐项测量。
            _rowStep = _filtered.Count > 60 ? Ui.S(284) + gap : 0;
            // 展开详情或窗口跨越分栏阈值时，保留屏幕中所点卡片的垂直位置。
            int anchor = -1;
            int screenY = 0;
            if (oldColumns != _columns)
            {
                foreach (SkinCard card in _cards)
                {
                    if (card.Bottom <= 0 || card.Top >= _grid.ClientSize.Height) continue;
                    if (anchor >= 0 && !card.DetailOpen && !card.Focused) continue;
                    anchor = _filtered.IndexOf(card.Skin);
                    screenY = card.Top;
                    if (anchor >= 0 && (card.DetailOpen || card.Focused)) break;
                }
            }
            _grid.StopScroll();
            _firstCard = -1;
            RenderViewport(anchor, screenY);
        }

        private void QueueViewport()
        {
            if (_rowStep == 0 || _gridPending || _rebuilding || !_grid.IsHandleCreated) return;
            _gridPending = true;
            _grid.BeginInvoke((MethodInvoker)delegate
            {
                _gridPending = false;
                if (!_grid.IsDisposed && _rowStep > 0) RenderViewport();
            });
        }

        private SkinCard GetCard(int index)
        {
            if (index < _cards.Count) return _cards[index];
            SkinCard card = new SkinCard();
            card.SelectionChanged += delegate
            {
                InstalledSkin skin = card.Skin;
                skin.Selected = card.Selected;
                if (card.Selected) _selectedBases.Add(skin.Folder);
                else _selectedBases.Remove(skin.Folder);
                UpdateButtons();
            };
            card.DetailsRequested += delegate { ToggleVehicleDetail(card.Skin); };
            _cards.Add(card);
            _grid.Controls.Add(card);
            return card;
        }

        private void RenderViewport(int anchor = -1, int screenY = 0)
        {
            if (_rebuilding || _columns <= 0) return;
            int gap = Ui.S(12);
            int count = _filtered.Count;
            int rows = (count + _columns - 1) / _columns;
            int offset = Math.Max(0, -_grid.AutoScrollPosition.Y);
            int first = 0;
            int end = count;
            if (_rowStep > 0)
            {
                if (anchor >= 0) offset = Math.Max(0, anchor / _columns * _rowStep - screenY);
                offset = Math.Min(offset, Math.Max(0, rows * _rowStep + Ui.S(4) - _grid.ClientSize.Height));
                int bufferRows = (_grid.ClientSize.Height + _rowStep - 1) / _rowStep + 3;
                int firstRow = Math.Min(Math.Max(0, offset / _rowStep - 1), Math.Max(0, rows - bufferRows));
                first = firstRow * _columns;
                end = Math.Min(count, first + bufferRows * _columns);
                if (_firstCard == first && _cards.Count == end - first) return;
            }
            // 复用控件时让键盘焦点跟随载具，防止按空格勾选到另一张卡片。
            InstalledSkin focused = null;
            foreach (SkinCard current in _cards)
                if (current.Focused) { focused = current.Skin; break; }
            _rebuilding = true;
            _grid.SuspendLayout();
            try
            {
                if (_firstCard == -1 && anchor >= 0) _grid.AutoScrollPosition = Point.Empty;
                // 保留仍在视口内的卡片和焦点，只将离开视口的控件移到新行。
                if (_firstCard >= 0 && _rowStep > 0 && first != _firstCard)
                {
                    int shift = first - _firstCard;
                    int required = end - first;
                    while (_cards.Count < required) GetCard(_cards.Count);
                    if (Math.Abs(shift) < _cards.Count)
                    {
                        int split = shift < 0 ? _cards.Count + shift : shift;
                        _cards.Reverse(0, split);
                        _cards.Reverse(split, _cards.Count - split);
                        _cards.Reverse();
                    }
                }
                _firstCard = first;
                while (_cards.Count > end - first)
                {
                    int last = _cards.Count - 1;
                    _cards[last].Dispose();
                    _cards.RemoveAt(last);
                }
                int top = first / _columns * _rowStep;
                int scroll = _grid.AutoScrollPosition.Y;
                for (int index = first; index < end; index += _columns)
                {
                    if (_rowStep == 0 && anchor >= index && anchor < index + _columns) offset = Math.Max(0, top - screenY);
                    int n = Math.Min(_columns, end - index);
                    int height = _rowStep > 0 ? _rowStep - gap : Ui.S(168);
                    for (int col = 0; col < n; col++)
                    {
                        SkinCard card = GetCard(index + col - first);
                        InstalledSkin skin = _filtered[index + col];
                        card.Bind(skin);
                        card.TabIndex = index + col;
                        card.DetailOpen = _detailOpen && string.Equals(skin.Folder, _detailFolder, StringComparison.OrdinalIgnoreCase);
                        card.Width = _cardWidth;
                        if (_rowStep == 0) height = Math.Max(height, card.PreferredHeight());
                    }
                    for (int col = 0; col < n; col++)
                        _cards[index + col - first].SetBounds(Ui.S(10) + col * (_cardWidth + gap), top + scroll, _cardWidth, height);
                    top += height + gap;
                }
                _empty.Visible = count == 0;
                if (count == 0)
                {
                    _empty.Text = _all.Count == 0
                        ? Lang.T("还没有涂装。请先导入一个涂装包。", "No skins yet. Import a package to get started.")
                        : Lang.T("没有匹配的涂装。请更换筛选条件。", "No matches. Try another filter.");
                    _empty.SetBounds(Ui.S(10), Ui.S(20), Math.Max(1, _grid.Width - Ui.S(40)), Ui.S(80));
                }
                _grid.AutoScrollMinSize = new Size(0, (_rowStep > 0 ? rows * _rowStep : top) + Ui.S(4));
            }
            finally
            {
                _grid.ResumeLayout();
                _rebuilding = false;
            }
            int maxScroll = Math.Max(0, _grid.AutoScrollMinSize.Height - _grid.ClientSize.Height);
            int target = Math.Min(offset, maxScroll);
            if (-_grid.AutoScrollPosition.Y != target) _grid.AutoScrollPosition = new Point(0, target);
            if (focused != null)
            {
                SkinCard match = _cards.Find(delegate(SkinCard card) { return card.Skin == focused; });
                if (match != null && match.Top < _grid.ClientSize.Height && match.Bottom > 0)
                {
                    if (!match.Focused) match.Focus();
                }
                else if (_grid.ContainsFocus) _grid.Focus();
            }
            _lastGridWidth = _grid.ClientSize.Width;
            _grid.Invalidate();
        }

        // ---------------- 选中与全选 ----------------

        private int CountSelected()
        {
            int n = 0;
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].Selected)
                {
                    n++;
                }
            }
            return n;
        }

        private List<InstalledSkin> SelectedSkins()
        {
            List<InstalledSkin> list = new List<InstalledSkin>();
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].Selected)
                {
                    list.Add(_all[i]);
                }
            }
            return list;
        }

        private void ToggleSelectAll()
        {
            List<InstalledSkin> visible = _filtered;
            if (visible.Count == 0)
            {
                return;
            }
            bool all = true;
            for (int i = 0; i < visible.Count; i++)
            {
                if (!visible[i].Selected)
                {
                    all = false;
                    break;
                }
            }
            for (int i = 0; i < visible.Count; i++)
            {
                visible[i].Selected = !all;
                if (!all)
                {
                    _selectedBases.Add(visible[i].Folder);
                }
                else
                {
                    _selectedBases.Remove(visible[i].Folder);
                }
            }
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].SyncSelection();
            }
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            if (_selectAll == null)
            {
                return;
            }
            List<InstalledSkin> visible = _filtered;
            int visibleSelected = 0;
            for (int i = 0; i < visible.Count; i++)
            {
                if (visible[i].Selected)
                {
                    visibleSelected++;
                }
            }
            bool allVisible = visible.Count > 0 && visibleSelected == visible.Count;
            _selectAll.Text = allVisible ? Lang.T("取消勾选", "Deselect all") : Lang.T("全选", "Select all");
            _selectAll.Primary = allVisible;
            _selectAll.Enabled = visible.Count > 0 && !_searchTimer.Enabled;

            int selected = CountSelected();
            bool any = selected > 0;
            _clearButton.Enabled = any;
            _openButton.Enabled = any;
            _restoreButton.Enabled = true;
            _backupButton.Enabled = _all.Count > 0;
            _updateButton.Enabled = !_updating;
            _updateAllButton.Enabled = !_updating;
            if (Content != null && Content.Width < Ui.S(1000))
            {
                _stats.Text = Lang.T("共", "Total ") + _all.Count + Lang.T(" · 筛", " · shown ") + visible.Count + Lang.T(" · 选", " · selected ") + selected;
            }
            else
            {
                _stats.Text = Lang.T("共 ", "Total ") + _all.Count + Lang.T(" 个 · 当前 ", "  · current ") + visible.Count + Lang.T(" 个 · 已选 ", " · selected ") + selected + Lang.T(" 个", "");
            }
        }

        // ---------------- 数据更新 ----------------

        private void UpdateVehicleMeta(bool full)
        {
            if (_updating)
            {
                return;
            }
            _updating = true;
            _updateButton.Enabled = false;
            _updateAllButton.Enabled = false;
            _updateButton.Text = Lang.T("更新中…", "Updating…");
            _updateButton.Invalidate();
            _metaLabel.Text = full ? Lang.T("正在采集全部载具数据…", "Collecting all vehicle data…") : Lang.T("正在更新本机涂装载具数据…", "Updating local vehicle data…");

            // 本机涂装模式只给这些载具补图；全部模式按清单补齐。
            List<string> scope = new List<string>();
            if (!full)
            {
                for (int i = 0; i < _all.Count; i++)
                {
                    if (!string.IsNullOrEmpty(_all[i].UnitId))
                    {
                        scope.Add(_all[i].UnitId);
                    }
                }
            }

            Thread thread = new Thread(delegate()
            {
                VehicleMetaUpdateResult result = null;
                IconUpdateResult icons = null;
                try
                {
                    result = VehicleMetaUpdater.Update(full, delegate(string text)
                    {
                        try
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                if (_updating && _metaLabel != null)
                                {
                                    _metaLabel.Text = text;
                                }
                            });
                        }
                        catch
                        {
                        }
                    });
                }
                catch (Exception ex)
                {
                    result = new VehicleMetaUpdateResult();
                    result.Message = Lang.T("更新失败：", "Update failed: ") + ex.Message;
                    Config.Log("载具数据更新异常：" + ex.Message);
                }
                // 等级权重采集结束后，同一任务继续补图标；两者共用同一份清单状态。
                try
                {
                    icons = VehicleIconUpdater.Update(full, full ? null : scope, delegate(string text)
                    {
                        try
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                if (_updating && _metaLabel != null)
                                {
                                    _metaLabel.Text = text;
                                }
                            });
                        }
                        catch
                        {
                        }
                    });
                }
                catch (Exception ex)
                {
                    icons = new IconUpdateResult();
                    icons.Message = Lang.T("图标更新失败：", "Icon update failed: ") + ex.Message;
                    Config.Log("载具图标更新异常：" + ex.Message);
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate { FinishVehicleMetaUpdate(result, icons); });
                }
                catch
                {
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void FinishVehicleMetaUpdate(VehicleMetaUpdateResult result, IconUpdateResult icons)
        {
            _updating = false;
            _updateButton.Enabled = true;
            _updateAllButton.Enabled = true;
            _updateButton.Text = Lang.T("更新数据", "Update data");
            _updateButton.Invalidate();
            _updateAllButton.Invalidate();
            VehicleMeta.Reload();
            VehicleCatalog.Reload();
            VehicleIcons.ClearCache();
            _metaLabel.Text = VehicleMeta.StatusText() + " · " + VehicleCatalog.CoverageShort();
            if (result != null && result.UnmatchedCount > 0)
            {
                _metaLabel.Text = _metaLabel.Text + Lang.T(" · 未匹配 ", " · unmatched ") + result.UnmatchedCount;
            }
            if (_grid != null)
            {
                _grid.Invalidate(true);
            }
            UpdateButtons();
            bool paused = (result != null && result.Paused) || (icons != null && icons.Paused);
            if (paused)
            {
                string why = result != null && result.Paused ? result.Message : icons.Message;
                MessageBox.Show(this,
                    why + Lang.T("\r\n\r\n请检查网络后再次点击「更新数据」，会从断点继续，已完成的条目不会重复请求。", "\r\n\r\nCheck the network and click Update data again to resume from where it stopped."),
                    Lang.T("更新已暂停", "Update paused"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                if (result != null && !string.IsNullOrEmpty(result.Message))
                {
                    Config.Log("界面载具数据更新结果：" + result.Message);
                }
                if (icons != null && !string.IsNullOrEmpty(icons.Message))
                {
                    Config.Log("界面载具图标更新结果：" + icons.Message);
                }
            }
        }

        /// <summary>「重试失败项」：清零计数后立即各请求一次。</summary>
        private void RetryFailedIcons()
        {
            if (_updating)
            {
                return;
            }
            _updating = true;
            _updateButton.Enabled = false;
            _updateAllButton.Enabled = false;
            _updateButton.Text = Lang.T("重试中…", "Retrying…");
            _updateButton.Invalidate();
            _metaLabel.Text = Lang.T("正在重试失败的图标…", "Retrying failed icons…");
            Thread thread = new Thread(delegate()
            {
                IconUpdateResult icons = null;
                try
                {
                    icons = VehicleIconUpdater.RetryFailed(delegate(string text)
                    {
                        try
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                if (_updating && _metaLabel != null)
                                {
                                    _metaLabel.Text = text;
                                }
                            });
                        }
                        catch
                        {
                        }
                    });
                }
                catch (Exception ex)
                {
                    icons = new IconUpdateResult();
                    icons.Message = Lang.T("重试失败：", "Retry failed: ") + ex.Message;
                    Config.Log("重试图标异常：" + ex.Message);
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate { FinishVehicleMetaUpdate(null, icons); });
                }
                catch
                {
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void ShowMetaInfo()
        {
            try
            {
                using (IconStatusForm form = new IconStatusForm())
                {
                    form.ShowDialog(this);
                    if (form.RetryRequested)
                    {
                        RetryFailedIcons();
                    }
                }
            }
            catch (Exception ex)
            {
                Config.Log("显示载具数据详情失败：" + ex.Message);
            }
        }

        // ---------------- 管理操作 ----------------

        private void ClearSelected()
        {
            List<InstalledSkin> selected = SelectedSkins();
            if (selected.Count == 0)
            {
                return;
            }
            using (ClearSkinsForm confirm = new ClearSkinsForm(selected))
            {
                if (confirm.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                if (confirm.BackupFirst)
                {
                    string root;
                    string error;
                    if (!BackupTo(selected, out root, out error))
                    {
                        MessageBox.Show(this, Lang.T("备份失败，未执行清空：\r\n\r\n", "Backup failed; nothing was cleared:\r\n\r\n") + error, Lang.T("清空文件夹", "Clear folder"),
                                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }
            }
            string deleteError;
            if (!DeleteSkins(selected, out deleteError))
            {
                MessageBox.Show(this, Lang.T("清空失败，已回滚：\r\n\r\n", "Clear failed; changes rolled back:\r\n\r\n") + deleteError, Lang.T("清空文件夹", "Clear folder"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                Reload();
                return;
            }
            for (int i = 0; i < selected.Count; i++)
            {
                _selectedBases.Remove(selected[i].Folder);
            }
            Config.Log("清空涂装 " + selected.Count + " 个");
            Reload();
        }

        /// <summary>删除前先复制到程序目录的撤销副本；任何一步失败都把已删的恢复回来。</summary>
        private bool DeleteSkins(List<InstalledSkin> skins, out string error)
        {
            error = null;
            string root;
            try
            {
                root = Path.GetFullPath(Config.UserSkinsDir).TrimEnd('\\');
            }
            catch (Exception ex)
            {
                error = Lang.T("无法解析 UserSkins 路径：", "Cannot resolve UserSkins path: ") + ex.Message;
                return false;
            }
            string prefix = root + "\\";
            for (int i = 0; i < skins.Count; i++)
            {
                string full;
                try
                {
                    full = Path.GetFullPath(skins[i].Path);
                }
                catch (Exception ex)
                {
                    error = Lang.T("路径无效：", "Invalid path: ") + skins[i].Path + "（" + ex.Message + Lang.T("）", " )");
                    return false;
                }
                if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrEmpty(skins[i].Folder) ||
                    skins[i].Folder.IndexOf('\\') >= 0 || skins[i].Folder.IndexOf('/') >= 0)
                {
                    error = Lang.T("拒绝删除 UserSkins 之外的路径：", "Refusing to delete outside UserSkins: ") + full;
                    return false;
                }
                if (!Directory.Exists(full))
                {
                    error = Lang.T("目录不存在：", "Folder not found: ") + full;
                    return false;
                }
            }

            string undo = Path.Combine(Config.BackupDir, "clear_undo_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            try
            {
                Directory.CreateDirectory(undo);
                for (int i = 0; i < skins.Count; i++)
                {
                    CopyDirectory(skins[i].Path, Path.Combine(undo, skins[i].Folder));
                }
            }
            catch (Exception ex)
            {
                Util.TryDeleteDirectory(undo);
                error = Lang.T("无法创建撤销副本，未删除任何文件：", "Cannot create undo copy; no files were deleted: ") + ex.Message;
                return false;
            }

            List<InstalledSkin> deleted = new List<InstalledSkin>();
            for (int i = 0; i < skins.Count; i++)
            {
                // 先把当前目录也放进回滚列表：删除到一半失败时，它同样需要从撤销副本恢复。
                deleted.Add(skins[i]);
                try
                {
                    DeleteTree(skins[i].Path);
                }
                catch (Exception ex)
                {
                    string rollback;
                    bool restored = RestoreFromUndo(deleted, undo, out rollback);
                    if (restored)
                    {
                        Util.TryDeleteDirectory(undo);
                        error = Lang.T("删除「", "Delete \"") + skins[i].Folder + Lang.T("」失败，已恢复先前删掉的涂装：", "\" failed; previously deleted skins restored: ") + ex.Message;
                    }
                    else
                    {
                        error = Lang.T("删除「", "Delete \"") + skins[i].Folder + Lang.T("」失败，恢复也失败：", "\" failed and restore also failed: ") + ex.Message +
                                Lang.T("\r\n撤销副本保留在：", "\r\nUndo copy kept at: ") + undo + "\r\n" + rollback;
                    }
                    return false;
                }
            }
            Util.TryDeleteDirectory(undo);
            return true;
        }

        private static bool RestoreFromUndo(List<InstalledSkin> deleted, string undo, out string error)
        {
            error = null;
            for (int i = deleted.Count - 1; i >= 0; i--)
            {
                try
                {
                    string source = Path.Combine(undo, deleted[i].Folder);
                    if (Directory.Exists(deleted[i].Path))
                    {
                        Util.TryDeleteDirectory(deleted[i].Path);
                    }
                    CopyDirectory(source, deleted[i].Path);
                }
                catch (Exception ex)
                {
                    error = deleted[i].Folder + "：" + ex.Message;
                    return false;
                }
            }
            return true;
        }

        private static void DeleteTree(string dir)
        {
            if (!Directory.Exists(dir))
            {
                return;
            }
            try
            {
                Directory.Delete(dir, true);
                return;
            }
            catch
            {
                // 只读文件：去掉只读属性后再试一次。
                string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        File.SetAttributes(files[i], FileAttributes.Normal);
                    }
                    catch
                    {
                    }
                }
                Directory.Delete(dir, true);
            }
        }

        private void OpenSelected()
        {
            List<InstalledSkin> selected = SelectedSkins();
            if (selected.Count == 0)
            {
                return;
            }
            string path = selected[0].Path;
            if (!Directory.Exists(path))
            {
                MessageBox.Show(this, Lang.T("目录不存在：\r\n\r\n", "Folder not found:\r\n\r\n") + path, Lang.T("打开文件夹", "Open folder"),
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Reload();
                return;
            }
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, Lang.T("无法打开资源管理器：", "Cannot open File Explorer: ") + ex.Message, Lang.T("打开文件夹", "Open folder"),
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BackupClicked()
        {
            List<InstalledSkin> selected = SelectedSkins();
            bool all = selected.Count == 0;
            List<InstalledSkin> targets = all ? new List<InstalledSkin>(_all) : selected;
            if (targets.Count == 0)
            {
                MessageBox.Show(this, Lang.T("UserSkins 里还没有可备份的涂装。", "No skins to back up in UserSkins."), Lang.T("备份", "Back up"),
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string preview = Path.Combine(InstalledSkins.BackupRootDir,
                                          DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            string text = Lang.T("将备份 ", "Back up ") + targets.Count + Lang.T(" 个涂装（", " skins (") + (all ? Lang.T("全部", "All") : Lang.T("选中的", "selected")) + Lang.T("）到：\r\n\r\n", " ) to:\r\n\r\n") +
                          preview + Lang.T("\r\n\r\n备份保留原目录结构，不写入战雷目录。", "\r\n\r\nThe backup keeps the folder structure and is not written into the game folder.");
            if (MessageBox.Show(this, text, Lang.T("备份", "Back up"), MessageBoxButtons.OKCancel,
                                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK)
            {
                return;
            }
            string root;
            string error;
            if (!BackupTo(targets, out root, out error))
            {
                MessageBox.Show(this, Lang.T("备份失败，已清理未完成的副本：\r\n\r\n", "Backup failed; incomplete copies removed:\r\n\r\n") + error, Lang.T("备份", "Back up"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Config.Log("备份涂装 " + targets.Count + " 个 -> " + root);
            MessageBox.Show(this, Lang.T("已备份 ", "Backed up ") + targets.Count + Lang.T(" 个涂装到：\r\n\r\n", " skins to:\r\n\r\n") + root +
                            Lang.T("\r\n\r\n可以从「还原备份」把文件复制回 UserSkins。", "\r\n\r\nUse Restore backup to copy them back to UserSkins."),
                            Lang.T("备份完成", "Backup complete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private bool BackupTo(List<InstalledSkin> skins, out string root, out string error)
        {
            root = Path.Combine(InstalledSkins.BackupRootDir, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            error = null;
            try
            {
                if (Directory.Exists(root))
                {
                    root = Path.Combine(InstalledSkins.BackupRootDir,
                                        DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                }
                Directory.CreateDirectory(root);
            }
            catch (Exception ex)
            {
                error = Lang.T("无法创建备份目录：", "Cannot create backup folder: ") + root + "（" + ex.Message + Lang.T("）", " )");
                return false;
            }
            for (int i = 0; i < skins.Count; i++)
            {
                try
                {
                    CopyDirectory(skins[i].Path, Path.Combine(root, skins[i].Folder));
                }
                catch (Exception ex)
                {
                    Util.TryDeleteDirectory(root);
                    error = skins[i].Folder + "：" + ex.Message;
                    return false;
                }
            }
            return true;
        }

        private void RestoreBackup()
        {
            string root = InstalledSkins.BackupRootDir;
            if (!Directory.Exists(root))
            {
                MessageBox.Show(this, Lang.T("还没有备份。\r\n\r\n默认备份目录：", "No backups yet.\r\n\r\nDefault backup folder: ") + root, Lang.T("还原备份", "Restore backup"),
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (RestoreBackupsForm form = new RestoreBackupsForm(root))
            {
                if (form.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                string run = form.SelectedRun;
                if (string.IsNullOrEmpty(run) || !Directory.Exists(run))
                {
                    return;
                }
                string userSkins = Config.UserSkinsDir;
                if (string.IsNullOrEmpty(userSkins))
                {
                    MessageBox.Show(this, Lang.T("还没有设置正确的游戏目录。", "No valid game folder configured."), Lang.T("还原备份", "Restore backup"),
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string[] dirs = Directory.GetDirectories(run);
                if (dirs.Length == 0)
                {
                    return;
                }
                string list = "";
                for (int i = 0; i < dirs.Length && i < 12; i++)
                {
                    list += "· " + Path.GetFileName(dirs[i]) + "\r\n";
                }
                if (dirs.Length > 12)
                {
                    list += Lang.T("… 等 ", "… and ") + dirs.Length + Lang.T(" 个\r\n", " more\r\n");
                }
                string text = Lang.T("将把 ", "Restore ") + dirs.Length + Lang.T(" 个涂装还原到：\r\n\r\n", " skins to:\r\n\r\n") + userSkins +
                              "\r\n\r\n" + list + Lang.T("\r\n同名文件夹会跳过，不会覆盖。", "\r\nSkipped if a folder with the same name exists; nothing is overwritten.");
                if (MessageBox.Show(this, text, Lang.T("还原备份", "Restore backup"), MessageBoxButtons.OKCancel,
                                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK)
                {
                    return;
                }
                List<string> created = new List<string>();
                List<string> skipped = new List<string>();
                string error = null;
                for (int i = 0; i < dirs.Length; i++)
                {
                    string name = Path.GetFileName(dirs[i]);
                    if (string.IsNullOrEmpty(name) || name.IndexOf('\\') >= 0 || name.IndexOf('/') >= 0)
                    {
                        continue;
                    }
                    string target = Path.Combine(userSkins, name);
                    if (Directory.Exists(target))
                    {
                        skipped.Add(name);
                        continue;
                    }
                    try
                    {
                        // 先登记目标再复制：复制到一半失败时，回滚才能把它清掉。
                        created.Add(target);
                        CopyDirectory(dirs[i], target);
                    }
                    catch (Exception ex)
                    {
                        error = name + "：" + ex.Message;
                        break;
                    }
                }
                if (error != null)
                {
                    for (int i = 0; i < created.Count; i++)
                    {
                        Util.TryDeleteDirectory(created[i]);
                    }
                    MessageBox.Show(this, Lang.T("还原失败，已移除本次新建的文件夹：\r\n\r\n", "Restore failed; folders created in this run were removed:\r\n\r\n") + error, Lang.T("还原备份", "Restore backup"),
                                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    string note = Lang.T("已还原 ", "Restored ") + created.Count + Lang.T(" 个涂装。", " skins.");
                    if (skipped.Count > 0)
                    {
                        note += Lang.T("\r\n跳过 ", "\r\nSkipped ") + skipped.Count + Lang.T(" 个同名文件夹：", " folders with the same name: ") + string.Join("、", skipped.ToArray());
                    }
                    MessageBox.Show(this, note, Lang.T("还原备份", "Restore backup"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                Reload();
            }
        }

        // ---------------- 右栏涂装列表：加载、选择与排序 ----------------

        /// <summary>点载具卡片（勾选框以外区域）：显示该载具的涂装列表；再点一次收起。</summary>
        private void ToggleVehicleDetail(InstalledSkin skin)
        {
            if (skin == null)
            {
                return;
            }
            if (_detailOpen && string.Equals(skin.Folder, _detailFolder, StringComparison.OrdinalIgnoreCase))
            {
                _detailOpen = false;
                _detailFolder = "";
                _detailVehicle = null;
                RebuildDetailList();
                UpdateCardDetailFlags();
                ScheduleLayout();
                return;
            }
            ManagerVehicleEntry entry = _library == null ? null : _library.Find(skin.Folder);
            _detailOpen = true;
            _detailFolder = skin.Folder;
            _detailVehicle = entry;
            RebuildDetailList();
            _revealPending = true;
            UpdateCardDetailFlags();
            ScheduleLayout();
        }

        /// <summary>
        /// 展开/收起右栏会改变卡片网格宽度，需要重排并重建卡片。
        /// 这个动作由卡片点击触发，直接重排会在卡片自己的事件里把它 Dispose 掉，所以推迟到消息循环下一拍。
        /// </summary>
        private void ScheduleLayout()
        {
            try
            {
                if (IsHandleCreated)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (!IsDisposed)
                        {
                            LayoutManager();
                            _resizeTimer.Stop();
                            LayoutGrid();
                            if (_revealPending && _detail.Visible)
                            {
                                _detailReveal.Snap(0.42f);
                                _detailReveal.To(1f, Tok.PanelMotionMs);
                            }
                            _revealPending = false;
                        }
                    });
                    return;
                }
            }
            catch
            {
            }
            LayoutManager();
        }

        private void UpdateCardDetailFlags()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].DetailOpen = _detailOpen &&
                    string.Equals(_cards[i].Skin.Folder, _detailFolder, StringComparison.OrdinalIgnoreCase);
            }
        }

        private void RebuildDetailList()
        {
            if (_detail == null || _detailList == null)
            {
                return;
            }
            _detailList.SuspendLayout();
            for (int i = _detailList.Controls.Count - 1; i >= 0; i--)
            {
                _detailList.Controls[i].Dispose();
            }
            _detailList.Controls.Clear();
            _detailRows.Clear();
            try
            {
                _detailList.AutoScrollPosition = new Point(0, 0);
            }
            catch
            {
            }

            if (!_detailOpen || _detailVehicle == null)
            {
                _detailEmpty.Text = "";
                _detailList.ResumeLayout();
                LayoutDetail();
                _detail.Invalidate();
                UpdateDetailButtons();
                return;
            }

            List<ManagerSkinItem> items = new List<ManagerSkinItem>(_detailVehicle.Items);
            items.Sort(CompareDetailItems);
            for (int i = 0; i < items.Count; i++)
            {
                ManagerSkinRow row = new ManagerSkinRow();
                row.Item = items[i];
                row.Height = RowHeight(row);
                row.SelectionChanged += delegate { UpdateDetailButtons(); };
                _detailList.Controls.Add(row);
                _detailRows.Add(row);
            }
            if (_detailVehicle.Unreadable)
            {
                _detailEmpty.Text = Lang.T("无法读取这个载具目录（可能没有访问权限）。", "Cannot read this vehicle folder (permission denied?).");
            }
            else if (items.Count == 0)
            {
                _detailEmpty.Text = Lang.T("这个载具还没有涂装。\r\n在游戏里为该载具创建涂装示例后，涂装会显示在这里。", "No skins for this vehicle yet.\r\nCreate a skin sample in game and it will appear here.");
            }
            else
            {
                _detailEmpty.Text = "";
            }
            _detailList.ResumeLayout();
            LayoutDetailRows();
            LayoutDetail();
            _detail.Invalidate();
            UpdateDetailButtons();
        }

        /// <summary>排序：名称升序（默认）；大小降序，计算中的条目排在末尾。</summary>
        private int CompareDetailItems(ManagerSkinItem a, ManagerSkinItem b)
        {
            if (_detailSortMode == 1)
            {
                bool ka = a.Size >= 0;
                bool kb = b.Size >= 0;
                if (ka != kb)
                {
                    return ka ? -1 : 1;
                }
                if (ka && a.Size != b.Size)
                {
                    return b.Size.CompareTo(a.Size);
                }
            }
            return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
        }

        private List<ManagerSkinItem> SelectedDetailItems()
        {
            List<ManagerSkinItem> list = new List<ManagerSkinItem>();
            if (_detailVehicle == null)
            {
                return list;
            }
            for (int i = 0; i < _detailVehicle.Items.Count; i++)
            {
                ManagerSkinItem item = _detailVehicle.Items[i];
                if (item.CanSelect && item.Selected)
                {
                    list.Add(item);
                }
            }
            return list;
        }

        private void UpdateDetailButtons()
        {
            if (_detailSelectAll == null)
            {
                return;
            }
            int selectable = 0;
            int selected = 0;
            if (_detailVehicle != null)
            {
                for (int i = 0; i < _detailVehicle.Items.Count; i++)
                {
                    ManagerSkinItem item = _detailVehicle.Items[i];
                    if (!item.CanSelect)
                    {
                        continue;
                    }
                    selectable++;
                    if (item.Selected)
                    {
                        selected++;
                    }
                }
            }
            bool all = selectable > 0 && selected == selectable;
            bool open = _detailOpen && _detailVehicle != null;
            _detailSelectAll.Text = all ? Lang.T("取消勾选", "Deselect all") : Lang.T("全选", "Select all");
            _detailSelectAll.Primary = all;
            _detailSelectAll.Enabled = open && selectable > 0;
            _detailBackup.Enabled = open && selected > 0;
            _detailDelete.Enabled = open && selected > 0;
            _detailRename.Enabled = open && selected == 1;
            _detailSort.Enabled = open;
            _detailRecalc.Enabled = open;
            _detailCount.Text = Lang.T("已选 ", "Selected ") + selected + Lang.T(" 个", "");
            _detailSort.Text = _detailSortMode == 0 ? Lang.T("排序：名称", "Sort: name") : Lang.T("排序：大小", "Sort: size");
        }

        private void DetailSelectAll()
        {
            if (_detailVehicle == null)
            {
                return;
            }
            int selectable = 0;
            int selected = 0;
            for (int i = 0; i < _detailVehicle.Items.Count; i++)
            {
                ManagerSkinItem item = _detailVehicle.Items[i];
                if (!item.CanSelect)
                {
                    continue;
                }
                selectable++;
                if (item.Selected)
                {
                    selected++;
                }
            }
            bool all = selectable > 0 && selected == selectable;
            for (int i = 0; i < _detailVehicle.Items.Count; i++)
            {
                ManagerSkinItem item = _detailVehicle.Items[i];
                if (item.CanSelect)
                {
                    item.Selected = !all;
                }
            }
            for (int i = 0; i < _detailRows.Count; i++)
            {
                _detailRows[i].Invalidate();
            }
            UpdateDetailButtons();
        }

        /// <summary>关闭右栏展开列表（不影响载具勾选状态）。</summary>
        private void CloseDetailPanel()
        {
            _detailOpen = false;
            _detailFolder = "";
            _detailVehicle = null;
            RebuildDetailList();
            UpdateCardDetailFlags();
            ScheduleLayout();
        }

        private void DetailRenameClicked()
        {
            List<ManagerSkinItem> selected = SelectedDetailItems();
            if (selected.Count != 1 || _detailVehicle == null)
            {
                return;
            }
            ManagerSkinItem item = selected[0];
            if (item.Legacy)
            {
                MessageBox.Show(this, Lang.T("这是载具目录本身，不能重命名。", "This is the vehicle folder itself and cannot be renamed."), Lang.T("重命名", "Rename"),
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (RenameSkinForm form = new RenameSkinForm(item.FolderName))
            {
                if (form.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                string name = form.Value;
                string error = SkinNameRules.Validate(name);
                if (error.Length > 0)
                {
                    MessageBox.Show(this, error, Lang.T("重命名", "Rename"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (string.Equals(name, item.FolderName, StringComparison.Ordinal))
                {
                    return;
                }
                string parent = Path.GetDirectoryName(item.Path);
                string target = Path.Combine(parent, name);
                if (Directory.Exists(target))
                {
                    MessageBox.Show(this, Lang.T("目标文件夹已存在：\r\n\r\n", "Target folder already exists:\r\n\r\n") + target, Lang.T("重命名", "Rename"),
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (File.Exists(target))
                {
                    MessageBox.Show(this, Lang.T("目标同名文件已存在，不能重命名：\r\n\r\n", "A file with that name exists; cannot rename:\r\n\r\n") + target, Lang.T("重命名", "Rename"),
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    Directory.Move(item.Path, target);
                    Config.Log("重命名涂装：" + item.Path + " → " + target);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Lang.T("重命名失败：\r\n\r\n", "Rename failed:\r\n\r\n") + ex.Message, Lang.T("重命名", "Rename"),
                                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            string keepFolder = _detailFolder;
            bool keepOpen = _detailOpen;
            Reload();
            if (keepOpen && _library != null)
            {
                ManagerVehicleEntry entry = _library.Find(keepFolder);
                _detailOpen = entry != null;
                _detailFolder = entry != null ? keepFolder : "";
                _detailVehicle = entry;
                RebuildDetailList();
                UpdateCardDetailFlags();
                ScheduleLayout();
            }
        }

        // ---------------- 右栏涂装列表：备份与删除 ----------------

        private void DetailBackupClicked()
        {
            List<ManagerSkinItem> selected = SelectedDetailItems();
            if (selected.Count == 0 || _detailVehicle == null)
            {
                return;
            }
            string root;
            int copied;
            string error;
            if (!ManagerSkins.BackupItems(selected, _detailVehicle.Folder, out root, out copied, out error))
            {
                MessageBox.Show(this, Lang.T("备份失败：\r\n\r\n", "Backup failed:\r\n\r\n") + error, Lang.T("备份所选", "Back up selected"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Config.Log("备份涂装 " + copied + " 个 -> " + root + "（载具 " + _detailVehicle.Folder + "）");
            MessageBox.Show(this, Lang.T("已备份 ", "Backed up ") + copied + Lang.T(" 个涂装到：\r\n\r\n", " skins to:\r\n\r\n") + root +
                            Lang.T("\r\n\r\n原目录未做改动。", "\r\n\r\nThe original folder was not changed."), Lang.T("备份完成", "Backup complete"),
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void DetailDeleteClicked()
        {
            List<ManagerSkinItem> selected = SelectedDetailItems();
            if (selected.Count == 0 || _detailVehicle == null)
            {
                return;
            }
            using (DeleteSkinsConfirmForm form = new DeleteSkinsConfirmForm(_detailVehicle, selected))
            {
                if (form.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                if (form.BackupFirst)
                {
                    string root;
                    int copied;
                    string error;
                    if (!ManagerSkins.BackupItems(selected, _detailVehicle.Folder, out root, out copied, out error))
                    {
                        MessageBox.Show(this, Lang.T("备份失败，未执行删除：\r\n\r\n", "Backup failed; nothing was deleted:\r\n\r\n") + error, Lang.T("删除所选", "Delete selected"),
                                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }
            }
            List<string> deleted = new List<string>();
            List<string> skipped = new List<string>();
            string vehicleFolder = _detailVehicle.Folder;
            string vehiclePath = _detailVehicle.Path;
            ManagerSkins.DeleteItems(selected, vehiclePath, deleted, skipped);
            Config.Log("删除涂装 " + deleted.Count + " 个，跳过 " + skipped.Count + " 个（载具 " + vehicleFolder + "）");
            // 刷新列表与左栏总占用；载具目录本身保留，全部删完时右栏显示空态。
            Reload();
            string text = Lang.T("已删除 ", "Deleted ") + deleted.Count + Lang.T(" 个涂装。", " skins.");
            if (skipped.Count > 0)
            {
                text += Lang.T("\r\n跳过 ", "\r\nSkipped ") + skipped.Count + Lang.T(" 个（可能被占用或无权限）：\r\n", " (in use or no permission):\r\n") +
                        string.Join("\r\n", skipped.ToArray());
            }
            text += Lang.T("\r\n\r\n载具目录本身已保留。", "\r\n\r\nThe vehicle folder itself was preserved.");
            MessageBox.Show(this, text, Lang.T("删除所选", "Delete selected"), MessageBoxButtons.OK,
                            skipped.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        // ---------------- 空间统计（后台线程 + 内存缓存） ----------------

        private void StartMeasure()
        {
            if (_library == null)
            {
                return;
            }
            int generation = ManagerSkins.CacheGeneration;
            _measureGeneration = generation;
            if (!_library.HasPendingSizes())
            {
                UpdateLibraryStats();
                return;
            }
            ManagerLibrary lib = _library;
            ManagerSkins.MeasureAsync(lib, generation,
                delegate(ManagerVehicleEntry entry) { PostMeasureVehicle(generation, entry); },
                delegate { PostMeasureDone(generation); });
        }

        private void PostMeasureVehicle(int generation, ManagerVehicleEntry entry)
        {
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed || generation != _measureGeneration)
                    {
                        return;
                    }
                    if (_detailVehicle != null && entry != null &&
                        string.Equals(_detailVehicle.Folder, entry.Folder, StringComparison.OrdinalIgnoreCase))
                    {
                        for (int i = 0; i < _detailRows.Count; i++)
                        {
                            _detailRows[i].Invalidate();
                        }
                    }
                });
            }
            catch
            {
            }
        }

        private void PostMeasureDone(int generation)
        {
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed || generation != _measureGeneration)
                    {
                        return;
                    }
                    UpdateLibraryStats();
                    if (_detailOpen && _detailSortMode == 1)
                    {
                        // 按大小排序时，尺寸陆续到位后顺序会变，统计完成后重排一次。
                        RebuildDetailList();
                    }
                    else
                    {
                        for (int i = 0; i < _detailRows.Count; i++)
                        {
                            _detailRows[i].Invalidate();
                        }
                    }
                    UpdateDetailButtons();
                });
            }
            catch
            {
            }
        }

        private void RecalculateOccupancy()
        {
            if (_library == null)
            {
                return;
            }
            ManagerSkins.ClearSizeCache();
            _library.ResetSizes();
            UpdateLibraryStats();
            for (int i = 0; i < _detailRows.Count; i++)
            {
                _detailRows[i].Invalidate();
            }
            UpdateDetailButtons();
            StartMeasure();
        }

        private void UpdateLibraryStats()
        {
            if (_libStats == null)
            {
                return;
            }
            if (_library == null)
            {
                _libStats.Text = Lang.T("已安装 0 个涂装 · 占用 计算中…", "No skins installed · size calculating…");
                return;
            }
            _libStats.Text = Lang.T("已安装 ", "Installed ") + _library.SkinCount + Lang.T(" 个涂装 · 占用 ", " skins · size ") +
                             ManagerSkins.FormatSize(_library.TotalBytes);
        }

        private static void CopyDirectory(string source, string target)
        {
            if (!Directory.Exists(source))
            {
                throw new DirectoryNotFoundException(Lang.T("目录不存在：", "Folder not found: ") + source);
            }
            Directory.CreateDirectory(target);
            string[] files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
            string root = source.TrimEnd('\\');
            for (int i = 0; i < files.Length; i++)
            {
                string rel = files[i].Substring(root.Length).TrimStart('\\');
                string dest = Path.Combine(target, rel);
                string dir = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.Copy(Util.LongPath(files[i]), Util.LongPath(dest), true);
            }
        }
    }

    /// <summary>左侧国家筛选项：选中时主题黄高亮，右侧显示数量。</summary>
    internal class NationItem : ChoiceControl
    {
        public string Code = "";
        public string Label = "";
        public int Count;


        public event EventHandler Picked;

        public NationItem()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.BgSoft;
            Font = Ui.Body;
            Cursor = Cursors.Hand;
            TabStop = false;
            Height = Ui.S(32);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = Ui.Mix(SurfaceColor(Ui.BgSoft), Ui.Mix(Ui.BgSoft, Ui.Accent, 0.18f), SelectionAmount);
            Ui.FillRound(g, r, Ui.S(7), bg);
            if (SelectionAmount > 0)
                Ui.FillRound(g, new Rectangle(r.X, r.Y + Ui.S(6), Ui.S(3), r.Height - Ui.S(12)), Ui.S(2), Ui.Mix(bg, Ui.Accent, SelectionAmount));
            Color text = Ui.Mix(Ui.TextDim, Ui.Accent, SelectionAmount);
            Ui.DrawText(g, Label, Selected ? Ui.BodyBold : Ui.Body, text,
                    new Rectangle(Ui.S(12), 0, Width - Ui.S(56), Height), Ui.LeftMiddle);
            Ui.DrawText(g, Count.ToString(CultureInfo.InvariantCulture), Ui.SmallBold, text,
                    new Rectangle(Width - Ui.S(46), 0, Ui.S(34), Height), Ui.RightMiddle);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Picked != null)
            {
                Picked(this, EventArgs.Empty);
            }
            base.OnClick(e);
        }
    }

    /// <summary>
    /// 管理卡片：左图右文，标题两行，四行键值（国家/等级·权重/机型代号/文件夹），右上角圆形勾选框。
    /// 勾选框只切换载具选中；卡片其余区域负责打开右栏涂装列表（再点收起）。
    /// </summary>
    internal class SkinCard : Control
    {
        private const int Pad = 11;
        // 图标条：铺满卡片宽度、固定高度 88（设计像素）——维基渲染图多为 2:1~3:1 宽幅，
        // 只有整条铺开才能在以“contain”显示时保持 72~96px 的显示高度，不裁切也不拉伸。
        private const int BandH = 88;
        private const int Gap = 12;
        private const int LabelW = 64;
        private const int RowH = 22;
        private const int TitleLineH = 21;
        private const int FullLineH = 18;
        private const int CheckSize = 22;
        private const int CheckHit = 32;

        private bool _selected;
        private readonly Tween _hoverT;
        private readonly Tween _selectedT;
        private bool _checkHot;
        private bool _detailOpen;
        public InstalledSkin Skin;

        public event EventHandler SelectionChanged;
        /// <summary>点了勾选框以外的区域：请求在右栏展开该载具的涂装列表。</summary>
        public event EventHandler DetailsRequested;

        public void Bind(InstalledSkin skin)
        {
            if (Skin == skin) return;
            Skin = skin;
            ClearThumbnail();
            _selected = skin.Selected;
            AccessibleName = skin.FullName;
            _selectedT.Snap(_selected ? 1 : 0);
            _hoverT.Snap(0);
            _checkHot = false;
            Invalidate();
        }

        public void SyncSelection()
        {
            _selected = Skin.Selected;
            _selectedT.To(_selected ? 1 : 0, 140);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { ClearThumbnail(); _hoverT.Dispose(); _selectedT.Dispose(); }
            base.Dispose(disposing);
        }

        public SkinCard()
        {
            _hoverT = new Tween(this, 0);
            _selectedT = new Tween(this, 0);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Ui.Bg;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        /// <summary>右栏当前是否正在显示这个载具的涂装列表（只影响描边，与勾选无关）。</summary>
        public bool DetailOpen
        {
            get { return _detailOpen; }
            set
            {
                if (_detailOpen == value)
                {
                    return;
                }
                _detailOpen = value;
                Invalidate();
            }
        }

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value)
                {
                    return;
                }
                _selected = value;
                _selectedT.To(value ? 1 : 0, 140);
                Invalidate();
                if (SelectionChanged != null)
                {
                    SelectionChanged(this, EventArgs.Empty);
                }
            }
        }

        private static int TextWidth(int cardWidth)
        {
            return Math.Max(Ui.S(80), cardWidth - Ui.S(Pad) * 2);
        }

        private static int TitleWidth(int cardWidth)
        {
            return Math.Max(Ui.S(60), TextWidth(cardWidth) - Ui.S(38));
        }

        private static int FolderValueWidth(int cardWidth)
        {
            return Math.Max(Ui.S(40), TextWidth(cardWidth) - Ui.S(LabelW) - Ui.S(6));
        }

        // 按字段缓存最近一次排版，避免悬停和滚动时重复测量相同文本。
        private sealed class Lines
        {
            private string text;
            private int width;
            private Font font;
            private List<string> lines;

            public List<string> Get(string value, Font style, int available)
            {
                if (lines == null || value != text || available != width || style != font)
                {
                    text = value;
                    width = available;
                    font = style;
                    lines = Ui.WrapLines(value, style, available);
                }
                return lines;
            }
        }

        private readonly Lines titleLines = new Lines();
        private readonly Lines folderLines = new Lines();
        private readonly Lines countryLines = new Lines();
        private readonly Lines modelLines = new Lines();

        private int FullLines()
        {
            string full = Skin == null ? "" : Skin.FullName;
            string shortName = Skin == null ? "" : Skin.ShortName;
            if (string.IsNullOrEmpty(full) ||
                string.Equals(full.Trim(), shortName.Trim(), StringComparison.Ordinal))
            {
                // 简称与全名完全相同时不显示第二行；只差类别前缀时仍显示。
                return 0;
            }
            int n = titleLines.Get(full, Ui.CardSub, TitleWidth(Width)).Count;
            return Math.Min(2, Math.Max(1, n));
        }

        private int FolderLines()
        {
            string folder = Skin == null ? "" : Skin.Folder;
            if (string.IsNullOrEmpty(folder))
            {
                return 1;
            }
            int n = folderLines.Get(folder, Ui.CardValue, FolderValueWidth(Width)).Count;
            return Math.Max(1, n);
        }

        private int ModelLines()
        {
            string model = Skin == null ? "" : Skin.UnitId;
            if (string.IsNullOrEmpty(model))
            {
                return 1;
            }
            int n = modelLines.Get(model, Ui.CardValue, FolderValueWidth(Width)).Count;
            return Math.Max(1, n);
        }

        /// <summary>测量卡片高度：图标条 + 四行键值完整显示；设计高度限制在 250~340px（再乘 Ui.S）。</summary>
        private int MeasureHeightExact(int cardWidth)
        {
            int titleH = Ui.S(TitleLineH) + FullLines() * Ui.S(FullLineH);
            int rows = Ui.S(RowH) * 2 + Math.Max(Ui.S(RowH), ModelLines() * Ui.S(FullLineH)) +
                       Math.Max(Ui.S(RowH), FolderLines() * Ui.S(FullLineH));
            int total = Ui.S(Pad) * 2 + Ui.S(BandH) + Ui.S(10) + titleH + Ui.S(8) + rows;
            if (total < Ui.S(230))
            {
                total = Ui.S(230);
            }
            if (total > Ui.S(330))
            {
                total = Ui.S(330);
            }
            return total;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hoverT.To(1, Tok.MotionMs);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverT.To(0, Tok.MotionMs);
            _checkHot = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hot = CheckHitRect().Contains(e.Location);
            if (hot != _checkHot)
            {
                _checkHot = hot;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                // 只有右上角勾选框切换载具选中；其余区域打开/收起右栏涂装列表。
                if (CheckHitRect().Contains(e.Location))
                {
                    Selected = !Selected;
                    return;
                }
                if (DetailsRequested != null)
                {
                    DetailsRequested(this, EventArgs.Empty);
                }
                return;
            }
            base.OnMouseDown(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Focused && (keyData == Keys.Space || keyData == Keys.Enter))
            {
                Selected = !Selected;
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            Invalidate();
        }

        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            Invalidate();
        }

        private Rectangle CheckHitRect()
        {
            return new Rectangle(Width - Ui.S(Pad) - Ui.S(CheckHit), Ui.S(Pad), Ui.S(CheckHit), Ui.S(CheckHit));
        }

        // 只保留控件自己的缩略图。源图由 VehicleIcons 的 LRU 管理，淘汰后仍可安全重绘。
        private Bitmap _thumbnail;
        private Size _thumbnailBox;
        private int _iconRevision;

        private void ClearThumbnail()
        {
            if (_thumbnail != null) _thumbnail.Dispose();
            _thumbnail = null;
        }

        private void DrawThumbnail(Graphics g, Rectangle box)
        {
            if (box.Width <= 0 || box.Height <= 0) return;
            if (_thumbnail == null || _thumbnailBox != box.Size || _iconRevision != VehicleIcons.Revision)
            {
                ClearThumbnail();
                _iconRevision = VehicleIcons.Revision;
                _thumbnailBox = box.Size;
                Bitmap source = Skin == null ? VehicleIcons.Placeholder : VehicleIcons.Get(Skin.UnitId);
                if (source == null) return;
                Size size = Fit(source.Size, box).Size;
                _thumbnail = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (Graphics picture = Graphics.FromImage(_thumbnail))
                {
                    picture.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    picture.DrawImage(source, new Rectangle(Point.Empty, size));
                }
            }
            g.DrawImageUnscaled(_thumbnail, box.X + (box.Width - _thumbnail.Width) / 2,
                                box.Y + (box.Height - _thumbnail.Height) / 2);
        }

        private static Rectangle Fit(Size image, Rectangle box)
        {
            if (image.Width <= 0 || image.Height <= 0)
            {
                return new Rectangle(box.X, box.Y, 1, 1);
            }
            float scale = Math.Min((float)box.Width / image.Width, (float)box.Height / image.Height);
            int w = Math.Max(1, (int)(image.Width * scale));
            int h = Math.Max(1, (int)(image.Height * scale));
            return new Rectangle(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);

            Rectangle shadow = new Rectangle(Ui.S(2), Ui.S(3), Width - Ui.S(5), Height - Ui.S(5));
            Ui.FillRound(g, shadow, Ui.S(10), Color.FromArgb(18, 0, 0, 0));
            Rectangle r = new Rectangle(0, 0, Width - Ui.S(3), Height - Ui.S(3));
            Color card = Ui.Mix(Ui.Mix(Ui.CardBg, Ui.CardSel, _selectedT.Value), Ui.PanelHover, _hoverT.Value);
            Ui.FillRound(g, r, Ui.S(10), card);

            int pad = Ui.S(Pad);
            Rectangle imageBox = new Rectangle(pad, pad, Width - pad * 2, Ui.S(BandH));
            Ui.FillRound(g, imageBox, Ui.S(7), Ui.BgSoft);
            DrawThumbnail(g, new Rectangle(imageBox.X + Ui.S(4), imageBox.Y + Ui.S(5),
                                           imageBox.Width - Ui.S(8), imageBox.Height - Ui.S(10)));

            int textX = pad;
            int textW = TextWidth(Width);
            int y = pad + Ui.S(BandH) + Ui.S(10);
            string shortName = Skin == null ? "" : Skin.ShortName;
            string fullName = Skin == null ? "" : Skin.FullName;
            if (string.IsNullOrEmpty(fullName))
            {
                fullName = Skin == null ? "" : Skin.Folder;
            }
            Ui.DrawText(g, shortName, Ui.CardTitle, Ui.Text,
                    new Rectangle(textX, y, TitleWidth(Width), Ui.S(TitleLineH)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            y += Ui.S(TitleLineH);
            int fullLines = FullLines();
            List<string> fullWrap = titleLines.Get(fullName, Ui.CardSub, TitleWidth(Width));
            for (int i = 0; i < fullWrap.Count && i < fullLines; i++)
            {
                Ui.DrawText(g, fullWrap[i], Ui.CardSub, Ui.TextDim,
                        new Rectangle(textX, y + i * Ui.S(FullLineH), TitleWidth(Width), Ui.S(FullLineH)),
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
            }
            y += fullLines * Ui.S(FullLineH) + Ui.S(8);

            DrawKeyValue(g, countryLines, Lang.T("国家", "Nation"), Skin == null ? "" : Skin.NationName, Skin == null ? "" : Skin.Nation, textX, textW, ref y, false);
            DrawLevelWeight(g, textX, textW, ref y);
            DrawKeyValue(g, modelLines, Lang.T("机型代号", "Vehicle ID"), Skin == null ? "" : Skin.UnitId, "", textX, textW, ref y, false);
            DrawFolder(g, textX, textW, ref y);

            Ui.DrawRound(g, r, Ui.RCard, Ui.Mix(Ui.LineSoft, Ui.Accent, _selectedT.Value), 1f + 0.6f * _selectedT.Value);
            if (_detailOpen)
            {
                // 右栏正在显示这个载具：左侧加一道强调色，便于和勾选框区分开。
                Ui.FillRound(g, new Rectangle(0, Ui.S(14), Math.Max(2, Ui.S(3)), Height - Ui.S(28)),
                             Ui.S(2), Ui.Accent);
            }
            if (Focused && !_selected)
            {
                Ui.DrawRound(g, new Rectangle(Ui.S(2), Ui.S(2), Width - Ui.S(7), Height - Ui.S(7)),
                             Ui.S(9), Ui.Accent, 1f);
            }

            Rectangle hit = CheckHitRect();
            Rectangle circle = new Rectangle(hit.X + (hit.Width - Ui.S(CheckSize)) / 2, hit.Y + (hit.Height - Ui.S(CheckSize)) / 2,
                                             Ui.S(CheckSize), Ui.S(CheckSize));
            if (_selected)
            {
                Ui.FillRound(g, circle, circle.Width / 2, Ui.Accent);
                using (Pen pen = new Pen(Ui.T.CheckMark, Math.Max(1.6f, Ui.Scale * 1.9f)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLines(pen, new Point[]
                    {
                        new Point(circle.X + Ui.S(5), circle.Y + Ui.S(10)),
                        new Point(circle.X + Ui.S(8), circle.Y + Ui.S(14)),
                        new Point(circle.X + Ui.S(16), circle.Y + Ui.S(6))
                    });
                }
            }
            else
            {
                using (Pen pen = new Pen(_checkHot ? Ui.TextDim : Ui.Line, 1f))
                {
                    g.DrawEllipse(pen, circle);
                }
            }
        }

        private void DrawKeyValue(Graphics g, Lines cache, string label, string value, string nationCode,
                                  int textX, int textW, ref int y, bool wrap)
        {
            Ui.DrawText(g, label, Ui.CardLabel, Ui.TextFaint,
                    new Rectangle(textX, y, Ui.S(LabelW), Ui.S(RowH)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            int valueX = textX + Ui.S(LabelW) + Ui.S(6);
            int available = textX + textW - valueX;
            if (!string.IsNullOrEmpty(nationCode))
            {
                int flagW = Ui.S(19);
                int flagH = Ui.S(13);
                Rectangle flagRect = new Rectangle(valueX, y + (Ui.S(RowH) - flagH) / 2, flagW, flagH);
                NationInfo.Draw(g, flagRect, nationCode);
                valueX = flagRect.Right + Ui.S(6);
                available = textX + textW - valueX;
            }
            string shown = string.IsNullOrEmpty(value) ? Lang.T("未知", "Unknown") : value;
            List<string> lines = cache.Get(shown, Ui.CardValue, available);
            int lineH = Ui.S(FullLineH);
            int contentH = lines.Count * lineH;
            int rowH = Math.Max(Ui.S(RowH), contentH);
            int textTop = y + (rowH - contentH) / 2;
            for (int i = 0; i < lines.Count; i++)
            {
                Ui.DrawText(g, lines[i], Ui.CardValue, string.IsNullOrEmpty(value) ? Ui.TextFaint : Ui.Text,
                        new Rectangle(valueX, textTop + i * lineH, available, lineH),
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
            }
            y += rowH;
        }

        /// <summary>等级 / 权重固定一行：例如「VII · 11.7」；缺数据显示「—」。</summary>
        private void DrawLevelWeight(Graphics g, int textX, int textW, ref int y)
        {
            Ui.DrawText(g, Lang.T("等级 / 权重", "Rank / BR"), Ui.CardLabel, Ui.TextFaint,
                    new Rectangle(textX, y, Ui.S(LabelW), Ui.S(RowH)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            int valueX = textX + Ui.S(LabelW) + Ui.S(6);
            int available = Math.Max(Ui.S(10), textX + textW - valueX);
            string value = VehicleMeta.Display(Skin == null ? "" : Skin.UnitId);
            Color color = value == "—" ? Ui.TextFaint : Ui.TextDim;
            Ui.DrawText(g, value, Ui.Small, color,
                    new Rectangle(valueX, y, available, Ui.S(RowH)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            y += Ui.S(RowH);
        }

        private void DrawFolder(Graphics g, int textX, int textW, ref int y)
        {
            string folder = Skin == null ? "" : Skin.Folder;
            bool fallback = string.IsNullOrEmpty(folder);
            string shown = fallback ? Lang.T("未知", "Unknown") : folder;
            Ui.DrawText(g, Lang.T("文件夹", "Folder"), Ui.CardLabel, Ui.TextFaint,
                    new Rectangle(textX, y, Ui.S(LabelW), Ui.S(RowH)),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
            int valueX = textX + Ui.S(LabelW) + Ui.S(6);
            int available = textX + textW - valueX;
            List<string> lines = folderLines.Get(shown, Ui.CardValue, available);
            int lineH = Ui.S(FullLineH);
            int fit = Math.Max(1, (Height - y - Ui.S(5)) / lineH);
            if (lines.Count > fit)
            {
                lines = lines.GetRange(0, fit);
                lines[fit - 1] += "…";
            }
            int contentH = lines.Count * lineH;
            int rowH = Math.Max(Ui.S(RowH), contentH);
            int textTop = y + (rowH - contentH) / 2;
            for (int i = 0; i < lines.Count; i++)
            {
                Ui.DrawText(g, lines[i], Ui.CardValue, fallback ? Ui.TextFaint : Ui.Text,
                        new Rectangle(valueX, textTop + i * lineH, available, lineH),
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
            }
            y += rowH;
        }

        /// <summary>实际高度按当前宽度再测一次，供网格在布局后微调。</summary>
        public int PreferredHeight()
        {
            return MeasureHeightExact(Width);
        }
    }

    /// <summary>清空确认：列出名称与完整路径，可先备份，默认按钮是取消。</summary>
    internal class ClearSkinsForm : ModalForm
    {
        public bool BackupFirst;

        public ClearSkinsForm(List<InstalledSkin> skins)
            : base(Lang.T("清空文件夹", "Clear folder"), 660, 520)
        {
            MakeLabel(Lang.T("将删除 ", "Delete ") + skins.Count + Lang.T(" 个涂装", " skins"), 24, 12, 600, 26, Ui.H1, Ui.Bad);
            MakeLabel(Lang.T("作用范围仅限当前勾选的载具目录；载具目录里的涂装子目录会一并删除。", "Only the selected vehicle folders are affected; their skin subfolders are deleted too."), 24, 40, 610, 20, Ui.Small, Ui.TextDim);

            ListBox list = new ListBox();
            list.Left = Ui.S(24);
            list.Top = Ui.S(66);
            list.Width = Ui.S(612);
            list.Height = Ui.S(250);
            list.BackColor = Ui.BgSoft;
            list.ForeColor = Ui.Text;
            list.BorderStyle = BorderStyle.None;
            list.Font = Ui.Mono;
            for (int i = 0; i < skins.Count; i++)
            {
                list.Items.Add(skins[i].Folder + "    " + skins[i].Path);
            }
            Content.Controls.Add(list);

            CheckBox backup = new CheckBox();
            backup.Text = Lang.T("先备份再清空", "Back up before clearing");
            backup.Left = Ui.S(24);
            backup.Top = Ui.S(326);
            backup.Width = Ui.S(240);
            backup.Height = Ui.S(26);
            backup.ForeColor = Ui.Text;
            backup.BackColor = Ui.Panel;
            backup.FlatStyle = FlatStyle.Flat;
            backup.Checked = true;
            Content.Controls.Add(backup);
            BackupFirst = true;
            backup.CheckedChanged += delegate { BackupFirst = backup.Checked; };

            MakeLabel(Lang.T("删除后无法撤销（除非勾选了备份）。按 Enter 或 Esc 都执行「取消」。", "This cannot be undone unless backed up. Enter or Esc cancels."),
                      24, 356, 600, 40, Ui.Small, Ui.TextFaint);

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 426, 418, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton ok = MakeButton(Lang.T("删除", "Delete"), 530, 418, 96, false);
            ok.Danger = true;
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            AcceptButton = null;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    /// <summary>
    /// 删除勾选涂装的二次确认：列出名称、大小、数量；提示载具目录本身会保留；
    /// 「先备份再删除」默认勾选；默认按钮为取消（Enter / Esc 都执行取消）。
    /// </summary>
    /// <summary>重命名涂装子目录：实时校验名称，默认焦点在取消上。</summary>
    internal class RenameSkinForm : ModalForm
    {
        public string Value = "";
        private readonly TextBox _box;
        private readonly Label _error;
        private FlatButton _ok;

        public RenameSkinForm(string current)
            : base(Lang.T("重命名涂装", "Rename skin"), 540, 300)
        {
            MakeLabel(Lang.T("涂装文件夹名", "Skin folder name"), 24, 18, 200, 22, Ui.SmallBold, Ui.TextDim);
            _box = new TextBox();
            _box.Left = Ui.S(24);
            _box.Top = Ui.S(44);
            _box.Width = Ui.S(492);
            _box.Font = Ui.Body;
            _box.BackColor = Ui.BgSoft;
            _box.ForeColor = Ui.Text;
            _box.BorderStyle = BorderStyle.FixedSingle;
            _box.Text = current;
            Content.Controls.Add(_box);
            _error = MakeLabel("", 24, 84, 492, 36, Ui.Small, Ui.Bad);
            MakeLabel(Lang.T("只改第二级涂装文件夹名，载具 template_ 目录本身不变。", "Only the skin subfolder name changes; the template_ vehicle folder stays."), 24, 124, 492, 22, Ui.Small, Ui.TextDim);

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 340, 210, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            _ok = MakeButton(Lang.T("确定", "OK"), 448, 210, 96, true);
            _ok.Click += delegate
            {
                Value = _box.Text.Trim();
                DialogResult = DialogResult.OK;
                Close();
            };
            _box.TextChanged += delegate { ValidateName(); };
            ValidateName();
            Shown += delegate
            {
                Native.ThemeScrollbars(this);
                int y = Content.Height - Ui.S(18) - Ui.S(38);
                _ok.SetBounds(Content.Width - Ui.S(24) - Ui.S(96), y, Ui.S(96), Ui.S(38));
                cancel.SetBounds(_ok.Left - Ui.S(12) - Ui.S(96), y, Ui.S(96), Ui.S(38));
                cancel.Focus();
                _box.SelectAll();
            };
        }

        private void ValidateName()
        {
            string error = SkinNameRules.Validate(_box.Text);
            _error.Text = error;
            _ok.Enabled = error.Length == 0;
        }
    }

    internal class DeleteSkinsConfirmForm : ModalForm
    {
        public bool BackupFirst;

        public DeleteSkinsConfirmForm(ManagerVehicleEntry vehicle, List<ManagerSkinItem> items)
            : base(Lang.T("删除涂装", "Delete skins"), 660, 540)
        {
            long total = 0;
            int unknown = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Size >= 0)
                {
                    total += items[i].Size;
                }
                else if (items[i].Size == -1)
                {
                    unknown++;
                }
            }
            string sizeText = ManagerSkins.FormatSize(total);
            if (unknown > 0)
            {
                sizeText += Lang.T("（另有 ", " (plus ") + unknown + Lang.T(" 个计算中）", " calculating)");
            }
            MakeLabel(Lang.T("将删除 ", "Delete ") + items.Count + Lang.T(" 个涂装（共 ", " skins (total ") + sizeText + Lang.T("）", " )"), 24, 12, 600, 26, Ui.H1, Ui.Bad);
            string vehicleName = "";
            if (vehicle != null)
            {
                vehicleName = string.IsNullOrEmpty(vehicle.Title)
                    ? vehicle.Folder
                    : vehicle.Title + " · " + vehicle.Folder;
            }
            MakeLabel(Lang.T("所属载具：", "Vehicle: ") + vehicleName, 24, 40, 610, 20, Ui.Small, Ui.TextDim);

            ListBox list = new ListBox();
            list.Left = Ui.S(24);
            list.Top = Ui.S(66);
            list.Width = Ui.S(612);
            list.Height = Ui.S(250);
            list.BackColor = Ui.BgSoft;
            list.ForeColor = Ui.Text;
            list.BorderStyle = BorderStyle.None;
            list.Font = Ui.Mono;
            for (int i = 0; i < items.Count; i++)
            {
                list.Items.Add(items[i].Name + "    " + ManagerSkins.FormatSize(items[i].Size));
            }
            Content.Controls.Add(list);

            MakeLabel(Lang.T("只删除勾选的涂装子目录；载具目录本身会保留。", "Only selected skin subfolders are deleted; the vehicle folder stays."), 24, 326, 600, 20, Ui.Small, Ui.TextDim);

            CheckBox backup = new CheckBox();
            backup.Text = Lang.T("先备份再删除", "Back up before deleting");
            backup.Left = Ui.S(24);
            backup.Top = Ui.S(354);
            backup.Width = Ui.S(240);
            backup.Height = Ui.S(26);
            backup.ForeColor = Ui.Text;
            backup.BackColor = Ui.Panel;
            backup.FlatStyle = FlatStyle.Flat;
            backup.Checked = true;
            Content.Controls.Add(backup);
            BackupFirst = true;
            backup.CheckedChanged += delegate { BackupFirst = backup.Checked; };

            MakeLabel(Lang.T("删除后无法撤销（除非勾选了备份）。按 Enter 或 Esc 都执行「取消」。", "This cannot be undone unless backed up. Enter or Esc cancels."),
                      24, 386, 600, 40, Ui.Small, Ui.TextFaint);

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 426, 438, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton ok = MakeButton(Lang.T("删除", "Delete"), 530, 438, 96, false);
            ok.Danger = true;
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            AcceptButton = null;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    /// <summary>选择要还原的备份批次。</summary>
    internal class RestoreBackupsForm : ModalForm
    {
        public string SelectedRun = "";
        private readonly ListBox _list = new ListBox();
        private readonly List<string> _runs = new List<string>();

        public RestoreBackupsForm(string root)
            : base(Lang.T("还原备份", "Restore backup"), 680, 560)
        {
            MakeLabel(Lang.T("备份目录：", "Backup folder: ") + root, 24, 12, 620, 22, Ui.Small, Ui.TextDim);
            MakeLabel(Lang.T("选择要还原的批次；同名文件夹会跳过，不会覆盖。", "Choose a backup to restore; same-name folders are skipped, not overwritten."), 24, 38, 620, 22, Ui.Small, Ui.TextFaint);

            _list.Left = Ui.S(24);
            _list.Top = Ui.S(68);
            _list.Width = Ui.S(632);
            _list.Height = Ui.S(350);
            _list.BackColor = Ui.BgSoft;
            _list.ForeColor = Ui.Text;
            _list.BorderStyle = BorderStyle.None;
            _list.Font = Ui.Body;
            _list.DoubleClick += delegate
            {
                if (_list.SelectedIndex >= 0)
                {
                    SelectedRun = _runs[_list.SelectedIndex];
                    DialogResult = DialogResult.OK;
                    Close();
                }
            };
            Content.Controls.Add(_list);

            string[] dirs = Directory.Exists(root) ? Directory.GetDirectories(root) : new string[0];
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            for (int i = dirs.Length - 1; i >= 0; i--)
            {
                string name = Path.GetFileName(dirs[i]);
                string[] skins = Directory.GetDirectories(dirs[i]);
                long size = 0;
                for (int s = 0; s < skins.Length; s++)
                {
                    size += Util.DirectorySize(skins[s]);
                }
                _list.Items.Add(name + "    (" + skins.Length + Lang.T(" 个涂装, ", " skins, ") + Util.HumanSize(size) + ")");
                _runs.Add(dirs[i]);
            }
            if (_runs.Count > 0)
            {
                _list.SelectedIndex = 0;
            }
            else
            {
                _list.Items.Add(Lang.T("（这个目录里还没有备份）", "(no backups in this folder)"));
            }

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 444, 438, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton ok = MakeButton(Lang.T("还原", "Restore"), 550, 438, 104, true);
            ok.Enabled = _runs.Count > 0;
            ok.Click += delegate
            {
                if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _runs.Count)
                {
                    return;
                }
                SelectedRun = _runs[_list.SelectedIndex];
                DialogResult = DialogResult.OK;
                Close();
            };
            AcceptButton = null;
        }
    }

    /// <summary>发现异常文件：列出非法与警告文件，默认取消。</summary>
    internal class AbnormalFilesForm : ModalForm
    {
        public AbnormalFilesForm(ValidationResult result)
            : base(Lang.T("发现异常文件", "Unexpected files"), 700, 600)
        {
            MakeLabel(Lang.T("这个包里有 ", "This package contains ") + result.Illegal.Count + Lang.T(" 个未通过校验的文件", " files that failed validation"), 24, 12, 620, 26, Ui.H1, Ui.Warn);
            MakeLabel(Lang.T("允许的类型：", "Allowed types: ") + AllowedText() + Lang.T("。下面这些文件可能有风险，是否仍然安装？", ". These files may be risky; install anyway?"),
                      24, 42, 640, 22, Ui.Small, Ui.TextDim);

            ListBox list = new ListBox();
            list.Left = Ui.S(24);
            list.Top = Ui.S(70);
            list.Width = Ui.S(640);
            list.Height = Ui.S(190);
            list.BackColor = Ui.BgSoft;
            list.ForeColor = Ui.Text;
            list.BorderStyle = BorderStyle.None;
            list.Font = Ui.Mono;
            for (int i = 0; i < result.Illegal.Count; i++)
            {
                list.Items.Add("! " + result.Illegal[i]);
            }
            Content.Controls.Add(list);

            int top = 270;
            if (result.Warn.Count > 0)
            {
                MakeLabel(Lang.T("已忽略的说明文件（不会安装）：", "Ignored readme files (not installed):"), 24, top, 400, 20, Ui.SmallBold, Ui.TextDim);
                top += 24;
                ListBox warns = new ListBox();
                warns.Left = Ui.S(24);
                warns.Top = Ui.S(top);
                warns.Width = Ui.S(640);
                warns.Height = Ui.S(Math.Min(90, 22 + result.Warn.Count * 18));
                warns.BackColor = Ui.BgSoft;
                warns.ForeColor = Ui.TextFaint;
                warns.BorderStyle = BorderStyle.None;
                warns.Font = Ui.Small;
                for (int i = 0; i < result.Warn.Count; i++)
                {
                    warns.Items.Add("· " + result.Warn[i]);
                }
                Content.Controls.Add(warns);
                top += warns.Height + 10;
            }

            MakeLabel(Lang.T("选「仍然安装」会按原包内容继续，完成后会标注未通过校验的文件数量。", "Install anyway continues with the package and records how many files failed validation."),
                      24, top, 640, 40, Ui.Small, Ui.TextFaint);

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 460, 470, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton ok = MakeButton(Lang.T("仍然安装", "Install anyway"), 566, 470, 110, true);
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            AcceptButton = null;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static string AllowedText()
        {
            string[] parts = Config.AllowedExt.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string text = "";
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    text += " / ";
                }
                text += parts[i].Trim();
            }
            return text.Length == 0 ? ".dds / .blk / .tga" : text;
        }
    }
}
