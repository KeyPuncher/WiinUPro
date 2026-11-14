using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using NintrollerLib;

namespace WiinUPro.Windows
{
    public partial class MotionPlusDebugWindow : Window
    {
        private enum GuideStep
        {
            Prepare,
            Initializing,
            YawTurn,
            PitchTilt,
            RollTilt,
            FastMotion,
            Complete
        }

        private readonly Nintroller _nintroller;
        private readonly StringBuilder _csv = new StringBuilder();
        private readonly object _logLock = new object();
        private readonly string _logPath;
        private GuideStep _step = GuideStep.Prepare;
        private bool _lastB;
        private bool _waitForRelease = true;
        private bool _buttonActionStarted;
        private bool _closed;
        private double _previewPhase;
        private readonly DispatcherTimer _previewTimer;

        public MotionPlusDebugWindow(Nintroller nintroller)
        {
            _nintroller = nintroller;
            _logPath = Path.Combine(
                Path.GetTempPath(),
                "WiinUPro-MotionPlus-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");

            InitializeComponent();
            _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _previewTimer.Tick += PreviewTimer_Tick;
            _previewTimer.Start();
            _csv.AppendLine("utc,step,rawX,rawY,rawZ,slowX,slowY,slowZ,accX,accY,accZ,speedX,speedY,speedZ,pitch,yaw,roll,pitchAngle,yawAngle,rollAngle,bPressed");
            File.WriteAllText(_logPath, _csv.ToString());
            _nintroller.StateUpdate += Nintroller_StateUpdate;
            SetStep(GuideStep.Prepare);
        }

