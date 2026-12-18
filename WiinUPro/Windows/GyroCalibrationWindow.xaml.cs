using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NintrollerLib;

namespace WiinUPro.Windows
{
    /// <summary>
    /// Interaction logic for GyroCalibrationWindow.xaml
    /// </summary>
    public partial class GyroCalibrationWindow : Window
    {
        private enum GuidedCaptureStage
        {
            None = 0,
            WaitingTopLeft = 1,
            WaitingBottomRight = 2
        }

        public event Action<GyroResetMode?> LiveResetRequested;
        public event Action<GyroCalibration> LiveCalibrationPreviewChanged;

        public bool Apply { get; private set; }
        public bool ResetRequested { get; private set; }
        public GyroResetMode? RequestedResetMode { get; private set; }
        public GyroCalibration Calibration => _calibration;
        public string FileName { get; private set; }

        private GyroCalibration _calibration;
        private Gyroscope _liveGyro;
        private bool _hasLiveGyro;
        private bool _isLoadingUI;
        private bool _syncingDeadzones;

        private GuidedCaptureStage _guidedStage;
        private bool _previousCaptureButtonDown;
        private bool _hasTopLeftCorner;
        private double _topLeftYaw;
        private double _topLeftPitch;
        private bool _hasBottomRightCorner;
        private double _bottomRightYaw;
        private double _bottomRightPitch;

        public GyroCalibrationWindow(GyroCalibration current, string filename = "")
        {
            _calibration = SanitizeCalibration(current);
            FileName = filename;

            InitializeComponent();
            LoadToUI(_calibration);
        }

        /// <summary>Called each frame to update the live readout and capture triggers.</summary>
        public void Update(Gyroscope gyro, bool available)
        {
            Update(gyro, available, false);
        }

        /// <summary>Called each frame with optional Wiimote A button state for guided corner capture.</summary>
        public void Update(Gyroscope gyro, bool available, bool captureButtonDown)
        {
            _liveGyro = gyro;
            _hasLiveGyro = available;

            bool captureRisingEdge = captureButtonDown && !_previousCaptureButtonDown;
            _previousCaptureButtonDown = captureButtonDown;
            if (available && captureRisingEdge && _guidedStage != GuidedCaptureStage.None)
            {
                HandleGuidedCaptureTrigger();
            }

            lblStatus.Text = available
                ? "Motion Plus active"
                : "Motion Plus unavailable";
            lblStatus.Foreground = available ? Brushes.LightGreen : Brushes.Orange;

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
            orientationPreview.ReferenceActive = available && gyro.HasOrientationReference;
            orientationPreview.StatusText = available ? string.Empty : "Motion Plus unavailable";

            string referenceStatus = available && gyro.HasOrientationReference
                ? (gyro.GravityCorrectionActive ? "Tracking active (gravity drift correction on)" : "Tracking active")
                : "Reference not established";
            lblReferenceStatus.Text = referenceStatus;

            lblLivePitch.Text = $"{gyro.SpeedAngleX:F1} °/s";
            lblLiveYaw.Text = $"{gyro.SpeedAngleY:F1} °/s";
            lblLiveRoll.Text = $"{gyro.SpeedAngleZ:F1} °/s";
            lblLivePitchAngle.Text = $"{NormDeg(gyro.PitchAngle):F1}°";
            lblLiveYawAngle.Text = $"{NormDeg(gyro.YawAngle):F1}°";
            lblLiveRollAngle.Text = $"{NormDeg(gyro.RollAngle):F1}°";

            UpdateVisualizers(gyro, available);
        }

        public static string GetReportMode(Gyroscope gyro)
        {
            return gyro.slowX && gyro.slowY && gyro.slowZ
                ? "normal"
                : (!gyro.slowX && !gyro.slowY && !gyro.slowZ ? "fast" : "mixed");
        }

