using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Drawing;

using System.Windows.Forms;

namespace WtSkin
{
    internal sealed class VoicePage : BufferedPanel
    {
        private VoiceLibrary library;
        private readonly Label status = new Label();
        private readonly Label summary = new Label();
        private readonly Label empty = new Label();
        private readonly VoiceFilter all = new VoiceFilter { Selected = true };
        private readonly VoiceFilter disabled = new VoiceFilter();
        private readonly Label notice = new Label();
        private readonly Timer noticeTimer = new Timer { Interval = 3800 };
        private List<VoicePack> packs = new List<VoicePack>();
        private readonly FlatButton refresh = new FlatButton();
        private readonly FlatButton import = new FlatButton();
        private readonly FlatButton settings = new FlatButton();
        private readonly SmoothFlowPanel list = new SmoothFlowPanel();
        private readonly Action openSettings;
        private readonly Tween entrance;
        private string checkedGame;
        private string folder;
        private int coverLoads;
        private int cardWidth;
        private int cardGap;

        public VoicePage(Action openSettings)
        {
            this.openSettings = openSettings;
            BackColor = Ui.Page;
            status.Font = Ui.BodyBold;
            status.ForeColor = Ui.Text;
            summary.Font = Ui.Small;
            summary.ForeColor = Ui.TextDim;
            summary.AutoEllipsis = true;
            empty.Font = Ui.Body;
            empty.ForeColor = Ui.TextDim;
            empty.TextAlign = ContentAlignment.MiddleCenter;
            refresh.Text = Lang.T("刷新", "Refresh");
            import.Text = Lang.T("导入语音包", "Import voices");
            import.Primary = true;
            settings.Text = Lang.T("去设置", "Settings");
            settings.Visible = false;
            settings.Click += delegate { this.openSettings(); };
            all.Click += delegate { Filter(false); };
            disabled.Click += delegate { Filter(true); };
            notice.Font = Ui.SmallBold;
            notice.ForeColor = Ui.Accent;
            notice.TextAlign = ContentAlignment.MiddleRight;
            noticeTimer.Tick += delegate { noticeTimer.Stop(); notice.Text = ""; };
            refresh.Click += delegate { Scan(disabled.Selected); };
            import.Click += delegate
            {
                using (var dialog = new OpenFileDialog
                {
                    Filter = Lang.T("语音包 (*.zip;*.bank)", "Voice packs (*.zip;*.bank)") + "|*.zip;*.bank",
                    Multiselect = true, RestoreDirectory = true
                })
                    if (dialog.ShowDialog(this) == DialogResult.OK) Import(dialog.FileNames);
            };
            list.FlowDirection = FlowDirection.LeftToRight;
            list.WrapContents = true;
            list.AutoScroll = true;
            list.BackColor = Ui.Page;
            list.Scroll += delegate { UpdateViewport(); };
            list.VisibleChanged += delegate { UpdateViewport(); };
            list.AccessibleName = Lang.T("语音包卡片", "Voice pack cards");
            Controls.AddRange(new Control[] { status, summary, refresh, import, settings, all, disabled, notice, list, empty });
            entrance = new Tween(this, 1, delegate(float value) { LayoutList(value); });
            Reflow();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) noticeTimer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (entrance == null) return;
            int x = Ui.Sp24;
            int right = Width - x;
            import.SetBounds(right - Ui.S(144), Ui.Sp16, Ui.S(144), Ui.S(38));
            refresh.SetBounds(import.Left - Ui.Sp8 - Ui.S(94), Ui.Sp16, Ui.S(94), Ui.S(38));
            settings.SetBounds(refresh.Left - Ui.Sp16 - Ui.S(106), Ui.Sp16, Ui.S(106), Ui.S(38));
            status.SetBounds(x, Ui.Sp16, Math.Max(0, settings.Left - x - Ui.Sp8), Ui.S(38));
            summary.SetBounds(x, Ui.S(60), Math.Max(0, right - x), Ui.S(30));
            all.SetBounds(x, Ui.S(94), Ui.S(112), Ui.S(36));
            disabled.SetBounds(all.Right + Ui.Sp8, all.Top, Ui.S(138), all.Height);
            notice.SetBounds(disabled.Right + Ui.Sp8, all.Top, Math.Max(0, right - disabled.Right - Ui.Sp8), all.Height);
            LayoutList(entrance.Value);
            Reflow();
        }