        private void Nintroller_StateUpdate(object sender, NintrollerStateEventArgs e)
        {
            WiimotePlus motionPlus = e.state is WiimotePlus
                ? (WiimotePlus)e.state
                : default(WiimotePlus);
            bool isMotionPlus = e.state is WiimotePlus &&
                motionPlus.MotionPlusConnected &&
                !motionPlus.gyroscope.RestCalibrationPending &&
                motionPlus.gyroscope.HasOrientationReference;
            bool bPressed = e.state != null && e.state.GetValue(INPUT_NAMES.WIIMOTE.B) > 0.5f;

            if (e.state is WiimotePlus)
            {
                AppendSample(motionPlus, bPressed);
                Dispatcher.BeginInvoke(new Action(() => UpdateLive(motionPlus, bPressed)));
            }

            bool pressed = bPressed && !_lastB;
            bool released = !bPressed && _lastB;
            _lastB = bPressed;

            if (_step == GuideStep.Initializing && isMotionPlus)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_step == GuideStep.Initializing)
                        SetStep(GuideStep.YawTurn);
                }));
            }
            else if (pressed || released)
            {
                Dispatcher.BeginInvoke(new Action(() => HandleButtonTransition(pressed, released)));
            }
        }

        private void HandleButtonTransition(bool pressed, bool released)
        {
            if (_step == GuideStep.Prepare && pressed)
            {
                _waitForRelease = true;
                SetStep(GuideStep.Initializing);
                _nintroller.InitializeMotionPlus();
                return;
            }

            if (_step == GuideStep.Initializing)
                return;

            if (_step == GuideStep.Complete)
                return;

            if (_waitForRelease)
            {
                if (released)
                    _waitForRelease = false;
                return;
            }

            if (pressed)
                _buttonActionStarted = true;

            if (released && _buttonActionStarted)
            {
                _buttonActionStarted = false;
                SetStep((GuideStep)((int)_step + 1));
            }
        }

        private void SetStep(GuideStep step)
        {
            _step = step;
            _buttonActionStarted = false;
            _previewPhase = 0;

            switch (step)
            {
                case GuideStep.Prepare:
                    stepTitle.Text = "Step 1: Establish the starting pose";
                    instruction.Text = "Place the Wiimote face up with the D-pad on top and B on the bottom, point it straight toward the screen, and press B once. Keep it still until initialization finishes.";
                    break;
                case GuideStep.Initializing:
                    stepTitle.Text = "Initializing Motion Plus";
                    instruction.Text = "Keep the Wiimote face up and still while Motion Plus initializes.";
                    break;
                case GuideStep.YawTurn:
                    stepTitle.Text = "Step 2: Yaw";
                    instruction.Text = "Turn the Wiimote face up with A pointing upward. Press and hold B, slowly turn it left and right around the vertical axis, then release B.";
                    _waitForRelease = _lastB;
                    break;
                case GuideStep.PitchTilt:
                    stepTitle.Text = "Step 3: Pitch";
                    instruction.Text = "Press and hold B, slowly tilt the front of the Wiimote upward, then return it to the starting pose and release B.";
                    _waitForRelease = _lastB;
                    break;
                case GuideStep.RollTilt:
                    stepTitle.Text = "Step 4: Roll";
                    instruction.Text = "Press and hold B, slowly roll the Wiimote onto its side and back to level, then release B.";
                    _waitForRelease = _lastB;
                    break;
                case GuideStep.FastMotion:
                    stepTitle.Text = "Step 5: Fast motion";
                    instruction.Text = "Press and hold B, make three quick left/right rotations, then release B. Move decisively; the log records the slow/fast flags and peak rates.";
                    _waitForRelease = _lastB;
                    break;
                case GuideStep.Complete:
                    stepTitle.Text = "Capture complete";
                    instruction.Text = "Copy the CSV or open the temporary log folder and provide the file for analysis.";
                    _waitForRelease = true;
                    break;
            }

            UpdateActionPreview();
        }

        private void PreviewTimer_Tick(object sender, EventArgs e)
        {
            _previewPhase += 0.08;
            UpdateActionPreview();
        }

        private void UpdateActionPreview()
        {
            double pitch = 0;
            double yaw = 0;
            double roll = 0;
            string status = "Starting pose";

            switch (_step)
            {
                case GuideStep.YawTurn:
                    yaw += 45 * Math.Sin(_previewPhase);
                    status = "Slowly turn left and right";
                    break;
                case GuideStep.PitchTilt:
                    pitch = 35 * Math.Max(0, Math.Sin(_previewPhase));
                    status = "Tilt the front upward, then return";
                    break;
                case GuideStep.RollTilt:
                    roll = 180 + 35 * Math.Sin(_previewPhase);
                    status = "Roll onto the side, then return";
                    break;
                case GuideStep.FastMotion:
                    yaw += 45 * Math.Sin(_previewPhase * 3);
                    status = "Quick left/right rotations";
                    break;
                case GuideStep.Initializing:
                    status = "Keep the controller still";
                    break;
                case GuideStep.Complete:
                    status = "Action capture complete";
                    break;
            }

            orientationPreview.PitchAngle = pitch;
            orientationPreview.YawAngle = yaw;
            orientationPreview.RollAngle = roll;
            orientationPreview.ReferenceActive = false;
            orientationPreview.StatusText = status;
        }

        private void AppendSample(WiimotePlus motionPlus, bool bPressed)
        {
            var g = motionPlus.gyroscope;
            var a = motionPlus.wiimote.accelerometer;
            string line = string.Join(",",
                DateTime.UtcNow.ToString("O"),
                _step,
                g.rawX, g.rawY, g.rawZ,
                g.slowX, g.slowY, g.slowZ,
                a.rawX, a.rawY, a.rawZ,
                g.SpeedAngleX.ToString("F4"), g.SpeedAngleY.ToString("F4"), g.SpeedAngleZ.ToString("F4"),
                g.Pitch.ToString("F4"), g.Yaw.ToString("F4"), g.Roll.ToString("F4"),
                g.PitchAngle.ToString("F4"), g.YawAngle.ToString("F4"), g.RollAngle.ToString("F4"),
                bPressed);

            lock (_logLock)
            {
                _csv.AppendLine(line);
                File.AppendAllText(_logPath, line + Environment.NewLine);
            }
        }

        private void UpdateLive(WiimotePlus motionPlus, bool bPressed)
        {
            var g = motionPlus.gyroscope;
            var a = motionPlus.wiimote.accelerometer;
            connectionText.Text = "Controller: " + _nintroller.Type + " | Motion Plus: " +
                (motionPlus.MotionPlusConnected
                    ? (motionPlus.gyroscope.RestCalibrationPending ? "calibrating" : "active")
                    : "inactive");
            buttonText.Text = "B: " + (bPressed ? "pressed" : "released") +
                " | Step: " + _step;
            gyroText.Text = string.Format(
                "Raw gyro: X={0} Y={1} Z={2}\nSpeed deg/s: X={3:F2} Y={4:F2} Z={5:F2}\nAngles: Pitch={6:F2} Yaw={7:F2} Roll={8:F2}",
                g.rawX, g.rawY, g.rawZ, g.SpeedAngleX, g.SpeedAngleY, g.SpeedAngleZ,
                g.PitchAngle, g.YawAngle, g.RollAngle);
            accelerometerText.Text = string.Format(
                "Accelerometer: X={0} Y={1} Z={2}\nSlow flags: X={3} Y={4} Z={5}",
                a.rawX, a.rawY, a.rawZ, g.slowX, g.slowY, g.slowZ);
            logText.Text = "Log: " + _logPath;

            orientationPreview.Availability = OrientationAvailability.Active;
        }

        private void CopyCsv_Click(object sender, RoutedEventArgs e)
        {
            lock (_logLock)
                Clipboard.SetText(_csv.ToString());
        }

        private void OpenLog_Click(object sender, RoutedEventArgs e)
        {
            Process.Start("explorer.exe", "/select,\"" + _logPath + "\"");
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            if (!_closed)
            {
                _closed = true;
                _previewTimer.Stop();
                _nintroller.StateUpdate -= Nintroller_StateUpdate;
            }
            base.OnClosed(e);
        }
    }
}