        private void UpdateVisualizers(Gyroscope gyro, bool available)
        {
            double pointerX = available ? Math.Max(-1d, Math.Min(1d, gyro.PointerX)) : 0d;
            double pointerY = available ? Math.Max(-1d, Math.Min(1d, gyro.PointerY)) : 0d;
            Canvas.SetLeft(pointerDot, 105d + pointerX * 95d - 5d);
            Canvas.SetTop(pointerDot, 70d - pointerY * 60d - 5d);
            lblPointerNorm.Text = $"X: {pointerX:F2}   Y: {pointerY:F2}";

            double halfSpanX = GyroCalibration.HasValidPointerBounds(_calibration)
                ? (_calibration.pointerMaxX - _calibration.pointerMinX) * 0.5
                : _calibration.angleRangeY;
            double halfSpanY = GyroCalibration.HasValidPointerBounds(_calibration)
                ? (_calibration.pointerMaxY - _calibration.pointerMinY) * 0.5
                : _calibration.angleRangeX;
            double dzXRatio = halfSpanX > 0 ? Math.Min(1d, _calibration.pointerDeadzone / halfSpanX) : 0d;
            double dzYRatio = halfSpanY > 0 ? Math.Min(1d, _calibration.pointerDeadzone / halfSpanY) : 0d;
            double dzW = dzXRatio * 190d;
            double dzH = dzYRatio * 120d;
            pointerDeadzoneVisual.Width = dzW;
            pointerDeadzoneVisual.Height = dzH;
            Canvas.SetLeft(pointerDeadzoneVisual, 105d - dzW * 0.5d);
            Canvas.SetTop(pointerDeadzoneVisual, 70d - dzH * 0.5d);

            double tiltYaw = available ? Math.Max(-1d, Math.Min(1d, gyro.Yaw)) : 0d;
            double tiltPitch = available ? Math.Max(-1d, Math.Min(1d, gyro.Pitch)) : 0d;
            double tiltRoll = available ? Math.Max(-1d, Math.Min(1d, gyro.Roll)) : 0d;
            Canvas.SetLeft(tiltStickDot, 90d + tiltYaw * 80d - 6d);
            Canvas.SetTop(tiltStickDot, 90d - tiltPitch * 80d - 6d);
            lblTiltNorm.Text = $"Pitch: {tiltPitch:F2}   Yaw: {tiltYaw:F2}   Roll: {tiltRoll:F2}";

            double ringW = _calibration.angleRangeY > 0
                ? Math.Min(1d, _calibration.angleDeadzoneY / _calibration.angleRangeY) * 160d
                : 0d;
            double ringH = _calibration.angleRangeX > 0
                ? Math.Min(1d, _calibration.angleDeadzoneX / _calibration.angleRangeX) * 160d
                : 0d;
            tiltDeadzoneRing.Width = ringW;
            tiltDeadzoneRing.Height = ringH;
            Canvas.SetLeft(tiltDeadzoneRing, 90d - ringW * 0.5d);
            Canvas.SetTop(tiltDeadzoneRing, 90d - ringH * 0.5d);

            UpdateHotspotVisualizers(gyro, available);
        }

