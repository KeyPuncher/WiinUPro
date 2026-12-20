using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using NintrollerLib;
using Shared;

namespace WiinUPro
{
    public struct DrumsVelocityConfig
    {
        public float medium;
        public float hard;
    }

    /// <summary>
    /// Interaction logic for WiiControl.xaml
    /// </summary>
    public partial class WiiControl : BaseControl, INintyControl
    {
        public event Delegates.BoolArrDel OnChangeLEDs;
        public event Action<IRCamMode> OnChangeCameraMode;
        public event Action<IRCamSensitivity> OnChangeCameraSensitivty;
        public bool IRBarBelow { get; set; }
        public event Delegates.JoystickDel OnJoystickCalibrated;
        public event Delegates.TriggerDel OnTriggerCalibrated;
        public event Windows.IRCalibrationWindow.IRCalibrationDel OnIRCalibrated;
        public event Action<GyroCalibration, string> OnGyroCalibrated;
        public event Action<GyroCalibration> OnGyroPreviewCalibrated;
        public event Action<Accelerometer, string, string> OnAccCalibrated;
        public event Action<Accelerometer, string> OnAccPreviewCalibrated;
        public event Action<GyroResetMode?> OnGyroReset;
        public event Action OnGyroInitialize;
        public event Action OnGyroRezero;
        public event Action<float, float> OnDrumsVelocityChanged;
        public event Action<float, float, string> OnDrumsVelocitySaved;

        protected string _calibrationTarget;
        protected Windows.JoyCalibrationWindow _openJoyWindow;
        protected Windows.TriggerCalibrationWindow _openTrigWindow;
        protected Windows.IRCalibrationWindow _openIRWindow;
        protected Windows.GyroCalibrationWindow _openGyroWindow;
        protected Windows.AccelCalibrationWindow _openAccWindow;
        protected INintrollerState _lastState;
        private bool _motionPlusInitializationPending;
        private double _ttPlatterAngle;
        private ContextMenu _gyroMenu;
        private ContextMenu _accelMenu;
        private MenuItem _gyroGesturesMenu;
        private DispatcherTimer _gyroToastTimer;

        public bool IsSuppressingAssignments
        {
            get
            {
                var win = _openGyroWindow;
                return win != null && win.IsSuppressingAssignments;
            }
        }

        private WiiControl()
        {
            InitializeComponent();
            InitializeGyroContextMenu();
            InitializeAccelContextMenu();
            _gyroToastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            _gyroToastTimer.Tick += (s, args) =>
            {
                _gyroToastTimer.Stop();
                if (borderGyroToast != null)
                    borderGyroToast.Visibility = Visibility.Collapsed;
            };
        }

        public WiiControl(string deviceID) : this()
        {
            DeviceID = deviceID;
        }

        public void ApplyInput(INintrollerState state)
        {
            // Do something
        }

        public void UpdateVisual(INintrollerState state)
        {
            _lastState = state;
            if (state is Wiimote)
            {
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                viewGyroRow.Visibility = Visibility.Visible;
                txtGyroStatus.Text = _motionPlusInitializationPending
                    ? "Motion Plus requires initialization"
                    : "Motion Plus unavailable";
                btnInitializeGyro.Visibility = Visibility.Visible;
                btnInitializeGyro.Content = "Initialize";
                btnRezeroGyro.IsEnabled = false;
                btnRecenterGyro.IsEnabled = false;

                UpdateWiimoteVisual((Wiimote)state);
                if (_motionPlusInitializationPending)
                    ShowMotionPlusInitialization();
            }
            else if (state is WiimotePlus)
            {
                _motionPlusInitializationPending = false;
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                if (viewGyroRow.Visibility != Visibility.Visible) viewGyroRow.Visibility = Visibility.Visible;

                var mp = (WiimotePlus)state;
                UpdateWiimoteVisual(mp.wiimote);

                // Feed live gyro to the calibration window if it's open
                if (_openGyroWindow != null)
                    _openGyroWindow.Update(mp.gyroscope, mp.MotionPlusConnected, mp.wiimote.buttons);

                if (mp.MotionPlusConnected && mp.gyroscope.ActiveGestureIndex > 0)
                {
                    int idx = mp.gyroscope.ActiveGestureIndex;
                    var tpl = mp.gyroCalibration.GetGestureSlot(idx - 1);
                    string name = (tpl != null && !string.IsNullOrWhiteSpace(tpl.Name)) ? tpl.Name : $"Gesture {idx}";
                    txtGyroToast.Text = $"Gesture Activated: #{idx} {name} ({mp.gyroscope.LastGestureScore * 100:F0}%)";
                    borderGyroToast.Visibility = Visibility.Visible;
                    _gyroToastTimer.Stop();
                    _gyroToastTimer.Start();
                }

                // Values are already normalized -1..+1 via GyroCalibration
                gaugeGyroPitch.Value = mp.gyroscope.SpeedX;
                gaugeGyroYaw.Value   = mp.gyroscope.SpeedY;
                gaugeGyroRoll.Value  = mp.gyroscope.SpeedZ;
                compassGyroPitch.Angle = mp.gyroscope.PitchAngle;
                compassGyroYaw.Angle = mp.gyroscope.YawAngle;
                compassGyroRoll.Angle = mp.gyroscope.RollAngle;
                compassGyroPitch.LabelText = string.Format("{0:0}°", FormatSignedDegrees(mp.gyroscope.PitchAngle));
                compassGyroYaw.LabelText = string.Format("{0:0}°", FormatSignedDegrees(mp.gyroscope.YawAngle));
                compassGyroRoll.LabelText = string.Format("{0:0}°", FormatSignedDegrees(mp.gyroscope.RollAngle));
                txtGyroStatus.Text = mp.MotionPlusConnected
                    ? (mp.gyroscope.RestCalibrationPending
                        ? "Calibrating rest zero (hold still)..."
                        : (mp.PassthroughEnabled ? "Active (Passthrough)" : "Active"))
                    : (mp.MotionPlusInitializationRequired
                        ? "Initialization required"
                        : "Unavailable");
                btnInitializeGyro.Visibility = Visibility.Visible;
                btnInitializeGyro.Content = mp.MotionPlusConnected ? "Re-init" : "Initialize";
                btnRezeroGyro.IsEnabled = mp.MotionPlusConnected;
                btnRecenterGyro.IsEnabled = mp.MotionPlusConnected;
                orientationPreview.BeginUpdate();
                orientationPreview.Pitch = mp.gyroscope.Pitch;
                orientationPreview.Yaw = mp.gyroscope.Yaw;
                orientationPreview.Roll = mp.gyroscope.Roll;
                orientationPreview.PitchAngle = mp.gyroscope.PitchAngle;
                orientationPreview.YawAngle = mp.gyroscope.YawAngle;
                orientationPreview.RollAngle = mp.gyroscope.RollAngle;
                orientationPreview.RightX = mp.gyroscope.RightX;
                orientationPreview.RightY = mp.gyroscope.RightY;
                orientationPreview.RightZ = mp.gyroscope.RightZ;
                orientationPreview.UpX = mp.gyroscope.UpX;
                orientationPreview.UpY = mp.gyroscope.UpY;
                orientationPreview.UpZ = mp.gyroscope.UpZ;
                orientationPreview.ForwardX = mp.gyroscope.PointingX;
                orientationPreview.ForwardY = mp.gyroscope.PointingY;
                orientationPreview.ForwardZ = mp.gyroscope.PointingZ;
                orientationPreview.UseOrientationBasis = mp.MotionPlusConnected;
                orientationPreview.UseAbsoluteAngles = mp.MotionPlusConnected;
                orientationPreview.ReferenceActive = mp.MotionPlusConnected && mp.gyroscope.HasOrientationReference;
                orientationPreview.Availability = mp.MotionPlusConnected
                    ? OrientationAvailability.Active
                    : OrientationAvailability.Unavailable;
                orientationPreview.StatusText = mp.MotionPlusConnected
                    ? string.Empty
                    : (mp.MotionPlusInitializationRequired
                        ? "Initialize Motion Plus"
                        : "Motion Plus unavailable");
                orientationPreview.EndUpdate();
            }

            else if (state is Nunchuk)
            {
                if (viewNunchuk.Visibility != Visibility.Visible) viewNunchuk.Visibility = Visibility.Visible;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                if (viewGyroRow.Visibility == Visibility.Visible) viewGyroRow.Visibility = Visibility.Collapsed;

                var nun = (Nunchuk)state;
                UpdateWiimoteVisual(nun.wiimote);

                Display(nBtnC, nun.C);
                Display(nBtnZ, nun.Z);
                nJoy.Margin = new Thickness(70 + 30 * nun.joystick.X, 360 - 30 * nun.joystick.Y, 0, 0);
                nGaugeAccelX.Value = nun.accelerometer.X;
                nGaugeAccelY.Value = nun.accelerometer.Y;
                nGaugeAccelZ.Value = nun.accelerometer.Z;

                if (_openJoyWindow != null && _calibrationTarget == App.CAL_NUN_JOYSTICK)
                {
                    _openJoyWindow.Update(nun.joystick);
                }
                if (_openAccWindow != null && _calibrationTarget == App.CAL_NUN_ACC)
                {
                    _openAccWindow.Update(nun.accelerometer);
                }
            }
            else if (state is ClassicController)
            {
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility != Visibility.Visible) viewClassicController.Visibility = Visibility.Visible;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                if (viewGyroRow.Visibility == Visibility.Visible) viewGyroRow.Visibility = Visibility.Collapsed;

                var cc = (ClassicController)state;
                UpdateWiimoteVisual(cc.wiimote);

                Display(ccBtnA, cc.A);
                Display(ccBtnB, cc.B);
                Display(ccBtnX, cc.X);
                Display(ccBtnY, cc.Y);
                Display(ccBtnUp, cc.Up);
                Display(ccBtnDown, cc.Down);
                Display(ccBtnRight, cc.Right);
                Display(ccBtnLeft, cc.Left);
                Display(ccPadCenter, cc.Up || cc.Down || cc.Left || cc.Right);
                Display(ccBtnHome, cc.Home);
                Display(ccBtnSelect, cc.Select);
                Display(ccBtnStart, cc.Start);
                Display(ccBtnZL, cc.ZL);
                Display(ccBtnZR, cc.ZR);
                Display(ccL, cc.L.value > 0);
                Display(ccR, cc.R.value > 0);
                ccLeftStick.Margin  = new Thickness(208 + 30 * cc.LJoy.X, 210 - 30 * cc.LJoy.Y, 0, 0);
                ccRightStick.Margin = new Thickness(364 + 30 * cc.RJoy.X, 210 - 30 * cc.RJoy.Y, 0, 0);

                if (_openJoyWindow != null && _calibrationTarget.StartsWith("cc"))
                {
                    if (_calibrationTarget == App.CAL_CC_LJOYSTICK) _openJoyWindow.Update(cc.LJoy);
                    else if (_calibrationTarget == App.CAL_CC_RJOYSTICK) _openJoyWindow.Update(cc.RJoy);
                }
                else if (_openTrigWindow != null && _calibrationTarget.StartsWith("cc"))
                {
                    if (_calibrationTarget == "ccLT") _openTrigWindow.Update(cc.L);
                    else if (_calibrationTarget == "ccRT") _openTrigWindow.Update(cc.R);
                }
            }
            else if (state is ClassicControllerPro)
            {
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility != Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Visible;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                if (viewGyroRow.Visibility == Visibility.Visible) viewGyroRow.Visibility = Visibility.Collapsed;

                var ccp = (ClassicControllerPro)state;
                UpdateWiimoteVisual(ccp.wiimote);

                Display(ccpBtnA, ccp.A);
                Display(ccpBtnB, ccp.B);
                Display(ccpBtnX, ccp.X);
                Display(ccpBtnY, ccp.Y);
                Display(ccpBtnUp, ccp.Up);
                Display(ccpBtnDown, ccp.Down);
                Display(ccpBtnRight, ccp.Right);
                Display(ccpBtnLeft, ccp.Left);
                Display(ccpPadCenter, ccp.Up || ccp.Down || ccp.Left || ccp.Right);
                Display(ccpBtnHome, ccp.Home);
                Display(ccpBtnSelect, ccp.Select);
                Display(ccpBtnStart, ccp.Start);
                Display(ccpBtnZL, ccp.ZL);
                Display(ccpBtnZR, ccp.ZR);
                Display(ccpBtnL, ccp.L);
                Display(ccpBtnR, ccp.R);
                ccpLeftStick.Margin  = new Thickness(255 + 30 * ccp.LJoy.X, 279 - 30 * ccp.LJoy.Y, 0, 0);
                ccpRightStick.Margin = new Thickness(485 + 30 * ccp.RJoy.X, 279 - 30 * ccp.RJoy.Y, 0, 0);

                if (_openJoyWindow != null && _calibrationTarget.StartsWith("ccp"))
                {
                    if (_calibrationTarget == App.CAL_CCP_LJOYSTICK) _openJoyWindow.Update(ccp.LJoy);
                    else if (_calibrationTarget == App.CAL_CCP_RJOYSTICK) _openJoyWindow.Update(ccp.RJoy);
                }
            }
            else if (state is Guitar)
            {
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility != Visibility.Visible) viewGuitar.Visibility = Visibility.Visible;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                if (viewGyroRow.Visibility == Visibility.Visible) viewGyroRow.Visibility = Visibility.Collapsed;

