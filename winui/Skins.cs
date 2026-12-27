using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WtSkin.WinUI
{
    public sealed partial class MainWindow
    {
        private readonly List<SkinPackage> queue = new();
        private CancellationTokenSource cancellation;
        private List<ManagerVehicleEntry> vehicles = new();
        private int skinScan;
        private readonly SemaphoreSlim thumbnailGate = new(1);

        private sealed class Row : System.ComponentModel.INotifyPropertyChanged
        {
            public string Title { get; init; }
            public string Detail { get; init; }
            public ManagerVehicleEntry Vehicle { get; init; }
            public ManagerSkinItem Skin { get; init; }
            public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
            public string CardBorder { get; private set; } = PaletteHex(false);
            private static string PaletteHex(bool selected)
            {
                var theme = Palettes.All[Config.ThemeIndex];
                var color = selected ? theme.Accent : theme.Line;
                return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            }
            public void SetSelected(bool selected)
            {
                CardBorder = PaletteHex(selected);
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(CardBorder)));
            }

            public string FullName => Vehicle?.Skin.FullName;
            public string Nation => Vehicle?.Skin.NationName;
            public string Count => Vehicle?.Items.Count + T(" 个涂装", " skins");
        }

        private void UpdateQueue()
        {
            Queue.ItemsSource = queue.Select(p => new Row
            {
                Title = Path.GetFileName(p.SourcePath),
                Detail = string.Join(" · ", p.Units.Select(u => u.Title)) + "  /  " + p.SizeText
            }).ToArray();
            QueueEmpty.Visibility = queue.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ClearQueue.IsEnabled = Install.IsEnabled = queue.Count != 0;
        }

        private async void PickSkins(object sender, RoutedEventArgs e) => await AddSkins(await PickFiles(".zip"));

        private async void PickSkinFolder(object sender, RoutedEventArgs e)
        {
            string path = await PickFolder();
            if (path != null) await AddSkins(new[] { path });
        }

        private async Task AddSkins(string[] files)
        {
            if (busy || files.Length == 0) return;
            busy = true;
            try
            {
                var errors = new List<string>();
                foreach (var file in files)
                {
                    if (queue.Any(p => string.Equals(p.SourcePath, file, StringComparison.OrdinalIgnoreCase))) continue;
                    var package = await Task.Run(() => SkinPackage.Analyze(file));
                    var validation = ImportValidation.Classify(package);
                    if (!package.Ready || validation.HasIllegal || package.Units.Count == 0)
                    {
                        errors.Add(Path.GetFileName(file) + "  " + (validation.HasIllegal ?
                            string.Join(", ", validation.Illegal) : package.Error.Length != 0 ? package.Error :
                            T("未识别载具", "Vehicle not identified")));
                    }
                    else queue.Add(package);
                }
                UpdateQueue();
                if (errors.Count != 0) await Dialog(T("无法加入列表", "Could not add"), string.Join("\n", errors));
            }
            catch (Exception ex) { await Error(ex); }
            finally { busy = false; }
        }

        private void Clear(object sender, RoutedEventArgs e)
        {
            if (busy) return;
            queue.Clear();
            UpdateQueue();
        }

        private async void InstallSkins(object sender, RoutedEventArgs e)
        {
            if (cancellation != null)
            {
                cancellation.Cancel();
                Install.IsEnabled = false;
                ImportProgress.Text = T("正在停止并恢复…", "Stopping and restoring…");
                return;
            }
            if (busy || !HasGame || queue.Count == 0) return;
            busy = true;
            try
            {
                var plan = Importer.Build(queue);
                if (plan.Missing.Count > 0)
                {
                    string missing = string.Join("\n", plan.Missing.Select(u => u.Title));
                    if (Config.MissingFolderPolicy == 2)
                    {
                        await Dialog(T("缺少载具目录，自动创建已关闭", "Missing folders, creation disabled"), missing);
                        return;
                    }
                    if (Config.MissingFolderPolicy == 0 && await Dialog(T("缺少载具目录", "Missing vehicle folders"),
                        missing, T("创建目录", "Create folders")) != ContentDialogResult.Primary) return;
                    var failures = TemplateFolders.CreateMany(plan.Missing).Where(f => f.Result == FolderCreateResult.Failed).ToArray();
                    if (failures.Length > 0) throw new IOException(string.Join("\n", failures.Select(f => f.Error)));
                    plan = Importer.Build(queue);
                }
                if (plan.Targets.Count == 0 || plan.Missing.Count > 0) return;
                var rows = new StackPanel { Spacing = 10 };
                var names = new List<TextBox>();
                foreach (var target in plan.Targets)
                {
                    var name = new TextBox { Header = target.Unit.Title, Text = target.SkinName };
                    rows.Children.Add(name);
                    names.Add(name);
                }
                var policy = new ComboBox { Header = T("同名涂装", "Name conflicts"), SelectedIndex = 0 };
                policy.Items.Add(T("自动改名", "Rename"));
                if (Config.Backup) policy.Items.Add(T("备份后覆盖", "Back up and overwrite"));
                policy.Items.Add(T("跳过", "Skip"));
                policy.SelectedIndex = 0;
                rows.Children.Add(policy);
                if (await Dialog(T("确认导入", "Confirm import"), new ScrollViewer { Content = rows, MaxHeight = 420 },
                    T("导入", "Import")) != ContentDialogResult.Primary) return;
                for (int i = 0; i < names.Count; i++)
                {
                    var target = plan.Targets[i];
                    target.SkinName = names[i].Text.Trim();
                    target.Policy = policy.SelectedIndex == 0 ? SkinConflictPolicy.Rename :
                        Config.Backup && policy.SelectedIndex == 1 ? SkinConflictPolicy.Overwrite : SkinConflictPolicy.Skip;
                    if (!Importer.TryTargetDir(target, out _)) throw new ArgumentException(T("涂装文件夹名无效", "Invalid skin folder name"));
                }
                Navigation.IsPaneVisible = false;
                ChooseFile.IsEnabled = ChooseFolder.IsEnabled = ClearQueue.IsEnabled = false;
                Install.Content = T("取消", "Cancel");
                Progress.Visibility = Visibility.Visible;
                cancellation = new CancellationTokenSource();
                var token = cancellation.Token;
                long last = 0;
                var result = await Task.Run(() => Importer.Execute(plan, (done, total, name) =>
                {
                    long now = Environment.TickCount64;
                    if (now - last < 50 && done != total && !token.IsCancellationRequested) return;
                    last = now;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        Progress.Value = total == 0 ? 0 : Math.Min(100, done * 100.0 / total);
                        ImportProgress.Text = name + "  ·  " + Util.HumanSize(done);
                    });
                }, () => token.IsCancellationRequested));
                foreach (var target in result.DoneTargets)
                    ImportHistory.Record(target.Package.Fingerprint, target.Unit.UnitId, target.TargetDir);
                queue.RemoveAll(p => plan.Targets.Where(t => t.Package == p).All(t => result.DoneTargets.Contains(t)));
                string summary = T("已导入 ", "Imported ") + result.Done.Count + "  ·  " +
                    T("已跳过 ", "Skipped ") + result.Skipped.Count + "  ·  " + T("失败 ", "Failed ") + result.Failed.Count;
                await Dialog(T("导入结果", "Import results"), summary + "\n" + string.Join("\n", result.Failed));
            }
            catch (Exception ex) { await Error(ex); }
            finally
            {
                cancellation?.Dispose();
                cancellation = null;
                Navigation.IsPaneVisible = true;
                ChooseFile.IsEnabled = ChooseFolder.IsEnabled = true;
                Install.Content = T("开始导入", "Import");
                Progress.Visibility = Visibility.Collapsed;
                ImportProgress.Text = "";
                UpdateQueue();
                busy = false;
            }
        }

        private async void RefreshSkinList(object sender, RoutedEventArgs e)
        {
            try { await ScanSkins(); }
            catch (Exception ex) { await Error(ex); }
        }

        private async Task ScanSkins()
        {
            int request = ++skinScan;
            string root = Config.UserSkinsDir;
            var library = await Task.Run(() => ManagerSkins.BuildLibrary(InstalledSkins.Scan(root)));
            if (request != skinScan || root != Config.UserSkinsDir) return;
            vehicles = library.Vehicles;
            ShowVehicles();
        }

        private void SearchChanged(object sender, TextChangedEventArgs e)
        {
            if (ready) ShowVehicles();
        }

        private void ResizeSkinPage(object sender, SizeChangedEventArgs e)
        {
            if (e.NewSize.Width == e.PreviousSize.Width) return;
            double detail = Math.Clamp(Math.Round(e.NewSize.Width * 0.32), 190, 300);
            double search = Math.Clamp(e.NewSize.Width - 245, 130, 235);
            if (SkinDetailColumn.Width.Value != detail) SkinDetailColumn.Width = new GridLength(detail);
            if (Search.Width != search) Search.Width = search;
        }

        private void ResizeVehicles(object sender, RoutedEventArgs e)
        {
            if (e is SizeChangedEventArgs size && size.NewSize.Width == size.PreviousSize.Width) return;
            QueueGridSize(Vehicles);
        }

        private void VehicleImageChanged(FrameworkElement sender, DataContextChangedEventArgs args)
        {
            var image = (Image)sender;
            image.Source = null;
            if (image.IsLoaded) LoadVehicleImage(image, null);
        }

        private void UnloadVehicleImage(object sender, RoutedEventArgs e)
        {
            ((Image)sender).Source = null;
        }

        private async void LoadVehicleImage(object sender, RoutedEventArgs e)
        {
            var image = (Image)sender;
            if (image.DataContext is not Row row || row.Vehicle == null || image.Source != null) return;
            // Only realized cards request icons. Serialize access to the shared bitmap cache.
            await thumbnailGate.WaitAsync();
            try
            {
                if (!image.IsLoaded || image.DataContext != row || image.Source != null) return;
                using var data = new MemoryStream();
                await Task.Run(() =>
                {
                    var bitmap = VehicleIcons.Get(row.Vehicle.Skin.UnitId);
                    bitmap.Save(data, System.Drawing.Imaging.ImageFormat.Png);
                });
                if (!image.IsLoaded || image.DataContext != row) return;
                data.Position = 0;
                using var stream = data.AsRandomAccessStream();
                var thumbnail = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage { DecodePixelWidth = 320 };
                await thumbnail.SetSourceAsync(stream);
                if (image.IsLoaded && image.DataContext == row) image.Source = thumbnail;
            }
            catch (Exception ex)
            {
                Config.Log(T("载具图标加载失败：", "Vehicle image failed: ") + ex.Message);
            }
            finally { thumbnailGate.Release(); }
        }

        private void ShowVehicles()
        {
            var selected = (Vehicles.SelectedItem as Row)?.Vehicle.Path;
            var selectedSkins = Skins.SelectedItems.Cast<Row>().Select(r => r.Skin.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string query = Search.Text.Trim();
            bool Match(string text) => text.Contains(query, StringComparison.OrdinalIgnoreCase);
            var rows = vehicles.Where(v => Match(v.Title) || Match(v.Skin.FullName) || Match(v.Folder) ||
                    Match(v.Skin.NationName) || v.Items.Any(item => Match(item.Name)))
                .Select(v => new Row { Title = v.Title, Detail = v.Folder, Vehicle = v }).ToArray();
            Vehicles.ItemsSource = rows;
            Vehicles.SelectedItem = rows.FirstOrDefault(r => r.Vehicle.Path == selected) ?? rows.FirstOrDefault();
            SkinEmpty.Text = query.Length == 0 ? T("还没有载具涂装", "No vehicle skins yet") : T("没有匹配的涂装", "No matching skins");
            SkinEmpty.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (rows.Length == 0) VehicleName.Text = T("没有找到涂装", "No skins found");
            if (selected != null && (Vehicles.SelectedItem as Row)?.Vehicle.Path == selected)
                foreach (Row item in Skins.Items)
                    if (selectedSkins.Contains(item.Skin.Path)) Skins.SelectedItems.Add(item);
        }

        private void VehicleChanged(object sender, SelectionChangedEventArgs e)
        {
            foreach (Row item in e.RemovedItems) item.SetSelected(false);
            foreach (Row item in e.AddedItems) item.SetSelected(true);
            var vehicle = (Vehicles.SelectedItem as Row)?.Vehicle;
            VehicleName.Text = vehicle?.Title ?? "";
            Skins.ItemsSource = vehicle?.Items.Select(item => new Row { Title = item.Name, Skin = item }).ToArray();
            SkinChanged(null, null);
        }

        private void SkinChanged(object sender, SelectionChangedEventArgs e)
        {
            OpenSkin.IsEnabled = Vehicles.SelectedItem != null;
            BackupSkin.IsEnabled = DeleteSkin.IsEnabled = Skins.SelectedItems.Count > 0 &&
                Skins.SelectedItems.Cast<Row>().All(r => r.Skin.CanSelect);
        }

        private void OpenSkinFolder(object sender, RoutedEventArgs e)
        {
            var path = (Skins.SelectedItem as Row)?.Skin.Path ?? (Vehicles.SelectedItem as Row)?.Vehicle.Path;
            if (path != null) OpenDirectory(path);
        }

        private async void BackupSelected(object sender, RoutedEventArgs e) => await ManageSkins(false);
        private async void DeleteSelected(object sender, RoutedEventArgs e) => await ManageSkins(true);

        private async Task ManageSkins(bool delete)
        {
            if (busy || Vehicles.SelectedItem is not Row row) return;
            var selected = Skins.SelectedItems.Cast<Row>().Select(r => r.Skin).Where(s => s.CanSelect).ToList();
            if (selected.Count == 0) return;
            if (delete && await Dialog(T("备份并删除涂装？", "Back up and delete skins?"),
                string.Join("\n", selected.Select(s => s.Name)), T("删除", "Delete")) != ContentDialogResult.Primary) return;
            busy = true;
            try
            {
                string backup = await Task.Run(() =>
                {
                    foreach (var item in selected) Recovery.CheckTree(item.Path);
                    if (!ManagerSkins.BackupItems(selected, row.Vehicle.Folder, out string root, out _, out string error))
                        throw new IOException(error);
                    if (delete)
                    {
                        var skipped = new List<string>();
                        ManagerSkins.DeleteItems(selected, row.Vehicle.Path, new List<string>(), skipped);
                        if (skipped.Count > 0) throw new IOException(string.Join("\n", skipped));
                    }
                    return root;
                });
                Status.Text = T("备份目录  ", "Backup folder  ") + backup;
                if (delete) await ScanSkins();
            }
            catch (Exception ex) { await Error(ex); }
            finally { busy = false; }
        }
    }
}