        private void UpdateHotspotVisualizers(Gyroscope gyro, bool available)
        {
            Brush inactiveBg = new SolidColorBrush(Color.FromRgb(0x18, 0x1C, 0x20));
            Brush postureActiveBg = new SolidColorBrush(Color.FromRgb(0x1D, 0x4E, 0x89));
            Brush flickActiveBg = new SolidColorBrush(Color.FromRgb(0xC9, 0x64, 0x18));
            Brush diagonalDisabledBg = new SolidColorBrush(Color.FromRgb(0x12, 0x14, 0x17));

            GyroPosture posture = available ? gyro.CurrentPosture : GyroPosture.Upright;
            postureUprightBadge.Background = available && posture == GyroPosture.Upright ? postureActiveBg : inactiveBg;
            postureLeftSideBadge.Background = available && posture == GyroPosture.LeftSide ? postureActiveBg : inactiveBg;
            postureRightSideBadge.Background = available && posture == GyroPosture.RightSide ? postureActiveBg : inactiveBg;
            postureUpsideDownBadge.Background = available && posture == GyroPosture.UpsideDown ? postureActiveBg : inactiveBg;

            GyroFlickDirection activeFlick = available ? gyro.ActiveFlick : GyroFlickDirection.None;
            bool eightWay = chkFlickEightWay.IsChecked ?? false;
            flickUpCell.Background = activeFlick == GyroFlickDirection.Up ? flickActiveBg : inactiveBg;
            flickDownCell.Background = activeFlick == GyroFlickDirection.Down ? flickActiveBg : inactiveBg;
            flickLeftCell.Background = activeFlick == GyroFlickDirection.Left ? flickActiveBg : inactiveBg;
            flickRightCell.Background = activeFlick == GyroFlickDirection.Right ? flickActiveBg : inactiveBg;
            flickRollLeftCell.Background = activeFlick == GyroFlickDirection.RollLeft ? flickActiveBg : inactiveBg;
            flickRollRightCell.Background = activeFlick == GyroFlickDirection.RollRight ? flickActiveBg : inactiveBg;

            flickUpLeftCell.Background = !eightWay ? diagonalDisabledBg : (activeFlick == GyroFlickDirection.UpLeft ? flickActiveBg : inactiveBg);
            flickUpRightCell.Background = !eightWay ? diagonalDisabledBg : (activeFlick == GyroFlickDirection.UpRight ? flickActiveBg : inactiveBg);
            flickDownLeftCell.Background = !eightWay ? diagonalDisabledBg : (activeFlick == GyroFlickDirection.DownLeft ? flickActiveBg : inactiveBg);
            flickDownRightCell.Background = !eightWay ? diagonalDisabledBg : (activeFlick == GyroFlickDirection.DownRight ? flickActiveBg : inactiveBg);
            double diagOpacity = eightWay ? 1.0 : 0.35;
            flickUpLeftCell.Opacity = diagOpacity;
            flickUpRightCell.Opacity = diagOpacity;
            flickDownLeftCell.Opacity = diagOpacity;
            flickDownRightCell.Opacity = diagOpacity;

            lblLastFlick.Text = available && gyro.LastTriggeredFlick != GyroFlickDirection.None
                ? $"Last Flick: {gyro.LastTriggeredFlickPosture} + {gyro.LastTriggeredFlick}"
                : "Last Flick: None";
        }

        private static GyroCalibration SanitizeCalibration(GyroCalibration cal)
        {
            if (cal.speedMaxX <= 0) cal.speedMaxX = GyroCalibration.Default.speedMaxX;
            if (cal.speedMaxY <= 0) cal.speedMaxY = GyroCalibration.Default.speedMaxY;
            if (cal.speedMaxZ <= 0) cal.speedMaxZ = GyroCalibration.Default.speedMaxZ;
            if (cal.angleRangeX <= 0) cal.angleRangeX = GyroCalibration.Default.angleRangeX;
            if (cal.angleRangeY <= 0) cal.angleRangeY = GyroCalibration.Default.angleRangeY;
            if (cal.angleRangeZ <= 0) cal.angleRangeZ = GyroCalibration.Default.angleRangeZ;
            if (cal.gravityCorrectionStrength < 0.05 || cal.gravityCorrectionStrength > 1.0)
                cal.gravityCorrectionStrength = GyroCalibration.Default.gravityCorrectionStrength;
            if (cal.pointerMaxX <= cal.pointerMinX)
            {
                cal.pointerMinX = -45.0;
                cal.pointerMaxX = 45.0;
            }
            if (cal.pointerMaxY <= cal.pointerMinY)
            {
                cal.pointerMinY = -45.0;
                cal.pointerMaxY = 45.0;
            }
            if (cal.flickThreshold <= 0) cal.flickThreshold = GyroCalibration.Default.flickThreshold;
            if (cal.flickPulseMs <= 0) cal.flickPulseMs = GyroCalibration.Default.flickPulseMs;
            if (cal.flickCooldownMs <= 0) cal.flickCooldownMs = GyroCalibration.Default.flickCooldownMs;
            return cal;
        }

