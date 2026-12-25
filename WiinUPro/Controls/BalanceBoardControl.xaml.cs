using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NintrollerLib;
using Shared;

namespace WiinUPro
{
    public partial class BalanceBoardControl : BaseControl, INintyControl
    {
        public event Delegates.BoolArrDel OnChangeLEDs;
        public event Action OnZeroRequested;
        public event Action<List<BalanceBoardRegion>> OnRegionsChanged;
        public event Action<float, float, float, float> OnCalibrationChanged;

        private BalanceBoard _lastBoard;
        private List<BalanceBoardRegion> _regions;
        private readonly Dictionary<string, FrameworkElement> _customVisuals = new Dictionary<string, FrameworkElement>();
        private Windows.BalanceBoardRegionsWindow _openRegionsWindow;

        public BalanceBoardControl()
        {
            InitializeComponent();
        }

        public BalanceBoardControl(string deviceID) : this()
        {
            DeviceID = deviceID;
        }

        public void ApplyInput(INintrollerState state)
        {
        }

        public void UpdateVisual(INintrollerState state)
        {
            if (state is BalanceBoard bb)
            {
                _lastBoard = bb;
                txtWeight.Text = $"{bb.totalKg:0.0} kg / {bb.totalLbs:0.0} lbs";
                txtCoG.Text = $"Balance: ({bb.cogX:0.00}, {bb.cogY:0.00})";

                txtKgTL.Text = $"{bb.kgTL:0.0} kg";
                txtKgTR.Text = $"{bb.kgTR:0.0} kg";
                txtKgBL.Text = $"{bb.kgBL:0.0} kg";
                txtKgBR.Text = $"{bb.kgBR:0.0} kg";

                bbRegionTL.Opacity = bb.RegionTL ? 0.85 : 0.30;
                bbRegionTR.Opacity = bb.RegionTR ? 0.85 : 0.30;
                bbRegionBL.Opacity = bb.RegionBL ? 0.85 : 0.30;
                bbRegionBR.Opacity = bb.RegionBR ? 0.85 : 0.30;

                double x = 741.0 + bb.cogX * 560.0 - 24.0;
                double y = 456.0 - bb.cogY * 300.0 - 24.0;
                Canvas.SetLeft(bbCoGDot, x);
                Canvas.SetTop(bbCoGDot, y);

                if (_regions != null && _regions.Count > 0)
                {
                    foreach (var r in _regions)
                    {
                        if (_customVisuals.TryGetValue(r.Id, out var el))
                            el.Opacity = !r.Enabled ? 0.15 : (r.IsActive(bb) ? 0.85 : 0.30);
                    }
                }

                if (_openRegionsWindow != null)
                    _openRegionsWindow.UpdateLiveBoard(bb);
            }
        }

        public void SetInputTooltip(string inputName, string tooltip)
        {
            switch (inputName)
            {
                case INPUT_NAMES.BALANCE_BOARD.CORNER_TL: bbRegionTL.ToolTip = "Top Left: " + tooltip; break;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_TR: bbRegionTR.ToolTip = "Top Right: " + tooltip; break;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_BL: bbRegionBL.ToolTip = "Bottom Left: " + tooltip; break;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_BR: bbRegionBR.ToolTip = "Bottom Right: " + tooltip; break;
            }
        }

        public void ClearTooltips()
        {
            bbRegionTL.ToolTip = "Top Left: UNSET";
            bbRegionTR.ToolTip = "Top Right: UNSET";
            bbRegionBL.ToolTip = "Bottom Left: UNSET";
            bbRegionBR.ToolTip = "Bottom Right: UNSET";
        }

        public void ChangeLEDs(bool one, bool two, bool three, bool four)
        {
        }

        public void RefreshLEDs()
        {
        }

        private void BtnZero_Click(object sender, RoutedEventArgs e)
        {
            OnZeroRequested?.Invoke();
        }

        private void BtnRegions_Click(object sender, RoutedEventArgs e)
        {
            var win = new Windows.BalanceBoardRegionsWindow(_regions, _lastBoard);
            win.Owner = Window.GetWindow(this);
            win.OnZeroRequested += () => OnZeroRequested?.Invoke();
            _openRegionsWindow = win;
            win.ShowDialog();
            _openRegionsWindow = null;
            if (win.Apply)
            {
                _regions = win.Regions;
                RebuildCustomRegions();
                OnRegionsChanged?.Invoke(_regions);
                OnCalibrationChanged?.Invoke(win.MinActiveKg, win.BalanceDeadzone, win.WeightMinKg, win.WeightMaxKg);
            }
        }

