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
            UpdateNations();
            ShowVehicles();
        }

        private string nationCode;
        private static string NationCode(ManagerVehicleEntry vehicle) => vehicle.Skin.Nation ?? "";

        private void UpdateNations()
        {
            var groups = vehicles.GroupBy(NationCode, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key.Length == 0 ? int.MaxValue : NationInfo.Rank(g.Key))
                .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase);
            NationFilter.SelectionChanged -= NationChanged;
            try
            {
                NationFilter.Items.Clear();
                NationFilter.Items.Add(new ComboBoxItem { Content = T("全部国家", "All nations") + $"  ({vehicles.Count})" });
                int index = 0;
                foreach (var group in groups)
                {
                    if (string.Equals(nationCode, group.Key, StringComparison.OrdinalIgnoreCase))
                        index = NationFilter.Items.Count;
                    NationFilter.Items.Add(new ComboBoxItem
                    {
                        Content = NameMap.NationName(group.Key) + $"  ({group.Count()})", Tag = group.Key
                    });
                }
                NationFilter.SelectedIndex = index;
                if (index == 0) nationCode = null;
            }
            finally { NationFilter.SelectionChanged += NationChanged; }
        }

        private void NationChanged(object sender, SelectionChangedEventArgs e)
        {
            if (NationFilter.SelectedItem is not ComboBoxItem item) return;
            nationCode = item.Tag as string;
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
            if (SkinDetailColumn.Width.Value != detail) SkinDetailColumn.Width = new GridLength(detail);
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
            var row = image.DataContext;
            string id = row switch
            {
                UnitRow unit => unit.Unit.UnitId,
                Row card => card.Vehicle?.Skin.UnitId,
                _ => null
            };
            if (string.IsNullOrEmpty(id) || image.Source != null) return;
            // Only realized cards request icons. Serialize access to the shared bitmap cache.
            await thumbnailGate.WaitAsync();
            try
            {
                if (!image.IsLoaded || image.DataContext != row || image.Source != null) return;
                using var data = new MemoryStream();
                await Task.Run(() =>
                {
                    var bitmap = VehicleIcons.Get(id);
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
            var rows = vehicles
                .Where(v => nationCode == null || string.Equals(NationCode(v), nationCode, StringComparison.OrdinalIgnoreCase))
                .Where(v => Match(v.Title) || Match(v.Skin.FullName) || Match(v.Folder) ||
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
