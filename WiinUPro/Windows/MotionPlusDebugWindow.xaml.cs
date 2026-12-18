using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Line = System.Windows.Shapes.Line;
using Polyline = System.Windows.Shapes.Polyline;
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
        private readonly object _logLock = new object();
        private StreamWriter _logWriter;
        private string _logPath;
        private long _sampleCount;
        private DateTime _captureStartedUtc;
        private GuideStep _step = GuideStep.Prepare;
        private bool _lastB;
        private bool _waitForRelease = true;
        private bool _buttonActionStarted;
        private bool _closed;
        private double _previewPhase;
        private readonly DispatcherTimer _previewTimer;
        private readonly Queue<GraphSample> _graphSamples = new Queue<GraphSample>();
        private const int MaxGraphSamples = 240;

        private struct GraphSample
        {
            public double measuredX, measuredY, measuredZ;
            public double predictedX, predictedY, predictedZ;
            public double pitch, yaw, roll;
            public double correctionX, correctionY, correctionZ;
            public double errorDegrees;
        }

        public MotionPlusDebugWindow(Nintroller nintroller)
        {
            _nintroller = nintroller;

            InitializeComponent();
            _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _previewTimer.Tick += PreviewTimer_Tick;
            _previewTimer.Start();
            _nintroller.StateUpdate += Nintroller_StateUpdate;
            SetStep(GuideStep.Prepare);
            UpdateCaptureControls();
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
                    roll = 35 * Math.Sin(_previewPhase);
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

            orientationPreview.UseOrientationBasis = false;
            orientationPreview.UseAbsoluteAngles = true;
            orientationPreview.PitchAngle = pitch;
            orientationPreview.YawAngle = yaw;
            orientationPreview.RollAngle = roll;
            orientationPreview.ReferenceActive = false;
            orientationPreview.StatusText = status;
        }

        private void AppendSample(WiimotePlus motionPlus, bool bPressed)
        {
            if (_logWriter == null)
                return;

            var g = motionPlus.gyroscope;
            var a = motionPlus.wiimote.accelerometer;
            DateTime timestamp = DateTime.UtcNow;
            string line = string.Join(",", new[]
            {
                timestamp.ToString("O", CultureInfo.InvariantCulture),
                _sampleCount.ToString(CultureInfo.InvariantCulture),
                _step.ToString(),
                bPressed ? "1" : "0",
                motionPlus.MotionPlusConnected ? "1" : "0",
                motionPlus.MotionPlusInitializationRequired ? "1" : "0",
                motionPlus.PassthroughEnabled ? "1" : "0",
                g.RestCalibrationPending ? "1" : "0",
                g.HasOrientationReference ? "1" : "0",
                g.rawX.ToString(CultureInfo.InvariantCulture),
                g.rawY.ToString(CultureInfo.InvariantCulture),
                g.rawZ.ToString(CultureInfo.InvariantCulture),
                g.slowX ? "1" : "0",
                g.slowY ? "1" : "0",
                g.slowZ ? "1" : "0",
                g.SpeedAngleX.ToString("R", CultureInfo.InvariantCulture),
                g.SpeedAngleY.ToString("R", CultureInfo.InvariantCulture),
                g.SpeedAngleZ.ToString("R", CultureInfo.InvariantCulture),
                g.SpeedX.ToString("R", CultureInfo.InvariantCulture),
                g.SpeedY.ToString("R", CultureInfo.InvariantCulture),
                g.SpeedZ.ToString("R", CultureInfo.InvariantCulture),
                a.rawX.ToString(CultureInfo.InvariantCulture),
                a.rawY.ToString(CultureInfo.InvariantCulture),
                a.rawZ.ToString(CultureInfo.InvariantCulture),
                a.X.ToString("R", CultureInfo.InvariantCulture),
                a.Y.ToString("R", CultureInfo.InvariantCulture),
                a.Z.ToString("R", CultureInfo.InvariantCulture),
                a.GravityX.ToString("R", CultureInfo.InvariantCulture),
                a.GravityY.ToString("R", CultureInfo.InvariantCulture),
                a.GravityZ.ToString("R", CultureInfo.InvariantCulture),
                g.MeasuredGravityX.ToString("R", CultureInfo.InvariantCulture),
                g.MeasuredGravityY.ToString("R", CultureInfo.InvariantCulture),
                g.MeasuredGravityZ.ToString("R", CultureInfo.InvariantCulture),
                g.PredictedGravityX.ToString("R", CultureInfo.InvariantCulture),
                g.PredictedGravityY.ToString("R", CultureInfo.InvariantCulture),
                g.PredictedGravityZ.ToString("R", CultureInfo.InvariantCulture),
                g.ReferenceGravityX.ToString("R", CultureInfo.InvariantCulture),
                g.ReferenceGravityY.ToString("R", CultureInfo.InvariantCulture),
                g.ReferenceGravityZ.ToString("R", CultureInfo.InvariantCulture),
                g.GravityCorrectionX.ToString("R", CultureInfo.InvariantCulture),
                g.GravityCorrectionY.ToString("R", CultureInfo.InvariantCulture),
                g.GravityCorrectionZ.ToString("R", CultureInfo.InvariantCulture),
                g.GravityCorrectionActive ? "1" : "0",
                g.GravityCorrectionEligible ? "1" : "0",
                g.GravityMagnitude.ToString("R", CultureInfo.InvariantCulture),
                g.GravityReferenceMagnitude.ToString("R", CultureInfo.InvariantCulture),
                g.GravityErrorAngle.ToString("R", CultureInfo.InvariantCulture),
                g.GravityCorrectionGain.ToString("R", CultureInfo.InvariantCulture),
                g.GravityStableSampleCount.ToString(CultureInfo.InvariantCulture),
                g.GravityStationary ? "1" : "0",
                g.GravityCorrectionErrorValid ? "1" : "0",
                g.Pitch.ToString("R", CultureInfo.InvariantCulture),
                g.Yaw.ToString("R", CultureInfo.InvariantCulture),
                g.Roll.ToString("R", CultureInfo.InvariantCulture),
                g.PitchAngle.ToString("R", CultureInfo.InvariantCulture),
                g.YawAngle.ToString("R", CultureInfo.InvariantCulture),
                g.RollAngle.ToString("R", CultureInfo.InvariantCulture),
                g.PointingX.ToString("R", CultureInfo.InvariantCulture),
                g.PointingY.ToString("R", CultureInfo.InvariantCulture),
                g.PointingZ.ToString("R", CultureInfo.InvariantCulture),
                g.PointerX.ToString("R", CultureInfo.InvariantCulture),
                g.PointerY.ToString("R", CultureInfo.InvariantCulture),
                g.RightX.ToString("R", CultureInfo.InvariantCulture),
                g.RightY.ToString("R", CultureInfo.InvariantCulture),
                g.RightZ.ToString("R", CultureInfo.InvariantCulture),
                g.UpX.ToString("R", CultureInfo.InvariantCulture),
                g.UpY.ToString("R", CultureInfo.InvariantCulture),
                g.UpZ.ToString("R", CultureInfo.InvariantCulture)
            });

            lock (_logLock)
            {
                if (_logWriter == null)
                    return;

                _logWriter.WriteLine(line);
                _sampleCount++;
                if ((_sampleCount & 255) == 0)
                    _logWriter.Flush();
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
                "Raw gyro: X={0} Y={1} Z={2}\nSpeed deg/s: X={3:F2} Y={4:F2} Z={5:F2}\nAngles: Pitch={6:F2} Yaw={7:F2} Roll={8:F2}\nGravity: {9} ({10} stable samples), error={11:F1}° ({12})",
                g.rawX, g.rawY, g.rawZ, g.SpeedAngleX, g.SpeedAngleY, g.SpeedAngleZ,
                g.PitchAngle, g.YawAngle, g.RollAngle,
                g.GravityStationary ? "stationary" : "moving",
                g.GravityStableSampleCount,
                g.GravityErrorAngle * (180d / Math.PI),
                g.GravityCorrectionErrorValid ? "trusted" : "too far to correct");
            accelerometerText.Text = string.Format(
                "Accelerometer: X={0} Y={1} Z={2}\nSlow flags: X={3} Y={4} Z={5}",
                a.rawX, a.rawY, a.rawZ, g.slowX, g.slowY, g.slowZ);
            AddGraphSample(g);
            UpdateGraphs();
            logText.Text = _logWriter == null
                ? "Capture: not running. Start Capture before making motions."
                : string.Format(
                    CultureInfo.InvariantCulture,
                    "Capture: {0} samples\n{1}",
                    _sampleCount,
                    _logPath);

            orientationPreview.Availability = OrientationAvailability.Active;
        }

        private void AddGraphSample(Gyroscope g)
        {
            _graphSamples.Enqueue(new GraphSample
            {
                measuredX = g.MeasuredGravityX,
                measuredY = g.MeasuredGravityY,
                measuredZ = g.MeasuredGravityZ,
                predictedX = g.PredictedGravityX,
                predictedY = g.PredictedGravityY,
                predictedZ = g.PredictedGravityZ,
                pitch = NormalizeAngleForGraph(g.PitchAngle),
                yaw = NormalizeAngleForGraph(g.YawAngle),
                roll = NormalizeAngleForGraph(g.RollAngle),
                correctionX = g.GravityCorrectionX,
                correctionY = g.GravityCorrectionY,
                correctionZ = g.GravityCorrectionZ,
                errorDegrees = g.GravityErrorAngle * (180d / Math.PI)
            });

            while (_graphSamples.Count > MaxGraphSamples)
                _graphSamples.Dequeue();
        }

        private void UpdateGraphs()
        {
            GraphSample[] samples = _graphSamples.ToArray();
            DrawGraph(gravityGraphCanvas, samples, -1, 1,
                new[] { "measuredX", "measuredY", "measuredZ", "predictedX", "predictedY", "predictedZ" },
                new[] { Brushes.OrangeRed, Brushes.LimeGreen, Brushes.DeepSkyBlue, Brushes.DarkRed, Brushes.DarkGreen, Brushes.DarkBlue });
            DrawGraph(orientationGraphCanvas, samples, -180, 180,
                new[] { "pitch", "roll", "yaw" },
                new[] { Brushes.Orange, Brushes.MediumPurple, Brushes.Cyan });
            DrawGraph(correctionGraphCanvas, samples, -45, 45,
                new[] { "correctionX", "correctionY", "correctionZ", "errorDegrees" },
                new[] { Brushes.OrangeRed, Brushes.LimeGreen, Brushes.DeepSkyBlue, Brushes.White });
        }

        private static double NormalizeAngleForGraph(double angle)
        {
            while (angle > 180) angle -= 360;
            return angle;
        }

        private static void DrawGraph(
            Canvas canvas,
            GraphSample[] samples,
            double min,
            double max,
            string[] series,
            Brush[] brushes)
        {
            canvas.Children.Clear();
            double width = canvas.ActualWidth > 1 ? canvas.ActualWidth : 280;
            double height = canvas.ActualHeight > 1 ? canvas.ActualHeight : 190;
            double range = max - min;

            Line center = new Line
            {
                X1 = 0,
                X2 = width,
                Y1 = height * (max / range),
                Y2 = height * (max / range),
                Stroke = Brushes.Gray,
                StrokeThickness = 1
            };
            canvas.Children.Add(center);

            if (samples.Length < 2)
                return;

            for (int seriesIndex = 0; seriesIndex < series.Length; seriesIndex++)
            {
                Polyline line = new Polyline
                {
                    Stroke = brushes[seriesIndex],
                    StrokeThickness = seriesIndex >= 3 ? 1.5 : 1
                };
                for (int i = 0; i < samples.Length; i++)
                {
                    double value = GetGraphValue(samples[i], series[seriesIndex]);
                    value = Math.Max(min, Math.Min(max, value));
                    double x = i * width / (samples.Length - 1);
                    double y = (max - value) * height / range;
                    line.Points.Add(new Point(x, y));
                }
                canvas.Children.Add(line);
            }
        }

        private static double GetGraphValue(GraphSample sample, string series)
        {
            switch (series)
            {
                case "measuredX": return sample.measuredX;
                case "measuredY": return sample.measuredY;
                case "measuredZ": return sample.measuredZ;
                case "predictedX": return sample.predictedX;
                case "predictedY": return sample.predictedY;
                case "predictedZ": return sample.predictedZ;
                case "pitch": return sample.pitch;
                case "yaw": return sample.yaw;
                case "roll": return sample.roll;
                case "correctionX": return sample.correctionX;
                case "correctionY": return sample.correctionY;
                case "correctionZ": return sample.correctionZ;
                case "errorDegrees": return sample.errorDegrees;
                default: return 0;
            }
        }

        private void StartCapture_Click(object sender, RoutedEventArgs e)
        {
            lock (_logLock)
            {
                if (_logWriter != null)
                    return;

                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "WiinUPro",
                    "MotionPlusCaptures");
                Directory.CreateDirectory(directory);
                _logPath = Path.Combine(
                    directory,
                    "MotionPlus-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".csv");
                _logWriter = new StreamWriter(_logPath, false, Encoding.UTF8);
                _logWriter.WriteLine(
                    "utc,sequence,step,bPressed,motionPlusConnected,initializationRequired,passthrough," +
                    "restCalibrationPending,orientationReference," +
                    "gyroRawX,gyroRawY,gyroRawZ,gyroSlowX,gyroSlowY,gyroSlowZ," +
                    "gyroDegreesPerSecondX,gyroDegreesPerSecondY,gyroDegreesPerSecondZ," +
                    "gyroNormalizedSpeedX,gyroNormalizedSpeedY,gyroNormalizedSpeedZ," +
                    "accRawX,accRawY,accRawZ,accUserX,accUserY,accUserZ," +
                    "gravityX,gravityY,gravityZ," +
                    "measuredGravityX,measuredGravityY,measuredGravityZ," +
                    "predictedGravityX,predictedGravityY,predictedGravityZ," +
                    "referenceGravityX,referenceGravityY,referenceGravityZ," +
                    "gravityCorrectionX,gravityCorrectionY,gravityCorrectionZ,gravityCorrectionActive," +
                    "gravityCorrectionEligible,gravityMagnitude,gravityReferenceMagnitude," +
                    "gravityErrorAngle,gravityCorrectionGain,gravityStableSampleCount,gravityStationary,gravityCorrectionErrorValid," +
                    "pitch,yaw,roll,pitchAngle,yawAngle,rollAngle," +
                    "pointingX,pointingY,pointingZ,pointerX,pointerY," +
                    "rightX,rightY,rightZ,upX,upY,upZ");
                _logWriter.Flush();
                _sampleCount = 0;
                _captureStartedUtc = DateTime.UtcNow;
            }

            UpdateCaptureControls();
        }

        private void StopCapture_Click(object sender, RoutedEventArgs e)
        {
            StopCapture();
            UpdateCaptureControls();
        }

        private void CopyLogPath_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_logPath))
                Clipboard.SetText(_logPath);
        }

        private void OpenLog_Click(object sender, RoutedEventArgs e)
        {
            string path;
            lock (_logLock)
            {
                if (_logWriter != null)
                    _logWriter.Flush();
                path = _logPath;
            }

            if (string.IsNullOrEmpty(path))
            {
                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "WiinUPro",
                    "MotionPlusCaptures");
                Directory.CreateDirectory(directory);
                Process.Start("explorer.exe", directory);
            }
            else
            {
                Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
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
                StopCapture();
            }
            base.OnClosed(e);
        }

        private void StopCapture()
        {
            lock (_logLock)
            {
                if (_logWriter == null)
                    return;

                _logWriter.Flush();
                _logWriter.Dispose();
                _logWriter = null;
            }
        }

        private void UpdateCaptureControls()
        {
            bool running;
            lock (_logLock)
                running = _logWriter != null;

            startCaptureButton.IsEnabled = !running;
            stopCaptureButton.IsEnabled = running;
            logText.Text = running
                ? string.Format(
                    CultureInfo.InvariantCulture,
                    "Capture running: {0} samples\n{1}\nStarted UTC: {2:O}",
                    _sampleCount,
                    _logPath,
                    _captureStartedUtc)
                : (string.IsNullOrEmpty(_logPath)
                    ? "Capture stopped. Start Capture before making motions."
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "Capture stopped: {0} samples\n{1}",
                        _sampleCount,
                        _logPath));
        }
    }
}
