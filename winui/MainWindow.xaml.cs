using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace WtSkin.WinUI
{
    public sealed partial class MainWindow : Window
    {
        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr handle);

        private bool ready;
        private bool busy;
        private bool HasGame => Config.GameDirLooksValid(Config.GameDir);
        private static string T(string zh, string en) => Lang.T(zh, en);

        public MainWindow()
        {
            InitializeComponent();
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(Caption);
            ApplyAppearance();
            resizeTimer = DispatcherQueue.CreateTimer();
            resizeTimer.Interval = TimeSpan.FromMilliseconds(90);
            resizeTimer.IsRepeating = false;
            resizeTimer.Tick += (_, _) => ApplyGridSize();
            // WinUI 默认的重排过渡会在连续拉伸时反复启动。
            Vehicles.ItemContainerTransitions.Clear();
            VoiceCards.ItemContainerTransitions.Clear();
            AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"));
            var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            double scale = Math.Max(1, GetDpiForWindow(WindowNative.GetWindowHandle(this)) / 96.0);
            int width = Math.Min(work.Width, (int)(1250 * scale));
            int height = Math.Min(work.Height, (int)(820 * scale));
            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(work.X + (work.Width - width) / 2,
                work.Y + (work.Height - height) / 2, width, height));
            Root.Loaded += Start;
            AppWindow.Closing += (_, e) =>
            {
                if (!busy) return;
                e.Cancel = true;
                cancellation?.Cancel();
            };
            Closed += (_, _) =>
            {
                resizeTimer.Stop();
                VehicleIcons.CloseCache();
            };
        }

        private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer resizeTimer;
        private GridView resizingGrid;
        private int skinColumns, voiceColumns;
        private int skinAnchor, voiceAnchor;
        private double skinRowOffset, voiceRowOffset;
        private ScrollViewer skinScroll, voiceScroll;

        private void TrackViewport(GridView grid, ItemsWrapGrid panel)
        {
            bool skin = grid == Vehicles;
            if ((skin ? skinScroll : voiceScroll) != null) return;
            DependencyObject parent = panel;
            while (parent != null && parent is not ScrollViewer)
                parent = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(parent);
            if (parent is not ScrollViewer scroll) return;
            if (skin) skinScroll = scroll;
            else voiceScroll = scroll;
            scroll.ViewChanged += (_, _) =>
            {
                // A transient column count during resizing must not become the new reading position.
                if (resizingGrid == grid || grid.ItemsPanelRoot != panel || panel.ItemHeight <= 0) return;
                int columns = skin ? skinColumns : voiceColumns;
                double row = scroll.VerticalOffset / panel.ItemHeight;
                int first = (int)Math.Floor(row) * columns;
                if (skin)
                {
                    skinAnchor = first;
                    skinRowOffset = row - Math.Floor(row);
                }
                else
                {
                    voiceAnchor = first;
                    voiceRowOffset = row - Math.Floor(row);
                }
            };
        }

        private void QueueGridSize(GridView grid)
        {
            if (grid.ItemsPanelRoot is not ItemsWrapGrid panel || grid.ActualWidth <= 0) return;
            TrackViewport(grid, panel);
            if (double.IsNaN(panel.ItemWidth) || panel.ItemWidth == 0)
            {
                SetGridSize(grid, panel);
                return;
            }
            resizingGrid = grid;
            resizeTimer.Stop();
            resizeTimer.Start();
        }

        private void ApplyGridSize()
        {
            var grid = resizingGrid;
            try
            {
                if (grid?.ItemsPanelRoot is not ItemsWrapGrid panel || grid.ActualWidth <= 0 || !grid.IsLoaded) return;
                bool skin = grid == Vehicles;
                int anchor = skin ? skinAnchor : voiceAnchor;
                var scroll = skin ? skinScroll : voiceScroll;
                double oldWidth = panel.ItemWidth;
                SetGridSize(grid, panel);
                double offset = skin ? skinRowOffset : voiceRowOffset;
                if (scroll == null || anchor >= grid.Items.Count || oldWidth == panel.ItemWidth ||
                    (anchor == 0 && offset == 0)) return;
                int columns = skin ? skinColumns : voiceColumns;
                grid.UpdateLayout();
                double top = Math.Min(scroll.ScrollableHeight, (anchor / columns + offset) * panel.ItemHeight);
                scroll.ChangeView(null, top, null, true);
            }
            finally { resizingGrid = null; }
        }

        private void SetGridSize(GridView grid, ItemsWrapGrid panel)
        {
            bool skin = grid == Vehicles;
            double available = grid.ActualWidth - (skin ? 2 : 18);
            int columns = Math.Clamp((int)(available / (skin ? 205 : 315)), 1, skin ? 4 : 3);
            double cell = Math.Max(1, Math.Floor(available / columns));
            if (skin) skinColumns = columns;
            else
            {
                voiceColumns = columns;
                cell = Math.Min(420, Math.Max(280, cell));
            }
            double height = skin ? 258 : Math.Floor((cell - 40) * 0.625) + 252;
            if (panel.ItemWidth != cell) panel.ItemWidth = cell;
            if (panel.ItemHeight != height) panel.ItemHeight = height;
        }

        private async void Start(object sender, RoutedEventArgs e)
        {
            Root.Loaded -= Start;
            Labels();
            if (!Config.AgreementAccepted)
            {
                using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("user-agreement.md");
                using var reader = new StreamReader(stream);
                var text = new TextBlock { Text = reader.ReadToEnd(), TextWrapping = TextWrapping.Wrap };
                if (await Dialog(T("用户协议", "User agreement"), new ScrollViewer { Content = text, MaxHeight = 380 },
                    T("同意并继续", "Agree and continue")) != ContentDialogResult.Primary)
                {
                    Close();
                    return;
                }
                Config.AgreementAccepted = true;
                Config.AgreementVersion = AgreementForm.Version;
                Config.Save();
            }
            if (Recovery.Pending)
            {
                var action = await Dialog(T("发现未完成的操作", "Unfinished operation"),
                    T("是否恢复中断前的文件？当前涂装文件会保留在 recovery 文件夹。", "Restore the previous files? Current skin files will be kept in the recovery folder."),
                    T("恢复", "Restore"), T("查看文件", "View files"));
                if (action != ContentDialogResult.Primary)
                {
                    if (action == ContentDialogResult.Secondary) OpenDirectory(Config.InstallDir);
                    Close();
                    return;
                }
                try { await Task.Run(Recovery.Restore); }
                catch (Exception ex) { await Error(ex); Close(); return; }
            }
            Config.EnsureDirs();
            NameMap.EnsureFile();
            ready = true;
            Navigation.SelectedItem = HasGame ? ImportTab : SettingsTab;
            if (!HasGame)
            {
                SettingTabs.SelectedIndex = 1;
                Status.Text = T("请选择 War Thunder 游戏目录", "Choose the War Thunder game folder");
            }
            if (Config.AutoCheckUpdate)
            {
                UpdateService.CheckAsync(true, result => DispatcherQueue.TryEnqueue(() =>
                {
                    if (result.State != UpdateState.NewVersion || !UpdateService.ShouldNotify(result.PublishedAt)) return;
                    Status.Text = T("有新版本  ", "Update available  ") + result.VersionText;
                    UpdateService.MarkNotified(result.PublishedAt);
                }));
            }
        }

        private void Labels()
        {
            Title = Brand.Text = T("战雷涂装管理器", "WTSkinManager");
            Version.Text = "v" + AppInfo.VersionText + "  ·  WinUI 3";
            ImportTab.Content = ImportTitle.Text = T("导入涂装", "Import skins");
            SkinTab.Content = SkinTitle.Text = T("涂装管理", "Manage skins");
            VoiceTab.Content = VoiceTitle.Text = T("语音包", "Voice packs");
            SettingsTab.Content = SettingsTitle.Text = T("设置", "Settings");
            DropTitle.Text = T("将涂装拖到这里", "Drop skins here");
            DropHint.Text = T("支持 ZIP 压缩包和已解压的文件夹", "ZIP archives and extracted folders");
            ChooseFile.Content = T("选择文件", "Choose files");
            ChooseFolder.Content = T("选择文件夹", "Choose folder");
            QueueTitle.Text = T("待导入涂装", "Import queue");
            QueueEmpty.Text = T("添加涂装后，可在这里核对载具和大小", "Add skins to review vehicles and file sizes");
            ClearQueue.Content = T("清空列表", "Clear");
            OpenUserSkins.Content = T("打开 UserSkins", "Open UserSkins");
            AssignUnit.Content = T("指定载具", "Assign vehicle");
            RefreshFolders.Content = T("刷新文件夹", "Refresh folders");
            Search.PlaceholderText = T("搜索载具或涂装", "Search vehicles or skins");
            RefreshSkins.Content = RefreshVoices.Content = T("刷新", "Refresh");
            OpenSkin.Content = T("打开文件夹", "Open folder");
            BackupSkin.Content = T("备份", "Back up");
            DeleteSkin.Content = T("删除", "Delete");
            ImportVoices.Content = T("导入语音包", "Import voices");
            EnableVoice.Content = T("开启自定义语音包", "Enable custom voices");
            SetupSettings();
            Status.Text = HasGame ? Config.GameDir : T("尚未选择游戏目录", "Game folder not configured");
            UpdateQueue();
        }

        private async void Navigate(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (!ready || args.SelectedItem is not NavigationViewItem selected) return;
            ImportPage.Visibility = selected == ImportTab ? Visibility.Visible : Visibility.Collapsed;
            SkinPage.Visibility = selected == SkinTab ? Visibility.Visible : Visibility.Collapsed;
            VoicePage.Visibility = selected == VoiceTab ? Visibility.Visible : Visibility.Collapsed;
            SettingsPage.Visibility = selected == SettingsTab ? Visibility.Visible : Visibility.Collapsed;
            if (selected == SettingsTab)
            {
                ShowSettings();
                return;
            }
            if (!HasGame) { Navigation.SelectedItem = SettingsTab; SettingTabs.SelectedIndex = 1; return; }
            if (Ui.Animations)
            {
                var page = selected == ImportTab ? ImportPage : selected == SkinTab ? SkinPage : VoicePage;
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(page);
                var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
                fade.InsertKeyFrame(0, 0.72f);
                fade.InsertKeyFrame(1, 1);
                fade.Duration = TimeSpan.FromMilliseconds(140);
                visual.StartAnimation("Opacity", fade);
            }
            try
            {
                if (selected == SkinTab) await ScanSkins();
                if (selected == VoiceTab) await ScanVoices(true);
            }
            catch (Exception ex) { await Error(ex); }
        }

        private Task<ContentDialogResult> Dialog(string title, object body, string apply = "", string alternate = "")
        {
            var dialog = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, Title = title, Content = body is string str ?
                    new TextBlock { Text = str, TextWrapping = TextWrapping.Wrap } : body,
                PrimaryButtonText = apply, SecondaryButtonText = alternate,
                CloseButtonText = apply.Length == 0 ? T("确定", "OK") : T("取消", "Cancel"),
                DefaultButton = ContentDialogButton.Close
            };
            return dialog.ShowAsync().AsTask();
        }

        private Task Error(Exception ex) => Dialog(T("操作失败", "Operation failed"), ex.Message);
        private static void OpenDirectory(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

        private async Task<string[]> PickFiles(params string[] types)
        {
            var picker = new FileOpenPicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
            foreach (var type in types) picker.FileTypeFilter.Add(type);
            return (await picker.PickMultipleFilesAsync()).Select(f => f.Path).ToArray();
        }

        private async Task<string> PickFolder()
        {
            var picker = new FolderPicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            return (await picker.PickSingleFolderAsync())?.Path;
        }

        private void DragFiles(object sender, DragEventArgs e)
        {
            if (!busy && e.DataView.Contains(StandardDataFormats.StorageItems)) e.AcceptedOperation = DataPackageOperation.Copy;
        }

        private async void DropFiles(object sender, DragEventArgs e)
        {
            if (busy || !e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            var paths = (await e.DataView.GetStorageItemsAsync()).Select(f => f.Path).ToArray();
            if (ReferenceEquals(sender, VoicePage)) await AddVoices(paths);
            else await AddSkins(paths);
        }

        private async void ChooseGame(object sender, RoutedEventArgs e)
        {
            string path = await PickFolder();
            if (path != null) await SetGame(path);
        }

        private async Task SetGame(string path)
        {
            if (!Config.GameDirLooksValid(path))
            {
                await Dialog(T("游戏目录", "Game folder"), T("请选择包含 UserSkins 和 config.blk 的游戏目录。", "Choose a game folder containing UserSkins and config.blk."));
                return;
            }
            if (Recovery.Pending) { await Dialog(T("游戏目录", "Game folder"), T("请先重启并恢复未完成的操作。", "Restart and recover the unfinished operation first.")); return; }
            Config.GameDir = path;
            Config.Save();
            Labels();
            Navigation.SelectedItem = ImportTab;
        }

        private void ResetVoicePrompt(object sender, RoutedEventArgs e)
        {
            Config.VoicePromptedFor = "";
            Config.Save();
            Status.Text = T("下次打开语音包页面时重新检测", "Voice settings will be checked again on next visit");
        }

        private async void CheckUpdates(object sender, RoutedEventArgs e)
        {
            if (busy) return;
            var button = (Button)sender;
            button.IsEnabled = false;
            busy = true;
            try
            {
                Status.Text = T("正在检查更新…", "Checking for updates…");
                var check = new TaskCompletionSource<UpdateCheckResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                UpdateService.CheckAsync(false, result => check.TrySetResult(result));
                var update = await check.Task;
                if (update.Failure != UpdateFailure.None || update.State == UpdateState.Failed)
                {
                    string message = update.Failure == UpdateFailure.RateLimit
                        ? T("GitHub 请求次数已达上限，请稍后重试。", "GitHub rate limit reached. Please try again later.")
                        : update.Failure == UpdateFailure.Network
                            ? T("无法连接 GitHub，请检查网络后重试。", "Cannot reach GitHub. Check your connection and retry.")
                            : T("无法读取发布信息，请稍后重试。", "Could not read release information. Please try again later.");
                    await Dialog(T("检查更新失败", "Update check failed"), message);
                    return;
                }
                if (update.State != UpdateState.NewVersion)
                {
                    await Dialog(button.Content.ToString(), ReleaseDates.Baseline() == DateTime.MinValue
                        ? T("无法确定当前版本的发布日期，请到发布页核对版本。",
                            "The current release date is unknown. Check the releases page.")
                        : T("已是最新版本", "Up to date"));
                    return;
                }
                if (!UpdateUrls.IsAllowed(update.DownloadUrl) || !update.DownloadUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    if (await Dialog(T("有新版本", "Update available"), update.VersionText, T("查看发布页", "View release")) == ContentDialogResult.Primary)
                        UpdateService.OpenUrl(update.ReleaseUrl);
                    return;
                }
                if (await Dialog(T("有新版本", "Update available"), update.VersionText + "\n" + update.DateText,
                    T("下载更新", "Download update")) != ContentDialogResult.Primary) return;

                var done = new TaskCompletionSource<DownloadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                var downloader = new UpdateDownloader(update.Latest.ToDisplay(), update.DownloadUrl, update.Sha256,
                    update.Sha256Url, update.DownloadSize, progress => DispatcherQueue.TryEnqueue(() =>
                        Status.Text = T("正在下载更新  ", "Downloading update  ") + Util.HumanSize(progress.Received)),
                    result => done.TrySetResult(result), update.PublishedAt);
                downloader.Start();
                var download = await done.Task;
                if (!download.Ok) throw new IOException(download.Error);
                if (await Dialog(T("更新已下载并校验", "Update downloaded and verified"),
                    T("安装时会关闭当前窗口。", "The current window will close for installation."),
                    T("启动安装程序", "Start setup")) != ContentDialogResult.Primary) return;
                if (!string.Equals(UpdateDownloader.HashFile(download.ExePath), download.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(T("安装包校验失败", "Installer verification failed"));
                var guard = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "SetupGuard.exe"))
                {
                    UseShellExecute = false
                };
                guard.ArgumentList.Add("launch");
                guard.ArgumentList.Add(Path.TrimEndingDirectorySeparator(App.ProgramFolder));
                guard.ArgumentList.Add(download.ExePath);
                guard.ArgumentList.Add(download.Sha256);
                using var helper = Process.Start(guard);
                if (helper == null) throw new IOException(T("无法启动更新助手。", "Cannot start the update helper."));
                busy = false;
                Close();
            }
            catch (Exception ex) { await Error(ex); }
            finally
            {
                busy = false;
                button.IsEnabled = true;
                Status.Text = Config.GameDir;
            }
        }
    }
}
