using System;
using NintrollerLib;
using System.Windows;

namespace WiinUPro.Windows
{
    /// <summary>
    /// Interaction logic for GyroCalibrationWindow.xaml
    /// </summary>
    public partial class GyroCalibrationWindow : Window
    {
        public bool Apply { get; private set; }
        public bool ResetRequested { get; private set; }
        public GyroCalibration Calibration => _calibration;
        public string FileName { get; private set; }

        private GyroCalibration _calibration;
        private Gyroscope _liveGyro; // updated from outside via Update()
        private bool _resetRequested;

        public GyroCalibrationWindow(GyroCalibration current, string filename = "")
        {
            _calibration = current;
            FileName = filename;

            InitializeComponent();
            LoadToUI(_calibration);
        }

        /// <summary>Called by WiiControl each frame to update the live readout.</summary>
        public void Update(Gyroscope gyro, bool available)
        {
            _liveGyro = gyro;
            _hasLiveGyro = available;
            string reportMode = GetReportMode(gyro);
            lblStatus.Text = _resetRequested
                ? "Orientation reset requested; close this window to apply it."
                : available
                    ? string.Format("Motion Plus active ({0} report mode)", reportMode)
                    : "Motion Plus unavailable";
            lblStatus.Foreground = available
                ? System.Windows.Media.Brushes.LightGreen
                : System.Windows.Media.Brushes.Orange;

            orientationPreview.Pitch = available ? gyro.Pitch : 0;
            orientationPreview.Yaw = available ? gyro.Yaw : 0;
            orientationPreview.Roll = available ? gyro.Roll : 0;
            orientationPreview.PitchAngle = available ? gyro.PitchAngle : 0;
            orientationPreview.YawAngle = available ? gyro.YawAngle : 0;
            orientationPreview.RollAngle = available ? gyro.RollAngle : 0;
            orientationPreview.RightX = available ? gyro.RightX : 1;
            orientationPreview.RightY = available ? gyro.RightY : 0;
            orientationPreview.RightZ = available ? gyro.RightZ : 0;
            orientationPreview.UpX = available ? gyro.UpX : 0;
            orientationPreview.UpY = available ? gyro.UpY : 1;
            orientationPreview.UpZ = available ? gyro.UpZ : 0;
            orientationPreview.ForwardX = available ? gyro.PointingX : 0;
            orientationPreview.ForwardY = available ? gyro.PointingY : 0;
            orientationPreview.ForwardZ = available ? gyro.PointingZ : 1;
            orientationPreview.UseOrientationBasis = available;
            orientationPreview.UseAbsoluteAngles = available;
            orientationPreview.Availability = available
                ? OrientationAvailability.Active
                : OrientationAvailability.Unavailable;
            orientationPreview.ReferenceActive = available && gyro.HasOrientationReference && !_resetRequested;
            orientationPreview.StatusText = _resetRequested
                ? "Reset requested"
                : available
                    ? string.Format("{0} report mode", reportMode)
                    : "Motion Plus unavailable";
            string referenceStatus = _resetRequested
                ? "Reference reset requested. The live controller will apply it when this window closes."
                : available && gyro.HasOrientationReference
                    ? "Runtime reference active"
                    : "Reference not established";
            if (available && gyro.GravityCorrectionActive)
                referenceStatus += " | Gravity correction active";
            else if (available && gyro.GravityCorrectionEligible)
                referenceStatus += " | Gravity correction eligible";
            lblReferenceStatus.Text = referenceStatus;

            lblLivePitch.Text      = $"{gyro.SpeedAngleX:F1} °/s";
            lblLiveYaw.Text        = $"{gyro.SpeedAngleY:F1} °/s";
            lblLiveRoll.Text       = $"{gyro.SpeedAngleZ:F1} °/s";
            lblLivePitchAngle.Text = $"{NormDeg(gyro.PitchAngle):F1}°";
            lblLiveYawAngle.Text   = $"{NormDeg(gyro.YawAngle):F1}°";
            lblLiveRollAngle.Text  = $"{NormDeg(gyro.RollAngle):F1}°";
            lblLivePitchNormalized.Text = $"angle {gyro.Pitch:F2} / speed {gyro.SpeedX:F2}";
            lblLiveYawNormalized.Text = $"angle {gyro.Yaw:F2} / speed {gyro.SpeedY:F2}";
            lblLiveRollNormalized.Text = $"angle {gyro.Roll:F2} / speed {gyro.SpeedZ:F2}";
        }