                var gut = (Guitar)state;
                UpdateWiimoteVisual(gut.wiimote);

                Display(gBtnGreen, gut.Green);
                Display(gBtnRed, gut.Red);
                Display(gBtnYellow, gut.Yellow);
                Display(gBtnBlue, gut.Blue);
                Display(gBtnOrange, gut.Orange);
                Display(gBtnStrumUp, gut.StrumUp);
                Display(gBtnStrumDown, gut.StrumDown);
                Display(gBtnPlus, gut.Plus);
                Display(gBtnMinus, gut.Minus);
                Display(gTouch1, gut.T1);
                Display(gTouch2, gut.T2);
                Display(gTouch3, gut.T3);
                Display(gTouch4, gut.T4);
                Display(gTouch5, gut.T5);
                gStick.Margin = new Thickness(1236 + 30 * gut.joystick.X, 283 - 30 * gut.joystick.Y, 0, 0);
                gStick.Margin = new Thickness(1236 + 30 * gut.joystick.X, 283 - 30 * gut.joystick.Y, 0, 0);
                gWhammy.Margin = new Thickness(345 + 60 * gut.whammyBar.value, 815 - 20 * gut.whammyBar.value, 0, 0);

                if (_openJoyWindow != null && _calibrationTarget == App.CAL_GUT_JOYSTICK)
                {
                    _openJoyWindow.Update(gut.joystick);
                }
                else if (_openTrigWindow != null && _calibrationTarget == App.CAL_GUT_WHAMMY)
                {
                    _openTrigWindow.Update(gut.whammyBar);
                }
            }
            else if (state is TaikoDrum)
            {
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility != Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Visible;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                if (viewGyroRow.Visibility == Visibility.Visible) viewGyroRow.Visibility = Visibility.Collapsed;

                var tak = (TaikoDrum)state;
                UpdateWiimoteVisual(tak.wiimote);

                takL.Fill = tak.centerLeft ? System.Windows.Media.Brushes.Red : System.Windows.Media.Brushes.White;
                takR.Fill = tak.centerRight ? System.Windows.Media.Brushes.Red : System.Windows.Media.Brushes.White;
                takRimL.Stroke = tak.rimLeft ? System.Windows.Media.Brushes.Blue : System.Windows.Media.Brushes.White;
                takRimR.Stroke = tak.rimRight ? System.Windows.Media.Brushes.Blue : System.Windows.Media.Brushes.White;
            }
            else if (state is TurnTable tt)
            {
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility != Visibility.Visible) viewTurnTable.Visibility = Visibility.Visible;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                if (viewGyroRow.Visibility == Visibility.Visible) viewGyroRow.Visibility = Visibility.Collapsed;

                UpdateWiimoteVisual(tt.wiimote);

                Display(ttBtnGreen, tt.LeftGreen || tt.RightGreen);
                Display(ttBtnRed, tt.LeftRed || tt.RightRed);
                Display(ttBtnBlue, tt.LeftBlue || tt.RightBlue);
                Display(ttBtnEuphoria, tt.Euphoria);
                Display(ttBtnMinus, tt.Minus);
                Display(ttBtnPlus, tt.Plus);

                float platterSpeed = tt.leftPlatter != 0 ? tt.leftPlatter : tt.rightPlatter;
                _ttPlatterAngle = (_ttPlatterAngle + platterSpeed * 12.0) % 360.0;
                ttPlatterRotate.Angle = _ttPlatterAngle;
                ttDialRotate.Angle = tt.effectsDial * 360.0;