        private void LoadToUI(GyroCalibration cal)
        {
            _isLoadingUI = true;
            try
            {
                cal = SanitizeCalibration(cal);
                _calibration = cal;

                comboResetMode.SelectedIndex = cal.resetMode == GyroResetMode.AllAxes ? 1 : 0;

                chkUsePointerBounds.IsChecked = cal.usePointerBounds;
                sliderPointerDeadzone.Value = Math.Max(0, Math.Min(15, cal.pointerDeadzone));
                lblPointerDeadzone.Text = $"{sliderPointerDeadzone.Value:F1}°";

                _hasTopLeftCorner = cal.usePointerBounds;
                _topLeftYaw = cal.pointerMinX;
                _topLeftPitch = cal.pointerMaxY;
                _hasBottomRightCorner = cal.usePointerBounds;
                _bottomRightYaw = cal.pointerMaxX;
                _bottomRightPitch = cal.pointerMinY;
                UpdatePointerBoundsSummary();

                sliderAngleX.Value = cal.angleRangeX;
                sliderAngleY.Value = cal.angleRangeY;
                sliderAngleZ.Value = cal.angleRangeZ;
                lblAngleX.Text = $"±{cal.angleRangeX:F0}°";
                lblAngleY.Text = $"±{cal.angleRangeY:F0}°";
                lblAngleZ.Text = $"±{cal.angleRangeZ:F0}°";

                sliderDeadzoneX.Maximum = Math.Min(40, Math.Max(0, sliderAngleX.Value - 1));
                sliderDeadzoneY.Maximum = Math.Min(40, Math.Max(0, sliderAngleY.Value - 1));
                sliderDeadzoneZ.Maximum = Math.Min(40, Math.Max(0, sliderAngleZ.Value - 1));
                sliderDeadzoneX.Value = Math.Min(sliderDeadzoneX.Maximum, Math.Max(0, cal.angleDeadzoneX));
                sliderDeadzoneY.Value = Math.Min(sliderDeadzoneY.Maximum, Math.Max(0, cal.angleDeadzoneY));
                sliderDeadzoneZ.Value = Math.Min(sliderDeadzoneZ.Maximum, Math.Max(0, cal.angleDeadzoneZ));
                lblDeadzoneX.Text = $"{sliderDeadzoneX.Value:F0}°";
                lblDeadzoneY.Text = $"{sliderDeadzoneY.Value:F0}°";
                lblDeadzoneZ.Text = $"{sliderDeadzoneZ.Value:F0}°";

                _syncingDeadzones = true;
                sliderTiltDeadzone.Maximum = Math.Min(30, Math.Max(0, Math.Min(sliderAngleX.Value, sliderAngleY.Value) - 1));
                sliderTiltDeadzone.Value = Math.Min(sliderTiltDeadzone.Maximum, Math.Round((sliderDeadzoneX.Value + sliderDeadzoneY.Value) * 0.5));
                lblTiltDeadzone.Text = $"{sliderTiltDeadzone.Value:F0}°";
                _syncingDeadzones = false;

                sliderSpeedX.Value = cal.speedMaxX;
                sliderSpeedY.Value = cal.speedMaxY;
                sliderSpeedZ.Value = cal.speedMaxZ;
                lblSpeedX.Text = $"{cal.speedMaxX:F0} °/s";
                lblSpeedY.Text = $"{cal.speedMaxY:F0} °/s";
                lblSpeedZ.Text = $"{cal.speedMaxZ:F0} °/s";

                sliderSpeedDeadzone.Value = Math.Max(0, Math.Min(10, cal.speedDeadzone));
                lblSpeedDeadzone.Text = $"{sliderSpeedDeadzone.Value:F1} °/s";

                sliderGravityCorrection.Value = cal.gravityCorrectionStrength;
                lblGravityCorrection.Text = $"{cal.gravityCorrectionStrength * 100:F0}%";

                sliderFlickThreshold.Value = Math.Max(40, Math.Min(600, cal.flickThreshold));
                lblFlickThreshold.Text = $"{sliderFlickThreshold.Value:F0} °/s";
                sliderFlickPulse.Value = Math.Max(30, Math.Min(300, cal.flickPulseMs));
                lblFlickPulse.Text = $"{sliderFlickPulse.Value:F0} ms";
                sliderFlickCooldown.Value = Math.Max(80, Math.Min(600, cal.flickCooldownMs));
                lblFlickCooldown.Text = $"{sliderFlickCooldown.Value:F0} ms";
                chkFlickEightWay.IsChecked = cal.flickEightWay;

                UpdateNeutralPoseLabel();
            }
            finally
            {
                _isLoadingUI = false;
            }
        }