        public static string GetReportMode(Gyroscope gyro)
        {
            return gyro.slowX && gyro.slowY && gyro.slowZ
                ? "normal"
                : (!gyro.slowX && !gyro.slowY && !gyro.slowZ ? "fast" : "mixed");
        }

        private void LoadToUI(GyroCalibration cal)
        {
            sliderSpeedX.Value = cal.speedMaxX;
            sliderSpeedY.Value = cal.speedMaxY;
            sliderSpeedZ.Value = cal.speedMaxZ;

            sliderAngleX.Value = cal.angleRangeX;
            sliderAngleY.Value = cal.angleRangeY;
            sliderAngleZ.Value = cal.angleRangeZ;
            sliderGravityCorrection.Value = cal.gravityCorrectionStrength >= 0.05
                ? Math.Min(1, cal.gravityCorrectionStrength)
                : 0.5;
            sliderDeadzoneX.Maximum = Math.Min(40, Math.Max(0, sliderAngleX.Value - 1));
            sliderDeadzoneY.Maximum = Math.Min(40, Math.Max(0, sliderAngleY.Value - 1));
            sliderDeadzoneZ.Maximum = Math.Min(40, Math.Max(0, sliderAngleZ.Value - 1));
            sliderDeadzoneX.Value = Math.Min(sliderDeadzoneX.Maximum, Math.Max(0, cal.angleDeadzoneX));
            sliderDeadzoneY.Value = Math.Min(sliderDeadzoneY.Maximum, Math.Max(0, cal.angleDeadzoneY));
            sliderDeadzoneZ.Value = Math.Min(sliderDeadzoneZ.Maximum, Math.Max(0, cal.angleDeadzoneZ));

            lblCenterX.Text = $"{NormDeg(cal.angleCenterX):F1}°";
            lblCenterY.Text = $"{NormDeg(cal.angleCenterY):F1}°";
            lblCenterZ.Text = $"{NormDeg(cal.angleCenterZ):F1}°";
        }

        private bool ReadFromUI()
        {
            if (!ValidateAngleSettings())
                return false;

            _calibration.speedMaxX = sliderSpeedX.Value;
            _calibration.speedMaxY = sliderSpeedY.Value;
            _calibration.speedMaxZ = sliderSpeedZ.Value;

            _calibration.angleRangeX = sliderAngleX.Value;
            _calibration.angleRangeY = sliderAngleY.Value;
            _calibration.angleRangeZ = sliderAngleZ.Value;
            _calibration.angleDeadzoneX = sliderDeadzoneX.Value;
            _calibration.angleDeadzoneY = sliderDeadzoneY.Value;
            _calibration.angleDeadzoneZ = sliderDeadzoneZ.Value;
            _calibration.gravityCorrectionStrength = sliderGravityCorrection.Value;
            return true;
        }

        private bool ValidateAngleSettings()
        {
            if (sliderDeadzoneX.Value >= sliderAngleX.Value ||
                sliderDeadzoneY.Value >= sliderAngleY.Value ||
                sliderDeadzoneZ.Value >= sliderAngleZ.Value)
            {
                MessageBox.Show(
                    "Each angle dead zone must be smaller than its angle range.",
                    "Invalid gyro calibration",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            return true;
        }

        /// <summary>Converts a 0-360 angle to ±180 for display.</summary>
        private static double NormDeg(double angle)
        {
            if (angle > 180) return angle - 360;
            return angle;
        }

        #region Slider events

        private void SliderSpeedX_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
                lblSpeedX.Content = $"{e.NewValue:F0} °/s";
        }

        private void SliderSpeedY_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
                lblSpeedY.Content = $"{e.NewValue:F0} °/s";
        }