                ttCrossfader.Margin = new Thickness(645 + tt.crossfader * 95.0, 378, 0, 0);
                ttJoystick.Margin = new Thickness(559 + tt.joystick.X * 18.0, 214 - tt.joystick.Y * 18.0, 0, 0);
            }
            else if (state is Drums drm)
            {
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility != Visibility.Visible) viewDrums.Visibility = Visibility.Visible;
                if (viewDrawTablet.Visibility == Visibility.Visible) viewDrawTablet.Visibility = Visibility.Collapsed;
                if (viewGyroRow.Visibility == Visibility.Visible) viewGyroRow.Visibility = Visibility.Collapsed;

                UpdateWiimoteVisual(drm.wiimote);

                Display(drmBtnYellow, drm.Yellow);
                Display(drmBtnOrange, drm.Orange);
                Display(drmBtnRed, drm.Red);
                Display(drmBtnBlue, drm.Blue);
                Display(drmBtnGreen, drm.Green);
                Display(drmBtnPedal, drm.Pedal);
                Display(drmBtnMinus, drm.Minus);
                Display(drmBtnPlus, drm.Plus);

                drmJoystick.Margin = new Thickness(331 + drm.joystick.X * 16.0, 474 - drm.joystick.Y * 16.0, 0, 0);
            }
            else if (state is DrawTablet dt)
            {
                if (viewNunchuk.Visibility == Visibility.Visible) viewNunchuk.Visibility = Visibility.Collapsed;
                if (viewClassicController.Visibility == Visibility.Visible) viewClassicController.Visibility = Visibility.Collapsed;
                if (viewClassicControllerPro.Visibility == Visibility.Visible) viewClassicControllerPro.Visibility = Visibility.Collapsed;
                if (viewGuitar.Visibility == Visibility.Visible) viewGuitar.Visibility = Visibility.Collapsed;
                if (viewTaikoDrum.Visibility == Visibility.Visible) viewTaikoDrum.Visibility = Visibility.Collapsed;
                if (viewTurnTable.Visibility == Visibility.Visible) viewTurnTable.Visibility = Visibility.Collapsed;
                if (viewDrums.Visibility == Visibility.Visible) viewDrums.Visibility = Visibility.Collapsed;
                if (viewDrawTablet.Visibility != Visibility.Visible) viewDrawTablet.Visibility = Visibility.Visible;
                if (viewGyroRow.Visibility == Visibility.Visible) viewGyroRow.Visibility = Visibility.Collapsed;

                UpdateWiimoteVisual(dt.wiimote);

                dtTipCover.Visibility = dt.isUDraw ? Visibility.Visible : Visibility.Collapsed;
                dtHitTip.Visibility = dt.isUDraw ? Visibility.Collapsed : Visibility.Visible;
                dtGlowTip.Visibility = dt.isUDraw ? Visibility.Collapsed : Visibility.Visible;
                if (!dt.isUDraw) Display(dtGlowTip, dt.Tip);
                Display(dtGlowBtn1, dt.Btn1);
                Display(dtGlowBtn2, dt.Btn2);

                double px = 80.0 + (Math.Max(0, Math.Min(4095, dt.rawX)) / 4095.0) * 640.0 - 14.0;
                double py = 100.0 + (Math.Max(0, Math.Min(4095, dt.rawY)) / 4095.0) * 400.0 - 14.0;
                dtCursor.Margin = new Thickness(px, py, 0, 0);
                double cursorScale = 0.75 + Math.Max(0f, Math.Min(1f, dt.pressure)) * 0.75;
                dtCursorScale.ScaleX = cursorScale;
                dtCursorScale.ScaleY = cursorScale;
                dtCoordLabel.Text = $"X: {dt.rawX}  Y: {dt.rawY}  P: {dt.rawPressure}";
            }
        }

        private static double FormatSignedDegrees(double angle)
        {
            angle %= 360d;
            if (angle > 180d) angle -= 360d;
            if (angle < -180d) angle += 360d;
            return angle;
        }

        private void InitializeGyro_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            txtGyroStatus.Text = "Initializing Motion Plus...";
            OnGyroInitialize?.Invoke();
        }

        private void RezeroGyro_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            txtGyroStatus.Text = "Calibrating rest zero (hold still)...";
            OnGyroRezero?.Invoke();
        }

        private void RecenterGyro_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            OnGyroReset?.Invoke(null);
        }

        private void CalibrateGyro_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            CalibrateInput(App.CAL_WII_GYRO);
        }

        public void ShowMotionPlusInitialization()
        {
            _motionPlusInitializationPending = true;
            viewGyroRow.Visibility = Visibility.Visible;
            txtGyroStatus.Text = "Motion Plus requires initialization";
            btnInitializeGyro.Visibility = Visibility.Visible;
            btnInitializeGyro.Content = "Initialize";
            btnRezeroGyro.IsEnabled = false;
            btnRecenterGyro.IsEnabled = false;
            orientationPreview.Availability = OrientationAvailability.Unavailable;
            orientationPreview.StatusText = "Initialize Motion Plus";
        }

        public void SetInputTooltip(string inputName, string tooltip)
        {
            switch (inputName)
            {
                case INPUT_NAMES.WIIMOTE.A: wBtnA.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.B: wBtnB.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.ONE: wBtnOne.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.TWO: wBtnTwo.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.PLUS: wBtnPlus.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.MINUS: wBtnMinus.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.HOME: wBtnHome.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.IR_UP: UpdateTooltipLine(irCanvas, tooltip, 0); break;
                case INPUT_NAMES.WIIMOTE.IR_LEFT: UpdateTooltipLine(irCanvas, tooltip, 1); break;
                case INPUT_NAMES.WIIMOTE.IR_RIGHT: UpdateTooltipLine(irCanvas, tooltip, 2); break;
                case INPUT_NAMES.WIIMOTE.IR_DOWN: UpdateTooltipLine(irCanvas, tooltip, 3); break;
                case INPUT_NAMES.WIIMOTE.IR_X: UpdateTooltipLine(irCanvas, tooltip, 4); break;
                case INPUT_NAMES.WIIMOTE.IR_Y: UpdateTooltipLine(irCanvas, tooltip, 5); break;
                case INPUT_NAMES.WIIMOTE.IR_X_NoDZ: UpdateTooltipLine(irCanvas, tooltip, 4); break;
                case INPUT_NAMES.WIIMOTE.IR_Y_NoDZ: UpdateTooltipLine(irCanvas, tooltip, 5); break;
                case INPUT_NAMES.WIIMOTE.TILT_UP: UpdateTooltipLine(wAccelArea, tooltip, 0); break;
                case INPUT_NAMES.WIIMOTE.TILT_LEFT: UpdateTooltipLine(wAccelArea, tooltip, 1); break;
                case INPUT_NAMES.WIIMOTE.TILT_RIGHT: UpdateTooltipLine(wAccelArea, tooltip, 2); break;
                case INPUT_NAMES.WIIMOTE.TILT_DOWN: UpdateTooltipLine(wAccelArea, tooltip, 3); break;
                case INPUT_NAMES.WIIMOTE.FACE_UP: UpdateTooltipLine(wAccelArea, tooltip, 4); break;
                case INPUT_NAMES.WIIMOTE.FACE_DOWN: UpdateTooltipLine(wAccelArea, tooltip, 5); break;
                case INPUT_NAMES.WIIMOTE.ACC_X: gaugeAccelX.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.ACC_Y: gaugeAccelY.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.ACC_Z: gaugeAccelZ.ToolTip = tooltip; break;
                case INPUT_NAMES.WIIMOTE.UP: 
                    wBtnUp.ToolTip = tooltip;
                    UpdateTooltipLine(wCenterPad, tooltip, 0);
                    break;
                case INPUT_NAMES.WIIMOTE.LEFT: 
                    wBtnLeft.ToolTip = tooltip;
                    UpdateTooltipLine(wCenterPad, tooltip, 1); 
                    break;
                case INPUT_NAMES.WIIMOTE.RIGHT: 
                    wBtnRight.ToolTip = tooltip;
                    UpdateTooltipLine(wCenterPad, tooltip, 2); 
                    break;
                case INPUT_NAMES.WIIMOTE.DOWN: 
                    wBtnDown.ToolTip = tooltip;
                    UpdateTooltipLine(wCenterPad, tooltip, 3); 
                    break;

                case INPUT_NAMES.NUNCHUK.C: nBtnC.ToolTip = tooltip; break;
                case INPUT_NAMES.NUNCHUK.Z: nBtnZ.ToolTip = tooltip; break;
                case INPUT_NAMES.NUNCHUK.TILT_UP: UpdateTooltipLine(nAccelArea, tooltip, 0); break;
                case INPUT_NAMES.NUNCHUK.TILT_LEFT: UpdateTooltipLine(nAccelArea, tooltip, 1); break;
                case INPUT_NAMES.NUNCHUK.TILT_RIGHT: UpdateTooltipLine(nAccelArea, tooltip, 2); break;
                case INPUT_NAMES.NUNCHUK.TILT_DOWN: UpdateTooltipLine(nAccelArea, tooltip, 3); break;
                case INPUT_NAMES.NUNCHUK.FACE_UP: UpdateTooltipLine(nAccelArea, tooltip, 4); break;
                case INPUT_NAMES.NUNCHUK.FACE_DOWN: UpdateTooltipLine(nAccelArea, tooltip, 5); break;
                case INPUT_NAMES.NUNCHUK.ACC_X: nGaugeAccelX.ToolTip = tooltip; break;
                case INPUT_NAMES.NUNCHUK.ACC_Y: nGaugeAccelY.ToolTip = tooltip; break;
                case INPUT_NAMES.NUNCHUK.ACC_Z: nGaugeAccelZ.ToolTip = tooltip; break;
                case INPUT_NAMES.NUNCHUK.UP: UpdateTooltipLine(nJoy, tooltip, 0); break;
                case INPUT_NAMES.NUNCHUK.LEFT: UpdateTooltipLine(nJoy, tooltip, 1); break;
                case INPUT_NAMES.NUNCHUK.RIGHT: UpdateTooltipLine(nJoy, tooltip, 2); break;
                case INPUT_NAMES.NUNCHUK.DOWN: UpdateTooltipLine(nJoy, tooltip, 3); break;

                case INPUT_NAMES.CLASSIC_CONTROLLER.A: ccBtnA.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.B: ccBtnB.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.X: ccBtnX.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.Y: ccBtnY.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.ZL: ccBtnZL.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.ZR: ccBtnZR.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.HOME: ccBtnHome.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.START: ccBtnStart.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.SELECT: ccBtnSelect.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.LT: UpdateTooltipLine(ccL, tooltip, 0); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.LFULL: UpdateTooltipLine(ccL, tooltip, 1); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.RT: UpdateTooltipLine(ccR, tooltip, 0); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.RFULL: UpdateTooltipLine(ccR, tooltip, 1); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.LUP: UpdateTooltipLine(ccLeftStick, tooltip, 0); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.LLEFT: UpdateTooltipLine(ccLeftStick, tooltip, 1); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.LRIGHT: UpdateTooltipLine(ccLeftStick, tooltip, 2); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.LDOWN: UpdateTooltipLine(ccLeftStick, tooltip, 3); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.RUP: UpdateTooltipLine(ccRightStick, tooltip, 0); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.RLEFT: UpdateTooltipLine(ccRightStick, tooltip, 1); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.RRIGHT: UpdateTooltipLine(ccRightStick, tooltip, 2); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.RDOWN: UpdateTooltipLine(ccRightStick, tooltip, 3); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.UP: 
                    ccBtnUp.ToolTip = tooltip;
                    UpdateTooltipLine(ccPadCenter, tooltip, 0);
                    break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.LEFT: 
                    ccBtnLeft.ToolTip = tooltip;
                    UpdateTooltipLine(ccPadCenter, tooltip, 1); 
                    break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.RIGHT: 
                    ccBtnRight.ToolTip = tooltip;
                    UpdateTooltipLine(ccPadCenter, tooltip, 2); 
                    break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.DOWN: 
                    ccBtnDown.ToolTip = tooltip;
                    UpdateTooltipLine(ccPadCenter, tooltip, 3); 
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.A: ccpBtnA.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.B: ccpBtnB.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.X: ccpBtnX.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.Y: ccpBtnY.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.L: ccpBtnL.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.R: ccpBtnR.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.ZL: ccpBtnZL.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.ZR: ccpBtnZR.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.HOME: ccpBtnHome.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.START: ccpBtnStart.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.SELECT: ccpBtnSelect.ToolTip = tooltip; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LUP: UpdateTooltipLine(ccpLeftStick, tooltip, 0); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LLEFT: UpdateTooltipLine(ccpLeftStick, tooltip, 1); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LRIGHT: UpdateTooltipLine(ccpLeftStick, tooltip, 2); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LDOWN: UpdateTooltipLine(ccpLeftStick, tooltip, 3); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RUP: UpdateTooltipLine(ccpRightStick, tooltip, 0); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RLEFT: UpdateTooltipLine(ccpRightStick, tooltip, 1); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RRIGHT: UpdateTooltipLine(ccpRightStick, tooltip, 2); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RDOWN: UpdateTooltipLine(ccpRightStick, tooltip, 3); break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.UP: 
                    ccpBtnUp.ToolTip = tooltip;
                    UpdateTooltipLine(ccpPadCenter, tooltip, 0);
                    break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LEFT: 
                    ccpBtnLeft.ToolTip = tooltip;
                    UpdateTooltipLine(ccpPadCenter, tooltip, 1);
                    break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RIGHT: 
                    ccpBtnRight.ToolTip = tooltip;
                    UpdateTooltipLine(ccpPadCenter, tooltip, 2); 
                    break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.DOWN: 
                    ccpBtnDown.ToolTip = tooltip;
                    UpdateTooltipLine(ccpPadCenter, tooltip, 3); 
                    break;

                case INPUT_NAMES.GUITAR.BLUE: gBtnBlue.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.ORANGE: gBtnOrange.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.YELLOW: gBtnYellow.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.GREEN: gBtnGreen.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.RED: gBtnRed.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.TOUCH_1: gTouch1.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.TOUCH_2: gTouch2.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.TOUCH_3: gTouch3.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.TOUCH_4: gTouch4.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.TOUCH_5: gTouch5.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.PLUS: gBtnPlus.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.MINUS: gBtnPlus.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.STRUM_UP: gBtnStrumUp.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.STRUM_DOWN: gBtnStrumDown.ToolTip = tooltip; break;
                case INPUT_NAMES.GUITAR.WHAMMY_BAR: UpdateTooltipLine(gWhammy, tooltip, 0); break;
                case INPUT_NAMES.GUITAR.WHAMMY_FULL: UpdateTooltipLine(gWhammy, tooltip, 1); break;
                case INPUT_NAMES.GUITAR.UP: UpdateTooltipLine(gStick, tooltip, 0); break;
                case INPUT_NAMES.GUITAR.LEFT: UpdateTooltipLine(gStick, tooltip, 1); break;
                case INPUT_NAMES.GUITAR.RIGHT: UpdateTooltipLine(gStick, tooltip, 2); break;
                case INPUT_NAMES.GUITAR.DOWN: UpdateTooltipLine(gStick, tooltip, 3); break;

                case INPUT_NAMES.TAIKO_DRUM.CENTER_LEFT: takL.ToolTip = tooltip; break;
                case INPUT_NAMES.DRAW_TABLET.X: UpdateTooltipLine(dtPadArea, tooltip, 0); break;
                case INPUT_NAMES.DRAW_TABLET.Y: UpdateTooltipLine(dtPadArea, tooltip, 1); break;
                case INPUT_NAMES.DRAW_TABLET.PRESSURE: UpdateTooltipLine(dtPadArea, tooltip, 2); break;
                case INPUT_NAMES.DRAW_TABLET.TIP: dtHitTip.ToolTip = tooltip; break;
                case INPUT_NAMES.DRAW_TABLET.BTN1: dtHitBtn1.ToolTip = tooltip; break;
                case INPUT_NAMES.DRAW_TABLET.BTN2: dtHitBtn2.ToolTip = tooltip; break;
                case INPUT_NAMES.TAIKO_DRUM.CENTER_RIGHT: takR.ToolTip = tooltip; break;
                case INPUT_NAMES.TAIKO_DRUM.RIM_LEFT: takRimL.ToolTip = tooltip; break;
                case INPUT_NAMES.TAIKO_DRUM.RIM_RIGHT: takRimR.ToolTip = tooltip; break;

                case INPUT_NAMES.TURNTABLE.LEFT_GREEN:
                case INPUT_NAMES.TURNTABLE.RIGHT_GREEN: ttHitGreen.ToolTip = tooltip; break;
                case INPUT_NAMES.TURNTABLE.LEFT_RED:
                case INPUT_NAMES.TURNTABLE.RIGHT_RED: ttHitRed.ToolTip = tooltip; break;
                case INPUT_NAMES.TURNTABLE.LEFT_BLUE:
                case INPUT_NAMES.TURNTABLE.RIGHT_BLUE: ttHitBlue.ToolTip = tooltip; break;
                case INPUT_NAMES.TURNTABLE.EUPHORIA: ttHitEuphoria.ToolTip = tooltip; break;
                case INPUT_NAMES.TURNTABLE.MINUS: ttHitMinus.ToolTip = tooltip; break;
                case INPUT_NAMES.TURNTABLE.PLUS: ttHitPlus.ToolTip = tooltip; break;
                case INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CCW:
                case INPUT_NAMES.TURNTABLE.RIGHT_PLATTER_CCW: UpdateTooltipLine(ttPlatterHit, "CCW: " + tooltip, 0); break;
                case INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CW:
                case INPUT_NAMES.TURNTABLE.RIGHT_PLATTER_CW: UpdateTooltipLine(ttPlatterHit, "CW: " + tooltip, 1); break;
                case INPUT_NAMES.TURNTABLE.LEFT_PLATTER:
                case INPUT_NAMES.TURNTABLE.RIGHT_PLATTER: UpdateTooltipLine(ttPlatterHit, "Axis: " + tooltip, 2); break;
                case INPUT_NAMES.TURNTABLE.CROSSFADER_LEFT: UpdateTooltipLine(ttCrossfaderHit, "Left: " + tooltip, 0); break;
                case INPUT_NAMES.TURNTABLE.CROSSFADER_RIGHT: UpdateTooltipLine(ttCrossfaderHit, "Right: " + tooltip, 1); break;
                case INPUT_NAMES.TURNTABLE.CROSSFADER: UpdateTooltipLine(ttCrossfaderHit, "Axis: " + tooltip, 2); break;
                case INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CCW: UpdateTooltipLine(ttDialHit, "CCW: " + tooltip, 0); break;
                case INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CW: UpdateTooltipLine(ttDialHit, "CW: " + tooltip, 1); break;
                case INPUT_NAMES.TURNTABLE.EFFECTS_DIAL: UpdateTooltipLine(ttDialHit, "Axis: " + tooltip, 2); break;
                case INPUT_NAMES.TURNTABLE.UP: UpdateTooltipLine(ttJoystickHit, tooltip, 0); break;
                case INPUT_NAMES.TURNTABLE.LEFT: UpdateTooltipLine(ttJoystickHit, tooltip, 1); break;
                case INPUT_NAMES.TURNTABLE.RIGHT: UpdateTooltipLine(ttJoystickHit, tooltip, 2); break;
                case INPUT_NAMES.TURNTABLE.DOWN: UpdateTooltipLine(ttJoystickHit, tooltip, 3); break;

                case INPUT_NAMES.DRUMS.YELLOW: UpdateTooltipLine(drmHitYellow, "Any: " + tooltip, 0); break;
                case INPUT_NAMES.DRUMS.YELLOW_SOFT: UpdateTooltipLine(drmHitYellow, "Soft: " + tooltip, 1); break;
                case INPUT_NAMES.DRUMS.YELLOW_MED: UpdateTooltipLine(drmHitYellow, "Med: " + tooltip, 2); break;
                case INPUT_NAMES.DRUMS.YELLOW_HARD: UpdateTooltipLine(drmHitYellow, "Hard: " + tooltip, 3); break;
                case INPUT_NAMES.DRUMS.ORANGE: UpdateTooltipLine(drmHitOrange, "Any: " + tooltip, 0); break;
                case INPUT_NAMES.DRUMS.ORANGE_SOFT: UpdateTooltipLine(drmHitOrange, "Soft: " + tooltip, 1); break;
                case INPUT_NAMES.DRUMS.ORANGE_MED: UpdateTooltipLine(drmHitOrange, "Med: " + tooltip, 2); break;
                case INPUT_NAMES.DRUMS.ORANGE_HARD: UpdateTooltipLine(drmHitOrange, "Hard: " + tooltip, 3); break;
                case INPUT_NAMES.DRUMS.RED: UpdateTooltipLine(drmHitRed, "Any: " + tooltip, 0); break;
                case INPUT_NAMES.DRUMS.RED_SOFT: UpdateTooltipLine(drmHitRed, "Soft: " + tooltip, 1); break;
                case INPUT_NAMES.DRUMS.RED_MED: UpdateTooltipLine(drmHitRed, "Med: " + tooltip, 2); break;
                case INPUT_NAMES.DRUMS.RED_HARD: UpdateTooltipLine(drmHitRed, "Hard: " + tooltip, 3); break;
                case INPUT_NAMES.DRUMS.BLUE: UpdateTooltipLine(drmHitBlue, "Any: " + tooltip, 0); break;
                case INPUT_NAMES.DRUMS.BLUE_SOFT: UpdateTooltipLine(drmHitBlue, "Soft: " + tooltip, 1); break;
                case INPUT_NAMES.DRUMS.BLUE_MED: UpdateTooltipLine(drmHitBlue, "Med: " + tooltip, 2); break;
                case INPUT_NAMES.DRUMS.BLUE_HARD: UpdateTooltipLine(drmHitBlue, "Hard: " + tooltip, 3); break;
                case INPUT_NAMES.DRUMS.GREEN: UpdateTooltipLine(drmHitGreen, "Any: " + tooltip, 0); break;
                case INPUT_NAMES.DRUMS.GREEN_SOFT: UpdateTooltipLine(drmHitGreen, "Soft: " + tooltip, 1); break;
                case INPUT_NAMES.DRUMS.GREEN_MED: UpdateTooltipLine(drmHitGreen, "Med: " + tooltip, 2); break;
                case INPUT_NAMES.DRUMS.GREEN_HARD: UpdateTooltipLine(drmHitGreen, "Hard: " + tooltip, 3); break;
                case INPUT_NAMES.DRUMS.PEDAL: UpdateTooltipLine(drmHitPedal, "Any: " + tooltip, 0); break;
                case INPUT_NAMES.DRUMS.PEDAL_SOFT: UpdateTooltipLine(drmHitPedal, "Soft: " + tooltip, 1); break;
                case INPUT_NAMES.DRUMS.PEDAL_MED: UpdateTooltipLine(drmHitPedal, "Med: " + tooltip, 2); break;
                case INPUT_NAMES.DRUMS.PEDAL_HARD: UpdateTooltipLine(drmHitPedal, "Hard: " + tooltip, 3); break;
                case INPUT_NAMES.DRUMS.MINUS: drmHitMinus.ToolTip = tooltip; break;
                case INPUT_NAMES.DRUMS.PLUS: drmHitPlus.ToolTip = tooltip; break;
                case INPUT_NAMES.DRUMS.UP: UpdateTooltipLine(drmJoystickHit, tooltip, 0); break;
                case INPUT_NAMES.DRUMS.LEFT: UpdateTooltipLine(drmJoystickHit, tooltip, 1); break;
                case INPUT_NAMES.DRUMS.RIGHT: UpdateTooltipLine(drmJoystickHit, tooltip, 2); break;
                case INPUT_NAMES.DRUMS.DOWN: UpdateTooltipLine(drmJoystickHit, tooltip, 3); break;

                case INPUT_NAMES.MOTION_PLUS.RAW_X:
                case INPUT_NAMES.MOTION_PLUS.SPEED_X:
                case INPUT_NAMES.MOTION_PLUS.SPEED_X_POS:
                case INPUT_NAMES.MOTION_PLUS.SPEED_X_NEG:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_X:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_X_POS:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_X_NEG:
                case INPUT_NAMES.MOTION_PLUS.UP:
                case INPUT_NAMES.MOTION_PLUS.DOWN:
                    gaugeGyroPitch.ToolTip = tooltip;
                    break;
                case INPUT_NAMES.MOTION_PLUS.RAW_Y:
                case INPUT_NAMES.MOTION_PLUS.SPEED_Y:
                case INPUT_NAMES.MOTION_PLUS.SPEED_Y_POS:
                case INPUT_NAMES.MOTION_PLUS.SPEED_Y_NEG:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Y:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Y_POS:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Y_NEG:
                case INPUT_NAMES.MOTION_PLUS.LEFT:
                case INPUT_NAMES.MOTION_PLUS.RIGHT:
                    gaugeGyroYaw.ToolTip = tooltip;
                    break;
                case INPUT_NAMES.MOTION_PLUS.RAW_Z:
                case INPUT_NAMES.MOTION_PLUS.SPEED_Z:
                case INPUT_NAMES.MOTION_PLUS.SPEED_Z_POS:
                case INPUT_NAMES.MOTION_PLUS.SPEED_Z_NEG:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Z:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Z_POS:
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Z_NEG:
                    gaugeGyroRoll.ToolTip = tooltip;
                    break;
                default:
                    if (inputName != null && inputName.StartsWith(INPUT_NAMES.MOTION_PLUS.PREFIX, StringComparison.Ordinal))
                        viewGyroRow.ToolTip = string.Format("{0}: {1}", inputName, tooltip);
                    break;
            }
        }

        public void ClearTooltips()
        {
            string unsetText = Globalization.Translate("Input_Unset");

            wBtnA.ToolTip = unsetText;
            wBtnB.ToolTip = unsetText;
            wBtnOne.ToolTip = unsetText;
            wBtnTwo.ToolTip = unsetText;
            wBtnPlus.ToolTip = unsetText;
            wBtnMinus.ToolTip = unsetText;
            wBtnHome.ToolTip = unsetText;
            wBtnUp.ToolTip = unsetText;
            wBtnLeft.ToolTip = unsetText;
            wBtnRight.ToolTip = unsetText;
            wBtnDown.ToolTip = unsetText;
            UpdateTooltipLine(irCanvas, unsetText, 0);
            UpdateTooltipLine(irCanvas, unsetText, 1);
            UpdateTooltipLine(irCanvas, unsetText, 2);
            UpdateTooltipLine(irCanvas, unsetText, 3);
            UpdateTooltipLine(irCanvas, unsetText, 4);
            UpdateTooltipLine(irCanvas, unsetText, 5);
            for (int i = 0; i < 6; i++)
                UpdateTooltipLine(wAccelArea, unsetText, i);
            gaugeAccelX.ToolTip = unsetText;
            gaugeAccelY.ToolTip = unsetText;
            gaugeAccelZ.ToolTip = unsetText;

            nBtnC.ToolTip = unsetText;
            nBtnZ.ToolTip = unsetText;
            UpdateTooltipLine(nJoy, unsetText, 0);
            UpdateTooltipLine(nJoy, unsetText, 1);
            UpdateTooltipLine(nJoy, unsetText, 2);
            UpdateTooltipLine(nJoy, unsetText, 3);
            for (int i = 0; i < 6; i++)
                UpdateTooltipLine(nAccelArea, unsetText, i);
            nGaugeAccelX.ToolTip = unsetText;
            nGaugeAccelY.ToolTip = unsetText;
            nGaugeAccelZ.ToolTip = unsetText;

            ccBtnA.ToolTip = unsetText;
            ccBtnB.ToolTip = unsetText;
            ccBtnX.ToolTip = unsetText;
            ccBtnY.ToolTip = unsetText;
            ccBtnZL.ToolTip = unsetText;
            ccBtnZR.ToolTip = unsetText;
            ccBtnHome.ToolTip = unsetText;
            ccBtnStart.ToolTip = unsetText;
            ccBtnSelect.ToolTip = unsetText;
            ccBtnUp.ToolTip = unsetText;
            ccBtnLeft.ToolTip = unsetText;
            ccBtnRight.ToolTip = unsetText;
            ccBtnDown.ToolTip = unsetText;
            UpdateTooltipLine(ccL, unsetText, 0);
            UpdateTooltipLine(ccL, unsetText, 1);
            UpdateTooltipLine(ccR, unsetText, 0);
            UpdateTooltipLine(ccR, unsetText, 1);
            UpdateTooltipLine(ccLeftStick, unsetText, 0);
            UpdateTooltipLine(ccLeftStick, unsetText, 1);
            UpdateTooltipLine(ccLeftStick, unsetText, 2);
            UpdateTooltipLine(ccLeftStick, unsetText, 3);
            UpdateTooltipLine(ccRightStick, unsetText, 0);
            UpdateTooltipLine(ccRightStick, unsetText, 1);
            UpdateTooltipLine(ccRightStick, unsetText, 2);
            UpdateTooltipLine(ccRightStick, unsetText, 3);

            ccpBtnA.ToolTip = unsetText;
            ccpBtnB.ToolTip = unsetText;
            ccpBtnX.ToolTip = unsetText;
            ccpBtnY.ToolTip = unsetText;
            ccpBtnL.ToolTip = unsetText;
            ccpBtnR.ToolTip = unsetText;
            ccpBtnZL.ToolTip = unsetText;
            ccpBtnZR.ToolTip = unsetText;
            ccpBtnHome.ToolTip = unsetText;
            ccpBtnStart.ToolTip = unsetText;
            ccpBtnSelect.ToolTip = unsetText;
            ccpBtnUp.ToolTip = unsetText;
            ccpBtnLeft.ToolTip = unsetText;
            ccpBtnRight.ToolTip = unsetText;
            ccpBtnDown.ToolTip = unsetText;
            UpdateTooltipLine(ccpLeftStick, unsetText, 0);
            UpdateTooltipLine(ccpLeftStick, unsetText, 1);
            UpdateTooltipLine(ccpLeftStick, unsetText, 2);
            UpdateTooltipLine(ccpLeftStick, unsetText, 3);
            UpdateTooltipLine(ccpRightStick, unsetText, 0);
            UpdateTooltipLine(ccpRightStick, unsetText, 1);
            UpdateTooltipLine(ccpRightStick, unsetText, 2);
            UpdateTooltipLine(ccpRightStick, unsetText, 3);

            gBtnBlue.ToolTip = unsetText;
            gBtnOrange.ToolTip = unsetText;
            gBtnYellow.ToolTip = unsetText;
            gBtnGreen.ToolTip = unsetText;
            gBtnRed.ToolTip = unsetText;
            gTouch1.ToolTip = unsetText;
            gTouch2.ToolTip = unsetText;
            gTouch3.ToolTip = unsetText;
            gTouch4.ToolTip = unsetText;
            gTouch5.ToolTip = unsetText;
            gBtnPlus.ToolTip = unsetText;
            gBtnPlus.ToolTip = unsetText;
            gBtnStrumUp.ToolTip = unsetText;
            gBtnStrumDown.ToolTip = unsetText;
            UpdateTooltipLine(gWhammy, unsetText, 0);
            UpdateTooltipLine(gWhammy, unsetText, 1);
            UpdateTooltipLine(gStick, unsetText, 0);
            UpdateTooltipLine(gStick, unsetText, 1);
            UpdateTooltipLine(gStick, unsetText, 2);
            UpdateTooltipLine(gStick, unsetText, 3);

            takL.ToolTip = unsetText;
            takR.ToolTip = unsetText;
            takRimL.ToolTip = unsetText;
            takRimR.ToolTip = unsetText;
            ttHitGreen.ToolTip = unsetText;
            ttHitRed.ToolTip = unsetText;
            ttHitBlue.ToolTip = unsetText;
            ttHitEuphoria.ToolTip = unsetText;
            ttHitMinus.ToolTip = unsetText;
            ttHitPlus.ToolTip = unsetText;
            UpdateTooltipLine(ttPlatterHit, "CCW: " + unsetText, 0);
            UpdateTooltipLine(ttPlatterHit, "CW: " + unsetText, 1);
            UpdateTooltipLine(ttPlatterHit, "Axis: " + unsetText, 2);
            UpdateTooltipLine(ttCrossfaderHit, "Left: " + unsetText, 0);
            UpdateTooltipLine(ttCrossfaderHit, "Right: " + unsetText, 1);
            UpdateTooltipLine(ttCrossfaderHit, "Axis: " + unsetText, 2);
            UpdateTooltipLine(ttDialHit, "CCW: " + unsetText, 0);
            UpdateTooltipLine(ttDialHit, "CW: " + unsetText, 1);
            UpdateTooltipLine(ttDialHit, "Axis: " + unsetText, 2);
            UpdateTooltipLine(ttJoystickHit, unsetText, 0);
            UpdateTooltipLine(ttJoystickHit, unsetText, 1);
            UpdateTooltipLine(ttJoystickHit, unsetText, 2);
            UpdateTooltipLine(ttJoystickHit, unsetText, 3);
            foreach (var pad in new FrameworkElement[] { drmHitYellow, drmHitOrange, drmHitRed, drmHitBlue, drmHitGreen, drmHitPedal })
            {
                UpdateTooltipLine(pad, "Any: " + unsetText, 0);
                UpdateTooltipLine(pad, "Soft: " + unsetText, 1);
                UpdateTooltipLine(pad, "Med: " + unsetText, 2);
                UpdateTooltipLine(pad, "Hard: " + unsetText, 3);
            }
            drmHitMinus.ToolTip = unsetText;
            drmHitPlus.ToolTip = unsetText;
            UpdateTooltipLine(drmJoystickHit, unsetText, 0);
            UpdateTooltipLine(drmJoystickHit, unsetText, 1);
            UpdateTooltipLine(drmJoystickHit, unsetText, 2);
            UpdateTooltipLine(drmJoystickHit, unsetText, 3);
            viewGyroRow.ToolTip = unsetText;
        }

        public void ChangeLEDs(bool one, bool two, bool three, bool four)
        {
            // TODO: Add LED images & Update
        }

        public void XboxAssign(ScpDirector.XInput_Device device = ScpDirector.XInput_Device.Device_A)
        {
            Dictionary<string, AssignmentCollection> defaults = new Dictionary<string, AssignmentCollection>();

            // Depends on what extension is connected
            // IR
            //defaults.Add(INPUT_NAMES.WIIMOTE.UP,    new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RY_Hi, device) }));
            //defaults.Add(INPUT_NAMES.WIIMOTE.RDOWN,  new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RY_Lo, device) }));
            //defaults.Add(INPUT_NAMES.WIIMOTE.RRIGHT, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RX_Hi, device) }));
            //defaults.Add(INPUT_NAMES.WIIMOTE.RLEFT,  new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RX_Lo, device) }));

            defaults.Add(INPUT_NAMES.WIIMOTE.UP,     new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Up, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.DOWN,   new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Down, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.LEFT,   new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Left, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.RIGHT,  new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Right, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.A,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.A, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.B,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.B, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.MINUS,  new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Start, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.PLUS, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Back, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.HOME,   new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Guide, device) }));

            defaults.Add(INPUT_NAMES.NUNCHUK.UP,    new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LY_Hi, device) }));
            defaults.Add(INPUT_NAMES.NUNCHUK.DOWN,  new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LY_Lo, device) }));
            defaults.Add(INPUT_NAMES.NUNCHUK.RIGHT, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LX_Hi, device) }));
            defaults.Add(INPUT_NAMES.NUNCHUK.LEFT,  new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LX_Lo, device) }));
            
            defaults.Add(INPUT_NAMES.WIIMOTE.ONE,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.X, device) }));
            defaults.Add(INPUT_NAMES.WIIMOTE.TWO,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Y, device) }));
            defaults.Add(INPUT_NAMES.NUNCHUK.C,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.LB, device) }));
            defaults.Add(INPUT_NAMES.NUNCHUK.Z,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.RB, device) }));
            //defaults.Add(INPUT_NAMES.NUNCHUK.ZL,     new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LT, device) }));
            //defaults.Add(INPUT_NAMES.NUNCHUK.ZR,     new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RT, device) }));
            //defaults.Add(INPUT_NAMES.WIIMOTE.LS,     new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.LS, device) }));
            //defaults.Add(INPUT_NAMES.WIIMOTE.RS,     new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.RS, device) }));

            #region Classic Controller
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.LUP,    new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LY_Hi, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.LDOWN,  new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LY_Lo, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.LRIGHT, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LX_Hi, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.LLEFT,  new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LX_Lo, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.RUP,    new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RY_Hi, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.RDOWN,  new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RY_Lo, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.RRIGHT, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RX_Hi, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.RLEFT,  new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RX_Lo, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.LT,     new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LT, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.RT,     new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RT, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.UP,     new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Up, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.DOWN,   new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Down, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.LEFT,   new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Left, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.RIGHT,  new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Right, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.A,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.A, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.B,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.B, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.X,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.X, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.Y,      new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Y, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.ZL,     new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.LB, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.ZR,     new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.RB, device) }));
            //defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.LFULL,  new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.LS, device) }));
            //defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.RFULL,  new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.RS, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.START,  new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Start, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.SELECT, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Back, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER.HOME,   new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Guide, device) }));
            #endregion

            #region Classic Controller Pro
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LUP, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LY_Hi, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LDOWN, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LY_Lo, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LRIGHT, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LX_Hi, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LLEFT, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LX_Lo, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RUP, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RY_Hi, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RDOWN, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RY_Lo, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RRIGHT, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RX_Hi, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RLEFT, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RX_Lo, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.ZL, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.LT, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.ZR, new AssignmentCollection(new List<IAssignment> { new XInputAxisAssignment(ScpControl.X360Axis.RT, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.UP, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Up, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.DOWN, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Down, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LEFT, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Left, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RIGHT, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Right, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.A, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.A, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.B, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.B, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.X, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.X, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.Y, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Y, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.L, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.LB, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.R, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.RB, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.START, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Start, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.SELECT, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Back, device) }));
            defaults.Add(INPUT_NAMES.CLASSIC_CONTROLLER_PRO.HOME, new AssignmentCollection(new List<IAssignment> { new XInputButtonAssignment(ScpControl.X360Button.Guide, device) }));
            #endregion
            
            CallEvent_OnQuickAssign(defaults);
        }

        private void UpdateWiimoteVisual(Wiimote wiimote)
        {
            if (_openIRWindow != null)
            {
                _openIRWindow.Update(wiimote.irSensor);
            }

            Display(wBtnA, wiimote.buttons.A);
            Display(wBtnB, wiimote.buttons.B);
            Display(wBtnOne, wiimote.buttons.One);
            Display(wBtnTwo, wiimote.buttons.Two);
            Display(wBtnUp, wiimote.buttons.Up);
            Display(wBtnRight, wiimote.buttons.Right);
            Display(wBtnDown, wiimote.buttons.Down);
            Display(wBtnLeft, wiimote.buttons.Left);
            Display(wBtnMinus, wiimote.buttons.Minus);
            Display(wBtnPlus, wiimote.buttons.Plus);
            Display(wBtnHome, wiimote.buttons.Home);
            Display(wCenterPad, wiimote.buttons.Up || wiimote.buttons.Down || wiimote.buttons.Left || wiimote.buttons.Right);

            irPoint1.Visibility = wiimote.irSensor.point1.visible ? Visibility.Visible : Visibility.Collapsed;
            irPoint2.Visibility = wiimote.irSensor.point2.visible ? Visibility.Visible : Visibility.Collapsed;
            irPoint3.Visibility = wiimote.irSensor.point3.visible ? Visibility.Visible : Visibility.Collapsed;
            irPoint4.Visibility = wiimote.irSensor.point4.visible ? Visibility.Visible : Visibility.Collapsed;

            gaugeAccelX.Value = wiimote.accelerometer.X;
            gaugeAccelY.Value = -wiimote.accelerometer.Y;
            gaugeAccelZ.Value = wiimote.accelerometer.Z;

            if (_openAccWindow != null && _calibrationTarget == App.CAL_WII_ACC)
            {
                _openAccWindow.Update(wiimote.accelerometer);
            }

            if (wiimote.irSensor.point1.visible)
            {
                Canvas.SetLeft(irPoint1, wiimote.irSensor.point1.rawX / 1023f * irCanvas.Width);
                Canvas.SetTop(irPoint1, wiimote.irSensor.point1.rawY / 1023f * irCanvas.Height);
            }
            if (wiimote.irSensor.point2.visible)
            {
                Canvas.SetLeft(irPoint2, wiimote.irSensor.point2.rawX / 1023f * irCanvas.Width);
                Canvas.SetTop(irPoint2, wiimote.irSensor.point2.rawY / 1023f * irCanvas.Height);
            }
            if (wiimote.irSensor.point3.visible)
            {
                Canvas.SetLeft(irPoint3, wiimote.irSensor.point3.rawX / 1023f * irCanvas.Width);
                Canvas.SetTop(irPoint3, wiimote.irSensor.point3.rawY / 1023f * irCanvas.Height);
            }
            if (wiimote.irSensor.point4.visible)
            {
                Canvas.SetLeft(irPoint4, wiimote.irSensor.point4.rawX / 1023f * irCanvas.Width);
                Canvas.SetTop(irPoint4, wiimote.irSensor.point4.rawY / 1023f * irCanvas.Height);
            }
        }

        protected override void CallEvent_OnQuickAssign(Dictionary<string, AssignmentCollection> collection)
        {
            // If we are quick assigning IR input, remove any conflixing assignment first
            bool doRemove = false;
            foreach (var key in collection.Keys)
            {
                if (key.StartsWith("wIR"))
                {
                    doRemove = true;
                    break;
                }
            }

            if (doRemove)
            {
                CallEvent_OnRemoveInputs(new string[] 
                {
                    INPUT_NAMES.WIIMOTE.IR_X,
                    INPUT_NAMES.WIIMOTE.IR_Y,
                    INPUT_NAMES.WIIMOTE.IR_X_NoDZ,
                    INPUT_NAMES.WIIMOTE.IR_Y_NoDZ,
                    INPUT_NAMES.WIIMOTE.IR_UP,
                    INPUT_NAMES.WIIMOTE.IR_DOWN,
                    INPUT_NAMES.WIIMOTE.IR_LEFT,
                    INPUT_NAMES.WIIMOTE.IR_RIGHT
                });
            }

            base.CallEvent_OnQuickAssign(collection);
        }

        protected override void QuickAssignMouseAbsolute_Click(object sender, RoutedEventArgs e)
        {
            Dictionary<string, AssignmentCollection> args = new Dictionary<string, AssignmentCollection>();
            if (_analogMenuInput == INPUT_NAMES.MOTION_PLUS.PREFIX)
            {
                args.Add(INPUT_NAMES.MOTION_PLUS.POINTER_X, new AssignmentCollection(new List<IAssignment> { new MouseAbsoluteAssignment(MousePosition.X) }));
                args.Add(INPUT_NAMES.MOTION_PLUS.POINTER_Y, new AssignmentCollection(new List<IAssignment> { new MouseAbsoluteAssignment(MousePosition.Y) }));
                CallEvent_OnQuickAssign(args);
                return;
            }

            args.Add(INPUT_NAMES.WIIMOTE.IR_X_NoDZ, new AssignmentCollection(new List<IAssignment> { new MouseAbsoluteAssignment(MousePosition.X) }));
            args.Add(INPUT_NAMES.WIIMOTE.IR_Y_NoDZ, new AssignmentCollection(new List<IAssignment> { new MouseAbsoluteAssignment(MousePosition.Y) }));
            CallEvent_OnQuickAssign(args);
            OnIRCalibrated?.Invoke(default);
        }

        protected override void SetIRCamMode_Click(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuItem;

            if (item != null)
            {
                // The Tag holds the enum name so this works in any language
                var tag = item.Tag as string;

                if (tag != null)
                {
                    IRCamMode camMode = IRCamMode.Off;
                    if (Enum.TryParse(tag, out camMode))
                    {
                        OnChangeCameraMode?.Invoke(camMode);
                    }
                }
            }
        }

        protected override void SetIRCamSensitivity_Click(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuItem;

            if (item != null)
            {
                // The Tag holds the enum name so this works in any language
                var tag = item.Tag as string;

                if (tag != null)
                {
                    IRCamSensitivity camSen = IRCamSensitivity.Level3;
                    if (Enum.TryParse(tag, out camSen))
                    {
                        OnChangeCameraSensitivty?.Invoke(camSen);
                    }
                }
            }
        }

        private void InitializeGyroContextMenu()
        {
            _gyroMenu = new ContextMenu();

            _gyroMenu.Items.Add(CreateGyroDirectItem("Tilt Up", INPUT_NAMES.MOTION_PLUS.UP));
            _gyroMenu.Items.Add(CreateGyroDirectItem("Tilt Left", INPUT_NAMES.MOTION_PLUS.LEFT));
            _gyroMenu.Items.Add(CreateGyroDirectItem("Tilt Right", INPUT_NAMES.MOTION_PLUS.RIGHT));
            _gyroMenu.Items.Add(CreateGyroDirectItem("Tilt Down", INPUT_NAMES.MOTION_PLUS.DOWN));
            _gyroMenu.Items.Add(new Separator());

            var flickMenu = new MenuItem { Header = "Flicks (Universal)" };
            flickMenu.Items.Add(CreateGyroDirectItem("Up", INPUT_NAMES.MOTION_PLUS.FLICK_UP));
            flickMenu.Items.Add(CreateGyroDirectItem("Down", INPUT_NAMES.MOTION_PLUS.FLICK_DOWN));
            flickMenu.Items.Add(CreateGyroDirectItem("Left", INPUT_NAMES.MOTION_PLUS.FLICK_LEFT));
            flickMenu.Items.Add(CreateGyroDirectItem("Right", INPUT_NAMES.MOTION_PLUS.FLICK_RIGHT));
            flickMenu.Items.Add(new Separator());
            flickMenu.Items.Add(CreateGyroDirectItem("Up-Left", INPUT_NAMES.MOTION_PLUS.FLICK_UP_LEFT));
            flickMenu.Items.Add(CreateGyroDirectItem("Up-Right", INPUT_NAMES.MOTION_PLUS.FLICK_UP_RIGHT));
            flickMenu.Items.Add(CreateGyroDirectItem("Down-Left", INPUT_NAMES.MOTION_PLUS.FLICK_DOWN_LEFT));
            flickMenu.Items.Add(CreateGyroDirectItem("Down-Right", INPUT_NAMES.MOTION_PLUS.FLICK_DOWN_RIGHT));
            flickMenu.Items.Add(new Separator());
            flickMenu.Items.Add(CreateGyroDirectItem("Roll Twist CCW", INPUT_NAMES.MOTION_PLUS.FLICK_ROLL_LEFT));
            flickMenu.Items.Add(CreateGyroDirectItem("Roll Twist CW", INPUT_NAMES.MOTION_PLUS.FLICK_ROLL_RIGHT));
            _gyroMenu.Items.Add(flickMenu);

            var postureFlickMenu = new MenuItem { Header = "Flicks by Posture" };
            postureFlickMenu.Items.Add(CreatePostureFlickSubmenu("Upright",
                INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_UP, INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_DOWN,
                INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_LEFT, INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_RIGHT));
            postureFlickMenu.Items.Add(CreatePostureFlickSubmenu("Left Side Down",
                INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_UP, INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_DOWN,
                INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_LEFT, INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_RIGHT));
            postureFlickMenu.Items.Add(CreatePostureFlickSubmenu("Right Side Down",
                INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_UP, INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_DOWN,
                INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_LEFT, INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_RIGHT));
            postureFlickMenu.Items.Add(CreatePostureFlickSubmenu("Upside Down",
                INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_UP, INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_DOWN,
                INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_LEFT, INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_RIGHT));
            _gyroMenu.Items.Add(postureFlickMenu);

            var postureMenu = new MenuItem { Header = "Held Postures" };
            postureMenu.Items.Add(CreateGyroDirectItem("Upright", INPUT_NAMES.MOTION_PLUS.POSTURE_UPRIGHT));
            postureMenu.Items.Add(CreateGyroDirectItem("Left Side Down", INPUT_NAMES.MOTION_PLUS.POSTURE_LEFT_SIDE));
            postureMenu.Items.Add(CreateGyroDirectItem("Right Side Down", INPUT_NAMES.MOTION_PLUS.POSTURE_RIGHT_SIDE));
            postureMenu.Items.Add(CreateGyroDirectItem("Upside Down", INPUT_NAMES.MOTION_PLUS.POSTURE_UPSIDE_DOWN));
            _gyroMenu.Items.Add(postureMenu);

            _gyroGesturesMenu = new MenuItem { Header = "Gestures" };
            RefreshGyroGesturesMenu();
            _gyroMenu.Items.Add(_gyroGesturesMenu);

            var quickMenu = new MenuItem { Header = Globalization.Translate("Context_Quick") };
            var quickMouse = new MenuItem { Header = Globalization.Translate("Context_Quick_Mouse") };
            foreach (var rate in new[] { "50", "100", "150", "200", "250", "300" })
            {
                var rateItem = new MenuItem { Header = rate + "%", Tag = rate };
                rateItem.Click += QuickAssignMouse_Click;
                quickMouse.Items.Add(rateItem);
            }
            quickMenu.Items.Add(quickMouse);
            var wasdItem = new MenuItem { Header = "WASD" };
            wasdItem.Click += QuickAssign_Click;
            quickMenu.Items.Add(wasdItem);
            var arrowsItem = new MenuItem { Header = Globalization.Translate("Context_Quick_Arrows") };
            arrowsItem.Click += QuickAssign_Click;
            quickMenu.Items.Add(arrowsItem);
            _gyroMenu.Items.Add(quickMenu);

            var pointerItem = new MenuItem { Header = Globalization.Translate("Context_Quick_Mouse_Pointer") };
            pointerItem.Click += QuickAssignMouseAbsolute_Click;
            _gyroMenu.Items.Add(pointerItem);

            _gyroMenu.Items.Add(new Separator());
            var calItem = new MenuItem { Header = Globalization.Translate("Context_Calibrate") };
            calItem.Click += CalibrateGyro_Click;
            _gyroMenu.Items.Add(calItem);
        }

        private void InitializeAccelContextMenu()
        {
            _accelMenu = new ContextMenu();

            _accelMenu.Items.Add(CreateAccelSuffixItem("Tilt Up", "UP"));
            _accelMenu.Items.Add(CreateAccelSuffixItem("Tilt Left", "LEFT"));
            _accelMenu.Items.Add(CreateAccelSuffixItem("Tilt Right", "RIGHT"));
            _accelMenu.Items.Add(CreateAccelSuffixItem("Tilt Down", "DOWN"));
            _accelMenu.Items.Add(CreateAccelSuffixItem("Face Up", "FACEUP"));
            _accelMenu.Items.Add(CreateAccelSuffixItem("Face Down", "FACEDOWN"));

            _accelMenu.Items.Add(new Separator());

            var axesMenu = new MenuItem { Header = "Axes" };
            axesMenu.Items.Add(CreateAccelAxisItem("X Axis", "AccX"));
            axesMenu.Items.Add(CreateAccelAxisItem("Y Axis", "AccY"));
            axesMenu.Items.Add(CreateAccelAxisItem("Z Axis", "AccZ"));
            _accelMenu.Items.Add(axesMenu);

            var quickMenu = new MenuItem { Header = Globalization.Translate("Context_Quick") };
            var quickMouse = new MenuItem { Header = Globalization.Translate("Context_Quick_Mouse") };
            foreach (var rate in new[] { "50", "100", "150", "200", "250", "300" })
            {
                var rateItem = new MenuItem { Header = rate + "%", Tag = rate };
                rateItem.Click += QuickAssignMouse_Click;
                quickMouse.Items.Add(rateItem);
            }
            quickMenu.Items.Add(quickMouse);
            var wasdItem = new MenuItem { Header = "WASD" };
            wasdItem.Click += QuickAssign_Click;
            quickMenu.Items.Add(wasdItem);
            var arrowsItem = new MenuItem { Header = Globalization.Translate("Context_Quick_Arrows") };
            arrowsItem.Click += QuickAssign_Click;
            quickMenu.Items.Add(arrowsItem);
            _accelMenu.Items.Add(quickMenu);
            _accelMenu.Items.Add(new Separator());

            var calItem = new MenuItem { Header = Globalization.Translate("Context_Calibrate") };
            calItem.Click += (s, args) => CalibrateInput(_menuOwnerTag ?? "");
            _accelMenu.Items.Add(calItem);
        }

        private MenuItem CreateAccelSuffixItem(string header, string tiltSuffix)
        {
            var item = new MenuItem { Header = header, Tag = tiltSuffix };
            item.Click += (s, args) => CallEvent_OnInputSelected(_analogMenuInput + tiltSuffix);
            return item;
        }

        private MenuItem CreateAccelAxisItem(string header, string axisSuffix)
        {
            var item = new MenuItem { Header = header, Tag = axisSuffix };
            item.Click += (s, args) =>
            {
                string devPrefix = (_menuOwnerTag ?? "").StartsWith("n", StringComparison.Ordinal) ? "n" : "w";
                CallEvent_OnInputSelected(_inputPrefix + devPrefix + axisSuffix);
            };
            return item;
        }

        private void OpenAccelerometerMenu(object sender, MouseButtonEventArgs e)
        {
            var item = sender as FrameworkElement;

            if (item != null)
            {
                _menuOwnerTag = item.Tag as string;
                _analogMenuInput = _inputPrefix + _menuOwnerTag;
                _accelMenu.PlacementTarget = item;
                _accelMenu.IsOpen = true;
            }
        }

        private MenuItem CreatePostureFlickSubmenu(string header, string up, string down, string left, string right)
        {
            var sub = new MenuItem { Header = header };
            sub.Items.Add(CreateGyroDirectItem("Flick Up", up));
            sub.Items.Add(CreateGyroDirectItem("Flick Down", down));
            sub.Items.Add(CreateGyroDirectItem("Flick Left", left));
            sub.Items.Add(CreateGyroDirectItem("Flick Right", right));
            return sub;
        }

        private MenuItem CreateGyroDirectItem(string header, string inputKey)
        {
            var item = new MenuItem { Header = header, Tag = inputKey };
            item.Click += (s, args) => CallEvent_OnInputSelected(_inputPrefix + inputKey);
            return item;
        }

        private void RefreshGyroGesturesMenu()
        {
            if (_gyroGesturesMenu == null) return;
            _gyroGesturesMenu.Items.Clear();

            GyroCalibration cal = _lastState is WiimotePlus mp ? mp.gyroCalibration : GyroCalibration.Default;
            string[] keys =
            {
                INPUT_NAMES.MOTION_PLUS.GESTURE_1, INPUT_NAMES.MOTION_PLUS.GESTURE_2,
                INPUT_NAMES.MOTION_PLUS.GESTURE_3, INPUT_NAMES.MOTION_PLUS.GESTURE_4,
                INPUT_NAMES.MOTION_PLUS.GESTURE_5, INPUT_NAMES.MOTION_PLUS.GESTURE_6,
                INPUT_NAMES.MOTION_PLUS.GESTURE_7, INPUT_NAMES.MOTION_PLUS.GESTURE_8
            };
            for (int i = 0; i < keys.Length; i++)
            {
                var tpl = cal.GetGestureSlot(i);
                string label = (tpl != null && !string.IsNullOrWhiteSpace(tpl.Name))
                    ? tpl.Name
                    : "Gesture " + (i + 1);
                _gyroGesturesMenu.Items.Add(CreateGyroDirectItem($"{i + 1}: {label}", keys[i]));
            }
        }

        protected override void OpenGyroMenu(object sender, MouseButtonEventArgs e)
        {
            var item = sender as FrameworkElement;

            if (item != null)
            {
                RefreshGyroGesturesMenu();
                _menuOwnerTag = item.Tag as string;
                _analogMenuInput = _inputPrefix + INPUT_NAMES.MOTION_PLUS.PREFIX;
                _gyroMenu.PlacementTarget = item;
                _gyroMenu.IsOpen = true;
            }
        }

        protected override void OpenJoystickMenu(object sender, MouseButtonEventArgs e)
        {
            base.OpenJoystickMenu(sender, e);

            // Preserving existing profile backwards compatability with dynamic context menu.
            // Remove the "Joy" text between things like nJoyUp input names.
            _analogMenuInput = _menuOwnerTag.Replace("Joy", "");
        }

        protected override void OpenTriggerMenu(object sender, MouseButtonEventArgs e)
        {
            base.OpenTriggerMenu(sender, e);

            // Preserving existing profile backwards compatability with dynamic context menu.
            // Remove the trailing "T" text between things like ccLT input names.
            _analogMenuInput = _menuOwnerTag.Replace("LT", "L").Replace("RT", "R").Replace("WT", "W");
        }

        protected override void QuickAssign(string prefix, string type)
        {
            // Preserving existing profile backwards compatability with dynamic context menu.
            // Remove the "Joy" text between things like nJoyUp input names.
            base.QuickAssign(prefix.Replace("Joy", ""), type);
        }

        protected override void QuickAssignMouse_Click(object sender, RoutedEventArgs e)
        {
            _menuOwnerTag = _menuOwnerTag.Replace("Joy", "");
            base.QuickAssignMouse_Click(sender, e);
        }

        private UIElement GetTurnTableGlowElement(object sender)
        {
            var tag = (sender as FrameworkElement)?.Tag as string;
            switch (tag)
            {
                case INPUT_NAMES.TURNTABLE.LEFT_GREEN: return ttBtnGreen;
                case INPUT_NAMES.TURNTABLE.LEFT_RED: return ttBtnRed;
                case INPUT_NAMES.TURNTABLE.LEFT_BLUE: return ttBtnBlue;
                case INPUT_NAMES.TURNTABLE.EUPHORIA: return ttBtnEuphoria;
                case INPUT_NAMES.TURNTABLE.MINUS: return ttBtnMinus;
                case INPUT_NAMES.TURNTABLE.PLUS: return ttBtnPlus;
                default: return null;
            }
        }

        private UIElement GetDrumsGlowElement(object sender)
        {
            var tag = (sender as FrameworkElement)?.Tag as string;
            switch (tag)
            {
                case INPUT_NAMES.DRUMS.YELLOW: return drmBtnYellow;
                case INPUT_NAMES.DRUMS.ORANGE: return drmBtnOrange;
                case INPUT_NAMES.DRUMS.RED: return drmBtnRed;
                case INPUT_NAMES.DRUMS.BLUE: return drmBtnBlue;
                case INPUT_NAMES.DRUMS.GREEN: return drmBtnGreen;
                case INPUT_NAMES.DRUMS.PEDAL: return drmBtnPedal;
                case INPUT_NAMES.DRUMS.MINUS: return drmBtnMinus;
                case INPUT_NAMES.DRUMS.PLUS: return drmBtnPlus;
                default: return null;
            }
        }

        private void DRM_ButtonEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var glow = GetDrumsGlowElement(sender);
            if (glow != null) HighlightElement(glow, true);
        }

        private void DRM_ButtonLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var glow = GetDrumsGlowElement(sender);
            if (glow != null) HighlightElement(glow, false);
        }

        private FrameworkElement GetDrawTabletGlowElement(object sender)
        {
            if (sender == dtHitTip) return dtGlowTip;
            if (sender == dtHitBtn1) return dtGlowBtn1;
            if (sender == dtHitBtn2) return dtGlowBtn2;
            return null;
        }

        private void DT_ButtonEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var glow = GetDrawTabletGlowElement(sender);
            if (glow != null) HighlightElement(glow, true);
        }

        private void DT_ButtonLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var glow = GetDrawTabletGlowElement(sender);
            if (glow != null) HighlightElement(glow, false);
        }

        private void OpenTabletMenu(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var menu = new ContextMenu();
            AddAxisMenuItem(menu, "X Axis (Pen X)", INPUT_NAMES.DRAW_TABLET.X);
            AddAxisMenuItem(menu, "Y Axis (Pen Y)", INPUT_NAMES.DRAW_TABLET.Y);
            AddAxisMenuItem(menu, "Pressure", INPUT_NAMES.DRAW_TABLET.PRESSURE);
            menu.Items.Add(new Separator());
            var absMouse = new MenuItem { Header = "Quick Assign: Absolute Mouse" };
            absMouse.Click += (s, args) =>
            {
                var quickArgs = new Dictionary<string, AssignmentCollection>
                {
                    { INPUT_NAMES.DRAW_TABLET.X, new AssignmentCollection(new List<IAssignment> { new MouseAbsoluteAssignment(MousePosition.X) }) },
                    { INPUT_NAMES.DRAW_TABLET.Y, new AssignmentCollection(new List<IAssignment> { new MouseAbsoluteAssignment(MousePosition.Y) }) }
                };
                CallEvent_OnQuickAssign(quickArgs);
            };
            menu.Items.Add(absMouse);
            menu.Items.Add(new Separator());
            AddAxisMenuClearItem(menu, new[] { INPUT_NAMES.DRAW_TABLET.X, INPUT_NAMES.DRAW_TABLET.Y, INPUT_NAMES.DRAW_TABLET.PRESSURE });
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void OpenDrumsPadMenu(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var tag = (sender as FrameworkElement)?.Tag as string;
            if (string.IsNullOrEmpty(tag))
                return;

            var menu = new ContextMenu();
            AddAxisMenuItem(menu, "Any Hit", tag);
            AddAxisMenuItem(menu, "Soft Hit", tag + "_Soft");
            AddAxisMenuItem(menu, "Medium Hit", tag + "_Med");
            AddAxisMenuItem(menu, "Hard Hit", tag + "_Hard");
            menu.Items.Add(new Separator());
            AddAxisMenuClearItem(menu, new[] { tag, tag + "_Soft", tag + "_Med", tag + "_Hard" });
            menu.IsOpen = true;
        }

        private void DRM_VelocitySliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsLoaded || drmVelMedSlider == null || drmVelHardSlider == null)
                return;

            int med = (int)Math.Round(drmVelMedSlider.Value);
            int hard = (int)Math.Round(drmVelHardSlider.Value);

            if (med >= hard)
            {
                if (sender == drmVelMedSlider)
                {
                    hard = Math.Min(127, med + 1);
                    drmVelHardSlider.Value = hard;
                }
                else
                {
                    med = Math.Max(1, hard - 1);
                    drmVelMedSlider.Value = med;
                }
            }

            if (drmVelMedLabel != null) drmVelMedLabel.Text = med.ToString();
            if (drmVelHardLabel != null) drmVelHardLabel.Text = hard.ToString();

            OnDrumsVelocityChanged?.Invoke(med / 127f, hard / 127f);
        }

        public void SetDrumsVelocityUI(float med, float hard)
        {
            int medVal = Math.Max(1, Math.Min(125, (int)Math.Round(med * 127f)));
            int hardVal = Math.Max(medVal + 1, Math.Min(127, (int)Math.Round(hard * 127f)));
            drmVelMedSlider.Value = medVal;
            drmVelHardSlider.Value = hardVal;
            drmVelMedLabel.Text = medVal.ToString();
            drmVelHardLabel.Text = hardVal.ToString();
        }

        private void DRM_SaveVelocity_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = "drums_velocity",
                DefaultExt = ".vel",
                Filter = App.DRUMS_VEL_FILTER
            };
            if (dialog.ShowDialog() == true)
            {
                float med = (float)(drmVelMedSlider.Value / 127.0);
                float hard = (float)(drmVelHardSlider.Value / 127.0);
                var data = new DrumsVelocityConfig { medium = med, hard = hard };
                if (App.SaveToFile(dialog.FileName, data))
                {
                    OnDrumsVelocitySaved?.Invoke(med, hard, dialog.FileName);
                }
            }
        }

        private void DRM_LoadVelocity_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                DefaultExt = ".vel",
                Filter = App.DRUMS_VEL_FILTER
            };
            if (dialog.ShowDialog() == true && dialog.CheckFileExists)
            {
                if (App.LoadFromFile<DrumsVelocityConfig>(dialog.FileName, out var data))
                {
                    SetDrumsVelocityUI(data.medium, data.hard);
                    OnDrumsVelocitySaved?.Invoke(data.medium, data.hard, dialog.FileName);
                }
            }
        }

        private void TT_ButtonEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var glow = GetTurnTableGlowElement(sender);
            if (glow != null) HighlightElement(glow, true);
        }

        private void TT_ButtonLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var glow = GetTurnTableGlowElement(sender);
            if (glow != null) HighlightElement(glow, false);
        }

        private void OpenTurnTableAxisMenu(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var tag = (sender as FrameworkElement)?.Tag as string;
            if (string.IsNullOrEmpty(tag))
                return;

            var menu = new ContextMenu();
            if (tag == "ttPlatter")
            {
                AddAxisMenuItem(menu, "Counter-Clockwise", INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CCW);
                AddAxisMenuItem(menu, "Clockwise", INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CW);
                AddAxisMenuItem(menu, "Full Axis (-1 to +1)", INPUT_NAMES.TURNTABLE.LEFT_PLATTER);
                menu.Items.Add(new Separator());
                AddAxisMenuClearItem(menu, new[] {
                    INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CCW,
                    INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CW,
                    INPUT_NAMES.TURNTABLE.LEFT_PLATTER
                });
            }
            else if (tag == "ttDial")
            {
                AddAxisMenuItem(menu, "Counter-Clockwise", INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CCW);
                AddAxisMenuItem(menu, "Clockwise", INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CW);
                AddAxisMenuItem(menu, "Absolute Position (0 to 1)", INPUT_NAMES.TURNTABLE.EFFECTS_DIAL);
                menu.Items.Add(new Separator());
                AddAxisMenuClearItem(menu, new[] {
                    INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CCW,
                    INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CW,
                    INPUT_NAMES.TURNTABLE.EFFECTS_DIAL
                });
            }
            else if (tag == "ttCF")
            {
                AddAxisMenuItem(menu, "Left", INPUT_NAMES.TURNTABLE.CROSSFADER_LEFT);
                AddAxisMenuItem(menu, "Right", INPUT_NAMES.TURNTABLE.CROSSFADER_RIGHT);
                AddAxisMenuItem(menu, "Full Axis (-1 to +1)", INPUT_NAMES.TURNTABLE.CROSSFADER);
                menu.Items.Add(new Separator());
                AddAxisMenuClearItem(menu, new[] {
                    INPUT_NAMES.TURNTABLE.CROSSFADER_LEFT,
                    INPUT_NAMES.TURNTABLE.CROSSFADER_RIGHT,
                    INPUT_NAMES.TURNTABLE.CROSSFADER
                });
            }

            menu.IsOpen = true;
        }

        private void AddAxisMenuItem(ContextMenu menu, string header, string inputName)
        {
            var item = new MenuItem { Header = header };
            item.Click += (s, args) => CallEvent_OnInputSelected(inputName);
            menu.Items.Add(item);
        }

        private void AddAxisMenuClearItem(ContextMenu menu, string[] inputNames)
        {
            var clear = new MenuItem { Header = Globalization.Translate("Context_Clear") };
            clear.Click += (s, args) => CallEvent_OnRemoveInputs(inputNames);
            menu.Items.Add(clear);
        }

        protected override void CalibrateInput(string inputName)
        {
            _calibrationTarget = inputName;

            switch (inputName)
            {
                case App.CAL_WII_IR:
                    CalibrateIR();
                    break;

                case App.CAL_WII_GYRO:
                    CalibrateGyro();
                    break;

                case App.CAL_WII_ACC:
                    CalibrateAccelerometer(App.CAL_WII_ACC, Calibrations.Defaults.WiimoteDefault.accelerometer, GetWiimoteAccelerometer(), "Wiimote Accelerometer Calibration");
                    break;

                case App.CAL_NUN_ACC:
                    CalibrateAccelerometer(App.CAL_NUN_ACC, Calibrations.Defaults.NunchukDefault.accelerometer, (_lastState as Nunchuk?)?.accelerometer, "Nunchuk Accelerometer Calibration");
                    break;

                // Joysticks
                case App.CAL_NUN_JOYSTICK:
                    CalibrateJoystick(Calibrations.None.NunchukRaw.joystick, (_lastState as Nunchuk?)?.joystick);
                    break;
                case App.CAL_CC_LJOYSTICK:
                    CalibrateJoystick(Calibrations.None.ClassicControllerRaw.LJoy, (_lastState as ClassicController?)?.LJoy);
                    break;
                case App.CAL_CC_RJOYSTICK:
                    CalibrateJoystick(Calibrations.None.ClassicControllerRaw.RJoy, (_lastState as ClassicController?)?.RJoy);
                    break;
                case App.CAL_CCP_LJOYSTICK:
                    CalibrateJoystick(Calibrations.None.ClassicControllerProRaw.LJoy, (_lastState as ClassicControllerPro?)?.LJoy);
                    break;
                case App.CAL_CCP_RJOYSTICK:
                    CalibrateJoystick(Calibrations.None.ClassicControllerProRaw.RJoy, (_lastState as ClassicControllerPro?)?.RJoy);
                    break;
                case App.CAL_GUT_JOYSTICK:
                    CalibrateJoystick(Calibrations.None.GuitarRaw.joystick, (_lastState as Guitar?)?.joystick);
                    break;

                // Triggers
                case App.CAL_CC_RTRIGGER:
                    CalibrateTrigger(Calibrations.None.ClassicControllerRaw.R, (_lastState as ClassicController?)?.R);
                    break;

                case App.CAL_CC_LTRIGGER:
                    CalibrateTrigger(Calibrations.None.ClassicControllerRaw.L, (_lastState as ClassicController?)?.L);
                    break;

                case App.CAL_GUT_WHAMMY:
                    CalibrateTrigger(Calibrations.None.GuitarRaw.whammyBar, (_lastState as Guitar?)?.whammyBar);
                    break;

                default:
                    _calibrationTarget = string.Empty;
                    break;
            }
        }

        private void CalibrateJoystick(Joystick nonCalibrated, Joystick? currentCalibration)
        {
            // If we don't have a value for the current calibration, use the raw value.
            Windows.JoyCalibrationWindow joyCal = new Windows.JoyCalibrationWindow(nonCalibrated, currentCalibration.HasValue ? currentCalibration.Value : nonCalibrated);
            _openJoyWindow = joyCal;

#if DEBUG
            // This will allow for the dummy device window to retain focus
            if (DeviceID.StartsWith("Dummy"))
            {
                joyCal.Closed += (obj, args) =>
                {
                    if (joyCal.Apply)
                    {
                        OnJoystickCalibrated?.Invoke(joyCal.Calibration, _calibrationTarget, joyCal.FileName);
                    }

                    _openJoyWindow = null;
                };

                joyCal.Show();
                return;
            }
#endif

            joyCal.ShowDialog();

            if (joyCal.Apply)
            {
                OnJoystickCalibrated?.Invoke(joyCal.Calibration, _calibrationTarget, joyCal.FileName);
            }

            _openJoyWindow = null;
        }

        private void CalibrateTrigger(NintrollerLib.Trigger nonCalibrated, NintrollerLib.Trigger? currentCalibration)
        {
            // If no current trigger calibration, use the raw calibration
            Windows.TriggerCalibrationWindow trigCal = new Windows.TriggerCalibrationWindow(nonCalibrated, currentCalibration.HasValue ? currentCalibration.Value : nonCalibrated);
            _openTrigWindow = trigCal;

#if DEBUG
            if (DeviceID.StartsWith("Dummy"))
            {
                trigCal.Closed += (obj, args) =>
                {
                    if (trigCal.Apply)
                    {
                        OnTriggerCalibrated?.Invoke(trigCal.Calibration, _calibrationTarget, trigCal.FileName);
                    }

                    _openTrigWindow = null;
                };
                trigCal.Show();

                return;
            }
#endif

            trigCal.ShowDialog();

            if (trigCal.Apply)
            {
                OnTriggerCalibrated?.Invoke(trigCal.Calibration, _calibrationTarget, trigCal.FileName);
            }

            _openTrigWindow = null;
        }

        private void CalibrateIR()
        {
            IR lastIR = new IR();
            if (_lastState is Wiimote) lastIR = ((Wiimote)_lastState).irSensor;
            if (_lastState is Nunchuk) lastIR = ((Nunchuk)_lastState).wiimote.irSensor;
            if (_lastState is ClassicController) lastIR = ((ClassicController)_lastState).wiimote.irSensor;
            if (_lastState is ClassicControllerPro) lastIR = ((ClassicControllerPro)_lastState).wiimote.irSensor;

            Windows.IRCalibrationWindow irCal = new Windows.IRCalibrationWindow(lastIR, "", IRBarBelow);
            _openIRWindow = irCal;

#if DEBUG
            if (DeviceID.StartsWith("Dummy"))
            {
                irCal.Closed += (obj, args) =>
                {
                    if (irCal.Apply)
                    {
                        OnIRCalibrated?.Invoke(irCal.Calibration, irCal.FileName);
                    }

                    _openIRWindow = null;
                };
                irCal.Show();
                return;
            }
#endif

            irCal.ShowDialog();

            if (irCal.Apply)
            {
                OnIRCalibrated?.Invoke(irCal.Calibration, irCal.FileName);
            }

            _openIRWindow = null;
        }

        private void OpenGyroCalibrationMenu(object sender, MouseButtonEventArgs e)
        {
            CalibrateInput(App.CAL_WII_GYRO);
        }

        private void CalibrateGyro()
        {
            NintrollerLib.GyroCalibration currentCal = NintrollerLib.GyroCalibration.Default;
            if (_lastState is WiimotePlus mp)
                currentCal = mp.gyroCalibration;

            Windows.GyroCalibrationWindow gyroCal = new Windows.GyroCalibrationWindow(currentCal);
            gyroCal.LiveResetRequested += mode => OnGyroReset?.Invoke(mode);
            gyroCal.LiveCalibrationPreviewChanged += cal => OnGyroPreviewCalibrated?.Invoke(cal);
            _openGyroWindow = gyroCal;

#if DEBUG
            if (DeviceID.StartsWith("Dummy"))
            {
                gyroCal.Closed += (obj, args) =>
                {
                    if (gyroCal.Apply)
                    {
                        OnGyroCalibrated?.Invoke(gyroCal.Calibration, gyroCal.FileName);
                    }
                    else
                    {
                        OnGyroPreviewCalibrated?.Invoke(currentCal);
                    }
                    if (gyroCal.ResetRequested)
                        OnGyroReset?.Invoke(gyroCal.RequestedResetMode);

                    _openGyroWindow = null;
                };
                gyroCal.Show();
                return;
            }
#endif

            gyroCal.ShowDialog();

            if (gyroCal.Apply)
            {
                OnGyroCalibrated?.Invoke(gyroCal.Calibration, gyroCal.FileName);
            }
            else
            {
                OnGyroPreviewCalibrated?.Invoke(currentCal);
            }
            if (gyroCal.ResetRequested)
                OnGyroReset?.Invoke(gyroCal.RequestedResetMode);

            _openGyroWindow = null;
        }

        private Accelerometer? GetWiimoteAccelerometer()
        {
            if (_lastState is Wiimote wm) return wm.accelerometer;
            if (_lastState is WiimotePlus mp) return mp.wiimote.accelerometer;
            if (_lastState is Nunchuk nun) return nun.wiimote.accelerometer;
            if (_lastState is ClassicController cc) return cc.wiimote.accelerometer;
            if (_lastState is ClassicControllerPro ccp) return ccp.wiimote.accelerometer;
            if (_lastState is Guitar gut) return gut.wiimote.accelerometer;
            if (_lastState is TaikoDrum td) return td.wiimote.accelerometer;
            if (_lastState is TurnTable tt) return tt.wiimote.accelerometer;
            if (_lastState is Drums drm) return drm.wiimote.accelerometer;
            if (_lastState is DrawTablet dt) return dt.wiimote.accelerometer;
            return null;
        }

        private void CalibrateAccelerometer(string target, Accelerometer defaultCal, Accelerometer? currentCal, string title)
        {
            bool isEmpty = !currentCal.HasValue ||
                (currentCal.Value.minX == 0 && currentCal.Value.centerX == 0 && currentCal.Value.maxX == 0 &&
                 currentCal.Value.minY == 0 && currentCal.Value.centerY == 0 && currentCal.Value.maxY == 0 &&
                 currentCal.Value.minZ == 0 && currentCal.Value.centerZ == 0 && currentCal.Value.maxZ == 0);
            Accelerometer initialCal = isEmpty ? defaultCal : currentCal.Value;
            var accCal = new Windows.AccelCalibrationWindow(defaultCal, initialCal, title);
            accCal.LiveCalibrationPreviewChanged += cal => OnAccPreviewCalibrated?.Invoke(cal, target);
            _openAccWindow = accCal;

#if DEBUG
            if (DeviceID.StartsWith("Dummy"))
            {
                accCal.Closed += (obj, args) =>
                {
                    if (accCal.Apply)
                    {
                        OnAccCalibrated?.Invoke(accCal.Calibration, target, accCal.FileName);
                    }
                    else
                    {
                        OnAccPreviewCalibrated?.Invoke(initialCal, target);
                    }

                    _openAccWindow = null;
                };
                accCal.Show();
                return;
            }
#endif

            accCal.ShowDialog();

            if (accCal.Apply)
            {
                OnAccCalibrated?.Invoke(accCal.Calibration, target, accCal.FileName);
            }
            else
            {
                OnAccPreviewCalibrated?.Invoke(initialCal, target);
            }

            _openAccWindow = null;
        }
    }
}