        private void ReadIntoCalibration()
        {
            _calibration.resetMode = comboResetMode.SelectedIndex == 1
                ? GyroResetMode.AllAxes
                : GyroResetMode.AimYawAndPitch;

            _calibration.usePointerBounds = chkUsePointerBounds.IsChecked ?? false;
            _calibration.pointerDeadzone = sliderPointerDeadzone.Value;

            _calibration.speedMaxX = sliderSpeedX.Value;
            _calibration.speedMaxY = sliderSpeedY.Value;
            _calibration.speedMaxZ = sliderSpeedZ.Value;
            _calibration.speedDeadzone = sliderSpeedDeadzone.Value;

            _calibration.angleRangeX = sliderAngleX.Value;
            _calibration.angleRangeY = sliderAngleY.Value;
            _calibration.angleRangeZ = sliderAngleZ.Value;
            _calibration.angleDeadzoneX = sliderDeadzoneX.Value;
            _calibration.angleDeadzoneY = sliderDeadzoneY.Value;
            _calibration.angleDeadzoneZ = sliderDeadzoneZ.Value;
            _calibration.gravityCorrectionStrength = sliderGravityCorrection.Value;

            _calibration.flickThreshold = sliderFlickThreshold.Value;
            _calibration.flickPulseMs = sliderFlickPulse.Value;
            _calibration.flickCooldownMs = sliderFlickCooldown.Value;
            _calibration.flickEightWay = chkFlickEightWay.IsChecked ?? false;
        }

        private void NotifyPreviewChanged()
        {
            if (_isLoadingUI || !IsInitialized)
                return;

            ReadIntoCalibration();
            LiveCalibrationPreviewChanged?.Invoke(_calibration);
        }

