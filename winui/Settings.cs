using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace WtSkin.WinUI
{
    public sealed partial class MainWindow
    {
        private bool buildingSettings;
        private TextBlock iconStatus;
        private TextBlock certificateStatus;

        private static Windows.UI.Color ColorOf(System.Drawing.Color color) =>
            Windows.UI.Color.FromArgb(color.A, color.R, color.G, color.B);

        private void ApplyAppearance()
        {
            var theme = Palettes.All[Config.ThemeIndex];
            Root.RequestedTheme = theme.Dark ? ElementTheme.Dark : ElementTheme.Light;
            var background = ColorOf(theme.Bg);
            Viewport.Background = Root.Background = new SolidColorBrush(background);
            var titleBar = AppWindow.TitleBar;
            titleBar.ButtonBackgroundColor = titleBar.ButtonInactiveBackgroundColor = background;
            titleBar.ButtonForegroundColor = titleBar.ButtonHoverForegroundColor =
                titleBar.ButtonPressedForegroundColor = ColorOf(theme.Text);
            titleBar.ButtonInactiveForegroundColor = ColorOf(theme.TextDim);
            titleBar.ButtonHoverBackgroundColor = ColorOf(theme.PanelHover);
            titleBar.ButtonPressedBackgroundColor = ColorOf(theme.PanelActive);
            void Set(string name, System.Drawing.Color color) =>
                ((SolidColorBrush)Root.Resources[name]).Color = ColorOf(color);
            Set("Panel", theme.CardBg);
            Set("Band", theme.PanelActive);
            Set("Muted", theme.TextDim);
            Set("Gold", theme.Accent);
            Set("OnGold", theme.OnAccent);
            Set("Stroke", theme.Line);
            Set("Danger", theme.Bad);
            Ui.RefreshMotion();
            ApplyZoom();
        }

        private void ViewportChanged(object sender, SizeChangedEventArgs args) => ApplyZoom();

        private void ApplyZoom()
        {
            if (ZoomTransform == null || Viewport.ActualWidth <= 0 || Viewport.ActualHeight <= 0) return;
            double scale = Config.ZoomPercent / 100.0;
            ZoomTransform.ScaleX = ZoomTransform.ScaleY = scale;
            Root.Width = Viewport.ActualWidth / scale;
            Root.Height = Viewport.ActualHeight / scale;
        }

        private void SetupSettings()
        {
            int page = Math.Max(0, SettingTabs.SelectedIndex);
            buildingSettings = true;
            SettingTabs.ItemsSource = new[]
            {
                T("界面设置", "Appearance"), T("使用偏好", "Preferences"),
                T("发布者签名", "Publisher"), T("更新与日志", "Updates and logs"),
                T("涂装包下载", "Icon packs"), T("关于", "About")
            };
            SettingTabs.SelectedIndex = page;
            buildingSettings = false;
            ShowSettings();
        }

        private void SelectSettings(object sender, SelectionChangedEventArgs args)
        {
            if (!buildingSettings && SettingTabs.SelectedIndex >= 0) ShowSettings();
        }

        private void ShowSettings()
        {
            SettingBody.Children.Clear();
            SettingsScroll.ChangeView(null, 0, null, true);
            switch (SettingTabs.SelectedIndex)
            {
                case 0: AppearanceSettings(); break;
                case 1: PreferenceSettings(); break;
                case 2: CertificateSettings(); break;
                case 3: UpdateSettings(); break;
                case 4: IconSettings(); break;
                case 5: AboutSettings(); break;
            }
        }

        private StackPanel Section(string title)
        {
            var panel = new StackPanel
            {
                Background = (Brush)Root.Resources["Panel"], Spacing = 14,
                Padding = new Thickness(20), CornerRadius = new CornerRadius(12)
            };
            panel.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            SettingBody.Children.Add(panel);
            return panel;
        }

        private TextBlock Note(string text) => new TextBlock
        {
            Text = text, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Root.Resources["Muted"]
        };

        private static Button ActionButton(string label, RoutedEventHandler click)
        {
            var button = new Button { Content = label };
            button.Click += click;
            return button;
        }

        private static void Actions(StackPanel panel, params UIElement[] buttons)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            foreach (var button in buttons) row.Children.Add(button);
            panel.Children.Add(row);
        }

        private static void Toggle(StackPanel panel, string text, bool value, Action<bool> change)
        {
            var toggle = new ToggleSwitch { Header = text, IsOn = value };
            toggle.Toggled += (_, _) => { change(toggle.IsOn); Config.Save(); };
            panel.Children.Add(toggle);
        }

        private static void Choice(StackPanel panel, string title, string[] options, int selected, Action<int> change)
        {
            var combo = new ComboBox { Header = title, ItemsSource = options, SelectedIndex = selected, MinWidth = 200 };
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedIndex < 0) return;
                change(combo.SelectedIndex);
                Config.Save();
            };
            panel.Children.Add(combo);
        }

        private void AppearanceSettings()
        {
            var panel = Section(T("界面设置", "Appearance"));
            Choice(panel, T("主题", "Theme"), new[]
            {
                T("暗夜琥珀", "Amber Night"), T("军绿战术", "Military Green"),
                T("冷蓝夜航", "Cold Blue"), T("纸白", "Paper White")
            }, Config.ThemeIndex, index => { Config.ThemeIndex = index; ApplyAppearance(); });
            var zoom = new Slider
            {
                Header = T("界面缩放", "UI zoom") + "  " + Config.ZoomPercent + "%",
                Minimum = 75, Maximum = 150, StepFrequency = 5, Value = Config.ZoomPercent,
                MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left, Width = 300
            };
            zoom.ValueChanged += (_, _) =>
            {
                Config.ZoomPercent = (int)zoom.Value;
                zoom.Header = T("界面缩放", "UI zoom") + "  " + Config.ZoomPercent + "%";
                ApplyZoom();
                Config.Save();
            };
            panel.Children.Add(zoom);
            Toggle(panel, T("界面动画", "UI animations"), Config.Animations, _ => { Config.Animations = _; Ui.RefreshMotion(); });
            Choice(panel, T("语言", "Language"), new[] { "中文", "English" }, Lang.English ? 1 : 0, index =>
            {
                Config.Language = index == 1 ? "en" : "zh";
                Labels();
            });
            var voice = Section(T("语音包", "Voice packs"));
            Toggle(voice, T("打开语音包页面时检测 config.blk", "Check config.blk when opening voice packs"),
                Config.CheckVoiceConfig, value => Config.CheckVoiceConfig = value);
            voice.Children.Add(ActionButton(T("重置语音包提示", "Reset voice prompt"), ResetVoicePrompt));
        }

        private void PreferenceSettings()
        {
            var game = Section(T("游戏目录", "Game folder"));
            game.Children.Add(Note(HasGame ? Config.GameDir : T("尚未选择", "Not configured")));
            Actions(game, ActionButton(T("选择游戏目录", "Choose game folder"), ChooseGame),
                ActionButton(T("自动检测", "Auto-detect"), async (_, _) =>
                {
                    string folder = await Task.Run(GameLocator.FindBest);
                    if (string.IsNullOrEmpty(folder)) await Dialog(T("自动检测", "Auto-detect"), T("请手动选择游戏目录", "Choose the game folder manually"));
                    else if (await Dialog(T("使用此游戏目录？", "Use this game folder?"), folder, T("使用", "Use")) == ContentDialogResult.Primary)
                        await SetGame(folder);
                }));
            var imports = Section(T("导入", "Import"));
            Toggle(imports, T("导入前备份旧文件夹", "Back up before overwriting"), Config.Backup, value => Config.Backup = value);
            imports.Children.Add(Note(T("关闭后只能改名或跳过同名涂装。", "When off, matching skins can only be renamed or skipped.")));
            var keep = new NumberBox { Header = T("保留最近的自动备份份数", "Automatic backups to keep"),
                Value = Config.KeepBackups, Minimum = 1, Maximum = 50, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                HorizontalAlignment = HorizontalAlignment.Left, Width = 240 };
            keep.ValueChanged += (_, args) =>
            {
                if (!double.IsFinite(args.NewValue)) { keep.Value = Config.KeepBackups; return; }
                Config.KeepBackups = Math.Clamp((int)Math.Round(args.NewValue), 1, 50);
                keep.Value = Config.KeepBackups;
                Config.Save();
            };
            imports.Children.Add(keep);
            Choice(imports, T("缺少涂装目录时", "Missing skin folders"), new[]
            {
                T("每次询问", "Ask every time"), T("自动创建", "Create automatically"), T("关闭", "Do not create")
            }, Config.MissingFolderPolicy, index => Config.MissingFolderPolicy = index);
            var folders = Section(T("程序数据目录", "App data folder"));
            folders.Children.Add(Note(Config.InstallDir));
            Actions(folders, ActionButton(T("打开程序目录", "Program folder"), (_, _) => OpenDirectory(App.ProgramFolder)),
                ActionButton(T("备份", "Backups"), (_, _) => OpenDirectory(Config.BackupDir)),
                ActionButton(T("查看导入日志", "Import logs"), (_, _) => OpenDirectory(Config.LogDir)));
            folders.Children.Add(ActionButton(T("历史版本", "Version history"), ShowHistory));
        }

        private void CertificateSettings()
        {
            var panel = Section(T("发布者签名", "Publisher signature"));
            certificateStatus = Note("");
            panel.Children.Add(certificateStatus);
            panel.Children.Add(Note(T("只管理当前用户的受信任发布者证书。安装证书不会给未签名的程序添加数字签名。",
                "This manages your Trusted Publishers store. Installing a certificate does not sign an unsigned app.")));
            panel.Children.Add(Note(PublisherCert.ExpectedSubject + "\nSHA-256  " + PublisherCert.ExpectedSha256));
            Actions(panel, ActionButton(T("补装发布者证书", "Install certificate"), (_, _) => ChangeCertificate(true)),
                ActionButton(T("移除发布者证书", "Remove certificate"), (_, _) => ChangeCertificate(false)));
            RefreshCertificate();
        }

        private void RefreshCertificate()
        {
            certificateStatus.Text = PublisherCert.IsInstalled() ? T("已安装", "Installed") : T("未安装", "Not installed");
        }

        private async void ChangeCertificate(bool install)
        {
            var title = install ? T("信任此发布者？", "Trust this publisher?") : T("移除此发布者证书？", "Remove publisher certificate?");
            if (await Dialog(title, PublisherCert.ExpectedSubject + "\n" + PublisherCert.ExpectedSha256,
                install ? T("安装", "Install") : T("移除", "Remove")) != ContentDialogResult.Primary) return;
            var result = install ? PublisherCert.InstallPackage() : PublisherCert.Remove();
            RefreshCertificate();
            await Dialog(title, result.Message + "\n" + result.Detail);
        }

        private void UpdateSettings()
        {
            var panel = Section(T("更新与日志", "Updates and logs"));
            Toggle(panel, T("启动时自动检查更新", "Check for updates at startup"), Config.AutoCheckUpdate, value => Config.AutoCheckUpdate = value);
            var UpdateButton = ActionButton(T("检查更新", "Check for updates"), CheckUpdates);
            Actions(panel, UpdateButton, new HyperlinkButton { Content = T("查看发布页", "Releases"), NavigateUri = new Uri(Config.ReleasesPage) });
            var cache = UpdateService.ReadCache();
            if (cache != null) panel.Children.Add(Note(T("上次检查  ", "Last checked  ") + UpdateService.FormatTime(cache.LastCheck)));
            var log = Section(T("更新日志", "Update log"));
            foreach (var note in ReleaseLog.All.Take(3)) log.Children.Add(Note(FormatNote(note)));
            log.Children.Add(ActionButton(T("加载更早的版本", "Older versions"), ShowHistory));
        }

        private static string FormatNote(ReleaseNote note) =>
            "v" + note.VersionText + "  ·  " + note.Date + "\n" +
            string.Join("\n", note.Added.Concat(note.Fixed).Concat(note.Improved).Concat(note.Removed).Concat(note.DataChanges));

        private async void ShowHistory(object sender, RoutedEventArgs e)
        {
            var notes = new StackPanel { Spacing = 18 };
            foreach (var item in ReleaseLog.All) notes.Children.Add(Note(FormatNote(item)));
            await Dialog(T("历史版本", "Version history"), new ScrollViewer { Content = notes, MaxHeight = 460 });
        }
        private void IconSettings()
        {
            var panel = Section(T("涂装包下载", "Icon pack download"));
            panel.Children.Add(Note(T("载具图标需要单独下载。解压后选择或拖入 vehicles.zip。", "Download the artwork separately and select or drop the extracted vehicles.zip.")));
            var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var downloads = new (string, string)[]
            {
                (T("百度网盘", "Baidu Pan"), "https://pan.baidu.com/s/1DMcRFAl16eaxmwVnKb-lEA?pwd=bedy"),
                (T("夸克网盘", "Quark"), "https://pan.quark.cn/s/dad0fa59501a"),
                (T("123 云盘", "123 Pan"), "https://1816316610.share.123pan.cn/123pan/mqhqVv-QiRG3?pwd=ilAq#"),
                (T("谷歌云盘", "Google Drive"), "https://drive.google.com/file/d/1Xgo_oAew1j6c37l1pP0UnnIR8sXJ6fiU/view?usp=sharing")
            };
            foreach (var (name, url) in downloads) links.Children.Add(new HyperlinkButton { Content = name, NavigateUri = new Uri(url) });
            panel.Children.Add(links);
            iconStatus = Note("");
            panel.Children.Add(iconStatus);
            var drop = new Border
            {
                AllowDrop = true, Background = (Brush)Root.Resources["Band"], CornerRadius = new CornerRadius(8),
                Padding = new Thickness(18), Child = Note(T("将 vehicles.zip 拖到这里", "Drop vehicles.zip here"))
            };
            drop.DragOver += DragFiles;
            drop.Drop += async (_, args) =>
            {
                if (!args.DataView.Contains(StandardDataFormats.StorageItems)) return;
                var paths = await args.DataView.GetStorageItemsAsync();
                if (paths.Count == 1) await SetIconPack(paths[0].Path);
            };
            panel.Children.Add(drop);
            Actions(panel, ActionButton(T("导入图标包", "Import icons"), async (_, _) =>
            {
                var paths = await PickFiles(".zip");
                if (paths.Length > 0) await SetIconPack(paths[0]);
            }), ActionButton(T("删除图标包", "Remove icons"), async (_, _) => await SetIconPack(null)),
                ActionButton(T("打开程序目录", "Program folder"), (_, _) => OpenDirectory(App.ProgramFolder)));
            RefreshIconStatus();
        }

        private static string IconPath => Path.Combine(App.Installed ? Config.InstallDir : Config.ExeDir, "vehicles.zip");

        private void RefreshIconStatus()
        {
            iconStatus.Text = File.Exists(IconPath) ? IconPath : T("暂无图标包，卡片将显示占位图。", "No icon pack installed. Cards use placeholders.");
        }

        private async Task SetIconPack(string source)
        {
            if (busy) return;
            string target = IconPath;
            bool exists = File.Exists(target);
            if (source == null && !exists) return;
            if (source != null && string.Equals(Path.GetFullPath(source), target, StringComparison.OrdinalIgnoreCase)) return;
            if (exists && await Dialog(source == null ? T("删除图标包？", "Remove icon pack?") : T("替换图标包？", "Replace icon pack?"),
                target, source == null ? T("删除", "Remove") : T("替换", "Replace")) != ContentDialogResult.Primary) return;
            busy = true;
            string temp = target + "." + Guid.NewGuid().ToString("N");
            await thumbnailGate.WaitAsync();
            try
            {
                VehicleIcons.CloseCache();
                await Task.Run(() =>
                {
                    if (source == null) { File.Delete(target); return; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(source, temp);
                    using (var zip = ZipFile.OpenRead(temp))
                    {
                        if (zip.GetEntry("manifest.json") == null || !zip.Entries.Any(e => e.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
                            throw new InvalidDataException(T("缺少图标或清单文件。", "The archive has no icons or manifest."));
                    }
                    if (exists) File.Replace(temp, target, target + ".bak");
                    else File.Move(temp, target);
                });
                RefreshIconStatus();
                ShowVehicles();
            }
            catch (Exception ex) { await Error(ex); }
            finally
            {
                thumbnailGate.Release();
                busy = false;
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private void AboutSettings()
        {
            var panel = Section(Title + "  ·  " + Version.Text);
            panel.Children.Add(Note(T("War Thunder 自定义涂装管理工具。个人开发，与 Gaijin Entertainment 无关联。",
                "A community tool for War Thunder skins. Independently developed and not affiliated with Gaijin Entertainment.")));
            Actions(panel, new HyperlinkButton { Content = "GitHub", NavigateUri = new Uri(Config.RepoUrl) },
                new HyperlinkButton { Content = T("问题反馈", "Issues"), NavigateUri = new Uri(Config.RepoUrl + "/issues") },
                new HyperlinkButton { Content = T("开源协议", "License"), NavigateUri = new Uri(Config.RepoUrl + "/blob/main/LICENSE") });
            var support = Section(T("赞助", "Support"));
            var codes = new Grid { ColumnSpacing = 16, RowSpacing = 16 };
            codes.ColumnDefinitions.Add(new ColumnDefinition());
            codes.ColumnDefinitions.Add(new ColumnDefinition());
            codes.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            codes.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            support.Children.Add(codes);
            foreach (var (name, path) in new[] { (T("支付宝", "Alipay"), "alipay.jpg"), (T("微信", "WeChat"), "wechat.png") })
            {
                var tile = new StackPanel { Spacing = 8, MaxWidth = 300 };
                tile.Children.Add(new TextBlock { Text = name, HorizontalAlignment = HorizontalAlignment.Center });
                var image = new Image
                {
                    Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/" + path)),
                    Stretch = Stretch.Uniform, MaxHeight = 350
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(image, name);
                tile.Children.Add(image);
                Grid.SetColumn(tile, codes.Children.Count);
                codes.Children.Add(tile);
            }
            var second = (FrameworkElement)codes.Children[1];
            codes.SizeChanged += (_, args) =>
            {
                bool stack = args.NewSize.Width < 400;
                codes.ColumnDefinitions[1].Width = stack ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
                codes.ColumnSpacing = stack ? 0 : 16;
                Grid.SetRow(second, stack ? 1 : 0);
                Grid.SetColumn(second, stack ? 0 : 1);
            };
        }
    }
}
