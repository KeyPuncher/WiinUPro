using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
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
        public bool IsGestureRecording => _isGestureRecording;
        public bool IsSuppressingAssignments => _isSuppressingAssignments;

        private GyroCalibration _calibration;
        private Gyroscope _liveGyro;
        private bool _hasLiveGyro;
        private bool _isLoadingUI;
        private bool _syncingDeadzones;
        private int _selectedGestureSlot;
        private bool _manualRecording;
        private bool _clutchRecording;
        private volatile bool _isGestureRecording;
        private volatile bool _isSuppressingAssignments;
        private bool _prevRecordButtonDown;
        private long _lastGestureSampleTicks;
        private double _recX;
        private double _recY;
        private double _recPeakSpeed;
        private readonly List<GyroGesturePoint> _recordingRaw = new List<GyroGesturePoint>();
        private struct LiveMeterSample
        {
            public double Time;
            public double X;
            public double Y;
            public double Speed;
        }
        private DispatcherTimer _gesturePlaybackTimer;
        private long _playbackStartTicks;
        private double _playbackPlayDuration = 1.2;
        private List<Point> _playbackCanvasPts = new List<Point>();
        private List<Point> _playbackNormAngles = new List<Point>();
        private long _lastMeterTicks;
        private double _meterX;
        private double _meterY;
        private readonly List<LiveMeterSample> _liveMeterSamples = new List<LiveMeterSample>(90);
        private double _latestMeterSpan;
        private double _latestMeterSpeed;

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
            _gesturePlaybackTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
            _gesturePlaybackTimer.Tick += GesturePlaybackTimer_Tick;
            Closed += (s, args) =>
            {
                _gesturePlaybackTimer.Stop();
                _isGestureRecording = false;
                _isSuppressingAssignments = false;
            };
            LoadToUI(_calibration);
            UpdateSuppressingAssignmentsFlag();
        }

        /// <summary>Called each frame to update the live readout and capture triggers.</summary>
        public void Update(Gyroscope gyro, bool available)
        {
            Update(gyro, available, new CoreButtons());
        }

        /// <summary>Called each frame with optional Wiimote A button state for guided corner capture.</summary>
        public void Update(Gyroscope gyro, bool available, bool captureButtonDown)
        {
            Update(gyro, available, new CoreButtons { A = captureButtonDown });
        }

        /// <summary>Called each frame with full Wiimote core buttons for pointer capture and push-to-record gestures.</summary>
        public void Update(Gyroscope gyro, bool available, CoreButtons buttons)
        {
            _liveGyro = gyro;
            _hasLiveGyro = available;

            bool captureButtonDown = buttons.A;
            bool captureRisingEdge = captureButtonDown && !_previousCaptureButtonDown;
            _previousCaptureButtonDown = captureButtonDown;
            if (available && captureRisingEdge && _guidedStage != GuidedCaptureStage.None)
            {
                HandleGuidedCaptureTrigger();
            }

            UpdateGestureRecording(gyro, available, buttons);
            UpdateLiveGestureMeters(gyro, available);

            lblStatus.Text = available
                ? "Motion Plus active"
                : "Motion Plus unavailable";
            lblStatus.Foreground = available ? StatusActiveBrush : StatusWarningBrush;

            orientationPreview.BeginUpdate();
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
            orientationPreview.EndUpdate();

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

        private static readonly Brush HotspotInactiveBg = CreateFrozenBrush(0x18, 0x1C, 0x20);
        private static readonly Brush HotspotPostureActiveBg = CreateFrozenBrush(0x1D, 0x4E, 0x89);
        private static readonly Brush HotspotFlickActiveBg = CreateFrozenBrush(0xC9, 0x64, 0x18);
        private static readonly Brush HotspotDiagonalDisabledBg = CreateFrozenBrush(0x12, 0x14, 0x17);
        private static readonly Brush StatusActiveBrush = CreateFrozenBrush(0x14, 0x53, 0x2D);
        private static readonly Brush StatusWarningBrush = CreateFrozenBrush(0x9A, 0x34, 0x12);
        private static readonly Brush StatusRecordingBrush = CreateFrozenBrush(0x78, 0x35, 0x0F);
        private static readonly Brush StatusNeutralBrush = CreateFrozenBrush(0x26, 0x26, 0x26);

        private static Brush CreateFrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private void UpdateHotspotVisualizers(Gyroscope gyro, bool available)
        {
            Brush inactiveBg = HotspotInactiveBg;
            Brush postureActiveBg = HotspotPostureActiveBg;
            Brush flickActiveBg = HotspotFlickActiveBg;
            Brush diagonalDisabledBg = HotspotDiagonalDisabledBg;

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

            if (available && gyro.LastTriggeredGestureIndex > 0)
            {
                var tpl = _calibration.GetGestureSlot(gyro.LastTriggeredGestureIndex - 1);
                string gName = (tpl != null && !string.IsNullOrWhiteSpace(tpl.Name))
                    ? tpl.Name
                    : $"Gesture {gyro.LastTriggeredGestureIndex}";
                lblLastGesture.Text = $"Last Match: #{gyro.LastTriggeredGestureIndex} ({gName}) [{gyro.LastGestureScore:F2}]";
            }
            else if (!available)
            {
                lblLastGesture.Text = "Last Match: Motion Plus unavailable";
            }
        }

        private static GyroCalibration SanitizeCalibration(GyroCalibration cal)
        {
            cal = cal.Clone();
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

                sliderGesturePulse.Value = Math.Max(40, Math.Min(300, cal.gesturePulseMs));
                lblGesturePulse.Text = $"{sliderGesturePulse.Value:F0} ms";
                sliderGestureCooldown.Value = Math.Max(120, Math.Min(800, cal.gestureCooldownMs));
                lblGestureCooldown.Text = $"{sliderGestureCooldown.Value:F0} ms";
                SelectRecordButtonTag(cal.gestureRecordButton);
                RefreshGestureSlotDropdown();
                LoadSelectedGestureSlotToUI();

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

            _calibration.gesturePulseMs = sliderGesturePulse.Value;
            _calibration.gestureCooldownMs = sliderGestureCooldown.Value;
            if (comboRecordButton.SelectedItem is ComboBoxItem recItem)
                _calibration.gestureRecordButton = recItem.Tag as string ?? "";
            SaveSelectedGestureSlotFromUI();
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

        private void SelectRecordButtonTag(string tag)
        {
            string target = tag ?? "";
            for (int i = 0; i < comboRecordButton.Items.Count; i++)
            {
                if (comboRecordButton.Items[i] is ComboBoxItem item &&
                    string.Equals(item.Tag as string ?? "", target, StringComparison.Ordinal))
                {
                    comboRecordButton.SelectedIndex = i;
                    return;
                }
            }
            comboRecordButton.SelectedIndex = 0;
        }

        private void RefreshGestureSlotDropdown()
        {
            bool prevLoading = _isLoadingUI;
            _isLoadingUI = true;
            try
            {
                int keepIdx = Math.Max(0, Math.Min(GyroCalibration.GestureSlotCount - 1, _selectedGestureSlot));
                comboGestureSlot.Items.Clear();
                for (int i = 0; i < GyroCalibration.GestureSlotCount; i++)
                {
                    var tpl = _calibration.GetGestureSlot(i);
                    string name = (tpl != null && !string.IsNullOrWhiteSpace(tpl.Name)) ? tpl.Name : $"Gesture {i + 1}";
                    bool hasShape = tpl != null && tpl.Points != null && tpl.Points.Count == GyroGestureTemplate.ResamplePointCount;
                    string status = (tpl != null && tpl.Enabled && hasShape)
                        ? (tpl.Continuous ? "ON/Cont" : "ON/Clutch")
                        : (hasShape ? "OFF" : "Empty");
                    comboGestureSlot.Items.Add($"{i + 1}: {name} [{status}]");
                }
                comboGestureSlot.SelectedIndex = keepIdx;
                _selectedGestureSlot = keepIdx;
            }
            finally
            {
                _isLoadingUI = prevLoading;
            }
        }

        private void LoadSelectedGestureSlotToUI()
        {
            bool prevLoading = _isLoadingUI;
            _isLoadingUI = true;
            try
            {
                var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
                if (tpl == null) return;

                txtGestureName.Text = string.IsNullOrWhiteSpace(tpl.Name) ? $"Gesture {_selectedGestureSlot + 1}" : tpl.Name;
                chkGestureEnabled.IsChecked = tpl.Enabled;
                chkGestureContinuous.IsChecked = tpl.Continuous;
                double thr = tpl.Threshold > 0 ? tpl.Threshold : 0.78;
                sliderGestureThreshold.Value = Math.Max(0.55, Math.Min(0.95, thr));
                lblGestureThreshold.Text = $"{sliderGestureThreshold.Value:F2}";
                sliderGestureMinSize.Value = Math.Max(0, Math.Min(200, tpl.MinPathDegrees));
                lblGestureMinSize.Text = sliderGestureMinSize.Value <= 0 ? "Any" : $"{sliderGestureMinSize.Value:F0}°";
                lblGestureRecordedSize.Text = tpl.RecordedPathDegrees > 0
                    ? $"Recorded: {tpl.RecordedPathDegrees:F0}°"
                    : "Recorded: --";
                sliderGestureMinSpeed.Value = Math.Max(0, Math.Min(500, tpl.MinSpeedDegPerSec));
                lblGestureMinSpeed.Text = sliderGestureMinSpeed.Value <= 0 ? "Any" : $"{sliderGestureMinSpeed.Value:F0}°/s";
                lblGestureRecordedSpeed.Text = tpl.RecordedPeakSpeedDegPerSec > 0
                    ? $"Peak: {tpl.RecordedPeakSpeedDegPerSec:F0}°/s"
                    : "Peak: --";
                DrawGesturePreview(tpl.Points, null);
                UpdateGestureMeterVisuals();
            }
            finally
            {
                _isLoadingUI = prevLoading;
            }
        }

        private void SaveSelectedGestureSlotFromUI()
        {
            var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
            if (tpl == null) return;

            tpl.Name = string.IsNullOrWhiteSpace(txtGestureName.Text)
                ? $"Gesture {_selectedGestureSlot + 1}"
                : txtGestureName.Text.Trim();
            tpl.Enabled = chkGestureEnabled.IsChecked ?? false;
            tpl.Continuous = chkGestureContinuous.IsChecked ?? false;
            tpl.Threshold = sliderGestureThreshold.Value;
            tpl.MinPathDegrees = sliderGestureMinSize.Value;
            tpl.MinSpeedDegPerSec = sliderGestureMinSpeed.Value;
        }

        private void ComboGestureSlot_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUI || !IsInitialized || comboGestureSlot.SelectedIndex < 0)
                return;

            SaveSelectedGestureSlotFromUI();
            _selectedGestureSlot = comboGestureSlot.SelectedIndex;
            LoadSelectedGestureSlotToUI();
        }

        private void TxtGestureName_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isLoadingUI || !IsInitialized) return;
            SaveSelectedGestureSlotFromUI();
            RefreshGestureSlotDropdown();
            NotifyPreviewChanged();
        }

        private void ChkGestureSlot_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUI || !IsInitialized) return;
            SaveSelectedGestureSlotFromUI();
            RefreshGestureSlotDropdown();
            NotifyPreviewChanged();
        }

        private void SliderGestureThreshold_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblGestureThreshold.Text = $"{e.NewValue:F2}";
            if (_isLoadingUI) return;
            SaveSelectedGestureSlotFromUI();
            NotifyPreviewChanged();
        }

        private void SliderGestureMinSize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblGestureMinSize.Text = e.NewValue <= 0 ? "Any" : $"{e.NewValue:F0}°";
            UpdateGestureMeterVisuals();
            if (_isLoadingUI) return;
            SaveSelectedGestureSlotFromUI();
            if (radioPreviewMinRequired?.IsChecked == true)
            {
                var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
                DrawGesturePreview(tpl?.Points, null);
            }
            NotifyPreviewChanged();
        }

        private void SliderGestureMinSpeed_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblGestureMinSpeed.Text = e.NewValue <= 0 ? "Any" : $"{e.NewValue:F0}°/s";
            UpdateGestureMeterVisuals();
            if (_isLoadingUI) return;
            SaveSelectedGestureSlotFromUI();
            if (radioPreviewMinRequired?.IsChecked == true)
            {
                var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
                DrawGesturePreview(tpl?.Points, null);
            }
            NotifyPreviewChanged();
        }

        private void PreviewMode_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUI || !IsInitialized) return;
            var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
            DrawGesturePreview(tpl?.Points, null);
        }

        private void GestureMeter_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!IsInitialized) return;
            UpdateGestureMeterVisuals();
        }

        private void SliderGesturePulse_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblGesturePulse.Text = $"{e.NewValue:F0} ms";
            NotifyPreviewChanged();
        }

        private void SliderGestureCooldown_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            lblGestureCooldown.Text = $"{e.NewValue:F0} ms";
            NotifyPreviewChanged();
        }

        private void ComboRecordButton_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUI || !IsInitialized) return;
            _prevRecordButtonDown = false;
            NotifyPreviewChanged();
        }

        private static bool IsRecordButtonPressed(CoreButtons buttons, string tag)
        {
            switch (tag)
            {
                case "wB": return buttons.B;
                case "wA": return buttons.A;
                case "wONE": return buttons.One;
                case "wTWO": return buttons.Two;
                case "wPLUS": return buttons.Plus;
                case "wMINUS": return buttons.Minus;
                case "wHOME": return buttons.Home;
                default: return false;
            }
        }

        private void UpdateGestureRecording(Gyroscope gyro, bool available, CoreButtons buttons)
        {
            bool onGesturesTab = tabCalibrationModes != null && tabCalibrationModes.SelectedItem == tabGestures;
            string recTag = (comboRecordButton?.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
            bool recBtnDown = available && onGesturesTab && !string.IsNullOrEmpty(recTag) && IsRecordButtonPressed(buttons, recTag);

            if (recBtnDown && !_prevRecordButtonDown && !_manualRecording)
            {
                BeginGestureRecording(viaClutch: true);
            }
            else if (!recBtnDown && _prevRecordButtonDown && _clutchRecording)
            {
                FinishGestureRecording();
            }
            _prevRecordButtonDown = recBtnDown;

            if (!_isGestureRecording)
                return;

            long now = Stopwatch.GetTimestamp();
            double dt = _lastGestureSampleTicks > 0
                ? (now - _lastGestureSampleTicks) / (double)Stopwatch.Frequency
                : 0.01;
            _lastGestureSampleTicks = now;
            if (dt <= 0 || dt > 0.25)
                dt = 0.01;

            if (!available)
                return;

            double vx = gyro.WorldYawRightSpeed;
            double vy = gyro.WorldPitchUpSpeed;
            double speed = Math.Sqrt(vx * vx + vy * vy);
            if (speed >= Math.Max(_calibration.speedDeadzone, 8.0))
            {
                _recX += vx * dt;
                _recY += vy * dt;
                if (speed > _recPeakSpeed)
                    _recPeakSpeed = speed;
                _recordingRaw.Add(new GyroGesturePoint(_recX, _recY));
                var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
                DrawGesturePreview(tpl?.Points, _recordingRaw);
                lblGestureRecordState.Text = $"Recording... ({_recordingRaw.Count} samples) — release to save.";
            }
        }

        private void BeginGestureRecording(bool viaClutch)
        {
            _recordingRaw.Clear();
            _recX = 0;
            _recY = 0;
            _recPeakSpeed = 0;
            _recordingRaw.Add(new GyroGesturePoint(0, 0));
            _lastGestureSampleTicks = Stopwatch.GetTimestamp();
            _clutchRecording = viaClutch;
            _manualRecording = !viaClutch;
            _isGestureRecording = true;
            UpdateSuppressingAssignmentsFlag();
            btnRecordGesture.Content = "Stop & Save";
            lblGestureRecordState.Text = "Recording... draw your gesture shape now.";
            lblGestureRecordState.Foreground = StatusRecordingBrush;
            var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
            DrawGesturePreview(tpl?.Points, _recordingRaw);
        }

        private void FinishGestureRecording()
        {
            _clutchRecording = false;
            _manualRecording = false;
            _isGestureRecording = false;
            UpdateSuppressingAssignmentsFlag();
            btnRecordGesture.Content = "Start Recording";

            double len = GyroGestureTemplate.ComputePathLength(_recordingRaw);
            List<GyroGesturePoint> normalized = GyroGestureTemplate.NormalizeStroke(_recordingRaw);
            if (len < GyroGestureTemplate.MinStrokePathDegrees || normalized.Count != GyroGestureTemplate.ResamplePointCount)
            {
                lblGestureRecordState.Text = "Motion too small — hold button and sweep a clearer shape.";
                lblGestureRecordState.Foreground = StatusWarningBrush;
                var existing = _calibration.GetGestureSlot(_selectedGestureSlot);
                DrawGesturePreview(existing?.Points, null);
                return;
            }

            var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
            if (tpl != null)
            {
                double span = GyroGestureTemplate.ComputeAngularSpan(_recordingRaw);
                tpl.Points = normalized;
                tpl.RecordedPathDegrees = span;
                tpl.RecordedExtentDegrees = span * 0.5;
                tpl.RecordedPeakSpeedDegPerSec = _recPeakSpeed;
                tpl.Enabled = true;
                _isLoadingUI = true;
                chkGestureEnabled.IsChecked = true;
                lblGestureRecordedSize.Text = $"Recorded: {span:F0}°";
                lblGestureRecordedSpeed.Text = $"Peak: {_recPeakSpeed:F0}°/s";
                _isLoadingUI = false;
                RefreshGestureSlotDropdown();
                DrawGesturePreview(tpl.Points, null);
                NotifyPreviewChanged();
                lblGestureRecordState.Text = $"Saved to Slot {_selectedGestureSlot + 1} ({tpl.Name}, {span:F0}° span, {_recPeakSpeed:F0}°/s peak).";
                lblGestureRecordState.Foreground = StatusActiveBrush;
            }
        }

        private void BtnRecordGesture_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasLiveGyro)
            {
                lblGestureRecordState.Text = "Connect Motion Plus before recording.";
                lblGestureRecordState.Foreground = StatusWarningBrush;
                return;
            }

            if (_manualRecording || _clutchRecording)
                FinishGestureRecording();
            else
                BeginGestureRecording(viaClutch: false);
        }

        private void BtnClearGesture_Click(object sender, RoutedEventArgs e)
        {
            var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
            if (tpl == null) return;

            tpl.Points.Clear();
            tpl.RecordedPathDegrees = 0;
            tpl.RecordedExtentDegrees = 0;
            tpl.RecordedPeakSpeedDegPerSec = 0;
            tpl.Enabled = false;
            _isLoadingUI = true;
            chkGestureEnabled.IsChecked = false;
            lblGestureRecordedSize.Text = "Recorded: --";
            lblGestureRecordedSpeed.Text = "Peak: --";
            _isLoadingUI = false;
            RefreshGestureSlotDropdown();
            DrawGesturePreview(null, null);
            NotifyPreviewChanged();
            lblGestureRecordState.Text = $"Cleared Slot {_selectedGestureSlot + 1}.";
            lblGestureRecordState.Foreground = StatusNeutralBrush;
        }

        private void DrawGesturePreview(IList<GyroGesturePoint> savedTemplate, IList<GyroGesturePoint> liveRaw)
        {
            if (gestureTemplatePolyline == null || gestureLivePolyline == null)
                return;

            var savedPts = ToCanvasPoints(savedTemplate, 220, 200, 22);
            gestureTemplatePolyline.Points = savedPts;
            RebuildPlaybackTrack(savedTemplate, savedPts);
            if (savedPts.Count >= 2)
            {
                gestureStartMarker.Visibility = Visibility.Visible;
                Canvas.SetLeft(gestureStartMarker, savedPts[0].X - 4.0);
                Canvas.SetTop(gestureStartMarker, savedPts[0].Y - 4.0);
                gestureEndMarker.Visibility = Visibility.Visible;
                Canvas.SetLeft(gestureEndMarker, savedPts[savedPts.Count - 1].X - 4.0);
                Canvas.SetTop(gestureEndMarker, savedPts[savedPts.Count - 1].Y - 4.0);
            }
            else
            {
                gestureStartMarker.Visibility = Visibility.Collapsed;
                gestureEndMarker.Visibility = Visibility.Collapsed;
            }

            if (liveRaw != null && liveRaw.Count >= 2)
            {
                gestureLivePolyline.Points = ToCanvasPoints(liveRaw, 220, 200, 22);
                gestureLivePolyline.Visibility = Visibility.Visible;
                gesturePlaybackDot.Visibility = Visibility.Collapsed;
            }
            else
            {
                gestureLivePolyline.Visibility = Visibility.Collapsed;
                gestureLivePolyline.Points = new PointCollection();
            }

            UpdateGesturePlaybackVisual(resetLoop: liveRaw == null);
        }

        private void TabCalibrationModes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsInitialized) return;
            UpdateSuppressingAssignmentsFlag();
            bool onGesturesTab = tabCalibrationModes != null && tabCalibrationModes.SelectedItem == tabGestures;
            if (onGesturesTab)
            {
                _playbackStartTicks = Stopwatch.GetTimestamp();
                _gesturePlaybackTimer?.Start();
            }
            else
            {
                _gesturePlaybackTimer?.Stop();
            }
        }

        private void ChkMuteWhileTeaching_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            UpdateSuppressingAssignmentsFlag();
        }

        private void UpdateSuppressingAssignmentsFlag()
        {
            bool onGesturesTab = tabCalibrationModes != null && tabCalibrationModes.SelectedItem == tabGestures;
            bool muteTab = chkMuteWhileTeaching == null || (chkMuteWhileTeaching.IsChecked ?? true);
            _isSuppressingAssignments = _isGestureRecording || (onGesturesTab && muteTab);
        }

        private static readonly Brush MeterAnyBrush = CreateFrozenBrush(0x38, 0xBD, 0xF8);
        private static readonly Brush MeterPassBrush = CreateFrozenBrush(0x22, 0xC5, 0x5E);
        private static readonly Brush MeterBelowBrush = CreateFrozenBrush(0xF5, 0x9E, 0x0B);

        private void UpdateLiveGestureMeters(Gyroscope gyro, bool available)
        {
            bool onGesturesTab = tabCalibrationModes != null && tabCalibrationModes.SelectedItem == tabGestures;
            if (!onGesturesTab)
                return;

            long nowTicks = Stopwatch.GetTimestamp();
            double nowSec = nowTicks / (double)Stopwatch.Frequency;
            double dt = _lastMeterTicks > 0 ? (nowTicks - _lastMeterTicks) / (double)Stopwatch.Frequency : 0.016;
            _lastMeterTicks = nowTicks;
            if (dt <= 0 || dt > 0.25) dt = 0.016;

            if (!available)
            {
                _liveMeterSamples.Clear();
                _latestMeterSpan = 0;
                _latestMeterSpeed = 0;
                UpdateGestureMeterVisuals();
                return;
            }

            double vx = gyro.WorldYawRightSpeed;
            double vy = gyro.WorldPitchUpSpeed;
            double speed = Math.Sqrt(vx * vx + vy * vy);
            if (speed >= Math.Max(_calibration.speedDeadzone, 10.0))
            {
                _meterX += vx * dt;
                _meterY += vy * dt;
            }

            _liveMeterSamples.Add(new LiveMeterSample
            {
                Time = nowSec,
                X = _meterX,
                Y = _meterY,
                Speed = speed
            });

            double cutoff = nowSec - 1.0;
            while (_liveMeterSamples.Count > 0 && _liveMeterSamples[0].Time < cutoff)
                _liveMeterSamples.RemoveAt(0);

            if (_liveMeterSamples.Count >= 2)
            {
                double minX = _liveMeterSamples[0].X, maxX = _liveMeterSamples[0].X;
                double minY = _liveMeterSamples[0].Y, maxY = _liveMeterSamples[0].Y;
                double peak = _liveMeterSamples[0].Speed;
                for (int i = 1; i < _liveMeterSamples.Count; i++)
                {
                    var s = _liveMeterSamples[i];
                    if (s.X < minX) minX = s.X;
                    if (s.X > maxX) maxX = s.X;
                    if (s.Y < minY) minY = s.Y;
                    if (s.Y > maxY) maxY = s.Y;
                    if (s.Speed > peak) peak = s.Speed;
                }
                _latestMeterSpan = Math.Max(maxX - minX, maxY - minY);
                _latestMeterSpeed = peak;
            }
            else
            {
                _latestMeterSpan = 0;
                _latestMeterSpeed = speed;
            }

            UpdateGestureMeterVisuals();
        }

        private void UpdateGestureMeterVisuals()
        {
            if (gridSpanMeter == null || gridSpeedMeter == null)
                return;

            double spanW = gridSpanMeter.ActualWidth;
            double speedW = gridSpeedMeter.ActualWidth;
            double minSpan = sliderGestureMinSize.Value;
            double minSpeed = sliderGestureMinSpeed.Value;

            if (spanW > 0)
            {
                double ratio = Math.Max(0, Math.Min(1.0, _latestMeterSpan / 200.0));
                barSpanLive.Width = ratio * spanW;
                barSpanLive.Background = minSpan <= 0
                    ? MeterAnyBrush
                    : (_latestMeterSpan >= minSpan ? MeterPassBrush : MeterBelowBrush);

                if (minSpan > 0)
                {
                    double tickPos = Math.Max(0, Math.Min(spanW - 2, (minSpan / 200.0) * spanW - 1));
                    tickSpanThreshold.Margin = new Thickness(tickPos, 0, 0, 0);
                    tickSpanThreshold.Visibility = Visibility.Visible;
                }
                else
                {
                    tickSpanThreshold.Visibility = Visibility.Collapsed;
                }
            }
            lblLiveSpanMeter.Text = minSpan > 0
                ? $"Live: {_latestMeterSpan:F0}° / {minSpan:F0}°"
                : $"Live: {_latestMeterSpan:F0}°";

            if (speedW > 0)
            {
                double ratio = Math.Max(0, Math.Min(1.0, _latestMeterSpeed / 500.0));
                barSpeedLive.Width = ratio * speedW;
                barSpeedLive.Background = minSpeed <= 0
                    ? MeterAnyBrush
                    : (_latestMeterSpeed >= minSpeed ? MeterPassBrush : MeterBelowBrush);

                if (minSpeed > 0)
                {
                    double tickPos = Math.Max(0, Math.Min(speedW - 2, (minSpeed / 500.0) * speedW - 1));
                    tickSpeedThreshold.Margin = new Thickness(tickPos, 0, 0, 0);
                    tickSpeedThreshold.Visibility = Visibility.Visible;
                }
                else
                {
                    tickSpeedThreshold.Visibility = Visibility.Collapsed;
                }
            }
            lblLiveSpeedMeter.Text = minSpeed > 0
                ? $"Live: {_latestMeterSpeed:F0}°/s / {minSpeed:F0}°/s"
                : $"Live: {_latestMeterSpeed:F0}°/s";
        }

        private void RebuildPlaybackTrack(IList<GyroGesturePoint> savedTemplate, PointCollection canvasPts)
        {
            _playbackCanvasPts.Clear();
            _playbackNormAngles.Clear();
            if (savedTemplate == null || savedTemplate.Count < 2 || canvasPts == null || canvasPts.Count != savedTemplate.Count)
            {
                if (lblPreviewModeHint != null)
                    lblPreviewModeHint.Text = string.Empty;
                return;
            }

            double minX = savedTemplate[0].X, maxX = savedTemplate[0].X;
            double minY = savedTemplate[0].Y, maxY = savedTemplate[0].Y;
            for (int i = 1; i < savedTemplate.Count; i++)
            {
                if (savedTemplate[i].X < minX) minX = savedTemplate[i].X;
                if (savedTemplate[i].X > maxX) maxX = savedTemplate[i].X;
                if (savedTemplate[i].Y < minY) minY = savedTemplate[i].Y;
                if (savedTemplate[i].Y > maxY) maxY = savedTemplate[i].Y;
            }
            double halfSpan = Math.Max(1e-4, Math.Max(maxX - minX, maxY - minY) * 0.5);
            double cx = (minX + maxX) * 0.5;
            double cy = (minY + maxY) * 0.5;

            var tpl = _calibration.GetGestureSlot(_selectedGestureSlot);
            bool previewMin = radioPreviewMinRequired != null && (radioPreviewMinRequired.IsChecked ?? false);
            double extentDeg;

            if (previewMin)
            {
                double minSpan = sliderGestureMinSize != null ? sliderGestureMinSize.Value : 0;
                double minSpeed = sliderGestureMinSpeed != null ? sliderGestureMinSpeed.Value : 0;
                double sweepDeg = minSpan > 0 ? minSpan : 24.0;
                extentDeg = Math.Max(6.0, Math.Min(85.0, sweepDeg * 0.5));
                _playbackPlayDuration = minSpeed > 0
                    ? Math.Max(0.25, Math.Min(2.4, (sweepDeg * 1.2) / (minSpeed * 0.6)))
                    : 1.5;
                if (lblPreviewModeHint != null)
                {
                    string spanStr = minSpan > 0 ? $"{minSpan:F0}° span" : "Any span";
                    string spdStr = minSpeed > 0 ? $"{minSpeed:F0}°/s" : "Any speed";
                    lblPreviewModeHint.Text = $"Min Required: {spanStr} @ {spdStr}";
                }
            }
            else
            {
                double recSpan = (tpl != null && tpl.RecordedPathDegrees > 0) ? tpl.RecordedPathDegrees : 70.0;
                double recPeak = (tpl != null && tpl.RecordedPeakSpeedDegPerSec > 0) ? tpl.RecordedPeakSpeedDegPerSec : 180.0;
                extentDeg = (tpl != null && tpl.RecordedExtentDegrees > 0)
                    ? Math.Max(10.0, Math.Min(85.0, tpl.RecordedExtentDegrees))
                    : 35.0;
                _playbackPlayDuration = Math.Max(0.35, Math.Min(2.2, (recSpan * 1.2) / (recPeak * 0.6)));
                if (lblPreviewModeHint != null)
                {
                    lblPreviewModeHint.Text = (tpl != null && tpl.RecordedPathDegrees > 0)
                        ? $"Recorded: {recSpan:F0}° span @ {recPeak:F0}°/s"
                        : "Recorded shape";
                }
            }

            for (int i = 0; i < savedTemplate.Count; i++)
            {
                _playbackCanvasPts.Add(canvasPts[i]);
                _playbackNormAngles.Add(new Point(
                    ((savedTemplate[i].X - cx) / halfSpan) * extentDeg,
                    ((savedTemplate[i].Y - cy) / halfSpan) * extentDeg));
            }
            _playbackStartTicks = Stopwatch.GetTimestamp();
        }

        private void GesturePlaybackTimer_Tick(object sender, EventArgs e)
        {
            UpdateGesturePlaybackVisual(resetLoop: false);
        }

        private void UpdateGesturePlaybackVisual(bool resetLoop)
        {
            if (gestureWiimotePreview == null || gesturePlaybackDot == null)
                return;

            if (_isGestureRecording)
            {
                gestureWiimotePreview.BeginUpdate();
                gestureWiimotePreview.Availability = _hasLiveGyro ? OrientationAvailability.Active : OrientationAvailability.Unavailable;
                gestureWiimotePreview.ReferenceActive = _hasLiveGyro;
                gestureWiimotePreview.StatusText = _hasLiveGyro ? string.Empty : "Motion Plus unavailable";
                gestureWiimotePreview.YawAngle = _hasLiveGyro ? _liveGyro.YawAngle : 0d;
                gestureWiimotePreview.PitchAngle = _hasLiveGyro ? _liveGyro.PitchAngle : 0d;
                gestureWiimotePreview.RollAngle = _hasLiveGyro ? _liveGyro.RollAngle : 0d;
                gestureWiimotePreview.EndUpdate();
                gesturePlaybackDot.Visibility = Visibility.Collapsed;
                return;
            }

            if (_playbackNormAngles.Count < 2)
            {
                gestureWiimotePreview.BeginUpdate();
                gestureWiimotePreview.Availability = OrientationAvailability.Unavailable;
                gestureWiimotePreview.ReferenceActive = false;
                gestureWiimotePreview.StatusText = "No pattern saved";
                gestureWiimotePreview.PitchAngle = 0;
                gestureWiimotePreview.YawAngle = 0;
                gestureWiimotePreview.RollAngle = 0;
                gestureWiimotePreview.EndUpdate();
                gesturePlaybackDot.Visibility = Visibility.Collapsed;
                return;
            }

            if (resetLoop || _playbackStartTicks <= 0)
                _playbackStartTicks = Stopwatch.GetTimestamp();

            const double startPause = 0.45;
            double playDuration = Math.Max(0.25, _playbackPlayDuration);
            const double endPause = 0.55;
            double totalCycle = startPause + playDuration + endPause;

            double elapsed = ((Stopwatch.GetTimestamp() - _playbackStartTicks) / (double)Stopwatch.Frequency) % totalCycle;
            double u;
            if (elapsed < startPause)
                u = 0.0;
            else if (elapsed < startPause + playDuration)
                u = (elapsed - startPause) / playDuration;
            else
                u = 1.0;

            double scaled = u * (_playbackNormAngles.Count - 1);
            int idx0 = Math.Max(0, Math.Min(_playbackNormAngles.Count - 1, (int)Math.Floor(scaled)));
            int idx1 = Math.Min(_playbackNormAngles.Count - 1, idx0 + 1);
            double frac = scaled - idx0;

            double yawDeg = _playbackNormAngles[idx0].X + (_playbackNormAngles[idx1].X - _playbackNormAngles[idx0].X) * frac;
            double pitchDeg = _playbackNormAngles[idx0].Y + (_playbackNormAngles[idx1].Y - _playbackNormAngles[idx0].Y) * frac;
            double dotX = _playbackCanvasPts[idx0].X + (_playbackCanvasPts[idx1].X - _playbackCanvasPts[idx0].X) * frac;
            double dotY = _playbackCanvasPts[idx0].Y + (_playbackCanvasPts[idx1].Y - _playbackCanvasPts[idx0].Y) * frac;

            gestureWiimotePreview.BeginUpdate();
            gestureWiimotePreview.Availability = OrientationAvailability.Active;
            gestureWiimotePreview.ReferenceActive = true;
            gestureWiimotePreview.StatusText = string.Empty;
            gestureWiimotePreview.YawAngle = yawDeg;
            gestureWiimotePreview.PitchAngle = pitchDeg;
            gestureWiimotePreview.RollAngle = 0d;
            gestureWiimotePreview.EndUpdate();

            gesturePlaybackDot.Visibility = Visibility.Visible;
            Canvas.SetLeft(gesturePlaybackDot, dotX - 5.0);
            Canvas.SetTop(gesturePlaybackDot, dotY - 5.0);
        }

        private static PointCollection ToCanvasPoints(IList<GyroGesturePoint> source, double width, double height, double pad)
        {
            var pts = new PointCollection();
            if (source == null || source.Count < 2)
                return pts;

            double minX = source[0].X, maxX = source[0].X;
            double minY = source[0].Y, maxY = source[0].Y;
            for (int i = 1; i < source.Count; i++)
            {
                if (source[i].X < minX) minX = source[i].X;
                if (source[i].X > maxX) maxX = source[i].X;
                if (source[i].Y < minY) minY = source[i].Y;
                if (source[i].Y > maxY) maxY = source[i].Y;
            }

            double spanX = maxX - minX;
            double spanY = maxY - minY;
            double span = Math.Max(1e-4, Math.Max(spanX, spanY));
            double drawSpan = Math.Min(width, height) - pad * 2.0;
            double scale = drawSpan / span;
            double cx = (minX + maxX) * 0.5;
            double cy = (minY + maxY) * 0.5;
            double midX = width * 0.5;
            double midY = height * 0.5;

            for (int i = 0; i < source.Count; i++)
            {
                double x = midX + (source[i].X - cx) * scale;
                double y = midY - (source[i].Y - cy) * scale;
                pts.Add(new Point(x, y));
            }
            return pts;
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