        private bool ValidateSettings()
        {
            ReadIntoCalibration();

            if (_calibration.angleDeadzoneX >= _calibration.angleRangeX ||
                _calibration.angleDeadzoneY >= _calibration.angleRangeY ||
                _calibration.angleDeadzoneZ >= _calibration.angleRangeZ)
            {
                MessageBox.Show(
                    "Each tilt dead zone must be smaller than its tilt range.",
                    "Invalid gyro calibration",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            if (_calibration.usePointerBounds && !GyroCalibration.HasValidPointerBounds(_calibration))
            {
                MessageBox.Show(
                    "Captured pointer bounds are too narrow. Capture both Top-Left and Bottom-Right corners separated by at least 2°.",
                    "Invalid pointer bounds",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            return true;
        }

        private void UpdatePointerBoundsSummary()
        {
            lblPointerBoundsSummary.Text =
                $"Horizontal (Yaw): {_calibration.pointerMinX:F1}° to {_calibration.pointerMaxX:F1}°  |  " +
                $"Vertical (Pitch): {_calibration.pointerMinY:F1}° to {_calibration.pointerMaxY:F1}°";
        }

        private void UpdateNeutralPoseLabel()
        {
            lblNeutralPose.Text =
                $"Saved neutral tilt: Pitch {NormDeg(_calibration.angleCenterX):F1}°, Roll {NormDeg(_calibration.angleCenterZ):F1}°";
        }

        private static double NormDeg(double angle)
        {
            angle %= 360d;
            if (angle > 180d) angle -= 360d;
            if (angle < -180d) angle += 360d;
            return angle;
        }

        #region Guided & Manual Corner Capture

        private void BtnGuidedPointerCapture_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasLiveGyro)
            {
                lblPointerCaptureStatus.Text = "Motion Plus must be active before starting guided capture.";
                return;
            }

            if (_guidedStage != GuidedCaptureStage.None)
            {
                _guidedStage = GuidedCaptureStage.None;
                btnGuidedPointerCapture.Content = "Guided A-Button Capture";
                lblPointerCaptureStatus.Text = "Guided capture cancelled.";
                return;
            }

            _hasTopLeftCorner = false;
            _hasBottomRightCorner = false;
            _guidedStage = GuidedCaptureStage.WaitingTopLeft;
            btnGuidedPointerCapture.Content = "Cancel Guided Capture";
            lblPointerCaptureStatus.Text = "Step 1/2: Point at the TOP-LEFT corner of your screen and press A (or click Capture Top-Left).";
        }

        private void HandleGuidedCaptureTrigger()
        {
            if (_guidedStage == GuidedCaptureStage.WaitingTopLeft)
            {
                CaptureTopLeftCorner();
                _guidedStage = GuidedCaptureStage.WaitingBottomRight;
                lblPointerCaptureStatus.Text = "Step 2/2: Point at the BOTTOM-RIGHT corner of your screen and press A.";
            }
            else if (_guidedStage == GuidedCaptureStage.WaitingBottomRight)
            {
                CaptureBottomRightCorner();
                _guidedStage = GuidedCaptureStage.None;
                btnGuidedPointerCapture.Content = "Guided A-Button Capture";
            }
        }

        private void BtnCaptureTopLeft_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasLiveGyro)
                return;

            CaptureTopLeftCorner();
            if (_guidedStage == GuidedCaptureStage.WaitingTopLeft)
            {
                _guidedStage = GuidedCaptureStage.WaitingBottomRight;
                lblPointerCaptureStatus.Text = "Step 2/2: Point at the BOTTOM-RIGHT corner of your screen and press A (or click Capture Bottom-Right).";
            }
        }

        private void BtnCaptureBottomRight_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasLiveGyro)
                return;