        private void LayoutList(float value)
        {
            int x = Ui.Sp24;
            int top = Ui.S(142) + (int)(Ui.Sp8 * (1 - value));
            list.SetBounds(x, top, Math.Max(0, Width - 2 * x), Math.Max(0, Height - top - x));
            empty.Bounds = list.Bounds;
        }

        private void Reflow()
        {
            int gap = Ui.S(12);
            int available = list.Width - SystemInformation.VerticalScrollBarWidth;
            int columns = Math.Max(1, Math.Min(3, available / (Ui.S(320) + gap)));
            int width = Math.Max(Ui.S(280), available / columns - gap);
            if (width == cardWidth && gap == cardGap)
            {
                UpdateViewport();
                return;
            }
            cardWidth = width;
            cardGap = gap;
            list.SuspendLayout();
            try
            {
                foreach (VoiceCard card in list.Controls) SizeCard(card);
            }
            finally { list.ResumeLayout(); }
            UpdateViewport();
        }

        private void SizeCard(VoiceCard card)
        {
            card.Margin = new Padding(0, 0, cardGap, cardGap);
            card.SetWidth(cardWidth);
        }

        private void UpdateViewport()
        {
            if (IsDisposed || Disposing) return;
            Rectangle viewport = list.ClientRectangle;
            viewport.Inflate(0, Ui.S(120));
            bool visible = list.Visible;
            foreach (VoiceCard card in list.Controls)
                card.SetNearViewport(visible && viewport.IntersectsWith(card.Bounds));
            LoadVisibleCovers();
        }

        private async void LoadVisibleCovers()
        {
            // 限制并发，滚动后优先处理当前屏幕里的卡片。
            while (!IsDisposed && !Disposing && coverLoads < 2)
            {
                VoiceCard card = null;
                Rectangle viewport = list.ClientRectangle;
                foreach (VoiceCard candidate in list.Controls)
                {
                    if (!candidate.NeedsCover) continue;
                    if (card == null) card = candidate;
                    if (viewport.IntersectsWith(candidate.Bounds))
                    {
                        card = candidate;
                        break;
                    }
                }
                if (card == null) return;
                coverLoads++;
                try { await card.LoadCover(); }
                finally { coverLoads--; }
            }
        }

        public void SettingsChanged()
        {
            checkedGame = null;
            RefreshPage();
        }

