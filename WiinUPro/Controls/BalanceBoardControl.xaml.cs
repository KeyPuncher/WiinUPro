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
                txtWeight.Text = $"{bb.totalKg:0.0} kg / {bb.totalLbs:0.0} lbs";
                txtCoG.Text = $"CoG: ({bb.cogX:0.00}, {bb.cogY:0.00})";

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
            }
        }

        public void SetInputTooltip(string inputName, string tooltip)
        {
            switch (inputName)
            {
                case INPUT_NAMES.BALANCE_BOARD.CORNER_TL: bbRegionTL.ToolTip = "TL: " + tooltip; break;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_TR: bbRegionTR.ToolTip = "TR: " + tooltip; break;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_BL: bbRegionBL.ToolTip = "BL: " + tooltip; break;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_BR: bbRegionBR.ToolTip = "BR: " + tooltip; break;
            }
        }

        public void ClearTooltips()
        {
            bbRegionTL.ToolTip = "TL: UNSET";
            bbRegionTR.ToolTip = "TR: UNSET";
            bbRegionBL.ToolTip = "BL: UNSET";
            bbRegionBR.ToolTip = "BR: UNSET";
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
            AddAssignItem(menu, "CoG X Axis", INPUT_NAMES.BALANCE_BOARD.COG_X);
            AddAssignItem(menu, "CoG Y Axis", INPUT_NAMES.BALANCE_BOARD.COG_Y);
            AddAssignItem(menu, "Total Weight", INPUT_NAMES.BALANCE_BOARD.WEIGHT_KG);
            menu.Items.Add(new Separator());
            AddAssignItem(menu, "Left Side", INPUT_NAMES.BALANCE_BOARD.LEFT);
            AddAssignItem(menu, "Right Side", INPUT_NAMES.BALANCE_BOARD.RIGHT);
            AddAssignItem(menu, "Top Side", INPUT_NAMES.BALANCE_BOARD.TOP);
            AddAssignItem(menu, "Bottom Side", INPUT_NAMES.BALANCE_BOARD.BOTTOM);
            menu.Items.Add(new Separator());
            AddAssignItem(menu, "Corner TL", INPUT_NAMES.BALANCE_BOARD.CORNER_TL);
            AddAssignItem(menu, "Corner TR", INPUT_NAMES.BALANCE_BOARD.CORNER_TR);
            AddAssignItem(menu, "Corner BL", INPUT_NAMES.BALANCE_BOARD.CORNER_BL);
            AddAssignItem(menu, "Corner BR", INPUT_NAMES.BALANCE_BOARD.CORNER_BR);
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