            CaptureBottomRightCorner();
            if (_guidedStage == GuidedCaptureStage.WaitingBottomRight)
            {
                _guidedStage = GuidedCaptureStage.None;
                btnGuidedPointerCapture.Content = "Guided A-Button Capture";
            }
        }

        private void CaptureTopLeftCorner()
        {
            _liveGyro.GetPointerAngles(out _topLeftYaw, out _topLeftPitch);
            _hasTopLeftCorner = true;
            lblPointerCaptureStatus.Text = $"Captured Top-Left ({_topLeftYaw:F1}°, {_topLeftPitch:F1}°).";
            ApplyCapturedCornersIfReady();
        }

        private void CaptureBottomRightCorner()
        {
            _liveGyro.GetPointerAngles(out _bottomRightYaw, out _bottomRightPitch);
            _hasBottomRightCorner = true;
            lblPointerCaptureStatus.Text = $"Captured Bottom-Right ({_bottomRightYaw:F1}°, {_bottomRightPitch:F1}°).";
            ApplyCapturedCornersIfReady();
        }

        private void ApplyCapturedCornersIfReady()
        {
            if (!_hasTopLeftCorner || !_hasBottomRightCorner)
                return;

            double minX = Math.Min(_topLeftYaw, _bottomRightYaw);
            double maxX = Math.Max(_topLeftYaw, _bottomRightYaw);
            double minY = Math.Min(_topLeftPitch, _bottomRightPitch);
            double maxY = Math.Max(_topLeftPitch, _bottomRightPitch);

            if (maxX - minX < 4.0 || maxY - minY < 4.0)
            {
                lblPointerCaptureStatus.Text = "Corners were too close together (< 4°). Aim distinctly at Top-Left then Bottom-Right and try again.";
                return;
            }

            _calibration.pointerMinX = minX;
            _calibration.pointerMaxX = maxX;
            _calibration.pointerMinY = minY;
            _calibration.pointerMaxY = maxY;
            _calibration.usePointerBounds = true;

            _isLoadingUI = true;
            chkUsePointerBounds.IsChecked = true;
            _isLoadingUI = false;

            UpdatePointerBoundsSummary();
            lblPointerCaptureStatus.Text = "Corner bounds calibrated! Move the Wiimote to test the Live Pointer Area.";
            NotifyPreviewChanged();
        }

        private void BtnResetPointerBounds_Click(object sender, RoutedEventArgs e)
        {
            _guidedStage = GuidedCaptureStage.None;
            btnGuidedPointerCapture.Content = "Guided A-Button Capture";
            _hasTopLeftCorner = false;
            _hasBottomRightCorner = false;
            _calibration.usePointerBounds = false;
            _calibration.pointerMinX = -45.0;
            _calibration.pointerMaxX = 45.0;
            _calibration.pointerMinY = -45.0;
            _calibration.pointerMaxY = 45.0;
            _calibration.pointerDeadzone = 0.0;

            _isLoadingUI = true;
            chkUsePointerBounds.IsChecked = false;
            sliderPointerDeadzone.Value = 0.0;
            lblPointerDeadzone.Text = "0.0°";
            _isLoadingUI = false;

            UpdatePointerBoundsSummary();
            lblPointerCaptureStatus.Text = "Pointer bounds reset to symmetrical ±45° fallback.";
            NotifyPreviewChanged();
        }

        #endregion

        #region Control Events

        private void ComboResetMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            NotifyPreviewChanged();
        }

        private void ChkUsePointerBounds_Changed(object sender, RoutedEventArgs e)
        {
            NotifyPreviewChanged();
        }

        private void SliderPointerDeadzone_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblPointerDeadzone.Text = $"{e.NewValue:F1}°";
            NotifyPreviewChanged();
        }

        private void SliderAngleX_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblAngleX.Text = $"±{e.NewValue:F0}°";
            sliderDeadzoneX.Maximum = Math.Min(40, Math.Max(0, e.NewValue - 1));
            sliderTiltDeadzone.Maximum = Math.Min(30, Math.Max(0, Math.Min(sliderAngleX.Value, sliderAngleY.Value) - 1));
            NotifyPreviewChanged();
        }

        private void SliderAngleY_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblAngleY.Text = $"±{e.NewValue:F0}°";
            sliderDeadzoneY.Maximum = Math.Min(40, Math.Max(0, e.NewValue - 1));
            sliderTiltDeadzone.Maximum = Math.Min(30, Math.Max(0, Math.Min(sliderAngleX.Value, sliderAngleY.Value) - 1));
            NotifyPreviewChanged();
        }

        private void SliderAngleZ_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblAngleZ.Text = $"±{e.NewValue:F0}°";
            sliderDeadzoneZ.Maximum = Math.Min(40, Math.Max(0, e.NewValue - 1));
            NotifyPreviewChanged();
        }

        private void SliderTiltDeadzone_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized || _syncingDeadzones) return;

            _syncingDeadzones = true;
            lblTiltDeadzone.Text = $"{e.NewValue:F0}°";
            sliderDeadzoneX.Value = Math.Min(sliderDeadzoneX.Maximum, e.NewValue);
            sliderDeadzoneY.Value = Math.Min(sliderDeadzoneY.Maximum, e.NewValue);
            _syncingDeadzones = false;

            NotifyPreviewChanged();
        }

        private void SliderDeadzoneX_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblDeadzoneX.Text = $"{e.NewValue:F0}°";
            if (!_syncingDeadzones)
            {
                _syncingDeadzones = true;
                sliderTiltDeadzone.Value = Math.Min(sliderTiltDeadzone.Maximum, Math.Round((sliderDeadzoneX.Value + sliderDeadzoneY.Value) * 0.5));
                lblTiltDeadzone.Text = $"{sliderTiltDeadzone.Value:F0}°";
                _syncingDeadzones = false;
            }
            NotifyPreviewChanged();
        }

        private void SliderDeadzoneY_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblDeadzoneY.Text = $"{e.NewValue:F0}°";
            if (!_syncingDeadzones)
            {
                _syncingDeadzones = true;
                sliderTiltDeadzone.Value = Math.Min(sliderTiltDeadzone.Maximum, Math.Round((sliderDeadzoneX.Value + sliderDeadzoneY.Value) * 0.5));
                lblTiltDeadzone.Text = $"{sliderTiltDeadzone.Value:F0}°";
                _syncingDeadzones = false;
            }
            NotifyPreviewChanged();
        }

        private void SliderDeadzoneZ_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblDeadzoneZ.Text = $"{e.NewValue:F0}°";
            NotifyPreviewChanged();
        }

        private void SliderSpeedX_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblSpeedX.Text = $"{e.NewValue:F0} °/s";
            NotifyPreviewChanged();
        }

        private void SliderSpeedY_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblSpeedY.Text = $"{e.NewValue:F0} °/s";
            NotifyPreviewChanged();
        }

        private void SliderSpeedZ_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblSpeedZ.Text = $"{e.NewValue:F0} °/s";
            NotifyPreviewChanged();
        }

        private void SliderSpeedDeadzone_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblSpeedDeadzone.Text = $"{e.NewValue:F1} °/s";
            NotifyPreviewChanged();
        }

        private void SliderFlickThreshold_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblFlickThreshold.Text = $"{e.NewValue:F0} °/s";
            NotifyPreviewChanged();
        }

        private void SliderFlickPulse_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblFlickPulse.Text = $"{e.NewValue:F0} ms";
            NotifyPreviewChanged();
        }

        private void SliderFlickCooldown_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblFlickCooldown.Text = $"{e.NewValue:F0} ms";
            NotifyPreviewChanged();
        }

        private void ChkFlickEightWay_Changed(object sender, RoutedEventArgs e)
        {
            NotifyPreviewChanged();
        }

        private void SliderGravityCorrection_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblGravityCorrection.Text = $"{e.NewValue * 100:F0}%";
            NotifyPreviewChanged();
        }

        private void BtnSetCenter_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasLiveGyro)
                return;

            ReadIntoCalibration();
            _liveGyro.GetWorldPitchAndRoll(out double worldPitch, out double worldRoll);
            _calibration.angleCenterX = worldPitch;
            _calibration.angleCenterY = 0;
            _calibration.angleCenterZ = _calibration.resetMode == GyroResetMode.AllAxes ? worldRoll : 0;
            UpdateNeutralPoseLabel();

            if (LiveResetRequested != null)
            {
                LiveResetRequested(_calibration.resetMode);
            }
            else
            {
                ResetRequested = true;
                RequestedResetMode = _calibration.resetMode;
            }
            NotifyPreviewChanged();
        }

        private void BtnClearCenter_Click(object sender, RoutedEventArgs e)
        {
            _calibration.angleCenterX = 0;
            _calibration.angleCenterY = 0;
            _calibration.angleCenterZ = 0;
            UpdateNeutralPoseLabel();
            NotifyPreviewChanged();
        }

        private void BtnResetOrientation_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasLiveGyro)
                return;

            ReadIntoCalibration();
            if (LiveResetRequested != null)
            {
                LiveResetRequested(_calibration.resetMode);
            }
            else
            {
                ResetRequested = true;
                RequestedResetMode = _calibration.resetMode;
                Update(_liveGyro, true);
            }
        }

        private void BtnAccept_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateSettings())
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
            if (!ValidateSettings())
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
                    LoadToUI(loaded);
                    NotifyPreviewChanged();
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

        #endregion
    }
}