        public void RefreshPage()
        {
            Scan(true);
            entrance.Snap(0);
            entrance.To(1, Tok.PanelMotionMs);
            if (!Config.CheckVoiceConfig)
            {
                checkedGame = null;
                SetStatus(Lang.T("语音包", "Voice packs"), false);
                return;
            }
            string game = Config.GameDir;
            if (string.Equals(game, checkedGame, StringComparison.OrdinalIgnoreCase)) return;
            checkedGame = game;
            try
            {
                var config = VoiceConfig.Read(game);
                if (config.Enabled)
                {
                    SetStatus(Lang.T("自定义语音包已开启", "Custom voice packs enabled"), false);
                    return;
                }
                SetStatus(Lang.T("游戏内未开启语音模组，启用的语音包也不会生效", "In-game voice mods are off. Enabled packs will not load"), true);
                if (string.Equals(Config.VoicePromptedFor, game, StringComparison.OrdinalIgnoreCase)) return;
                using (var prompt = new VoicePrompt(game, config))
                {
                    bool apply = prompt.ShowDialog(this) == DialogResult.OK;
                    Config.VoicePromptedFor = game;
                    Config.Save();
                    if (!apply) return;
                }
                string backup = config.Enable(game);
                SetStatus(Lang.T("自定义语音包已开启", "Custom voice packs enabled"), false);
                string message = Lang.T("已开启自定义语音包。", "Custom voice packs enabled.");
                if (backup != null) message += Lang.T("\n原配置备份\n", "\nOriginal config backup\n") + backup;
                MessageBox.Show(this, message, Lang.T("语音包", "Voice packs"));
            }
            catch (Exception ex)
            {
                SetStatus(Lang.T("无法检测或修改 config.blk", "Cannot check or update config.blk"), true);
                status.AccessibleDescription = ex.Message;
                MessageBox.Show(this, ex.Message, Lang.T("语音包配置", "Voice settings"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SetStatus(string text, bool warning)
        {
            status.Text = text;
            status.ForeColor = warning ? Ui.Accent : Ui.Text;
            settings.Visible = warning;
        }

        private void Scan(bool reset = false)
        {
            if (reset)
            {
                all.Selected = true;
                disabled.Selected = false;
                noticeTimer.Stop();
                notice.Text = "";
            }
            try
            {
                string nextFolder = VoiceFiles.ModDirectory(Config.GameDir);
                if (!string.Equals(nextFolder, folder, StringComparison.OrdinalIgnoreCase))
                {
                    packs.Clear();
                    RenderCards(true);
                    folder = nextFolder;
                }
                library = new VoiceLibrary(Config.GameDir);
                packs = library.Scan();
                int count = packs.Count(p => !p.Enabled);
                summary.Text = Lang.T("共 " + packs.Count + " 个语音包 · 已启用 " + (packs.Count - count) + " 个 · 已禁用 " + count + " 个",
                    packs.Count + " packs · " + (packs.Count - count) + " enabled · " + count + " disabled") +
                    Lang.T("  ·  拖入 .zip 或 .bank 文件", "  ·  Drop .zip or .bank files") + "  ·  " + folder;
                all.Text = Lang.T("全部 ", "All ") + packs.Count;
                disabled.Text = Lang.T("已禁用 ", "Disabled ") + count;
                RenderCards(reset);
            }
            catch (Exception ex)
            {
                packs.Clear();
                RenderCards(true);
                summary.Text = Lang.T("无法读取语音包目录", "Cannot read voice pack folder");
                empty.Text = ex.Message;
            }
        }

        private void Filter(bool onlyDisabled)
        {
            if (disabled.Selected == onlyDisabled) return;
            all.Selected = !onlyDisabled;
            disabled.Selected = onlyDisabled;
            RenderCards(true);
        }

        private void RenderCards(bool reset)
        {
            int offset = reset ? 0 : -list.AutoScrollPosition.Y;
            var current = list.Controls.OfType<VoiceCard>().ToArray();
            var anchor = reset ? null : current.FirstOrDefault(c => c.Bottom > 0);
            int anchorTop = anchor == null ? 0 : anchor.Top;
            var existing = current.ToDictionary(c => c.PackId, StringComparer.OrdinalIgnoreCase);
            var visible = packs.Where(p => !disabled.Selected || !p.Enabled).ToArray();
            bool layout = current.Length != visible.Length ||
                !current.Select(c => c.PackId).SequenceEqual(visible.Select(p => p.Id), StringComparer.OrdinalIgnoreCase);
            if (layout) list.SuspendLayout();
            try
            {
                for (int i = 0; i < visible.Length; i++)
                {
                    var pack = visible[i];
                    string path = library.CoverPath(pack);
                    VoiceCard card;
                    if (existing.TryGetValue(pack.Id, out card))
                    {
                        existing.Remove(pack.Id);
                        card.UpdatePack(pack, path);
                    }
                    else
                    {
                        card = new VoiceCard(pack, path, OpenFolder, EditSource,
                            p => UpdateSource(p, p.Link, true), DeletePack, Toggle, EditInfo);
                        SizeCard(card);
                        list.Controls.Add(card);
                    }
                    if (layout && list.Controls[i] != card) list.Controls.SetChildIndex(card, i);
                }
                foreach (VoiceCard card in existing.Values) card.Dispose();
                empty.Text = disabled.Selected ? Lang.T("没有已禁用的语音包", "No disabled voice packs") :
                    Lang.T("还没有语音包。拖入 ZIP 或 .bank 文件，或点击「导入语音包」。",
                        "No voice packs yet. Drop a ZIP or .bank file, or choose Import voices.");
                empty.Visible = visible.Length == 0;
                list.Visible = visible.Length != 0;
            }
            finally { if (layout) list.ResumeLayout(); }

            if (layout && anchor != null && !anchor.IsDisposed)
                offset = Math.Max(0, -list.AutoScrollPosition.Y + anchor.Top - anchorTop);
            if (-list.AutoScrollPosition.Y != offset) list.AutoScrollPosition = new Point(0, offset);
            UpdateViewport();
        }

        private void Toggle(VoicePack pack)
        {
            if (pack.Enabled)
            {
                using (var dialog = new VoiceDisableDialog(pack))
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
            }
            try
            {
                library.Toggle(pack);
                notice.Text = pack.Enabled ? Lang.T("已禁用，下次启动游戏生效", "Disabled. Takes effect next launch.") :
                    Lang.T("已启用，下次启动游戏生效", "Enabled. Takes effect next launch.");
                noticeTimer.Stop();
                noticeTimer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Lang.T("切换语音包失败", "Cannot switch voice pack"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Scan(); }
        }

        private void DeletePack(VoicePack pack)
        {
            using (var dialog = new VoiceDeleteDialog(pack, library.Folder(pack)))
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                string backup = library.Delete(pack);
                MessageBox.Show(this, Lang.T("已删除语音包，文件备份在以下目录。", "Voice pack deleted. Files backed up in:") +
                    "\n\n" + backup, Lang.T("删除完成", "Deleted"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Lang.T("无法删除语音包", "Could not delete voice pack"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Scan(); }
        }

        private void OpenFolder(VoicePack pack)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + library.Folder(pack) + "\""); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }

        private void EditInfo(VoicePack pack)
        {
            using (var dialog = new VoiceInfoDialog(library, pack))
            {
                dialog.ShowOver(FindForm());
                if (dialog.DialogResult != DialogResult.OK) return;
                if (dialog.RestoredName)
                {
                    notice.Text = Lang.T("已恢复默认名称", "Default name restored");
                    noticeTimer.Stop();
                    noticeTimer.Start();
                }
                RefreshSource(library, dialog.Revision, dialog.SavedLink, false);
            }
        }

        private void EditSource(VoicePack pack)
        {
            using (var dialog = new VoiceSourceDialog(pack.Link))
                if (dialog.ShowDialog(this) == DialogResult.OK) UpdateSource(pack, dialog.Link, false);
        }

        private void UpdateSource(VoicePack pack, string link, bool force)
        {
            VoiceLibrary store = library;
            string revision;
            try { revision = store.SetSource(pack.Id, link, force); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Lang.T("无法保存来源链接", "Cannot save source link"));
                return;
            }
            if (revision != null) RefreshSource(store, revision, link, force);
        }

        private async void RefreshSource(VoiceLibrary store, string revision, string link, bool force)
        {
            Scan();
            if (revision == null || link.Length == 0) return;
            try
            {
                await Task.Run(() => store.Finish(revision, VoicePreview.Fetch(link, store.Cache, force)));
                if (!IsDisposed && !Disposing) Scan();
            }
            catch { /* The saved link remains usable even if preview data cannot be cached. */ }
        }

        public void DragOverFiles(DragEventArgs e)
        {
            e.Effect = DragDropEffects.None;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;
            foreach (string path in paths)
                if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                    !path.EndsWith(".bank", StringComparison.OrdinalIgnoreCase)) return;
            e.Effect = DragDropEffects.Copy;
        }

        public void Import(string[] paths)
        {
            try
            {
                using (var plan = new VoiceImport(Config.GameDir, paths))
                {
                    VoiceConflict choice = VoiceConflict.Skip;
                    if (plan.Conflicts > 0)
                    {
                        using (var dialog = new VoiceConflictDialog(plan.Conflicts))
                        {
                            if (dialog.ShowDialog(this) != DialogResult.OK) return;
                            choice = dialog.Choice;
                        }
                    }
                    Exception error = null;
                    if (plan.Count > 0)
                    {
                        using (var progress = new VoiceProgress(plan, choice))
                        {
                            progress.ShowDialog(this);
                            error = progress.Error;
                        }
                    }
                    Scan();
                    string message = Lang.T("成功 " + plan.Imported + " 个，跳过 " + plan.Skipped + " 个。",
                        "Imported " + plan.Imported + ", skipped " + plan.Skipped + ".");
                    if (plan.HasDisabled && error == null)
                        message += Lang.T("\n该语音包当前为禁用状态。", "\nThis voice pack remains disabled.");
                    if (plan.Notes > 0) message += Lang.T("\n已跳过说明文件（# 或 READ_ME）", "\nSkipped readme files (# or READ_ME)") + " × " + plan.Notes;
                    if (choice == VoiceConflict.Overwrite && plan.BackupFolder != null)
                        message += Lang.T("\n备份目录\n", "\nBackup folder\n") + plan.BackupFolder;
                    if (error != null) message += Lang.T("\n导入中止\n", "\nImport stopped\n") + error.Message;
                    MessageBox.Show(this, message, Lang.T("语音包导入结果", "Voice import results"),
                        MessageBoxButtons.OK, error == null ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Lang.T("无法导入语音包", "Cannot import voices"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
