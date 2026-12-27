using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace WtSkin.WinUI
{
    public sealed partial class MainWindow
    {
        private VoiceLibrary library;
        private List<VoicePack> packs = new();
        private readonly ObservableCollection<Card> displayed = new();
        private int voiceScan;
        private string voiceGame;
        private bool filtering;

        private sealed class Card
        {
            public VoicePack Pack { get; set; }
            public string Title => Pack.DisplayName;
            public string Detail => Util.HumanSize(Pack.Size) + "  ·  " + Pack.Files.Count + T(" 个文件", " files");
            public string Description => Pack.DisplayDescription.Length == 0 ? T("暂无简介", "No description") : Pack.DisplayDescription;
            public string Placeholder => T("暂无图片", "No image");
            public string Status => Pack.Enabled ? T("已启用", "Enabled") : T("已禁用", "Disabled");
            public string SourceText => T("来源未知", "Unknown source");
            public Visibility Unknown => Pack.Unknown ? Visibility.Visible : Visibility.Collapsed;
            public double Opacity => Pack.Enabled ? 1 : 0.65;
            public string ToggleText => Pack.Enabled ? T("禁用", "Disable") : T("启用", "Enable");
            public string FolderText => T("打开文件夹", "Open folder");
            public string InfoText => T("更改信息", "Edit info");
            public string DeleteText => T("删除", "Delete");
            public string FetchText => T("重新抓取", "Refetch");
            public bool HasLink => Pack.Link.Length != 0;
            private static Palette Theme => Palettes.All[Config.ThemeIndex];
            public Brush StatusBrush => new SolidColorBrush(ColorOf(Pack.Enabled ? Theme.Good : Theme.TextDim));
            public Brush ToggleBrush => new SolidColorBrush(ColorOf(Pack.Enabled ? Theme.Text : Theme.Accent));
            public string Path { get; init; }
            public BitmapImage Cover => Path.Length == 0 ? null : new BitmapImage(new Uri(Path)) { DecodePixelWidth = 600 };
        }

        private async void RefreshVoiceList(object sender, RoutedEventArgs e)
        {
            try { await ScanVoices(true); }
            catch (Exception ex) { await Error(ex); }
        }

        private async Task ScanVoices(bool reset = false)
        {
            int request = ++voiceScan;
            string game = Config.GameDir;
            var store = new VoiceLibrary(game);
            var result = await Task.Run(store.Scan);
            if (request != voiceScan || game != Config.GameDir) return;
            library = store;
            packs = result;
            filtering = true;
            int selected = reset ? 0 : Math.Max(0, VoiceFilter.SelectedIndex);
            VoiceFilter.Items.Clear();
            VoiceFilter.Items.Add(T("全部 ", "All ") + packs.Count);
            VoiceFilter.Items.Add(T("已禁用 ", "Disabled ") + packs.Count(p => !p.Enabled));
            VoiceFilter.SelectedIndex = selected;
            filtering = false;
            ShowCards();
            if (reset && Config.CheckVoiceConfig)
            {
                var config = VoiceConfig.Read(game);
                VoiceStatus.Text = config.Enabled ? T("自定义语音包已开启", "Custom voices enabled") :
                    T("游戏内未开启语音模组", "Custom voices are off in game");
                EnableVoice.Visibility = config.Enabled ? Visibility.Collapsed : Visibility.Visible;
                if (!config.Enabled && Config.VoicePromptedFor != game)
                {
                    Config.VoicePromptedFor = game;
                    Config.Save();
                    await EnableConfig(config);
                }
            }
            else if (!Config.CheckVoiceConfig)
            {
                EnableVoice.Visibility = Visibility.Collapsed;
                VoiceStatus.Text = "";
            }
            voiceGame = game;
        }

        private async void EnableVoiceConfig(object sender, RoutedEventArgs e)
        {
            try { await EnableConfig(VoiceConfig.Read(Config.GameDir)); }
            catch (Exception ex) { await Error(ex); }
        }

        private async Task EnableConfig(VoiceConfig config)
        {
            if (await Dialog(T("自定义语音包尚未开启", "Custom voices are off"),
                VoiceFiles.ConfigPath(Config.GameDir) + "\n\n" + string.Join("\n", config.Missing),
                T("备份并修改", "Back up and enable")) != ContentDialogResult.Primary) return;
            string backup = config.Enable(Config.GameDir);
            VoiceStatus.Text = T("自定义语音包已开启", "Custom voices enabled");
            EnableVoice.Visibility = Visibility.Collapsed;
            Status.Text = backup ?? VoiceStatus.Text;
        }

        private void FilterChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ready && !filtering) ShowCards();
        }

        private void ResizeCards(object sender, RoutedEventArgs e)
        {
            if (e is SizeChangedEventArgs size && size.NewSize.Width == size.PreviousSize.Width) return;
            QueueGridSize(VoiceCards);
        }

        private void ShowCards()
        {
            if (library == null) return;
            var cards = packs.Where(p => VoiceFilter.SelectedIndex != 1 || !p.Enabled).ToArray();
            if (VoiceCards.ItemsSource == null) VoiceCards.ItemsSource = displayed;
            for (int i = 0; i < cards.Length; i++)
            {
                var pack = cards[i];
                var card = new Card { Pack = pack, Path = library.CoverPath(pack) };
                if (i >= displayed.Count) displayed.Add(card);
                else
                {
                    var old = displayed[i];
                    if (old.Pack.Id != pack.Id || old.Path != card.Path ||
                        old.Title != card.Title || old.Detail != card.Detail || old.Status != card.Status ||
                        old.Description != card.Description || old.Pack.Link != pack.Link || old.Pack.Ambiguous != pack.Ambiguous)
                        displayed[i] = card;
                    else old.Pack = pack;
                }
            }
            while (displayed.Count > cards.Length) displayed.RemoveAt(displayed.Count - 1);
            VoiceEmpty.Text = VoiceFilter.SelectedIndex == 1 ? T("没有已禁用的语音包", "No disabled packs") :
                T("拖入 ZIP 或 .bank 文件，或选择「导入语音包」", "Drop ZIP or .bank files, or choose Import voices");
            VoiceEmpty.Visibility = cards.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static VoicePack PackOf(object sender) => ((Card)((Button)sender).DataContext).Pack;

        private async void PickVoices(object sender, RoutedEventArgs e) => await AddVoices(await PickFiles(".zip", ".bank"));

        private async Task AddVoices(string[] paths)
        {
            if (busy || paths.Length == 0) return;
            busy = true;
            try
            {
                using var plan = await Task.Run(() => new VoiceImport(Config.GameDir, paths));
                var choice = VoiceConflict.Skip;
                if (plan.Conflicts > 0)
                {
                    var answer = await Dialog(T("同名语音文件", "Existing voice files"),
                        T("发现同名文件。覆盖前将备份旧文件。", "Existing files are backed up before replacement.") + "\n" + plan.Conflicts,
                        T("跳过", "Skip"), T("覆盖", "Overwrite"));
                    if (answer == ContentDialogResult.None) return;
                    choice = answer == ContentDialogResult.Primary ? VoiceConflict.Skip : VoiceConflict.Overwrite;
                }
                await Task.Run(() => plan.Install(choice));
                await ScanVoices();
                Status.Text = T("已导入 ", "Imported ") + plan.Imported + T("  ·  已跳过 ", "  ·  Skipped ") + plan.Skipped +
                    (plan.HasDisabled ? T("  ·  保持禁用", "  ·  Remains disabled") : "");
            }
            catch (Exception ex) { await Error(ex); }
            finally { busy = false; }
        }

        private void OpenVoice(object sender, RoutedEventArgs e) => OpenDirectory(library.Folder(PackOf(sender)));

        private async void ToggleVoice(object sender, RoutedEventArgs e)
        {
            if (busy) return;
            var pack = PackOf(sender);
            if (pack.Enabled && await Dialog(T("禁用语音包？", "Disable voice pack?"), pack.DisplayName + "\n" +
                T("文件会移到禁用区，下次启动游戏时生效。", "Files move to disabled storage. Takes effect next launch."),
                T("禁用", "Disable")) != ContentDialogResult.Primary) return;
            busy = true;
            try
            {
                await Task.Run(() => library.Toggle(pack));
                await ScanVoices();
                Status.Text = T("下次启动游戏时生效", "Takes effect next launch");
            }
            catch (Exception ex) { await Error(ex); }
            finally { busy = false; }
        }

        private async void DeleteVoice(object sender, RoutedEventArgs e)
        {
            if (busy) return;
            var pack = PackOf(sender);
            if (await Dialog(T("备份并删除语音包？", "Back up and delete voice pack?"), pack.DisplayName,
                T("删除", "Delete")) != ContentDialogResult.Primary) return;
            busy = true;
            try
            {
                string backup = await Task.Run(() => library.Delete(pack));
                await ScanVoices();
                Status.Text = T("备份目录  ", "Backup folder  ") + backup;
            }
            catch (Exception ex) { await Error(ex); }
            finally { busy = false; }
        }

        private async void FetchVoice(object sender, RoutedEventArgs e)
        {
            var pack = PackOf(sender);
            try { await SavePreview(pack, pack.Link, true, null); }
            catch (Exception ex) { await Error(ex); }
        }

        private async Task SavePreview(VoicePack pack, string link, bool force, VoiceInfoChanges changes)
        {
            var store = library;
            string game = voiceGame;
            string revision = store.SaveInfo(pack.Id, link, force, changes);
            await ScanVoices();
            if (revision == null || string.IsNullOrWhiteSpace(link)) return;
            await Task.Run(() => store.Finish(revision, VoicePreview.Fetch(link, store.Cache, force)));
            if (game == Config.GameDir) await ScanVoices();
        }

        private async void EditVoice(object sender, RoutedEventArgs e)
        {
            var pack = PackOf(sender);
            var name = new TextBox { Header = T("显示名", "Display name"), Text = pack.DisplayName, MaxLength = 60 };
            var description = new TextBox { Header = T("简介", "Description"), Text = pack.DisplayDescription,
                MaxLength = 500, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 105 };
            var link = new TextBox { Header = T("来源链接", "Source link"), Text = pack.Link };
            var error = new TextBlock { Foreground = new SolidColorBrush(Colors.Orange), TextWrapping = TextWrapping.Wrap };
            var choose = new Button { Content = T("选择封面", "Choose cover") };
            var clear = new Button { Content = T("清除封面", "Clear cover") };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            actions.Children.Add(choose);
            actions.Children.Add(clear);
            var changes = new VoiceInfoChanges();
            choose.Click += async (_, _) =>
            {
                try
                {
                    var selected = await PickFiles(".png", ".jpg", ".jpeg", ".webp");
                    if (selected.Length == 0) return;
                    var cover = await Task.Run(() => VoiceCover.Select(selected[0]));
                    changes.Cover?.Dispose();
                    changes.Cover = cover;
                    changes.CoverChanged = true;
                    error.Text = Path.GetFileName(selected[0]);
                }
                catch (Exception ex) { error.Text = ex.Message; }
            };
            clear.Click += (_, _) =>
            {
                changes.Cover?.Dispose();
                changes.Cover = null;
                changes.CoverChanged = true;
                error.Text = T("暂无图片", "No image");
            };
            var content = new StackPanel { Spacing = 12 };
            foreach (var element in new UIElement[] { name, description, actions, link, error }) content.Children.Add(element);
            try
            {
                while (true)
                {
                    var answer = await Dialog(T("更改信息", "Edit info"), new ScrollViewer { Content = content, MaxHeight = 420 },
                        T("保存", "Save"), pack.HasManual ? T("恢复为自动", "Restore automatic") : "");
                    if (answer == ContentDialogResult.None)
                    {
                        bool dirty = changes.CoverChanged || name.Text != pack.DisplayName ||
                            description.Text != pack.DisplayDescription || link.Text != pack.Link;
                        if (!dirty || await Dialog(T("放弃未保存的更改？", "Discard unsaved changes?"),
                            pack.DisplayName, T("放弃更改", "Discard")) == ContentDialogResult.Primary) return;
                        continue;
                    }
                    if (!VoicePreview.TryLink(link.Text, out string normalized))
                    {
                        error.Text = VoicePreview.LinkError;
                        continue;
                    }
                    changes.Reset = answer == ContentDialogResult.Secondary;
                    if (changes.Reset) changes.CoverChanged = false;
                    else
                    {
                        if (name.Text != pack.DisplayName) changes.Name = name.Text.Trim();
                        if (description.Text != pack.DisplayDescription) changes.Description = description.Text;
                    }
                    await SavePreview(pack, normalized, false, changes);
                    return;
                }
            }
            catch (Exception ex) { await Error(ex); }
            finally { changes.Cover?.Dispose(); }
        }
    }
}