        private void RebuildCustomRegions()
        {
            bbCustomOverlay.Children.Clear();
            _customVisuals.Clear();

            bool hasCustom = _regions != null && _regions.Count > 0;
            Visibility defaultVis = hasCustom ? Visibility.Collapsed : Visibility.Visible;
            bbRegionTL.Visibility = defaultVis;
            bbRegionTR.Visibility = defaultVis;
            bbRegionBL.Visibility = defaultVis;
            bbRegionBR.Visibility = defaultVis;
            lblTL.Visibility = defaultVis;
            lblTR.Visibility = defaultVis;
            lblBL.Visibility = defaultVis;
            lblBR.Visibility = defaultVis;
            txtKgTL.Visibility = defaultVis;
            txtKgTR.Visibility = defaultVis;
            txtKgBL.Visibility = defaultVis;
            txtKgBR.Visibility = defaultVis;

            if (!hasCustom)
                return;

            foreach (var r in _regions)
            {
                System.Windows.Media.Color color = r.Enabled ? System.Windows.Media.Colors.DeepSkyBlue : System.Windows.Media.Color.FromRgb(0x90, 0x98, 0x9E);
                if (r.Enabled)
                {
                    try { color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(r.ColorHex); } catch { }
                }
                var fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(r.Enabled ? (byte)0x66 : (byte)0x26, color.R, color.G, color.B));
                var stroke = new System.Windows.Media.SolidColorBrush(color);

                double w = Math.Max(40, r.Width / 2.0 * 1482.0);
                double h = Math.Max(40, r.Height / 2.0 * 912.0);
                double left = (r.X + 1.0) / 2.0 * 1482.0 - w * 0.5;
                double top = (1.0 - r.Y) / 2.0 * 912.0 - h * 0.5;

                var path = new System.Windows.Shapes.Path
                {
                    Data = Windows.BalanceBoardRegionsWindow.ShapeFor(r, new Rect(0, 0, w, h)),
                    Fill = fill,
                    Stroke = stroke,
                    StrokeThickness = r.Enabled ? 4 : 2
                };

                var container = new Grid { Width = w, Height = h, Opacity = r.Enabled ? 0.30 : 0.15 };
                container.Children.Add(path);
                container.Children.Add(new TextBlock
                {
                    Text = r.Label,
                    Foreground = System.Windows.Media.Brushes.White,
                    FontSize = 28,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });

                Canvas.SetLeft(container, left);
                Canvas.SetTop(container, top);
                bbCustomOverlay.Children.Add(container);
                _customVisuals[r.Id] = container;
            }
        }

        private void Region_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is FrameworkElement el)
                el.Opacity = Math.Min(1.0, el.Opacity + 0.25);
        }

        private void Region_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is FrameworkElement el)
                el.Opacity = Math.Max(0.30, el.Opacity - 0.25);
        }

        private void OpenBoardMenu(object sender, MouseButtonEventArgs e)
        {
            var menu = new ContextMenu();
            AddAssignItem(menu, "Balance Left / Right (X)", INPUT_NAMES.BALANCE_BOARD.COG_X);
            AddAssignItem(menu, "Balance Back / Forward (Y)", INPUT_NAMES.BALANCE_BOARD.COG_Y);
            AddAssignItem(menu, "Board Weight", INPUT_NAMES.BALANCE_BOARD.WEIGHT_KG);
            menu.Items.Add(new Separator());
            AddAssignItem(menu, "Left Side", INPUT_NAMES.BALANCE_BOARD.LEFT);
            AddAssignItem(menu, "Right Side", INPUT_NAMES.BALANCE_BOARD.RIGHT);
            AddAssignItem(menu, "Top Side", INPUT_NAMES.BALANCE_BOARD.TOP);
            AddAssignItem(menu, "Bottom Side", INPUT_NAMES.BALANCE_BOARD.BOTTOM);
            menu.Items.Add(new Separator());
            if (_regions != null && _regions.Count > 0)
            {
                foreach (var r in _regions)
                {
                    string modeLabel = r.Mode == BalanceBoardActivationMode.CoG ? "Balance" : "Pressure";
                    AddAssignItem(menu, $"{r.Label} ({modeLabel})", r.Id);
                }
            }
            else
            {
                AddAssignItem(menu, "Top Left", INPUT_NAMES.BALANCE_BOARD.CORNER_TL);
                AddAssignItem(menu, "Top Right", INPUT_NAMES.BALANCE_BOARD.CORNER_TR);
                AddAssignItem(menu, "Bottom Left", INPUT_NAMES.BALANCE_BOARD.CORNER_BL);
                AddAssignItem(menu, "Bottom Right", INPUT_NAMES.BALANCE_BOARD.CORNER_BR);
            }
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void AddAssignItem(ContextMenu menu, string label, string inputName)
        {
            var item = new MenuItem { Header = label };
            item.Click += (s, args) => CallEvent_OnInputSelected(inputName);
            menu.Items.Add(item);
        }

        protected override void CalibrateInput(string inputName)
        {
        }
    }
}
