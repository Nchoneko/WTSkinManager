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
        private CancellationTokenSource scan;
        private Dictionary<string, string> folders;
        private SkinPackage CurrentPackage => (Queue.SelectedItem as PackageRow)?.Package;

        private sealed class PackageRow
        {
            public SkinPackage Package { get; init; }
            public string Title => Path.GetFileName(Path.TrimEndingDirectorySeparator(Package.SourcePath));
            public string Detail => Package.Ready
                ? Package.SizeText + "  ·  " + Package.Units.Count + T(" 个载具", " vehicles")
                : Package.Error;
            public string RemoveText => T("移除", "Remove");
        }

        private sealed class UnitRow
        {
            public DetectedUnit Unit { get; init; }
            public bool Selected => Unit.Selected;
            public string Modes => VehicleMeta.ModesLine(Unit.UnitId);
            public string Title => Unit.ShortTitle + (Unit.Manual ? T("  ·  手动指定", "  ·  Manual") : "");
            public string Detail { get; init; }
        }

        private void UpdateQueue(SkinPackage current = null)
        {
            current ??= CurrentPackage;
            folders = Importer.IndexFolders(Config.UserSkinsDir);
            Queue.ItemsSource = queue.Select(p => new PackageRow { Package = p }).ToArray();
            Queue.SelectedIndex = queue.Count == 0 ? -1 : Math.Max(0, queue.IndexOf(current));
            DropZone.Visibility = QueueEmpty.Visibility = queue.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Queue.Visibility = PackageActions.Visibility = queue.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            QueueTitle.Text = T("待导入涂装", "Import queue") + "  ·  " + queue.Count;
            ClearQueue.IsEnabled = queue.Count != 0;
            OpenUserSkins.IsEnabled = HasGame;
            if (queue.Count == 0) ShowPackage();
        }

        private void PackageChanged(object sender, SelectionChangedEventArgs e) => ShowPackage();

        private void ShowPackage()
        {
            if (folders == null) return;
            var package = CurrentPackage;
            UnitList.ItemsSource = null;
            UnknownUnits.Text = "";
            ToolTipService.SetToolTip(UnknownUnits, null);
            PackageTitle.Text = package?.Name ?? T("涂装包详情", "Package details");
            PackageInfo.Text = "";
            ToolTipService.SetToolTip(PackageTitle, package?.SourcePath);
            AssignUnit.IsEnabled = package?.Ready == true && package.FirstBlkRel().Length > 0;
            UpdateSelection();
            if (package == null) return;
            if (!package.Ready)
            {
                PackageInfo.Text = package.Error;
                return;
            }
            var units = package.Units.ToList();
            units.Sort(NationInfo.CompareUnits);
            NameMap.ApplyUniqueTitles(units);
            UnitList.ItemsSource = units.OrderBy(u => Importer.LookupFolder(folders, u.UnitId) == null)
                .Select(u =>
                {
                    string folder = Importer.LookupFolder(folders, u.UnitId);
                    var history = ImportHistory.Lookup(package.Fingerprint, u.UnitId);
                    string status = folder == null ? T("缺少文件夹", "Folder missing") :
                        history == null ? T("准备就绪", "Ready") : T("上次导入", "Last imported") + " " + history.Time.ToString("g");
                    string detail = string.Join("  ·  ", new[] { NameMap.NationName(u.Vehicle?.Nation ?? ""),
                        u.UnitId, VehicleMeta.Display(u.UnitId), Path.GetFileName(folder), status }
                        .Where(s => !string.IsNullOrEmpty(s)));
                    return new UnitRow { Unit = u, Detail = detail };
                }).ToArray();
            if (package.UnknownIds.Count > 0)
            {
                UnknownUnits.Text = T("未识别的 .blk  ", "Unrecognized .blk  ") + string.Join(", ", package.UnknownIds);
                ToolTipService.SetToolTip(UnknownUnits, UnknownUnits.Text);
            }
            else if (units.Count == 0) UnknownUnits.Text = T("未找到载具配置文件", "No vehicle .blk found");
        }

        private void UnitChecked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox box && box.DataContext is UnitRow row)
            {
                row.Unit.Selected = box.IsChecked == true;
                UpdateSelection();
            }
        }

        private void UpdateSelection()
        {
            var package = CurrentPackage;
            if (package?.Ready == true)
                PackageInfo.Text = package.Files.Count + T(" 个文件", " files") + "  ·  " + package.SizeText +
                    T("  ·  已选 ", "  ·  Selected ") + package.SelectedUnits().Count + "/" + package.Units.Count;
            var selected = queue.SelectMany(p => p.SelectedUnits()).ToArray();
            int missing = selected.Count(u => Importer.LookupFolder(folders, u.UnitId) == null);
            ImportProgress.Text = queue.Count == 0 ? T("准备就绪", "Ready") :
                queue.Count + T(" 个包  ·  已选 ", " packages  ·  Selected ") + selected.Length + T(" 个载具", " vehicles");
            if (missing > 0) ImportProgress.Text += "  ·  " + missing + T(" 个缺少目录", " missing folders");
            Install.Content = T("导入选中", "Import selected") + " (" + selected.Length + ")";
            Install.IsEnabled = selected.Length > 0 && HasGame;
        }

        private async void PickSkins(object sender, RoutedEventArgs e) => await AddSkins(await PickFiles(".zip"));

        private async void PickSkinFolder(object sender, RoutedEventArgs e)
        {
            string path = await PickFolder();
            if (path != null) await AddSkins(new[] { path });
        }

        private void SetQueueControls(bool enabled)
        {
            ChooseFile.IsEnabled = ChooseFolder.IsEnabled = OpenUserSkins.IsEnabled = Queue.IsEnabled = UnitList.IsEnabled =
                RefreshFolders.IsEnabled = enabled;
            ImportTab.IsEnabled = SkinTab.IsEnabled = VoiceTab.IsEnabled = SettingsTab.IsEnabled = enabled;
            AssignUnit.IsEnabled = enabled && CurrentPackage?.Ready == true && CurrentPackage.FirstBlkRel().Length > 0;
        }

        private async Task AddSkins(string[] files)
        {
            if (busy || files.Length == 0) return;
            var paths = files.Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(f => !queue.Any(p => string.Equals(p.SourcePath, f, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (paths.Length == 0) return;
            busy = true;
            SetQueueControls(false);
            ClearQueue.Content = T("取消识别", "Cancel scan");
            ClearQueue.IsEnabled = true;
            Install.IsEnabled = false;
            scan = cancellation = new CancellationTokenSource();
            var added = new List<SkinPackage>();
            try
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    ImportProgress.Text = T("正在识别 ", "Scanning ") + (i + 1) + " / " + paths.Length;
                    var package = await Task.Run(() => SkinPackage.Analyze(paths[i]));
                    if (scan.IsCancellationRequested) return;
                    added.Add(package);
                }
                var index = Importer.IndexFolders(Config.UserSkinsDir);
                foreach (var unit in added.SelectMany(p => p.Units))
                    unit.Selected = Importer.LookupFolder(index, unit.UnitId) != null;
                queue.AddRange(added);
            }
            catch (Exception ex) { await Error(ex); }
            finally
            {
                bool cancelled = scan.IsCancellationRequested;
                scan.Dispose();
                scan = cancellation = null;
                busy = false;
                SetQueueControls(true);
                ClearQueue.Content = T("清空列表", "Clear");
                UpdateQueue(cancelled ? null : added.LastOrDefault());
                if (cancelled) ImportProgress.Text = T("已取消识别，原列表已保留", "Scan cancelled. Original queue retained.");
            }
        }

        private async void OpenSkinsDirectory(object sender, RoutedEventArgs e)
        {
            try { OpenDirectory(Config.UserSkinsDir); }
            catch (Exception ex) { await Error(ex); }
        }

        private void Clear(object sender, RoutedEventArgs e)
        {
            if (scan != null)
            {
                scan.Cancel();
                ClearQueue.IsEnabled = false;
                ImportProgress.Text = T("完成当前文件后停止…", "Stopping after the current file…");
                return;
            }
            if (busy) return;
            queue.Clear();
            UpdateQueue();
        }

        private void RemovePackage(object sender, RoutedEventArgs e)
        {
            if (busy || ((Button)sender).DataContext is not PackageRow row) return;
            var previous = CurrentPackage;
            int index = queue.IndexOf(row.Package);
            if (index < 0) return;
            queue.RemoveAt(index);
            UpdateQueue(previous == row.Package ? queue.ElementAtOrDefault(Math.Min(index, queue.Count - 1)) : previous);
        }

        private async void AssignVehicle(object sender, RoutedEventArgs e)
        {
            var package = CurrentPackage;
            if (busy || package == null) return;
            var search = new TextBox { PlaceholderText = T("搜索载具名称或 ID", "Search vehicle name or ID") };
            var list = new ListView { Height = 220, SelectionMode = ListViewSelectionMode.Single };
            var manual = new TextBox { Header = T("或输入载具 ID", "Or enter a vehicle ID"),
                PlaceholderText = package.UnknownIds.FirstOrDefault() ?? "z_10me" };
            var panel = new StackPanel { Spacing = 10, Children = { search, list, manual } };
            List<Vehicle> matches = null;
            void SearchVehicles()
            {
                matches = VehicleDb.Search(search.Text, 400);
                list.ItemsSource = matches.Select(v =>
                    (Lang.English ? v.En : v.Zh) + "  ·  " + v.Id).ToArray();
                list.SelectedIndex = -1;
            }
            search.TextChanged += (_, _) => SearchVehicles();
            SearchVehicles();
            if (await Dialog(T("指定载具", "Assign vehicle"), panel, T("添加", "Add")) != ContentDialogResult.Primary) return;
            string id = manual.Text.Trim().ToLowerInvariant();
            if (id.Length == 0 && list.SelectedIndex >= 0) id = matches[list.SelectedIndex].Id;
            if (!TemplateFolders.IsValidUnitId(id) || SkinNameRules.Validate(id).Length > 0)
            {
                await Dialog(T("载具 ID 无效", "Invalid vehicle ID"), T("请选择载具或输入有效的 ID。", "Select a vehicle or enter a valid ID."));
                return;
            }
            var vehicle = VehicleDb.Find(id);
            id = vehicle?.Id ?? id;
            if (package.Units.Any(u => string.Equals(u.UnitId, id, StringComparison.OrdinalIgnoreCase)))
            {
                await Dialog(T("提示", "Notice"), T("这个载具已经在列表里了。", "This vehicle is already in the list."));
                return;
            }
            var blk = package.Files.FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f.Rel), id,
                StringComparison.OrdinalIgnoreCase) && f.Rel.EndsWith(".blk", StringComparison.OrdinalIgnoreCase));
            package.Units.Add(new DetectedUnit { UnitId = id, Vehicle = vehicle, Confidence = 100, Manual = true,
                Selected = true, BlkRel = blk?.Rel ?? package.FirstBlkRel() });
            package.UnknownIds.RemoveAll(u => string.Equals(u, id, StringComparison.OrdinalIgnoreCase));
            UpdateQueue();
        }

        private List<SkinPackage> SelectedPackages() => queue.Where(p => p.Units.Any(u => u.Selected)).ToList();

        private async void RefreshTargets(object sender, RoutedEventArgs e)
        {
            if (busy || !HasGame) return;
            busy = true;
            try
            {
                await EnsureFolders(Importer.Build(SelectedPackages()).Missing);
                UpdateQueue();
            }
            catch (Exception ex) { await Error(ex); }
            finally { busy = false; }
        }

        private async Task EnsureFolders(List<DetectedUnit> missing)
        {
            if (missing.Count == 0 || Config.MissingFolderPolicy == 2) return;
            var valid = missing.Where(u => TemplateFolders.IsValidUnitId(u.UnitId)).ToList();
            if (valid.Count == 0) return;
            if (Config.MissingFolderPolicy == 0)
            {
                var names = valid.Select(u => u.Title + "  ·  " + TemplateFolders.TargetName(u.UnitId));
                var message = new TextBlock { Text = string.Join("\n", names), TextWrapping = TextWrapping.Wrap };
                if (await Dialog(T("缺少载具目录", "Missing vehicle folders"),
                    new ScrollViewer { Content = message, MaxHeight = 320 }, T("创建目录", "Create folders")) != ContentDialogResult.Primary) return;
            }
            var outcomes = await Task.Run(() => TemplateFolders.CreateMany(valid));
            var failures = outcomes.Where(f => f.Result == FolderCreateResult.Failed).ToArray();
            if (failures.Length > 0)
                await Dialog(T("未能创建部分目录", "Some folders could not be created"), string.Join("\n", failures.Select(f => f.Error)));
        }

        private async Task<bool> ConfirmImport(ImportPlan plan, ValidationResult validation)
        {
            var panel = new StackPanel { Spacing = 12 };
            var backup = new CheckBox { Content = T("允许备份后覆盖", "Allow overwrite with backup"), IsChecked = Config.Backup };
            panel.Children.Add(backup);
            panel.Children.Add(new TextBlock { Text = T("涂装将写入载具目录下的独立子文件夹。", "Each skin goes into a separate subfolder under its vehicle."), TextWrapping = TextWrapping.Wrap });
            var edits = new List<(ImportTarget Target, TextBox Name, ComboBox Policy, TextBlock Status)>();
            foreach (var target in plan.Targets)
            {
                var name = new TextBox { Text = target.DefaultSkinName, Header = T("涂装文件夹名", "Skin folder name") };
                var reset = new Button { Content = T("还原", "Reset"), VerticalAlignment = VerticalAlignment.Bottom };
                reset.Click += (_, _) => name.Text = target.DefaultSkinName;
                var policy = new ComboBox { Header = T("同名涂装", "Name conflict"), HorizontalAlignment = HorizontalAlignment.Stretch };
                policy.Items.Add(T("自动改名", "Rename"));
                policy.Items.Add(new ComboBoxItem { Content = T("备份后覆盖", "Back up and overwrite") });
                policy.Items.Add(T("跳过", "Skip"));
                policy.SelectedIndex = 0;
                var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
                var field = new Grid { ColumnSpacing = 8 };
                field.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                field.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(reset, 1);
                field.Children.Add(name);
                field.Children.Add(reset);
                panel.Children.Add(new StackPanel { Spacing = 6, Children = {
                    new TextBlock { Text = target.Unit.Title + "  ·  " + target.Unit.UnitId + (target.Unit.Confidence < 100 ? T("  ·  请核对识别结果", "  ·  Verify match") : ""), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap },
                    field, policy, status } });
                edits.Add((target, name, policy, status));
            }
            foreach (var unit in plan.Missing)
                panel.Children.Add(new TextBlock { Text = unit.Title + T("  ·  缺少目录，将跳过", "  ·  Missing folder, will skip"), TextWrapping = TextWrapping.Wrap });
            if (validation.Warn.Count > 0)
                panel.Children.Add(new TextBlock { Text = T("忽略的说明文件  ", "Ignored readme files  ") + validation.Warn.Count,
                    TextWrapping = TextWrapping.Wrap });

            var dialog = new ContentDialog { XamlRoot = Root.XamlRoot, Title = T("确认导入", "Confirm import"),
                Content = new ScrollViewer { Content = panel, MaxHeight = 420 }, PrimaryButtonText = T("导入", "Import"),
                CloseButtonText = T("取消", "Cancel"), DefaultButton = ContentDialogButton.Close };
            void Validate()
            {
                var groups = edits.GroupBy(e => e.Target.Folder, StringComparer.OrdinalIgnoreCase);
                bool valid = true;
                foreach (var group in groups)
                {
                    var reserved = group.Select(e => e.Name.Text.Trim()).ToList();
                    var duplicates = reserved.GroupBy(n => n, StringComparer.OrdinalIgnoreCase)
                        .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    foreach (var row in group)
                    {
                        var target = row.Target;
                        target.SkinName = row.Name.Text;
                        string error = SkinNameRules.Validate(target.SkinName);
                        if (error.Length == 0 && !Importer.TryTargetDir(target, out _))
                            error = T("无效的目标路径", "Invalid target path");
                        if (error.Length == 0 && duplicates.Contains(target.SkinName.Trim()))
                            error = T("同一载具下名称重复，请修改", "Duplicate folder for this vehicle. Rename it.");
                        bool exists = error.Length == 0 && (Directory.Exists(target.TargetDir) || File.Exists(target.TargetDir));
                        row.Policy.IsEnabled = exists;
                        ((ComboBoxItem)row.Policy.Items[1]).IsEnabled = backup.IsChecked == true;
                        if (row.Policy.SelectedIndex == 1 && backup.IsChecked != true) row.Policy.SelectedIndex = 0;
                        target.Policy = (SkinConflictPolicy)row.Policy.SelectedIndex;
                        if (error.Length != 0)
                        {
                            row.Status.Text = T(error, "Invalid folder name. Use up to 64 characters and avoid reserved names or paths.");
                            valid = false;
                            continue;
                        }
                        if (exists && target.Policy == SkinConflictPolicy.Rename)
                        {
                            target.SkinName = Importer.UniqueSkinName(target.Folder, target.SkinName, reserved);
                            reserved.Add(target.SkinName);
                        }
                        row.Status.Text = Path.GetFileName(target.Folder) + "\\" + target.SkinName;
                    }
                }
                dialog.IsPrimaryButtonEnabled = valid;
            }
            foreach (var row in edits)
            {
                row.Name.TextChanged += (_, _) => Validate();
                row.Policy.SelectionChanged += (_, _) => Validate();
            }
            backup.Click += (_, _) => Validate();
            Validate();
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return false;
            Config.Backup = backup.IsChecked == true;
            Config.Save();
            plan.TotalBytes = Importer.EstimateBytes(plan);
            return true;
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
            if (busy || !HasGame) return;
            var packages = SelectedPackages();
            if (packages.Count == 0) return;
            busy = true;
            SetQueueControls(false);
            ClearQueue.IsEnabled = false;
            try
            {
                var validation = ImportValidation.ClassifyAll(packages);
                if (validation.HasIllegal)
                {
                    await Dialog(T("发现异常文件，已停止导入", "Unexpected files. Import blocked"),
                        new ScrollViewer { MaxHeight = 320, Content = new TextBlock {
                            Text = string.Join("\n", validation.Illegal), TextWrapping = TextWrapping.Wrap } });
                    return;
                }
                var plan = Importer.Build(packages);
                if (plan.Missing.Count > 0)
                {
                    await EnsureFolders(plan.Missing);
                    plan = Importer.Build(packages);
                }
                if (plan.Targets.Count == 0)
                {
                    await Dialog(T("没有可导入的目标", "No import targets"), T("请先创建载具目录并刷新。", "Create vehicle folders and refresh first."));
                    return;
                }
                if (!await ConfirmImport(plan, validation)) return;
                Install.Content = T("取消", "Cancel");
                Progress.Value = 0;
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
                var summary = T("已导入 ", "Imported ") + (result.Done.Count - result.Overwritten.Count) +
                    T("  ·  覆盖 ", "  ·  Overwritten ") + result.Overwritten.Count +
                    T("  ·  跳过 ", "  ·  Skipped ") + result.Skipped.Count + T("  ·  失败 ", "  ·  Failed ") + result.Failed.Count;
                var lines = new List<string> { summary };
                if (token.IsCancellationRequested) lines.Add(T("已取消导入", "Import cancelled"));
                lines.AddRange(result.Done);
                lines.AddRange(result.Skipped);
                lines.AddRange(result.Failed);
                if (validation.Warn.Count > 0)
                {
                    lines.Add(T("已忽略的说明文件", "Ignored readme files"));
                    lines.AddRange(validation.Warn);
                }
                await Dialog(T("导入结果", "Import results"), new ScrollViewer { MaxHeight = 420,
                    Content = new TextBlock { Text = string.Join("\n", lines), TextWrapping = TextWrapping.Wrap } });
            }
            catch (Exception ex) { await Error(ex); }
            finally
            {
                cancellation?.Dispose();
                cancellation = null;
                busy = false;
                SetQueueControls(true);
                Progress.Visibility = Visibility.Collapsed;
                UpdateQueue();
            }
        }
    }
}
