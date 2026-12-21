using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using NintrollerLib;

namespace WiinUPro.Windows
{
    public partial class BalanceBoardRegionsWindow : Window
    {
        public bool Apply { get; private set; }
        public List<BalanceBoardRegion> Regions { get { return _regions.ToList(); } }

        private ObservableCollection<BalanceBoardRegion> _regions;

        public BalanceBoardRegionsWindow(List<BalanceBoardRegion> current)
        {
            InitializeComponent();
            colShape.ItemsSource = Enum.GetValues(typeof(BalanceBoardRegionShape));
            colMode.ItemsSource = Enum.GetValues(typeof(BalanceBoardActivationMode));

            var source = (current != null && current.Count > 0) ? current : BalanceBoard.GetDefaultRegions();
            _regions = new ObservableCollection<BalanceBoardRegion>(source.Select(CloneRegion));
            gridRegions.ItemsSource = _regions;
        }

        private static BalanceBoardRegion CloneRegion(BalanceBoardRegion r)
        {
            return new BalanceBoardRegion
            {
                Id = r.Id,
                Label = r.Label,
                ColorHex = r.ColorHex,
                Shape = r.Shape,
                Mode = r.Mode,
                X = r.X,
                Y = r.Y,
                Width = r.Width,
                Height = r.Height,
                Threshold = r.Threshold
            };
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            int idx = _regions.Count + 1;
            _regions.Add(new BalanceBoardRegion
            {
                Id = $"bbR{idx}",
                Label = $"Region {idx}",
                ColorHex = "#FF9B59B6",
                Shape = BalanceBoardRegionShape.Rectangle,
                Mode = BalanceBoardActivationMode.CoG,
                X = 0f,
                Y = 0f,
                Width = 0.6f,
                Height = 0.6f,
                Threshold = 0.15f
            });
        }

        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (gridRegions.SelectedItem is BalanceBoardRegion selected)
                _regions.Remove(selected);
        }

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            _regions.Clear();
            foreach (var r in BalanceBoard.GetDefaultRegions())
                _regions.Add(r);
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                FileName = "balance_board_regions",
                DefaultExt = ".bbr",
                Filter = "Balance Board Regions|*.bbr"
            };
            if (dlg.ShowDialog() == true)
                App.SaveToFile(dlg.FileName, _regions.ToList());
        }

        private void BtnLoad_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                DefaultExt = ".bbr",
                Filter = "Balance Board Regions|*.bbr"
            };
            if (dlg.ShowDialog() == true && dlg.CheckFileExists &&
                App.LoadFromFile<List<BalanceBoardRegion>>(dlg.FileName, out var loaded) &&
                loaded != null)
            {
                _regions.Clear();
                foreach (var r in loaded)
                    _regions.Add(r);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BtnAccept_Click(object sender, RoutedEventArgs e)
        {
            Apply = true;
            Close();
        }
    }
}