        private void SliderSpeedZ_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
                lblSpeedZ.Content = $"{e.NewValue:F0} °/s";
        }

        private void SliderAngleX_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
            {
                lblAngleX.Content = $"±{e.NewValue:F0}°";
                sliderDeadzoneX.Maximum = Math.Min(40, Math.Max(0, e.NewValue - 1));
            }
        }

        private void SliderAngleY_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
            {
                lblAngleY.Content = $"±{e.NewValue:F0}°";
                sliderDeadzoneY.Maximum = Math.Min(40, Math.Max(0, e.NewValue - 1));
            }
        }

        private void SliderAngleZ_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
            {
                lblAngleZ.Content = $"±{e.NewValue:F0}°";
                sliderDeadzoneZ.Maximum = Math.Min(40, Math.Max(0, e.NewValue - 1));
            }
        }

        private void SliderDeadzoneX_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
                lblDeadzoneX.Content = $"{e.NewValue:F0}°";
        }

        private void SliderDeadzoneY_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
                lblDeadzoneY.Content = $"{e.NewValue:F0}°";
        }

        private void SliderDeadzoneZ_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
                lblDeadzoneZ.Content = $"{e.NewValue:F0}°";
        }

        private void SliderGravityCorrection_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsInitialized)
                lblGravityCorrection.Content = $"{e.NewValue * 100:F0}%";
        }

        #endregion

        private void BtnSetCenter_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasLiveGyro)
                return;

            _calibration.angleCenterX = _liveGyro.PitchAngle;
            _calibration.angleCenterY = _liveGyro.YawAngle;
            _calibration.angleCenterZ = _liveGyro.RollAngle;

            lblCenterX.Text = $"{NormDeg(_liveGyro.PitchAngle):F1}°";
            lblCenterY.Text = $"{NormDeg(_liveGyro.YawAngle):F1}°";
            lblCenterZ.Text = $"{NormDeg(_liveGyro.RollAngle):F1}°";
        }

        private bool _hasLiveGyro;

        private void BtnResetOrientation_Click(object sender, RoutedEventArgs e)
        {
            if (_hasLiveGyro)
            {
                ResetRequested = true;
                _resetRequested = true;
                Update(_liveGyro, true);
            }
        }

        private void BtnAccept_Click(object sender, RoutedEventArgs e)
        {
            if (!ReadFromUI())
                return;
            Apply = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!ReadFromUI())
                return;

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = string.IsNullOrEmpty(FileName) ? "gyro_calibration" : FileName,
                DefaultExt = ".gyr",
                Filter = App.GYRO_CAL_FILTER
            };

            if (dialog.ShowDialog() == true)
            {
                if (App.SaveToFile(dialog.FileName, _calibration))
                    FileName = dialog.FileName;
            }
        }

        private void BtnLoad_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                FileName = string.IsNullOrEmpty(FileName) ? "gyro_calibration" : FileName,
                DefaultExt = ".gyr",
                Filter = App.GYRO_CAL_FILTER
            };

            if (dialog.ShowDialog() == true && dialog.CheckFileExists)
            {
                if (App.LoadFromFile(dialog.FileName, out GyroCalibration loaded))
                {
                    FileName = dialog.FileName;
                    _calibration = loaded;
                    LoadToUI(_calibration);
                }
                else
                {
                    MessageBox.Show(
                        Shared.Globalization.TranslateFormat("Calibration_Load_Error_Msg", dialog.FileName),
                        Shared.Globalization.Translate("Calibration_Load_Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}
