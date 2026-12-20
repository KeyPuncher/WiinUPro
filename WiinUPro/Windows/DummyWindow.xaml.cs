using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NintrollerLib;
using Shared;

namespace WiinUPro.Windows
{
    /// <summary>
    /// Interaction logic for DummyWindow.xaml
    /// </summary>
    public partial class DummyWindow : Window
    {
        public DummyDevice Device { get; protected set; }
        public ControllerType Type { get; set; }

        bool isWiimote { get { return Device.State is Wiimote; } }
        bool isNunchuk { get { return Device.State is Nunchuk; } }
        bool isClassic { get { return Device.State is ClassicController; } }
        bool isClassicPro { get { return Device.State is ClassicControllerPro; } }
        bool isPro { get { return Device.State is ProController; } }
        bool isGuitar { get { return Device.State is Guitar; } }
        bool isTaiko { get { return Device.State is TaikoDrum; } }
        bool isTurnTable { get { return Device.State is TurnTable; } }
        bool isDrums { get { return Device.State is Drums; } }
        bool isDrawTablet { get { return Device.State is DrawTablet; } }
        bool isGCN { get { return Device.State is GameCubeAdapter; } }
        bool isWiiPlus { get { return Device.State is WiimotePlus; } }

        private DispatcherTimer _motionPlusMoveTimer;
        private double _motionPlusMoveElapsed;
        private double _motionPlusMoveDuration;
        private double _motionPlusMoveSpeed;
        private char _motionPlusMoveAxis;
        private bool _updatingMotionPlusDistance;

        public DummyWindow(DummyDevice device)
        {
            InitializeComponent();
            Device = device;
            Closed += DummyWindow_Closed;
            SwitchType(Device.DeviceType, true);
        }

        public void SwitchType(ControllerType newType, bool init = false)
        {
            StopMotionPlusMove();
            Title = newType.ToString();

            switch (newType)
            {
                case ControllerType.Wiimote:
                    if (init || Device.State == null || !(Device.State is Wiimote))
                    {
                        var wiiIR = Calibrations.None.WiimoteRaw.irSensor;
                        var wiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        wiiAcc.rawX = wiiAcc.centerX;
                        wiiAcc.rawY = wiiAcc.centerY;
                        wiiAcc.rawZ = wiiAcc.centerZ;
                        wiiIR.point1.rawX = 512;
                        wiiIR.point1.rawY = 384;
                        wiiIR.point2.rawX = 512;
                        wiiIR.point2.rawY = 384;

                        Device.State = new Wiimote
                        {
                            irSensor = wiiIR,
                            accelerometer = wiiAcc
                        };
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.Nunchuk:
                    if (init || Device.State == null || !isNunchuk)
                    {
                        var nunJoystick = Calibrations.Defaults.NunchukDefault.joystick;
                        nunJoystick.rawX = nunJoystick.centerX;
                        nunJoystick.rawY = nunJoystick.centerY;
                        var nunAcc = Calibrations.Defaults.NunchukDefault.accelerometer;
                        nunAcc.rawX = nunAcc.centerX;
                        nunAcc.rawY = nunAcc.centerY;
                        nunAcc.rawZ = nunAcc.centerZ;

                        var nunWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        nunWiiAcc.rawX = nunWiiAcc.centerX;
                        nunWiiAcc.rawY = nunWiiAcc.centerY;
                        nunWiiAcc.rawZ = nunWiiAcc.centerZ;

                        var nun = new Nunchuk
                        {
                            joystick = nunJoystick,
                            accelerometer = nunAcc
                        };
                        nun.wiimote = new Wiimote { accelerometer = nunWiiAcc };
                        Device.State = nun;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Visible;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.ClassicController:
                    if (init || Device.State == null || !isClassic)
                    {
                        var ccLJoy = Calibrations.Defaults.ClassicControllerDefault.LJoy;
                        ccLJoy.rawX = ccLJoy.centerX;
                        ccLJoy.rawY = ccLJoy.centerY;
                        var ccRJoy = Calibrations.Defaults.ClassicControllerDefault.RJoy;
                        ccRJoy.rawX = ccRJoy.centerX;
                        ccRJoy.rawY = ccRJoy.centerY;
                        var ccL = Calibrations.Defaults.ClassicControllerDefault.L;
                        var ccR = Calibrations.Defaults.ClassicControllerDefault.R;

                        var ccWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        ccWiiAcc.rawX = ccWiiAcc.centerX;
                        ccWiiAcc.rawY = ccWiiAcc.centerY;
                        ccWiiAcc.rawZ = ccWiiAcc.centerZ;

                        var cc = new ClassicController
                        {
                            LJoy = ccLJoy,
                            RJoy = ccRJoy,
                            L = ccL,
                            R = ccR
                        };
                        cc.wiimote = new Wiimote { accelerometer = ccWiiAcc };
                        Device.State = cc;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Visible;
                    groupSticks.Visibility = Visibility.Visible;
                    groupTriggers.Visibility = Visibility.Visible;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.ClassicControllerPro:
                    if (init || Device.State == null || !isClassicPro)
                    {
                        var ccpLJoy = Calibrations.Defaults.ClassicControllerProDefault.LJoy;
                        ccpLJoy.rawX = ccpLJoy.centerX;
                        ccpLJoy.rawY = ccpLJoy.centerY;
                        var ccpRJoy = Calibrations.Defaults.ClassicControllerProDefault.RJoy;
                        ccpRJoy.rawX = ccpRJoy.centerX;
                        ccpRJoy.rawY = ccpRJoy.centerY;

                        var ccpWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        ccpWiiAcc.rawX = ccpWiiAcc.centerX;
                        ccpWiiAcc.rawY = ccpWiiAcc.centerY;
                        ccpWiiAcc.rawZ = ccpWiiAcc.centerZ;

                        var ccp = new ClassicControllerPro
                        {
                            LJoy = ccpLJoy,
                            RJoy = ccpRJoy
                        };
                        ccp.wiimote = new Wiimote { accelerometer = ccpWiiAcc };
                        Device.State = ccp;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Visible;
                    groupSticks.Visibility = Visibility.Visible;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.ProController:
                    if (init || Device.State == null || !isPro)
                    {
                        var proLJoy = Calibrations.Defaults.ProControllerDefault.LJoy;
                        proLJoy.rawX = proLJoy.centerX;
                        proLJoy.rawY = proLJoy.centerY;
                        var proRJoy = Calibrations.Defaults.ProControllerDefault.RJoy;
                        proRJoy.rawX = proRJoy.centerX;
                        proRJoy.rawY = proRJoy.centerY;

                        Device.State = new ProController
                        {
                            LJoy = proLJoy,
                            RJoy = proRJoy
                        };
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Hidden;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Visible;
                    groupSticks.Visibility = Visibility.Visible;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.Guitar:
                    if (init || Device.State == null || !isGuitar)
                    {
                        var gJoy = Calibrations.Defaults.GuitarDefault.joystick;
                        gJoy.rawX = gJoy.centerX;
                        gJoy.rawY = gJoy.centerY;
                        var gWham = Calibrations.Defaults.GuitarDefault.whammyBar;

                        var gWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        gWiiAcc.rawX = gWiiAcc.centerX;
                        gWiiAcc.rawY = gWiiAcc.centerY;
                        gWiiAcc.rawZ = gWiiAcc.centerZ;

                        var gut = new Guitar
                        {
                            joystick = gJoy,
                            whammyBar = gWham
                        };
                        gut.wiimote = new Wiimote { accelerometer = gWiiAcc };
                        Device.State = gut;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Visible;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.TaikoDrum:
                    if (init || Device.State == null || !isTaiko)
                    {
                        var takWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        takWiiAcc.rawX = takWiiAcc.centerX;
                        takWiiAcc.rawY = takWiiAcc.centerY;
                        takWiiAcc.rawZ = takWiiAcc.centerZ;
                        var tak = new TaikoDrum();
                        tak.wiimote = new Wiimote { accelerometer = takWiiAcc };
                        Device.State = tak;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Visible;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    groupGyro.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.TurnTable:
                    if (init || Device.State == null || !isTurnTable)
                    {
                        var ttWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        ttWiiAcc.rawX = ttWiiAcc.centerX;
                        ttWiiAcc.rawY = ttWiiAcc.centerY;
                        ttWiiAcc.rawZ = ttWiiAcc.centerZ;
                        var tt = new TurnTable();
                        tt.SetCalibration(Calibrations.CalibrationPreset.Default);
                        tt.joystick.rawX = tt.joystick.centerX;
                        tt.joystick.rawY = tt.joystick.centerY;
                        tt.joystick.Normalize();
                        tt.rawCrossfader = 8;
                        tt.crossfader = (tt.rawCrossfader - 7.5f) / 7.5f;
                        tt.wiimote = new Wiimote { accelerometer = ttWiiAcc };
                        Device.State = tt;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Visible;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    groupGyro.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.Drums:
                    if (init || Device.State == null || !isDrums)
                    {
                        var drmWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        drmWiiAcc.rawX = drmWiiAcc.centerX;
                        drmWiiAcc.rawY = drmWiiAcc.centerY;
                        drmWiiAcc.rawZ = drmWiiAcc.centerZ;
                        var drm = new Drums();
                        drm.SetCalibration(Calibrations.CalibrationPreset.Default);
                        drm.joystick.rawX = drm.joystick.centerX;
                        drm.joystick.rawY = drm.joystick.centerY;
                        drm.joystick.Normalize();
                        drm.wiimote = new Wiimote { accelerometer = drmWiiAcc };
                        Device.State = drm;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Visible;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    groupGyro.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.DrawTablet:
                case ControllerType.UDrawTablet:
                    bool uDraw = newType == ControllerType.UDrawTablet;
                    if (init || Device.State == null || !isDrawTablet || ((DrawTablet)Device.State).isUDraw != uDraw)
                    {
                        var dtWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        dtWiiAcc.rawX = dtWiiAcc.centerX;
                        dtWiiAcc.rawY = dtWiiAcc.centerY;
                        dtWiiAcc.rawZ = dtWiiAcc.centerZ;
                        var dt = new DrawTablet { isUDraw = uDraw };
                        dt.SetCalibration(Calibrations.CalibrationPreset.Default);
                        dt.rawX = 2048;
                        dt.rawY = 2048;
                        dt.wiimote = new Wiimote { accelerometer = dtWiiAcc };
                        Device.State = dt;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Visible;
                    groupGyro.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;

                case ControllerType.MotionPlus:
                    if (init || Device.State == null || !(Device.State is WiimotePlus))
                    {
                        // SetCalibration doesn't propagate to the wiimote auto-property;
                        // initialize it directly using the same WiimoteRaw pattern.
                        var mpWiiAcc = Calibrations.None.WiimoteRaw.accelerometer;
                        mpWiiAcc.rawX = mpWiiAcc.centerX;
                        mpWiiAcc.rawY = mpWiiAcc.centerY;
                        mpWiiAcc.rawZ = mpWiiAcc.centerZ;

                        var mpState = new WiimotePlus();
                        mpState.SetCalibration(Calibrations.Defaults.MotionPlusDefault); // sets gyroscope calibration
                        mpState = Device.ConfigureWiimotePlus(mpState);
                        mpState.wiimote = new Wiimote { accelerometer = mpWiiAcc };
                        Device.State = mpState;
                    }
                    groupCore.Visibility = Visibility.Visible;
                    wiimoteGrid.Visibility = Visibility.Visible;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    groupTurnTable.Visibility = Visibility.Hidden;
                    groupDrums.Visibility = Visibility.Hidden;
                    groupDrawTablet.Visibility = Visibility.Hidden;
                    groupGyro.Visibility = Visibility.Visible;
                    gcnGrid.Visibility = Visibility.Hidden;
                    break;


                case ControllerType.Other:
                    if (init || Device.State == null || !isGCN)
                    {
                        var gJoy = Calibrations.Defaults.GameCubeControllerDefault.joystick;
                        var gCJoy = Calibrations.Defaults.GameCubeControllerDefault.cStick;

                        Device.State = new GameCubeAdapter
                        {
                            port1 = new GameCubeController(INPUT_NAMES.GCN_ADAPTER.PORT_1_PREFIX)
                            {
                                joystick = gJoy,
                                cStick = gCJoy
                            },
                            port2 = new GameCubeController(INPUT_NAMES.GCN_ADAPTER.PORT_2_PREFIX)
                            {
                                joystick = gJoy,
                                cStick = gCJoy
                            },
                            port3 = new GameCubeController(INPUT_NAMES.GCN_ADAPTER.PORT_3_PREFIX)
                            {
                                joystick = gJoy,
                                cStick = gCJoy
                            },
                            port4 = new GameCubeController(INPUT_NAMES.GCN_ADAPTER.PORT_4_PREFIX)
                            {
                                joystick = gJoy,
                                cStick = gCJoy
                            }
                        };
                    }
                    groupCore.Visibility = Visibility.Hidden;
                    wiimoteGrid.Visibility = Visibility.Hidden;
                    groupNun.Visibility = Visibility.Hidden;
                    groupPad.Visibility = Visibility.Hidden;
                    groupSticks.Visibility = Visibility.Hidden;
                    groupTriggers.Visibility = Visibility.Hidden;
                    groupGuitar.Visibility = Visibility.Hidden;
                    groupTaiko.Visibility = Visibility.Hidden;
                    gcnGrid.Visibility = Visibility.Visible;
                    break;
            }

            // Keep DeviceType in sync so DummyDevice packs the right byte reports,
            // then trigger a Status report so Nintroller re-detects the controller type.
            Device.DeviceType = newType;
            Device.TriggerStatusReport();
        }

        public void SetMotionPlusStationary()
        {
            StopMotionPlusMove();
            EnsureMotionPlus();
            Device.SetMotionPlusStationary();
        }

        public void SetMotionPlusRotation(int rawX, int rawY, int rawZ, bool fastMode)
        {
            EnsureMotionPlus();
            Device.SetMotionPlusSample(rawX, rawY, rawZ, !fastMode, !fastMode, !fastMode);
        }

        public void SetMotionPlusModeTransition(int rawX, int rawY, int rawZ)
        {
            EnsureMotionPlus();
            Device.SetMotionPlusSample(rawX, rawY, rawZ, true, true, true);
            Device.SetMotionPlusSample(rawX, rawY, rawZ, false, false, false);
        }

        public void ResetMotionPlus()
        {
            StopMotionPlusMove();
            EnsureMotionPlus();
            var motionPlus = (WiimotePlus)Device.State;
            motionPlus.gyroscope.PitchAngle = 0;
            motionPlus.gyroscope.YawAngle = 0;
            motionPlus.gyroscope.RollAngle = 0;
            motionPlus.gyroscope.RefreshNormalizedValues();
            motionPlus.gyroscope.extensionConnected = false;
            Device.State = motionPlus;
        }

        public void SetMotionPlusDisconnected()
        {
            EnsureMotionPlus();
            Device.SetMotionPlusDisconnected();
        }

        private void MotionPlusMove_Click(object sender, RoutedEventArgs e)
        {
            EnsureMotionPlus();

            _motionPlusMoveAxis = radioGyroX.IsChecked == true ? 'X' : radioGyroY.IsChecked == true ? 'Y' : 'Z';
            _motionPlusMoveDuration = Math.Max(0.1, sliderGyroDuration.Value);
            _motionPlusMoveSpeed = sliderGyroDistance.Value / _motionPlusMoveDuration;
            _motionPlusMoveElapsed = 0;

            if (_motionPlusMoveTimer != null)
                _motionPlusMoveTimer.Stop();

            _motionPlusMoveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            _motionPlusMoveTimer.Tick += MotionPlusMoveTimer_Tick;
            _motionPlusMoveTimer.Start();
        }

        private void MotionPlusMoveTimer_Tick(object sender, EventArgs e)
        {
            const double tickSeconds = 0.02;
            if (_motionPlusMoveElapsed >= _motionPlusMoveDuration)
            {
                _motionPlusMoveTimer.Stop();
                Device.SetMotionPlusStationary();
                return;
            }

            Device.SetMotionPlusVelocity(_motionPlusMoveAxis, _motionPlusMoveSpeed);
            _motionPlusMoveElapsed += tickSeconds;
        }

        private void StopMotionPlusMove()
        {
            if (_motionPlusMoveTimer != null)
            {
                _motionPlusMoveTimer.Stop();
                _motionPlusMoveTimer = null;
            }
        }

        private void DummyWindow_Closed(object sender, EventArgs e)
        {
            StopMotionPlusMove();
        }

        private void MotionPlusDistance_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingMotionPlusDistance)
                return;

            _updatingMotionPlusDistance = true;
            textGyroDistance.Text = e.NewValue.ToString("0.##");
            _updatingMotionPlusDistance = false;
        }

        private void MotionPlusDistance_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_updatingMotionPlusDistance)
                return;

            double value;
            if (!double.TryParse(textGyroDistance.Text, out value))
                return;

            value = Math.Max(sliderGyroDistance.Minimum, Math.Min(sliderGyroDistance.Maximum, value));
            if (sliderGyroDistance.Value == value)
                return;

            _updatingMotionPlusDistance = true;
            sliderGyroDistance.Value = value;
            _updatingMotionPlusDistance = false;
        }

        public static void AssertMotionPlus(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        public static void AssertMotionPlusNear(double actual, double expected, double tolerance, string message)
        {
            if (Math.Abs(actual - expected) > tolerance)
                throw new InvalidOperationException(message);
        }

        public static void AssertMotionPlusAngle(double angle, string message)
        {
            AssertMotionPlus(angle >= 0 && angle < 360, message);
        }

        public static void AssertMotionPlusDirection(double speed, int direction, string message)
        {
            AssertMotionPlus(direction == 0 || (direction > 0 && speed > 0) || (direction < 0 && speed < 0), message);
        }

        public static void AssertMotionPlusDisconnected(WiimotePlus motionPlus, string message)
        {
            AssertMotionPlus(!motionPlus.MotionPlusConnected, message);
            AssertMotionPlusNear(motionPlus.GetValue(INPUT_NAMES.MOTION_PLUS.SPEED_X), 0, 0, message);
            AssertMotionPlusNear(motionPlus.GetValue(INPUT_NAMES.MOTION_PLUS.SPEED_Y), 0, 0, message);
            AssertMotionPlusNear(motionPlus.GetValue(INPUT_NAMES.MOTION_PLUS.SPEED_Z), 0, 0, message);

            int motionPlusInputCount = 0;
            foreach (var input in motionPlus)
            {
                if (input.Key.StartsWith("mp"))
                {
                    motionPlusInputCount++;
                    AssertMotionPlusNear(input.Value, 0, 0, message);
                }
            }

            AssertMotionPlus(motionPlusInputCount == 68, "Unavailable Motion Plus state did not enumerate neutral inputs.");
        }


        public static void RunMotionPlusRegressionAssertions()
        {
            AssertOrientationPreviewGeometry();
            AssertGyroCalibrationPreviewState();
            var slow = ParseMotionPlusSample(100, true);
            var fast = ParseMotionPlusSample(100, false);

            AssertMotionPlusDirection(slow.SpeedAngleX, 1, "Slow Motion Plus direction was lost.");
            AssertMotionPlusDirection(fast.SpeedAngleX, 1, "Fast Motion Plus direction was lost.");
            AssertMotionPlusNear(fast.SpeedAngleX / slow.SpeedAngleX, 2000d / 440d, 0.01, "Fast Motion Plus scale is incorrect.");
            AssertMotionPlusNear(slow.SpeedX, slow.SpeedAngleX / 380d, 0.001, "Motion Plus speed was not normalized by the gyro.");

            var transition = ParseMotionPlusSample(100, true);
            var slowSpeed = transition.SpeedAngleX;
            transition = ParseMotionPlusSample(100, false);
            AssertMotionPlus(transition.SpeedAngleX > slowSpeed, "Motion Plus mode transition did not increase the fast-mode scale.");

            slow.UpdateOrientation(0.01, default(Accelerometer));
            AssertMotionPlusAngle(slow.PitchAngle, "Motion Plus pitch did not remain in the wrapped range.");
            AssertMotionPlusNear(slow.Pitch, 0, 0.001, "Motion Plus first orientation sample was not neutral.");
            slow.UpdateOrientation(0.01, default(Accelerometer));
            AssertMotionPlus(slow.Pitch > 0, "Motion Plus relative angle did not advance after the neutral sample.");

            var tiltCorrection = ParseMotionPlusSample(0, true);
            tiltCorrection.UpdateOrientation(0.01, CreateGravitySample(0, 0, 1));
            for (int i = 0; i < 30; i++)
                tiltCorrection.UpdateOrientation(0.02, CreateGravitySample(0.5, 0, 0.8660254));
            AssertMotionPlus(tiltCorrection.RollAngle > 5 && tiltCorrection.RollAngle < 360,
                "Motion Plus roll was not corrected by gravity.");

            var pitchCorrection = ParseMotionPlusSample(0, true);
            pitchCorrection.UpdateOrientation(0.01, CreateGravitySample(0, 0, 1));
            for (int i = 0; i < 30; i++)
                pitchCorrection.UpdateOrientation(0.02, CreateGravitySample(0, 0.5, 0.8660254));
            AssertMotionPlus(pitchCorrection.PitchAngle > 5 && pitchCorrection.PitchAngle < 180,
                "Motion Plus pitch gravity correction was mirrored.");

            var userCalibratedAccelerometer = CreateGravitySample(0.5, 0, 0.8660254);
            userCalibratedAccelerometer.minX = 120;
            userCalibratedAccelerometer.centerX = 127;
            userCalibratedAccelerometer.maxX = 134;
            AssertMotionPlusNear(userCalibratedAccelerometer.GravityX, 0.5, 0.01,
                "Motion Plus gravity used user accelerometer calibration.");

            var unavailable = new WiimotePlus(new Wiimote());
            AssertMotionPlusDisconnected(unavailable, "Unavailable Motion Plus state produced output.");

            var calibration = GyroCalibration.Default;
            calibration.speedMaxX = 500;
            calibration.angleRangeX = 60;
            calibration.angleDeadzoneX = 10;
            unavailable.SetCalibration(calibration);
            AssertMotionPlusNear(unavailable.gyroCalibration.speedMaxX, 500, 0, "Motion Plus speed calibration was not applied.");
            AssertMotionPlusNear(unavailable.gyroCalibration.angleRangeX, 60, 0, "Motion Plus angle calibration was not applied.");
            AssertMotionPlusNear(unavailable.gyroCalibration.angleDeadzoneX, 10, 0, "Motion Plus angle dead zone was not applied.");
            AssertMotionPlusNear(unavailable.gyroCalibration.gravityCorrectionStrength, 0.5, 0.001, "Motion Plus gravity correction strength was not applied.");

            AssertMotionPlusNear(GyroCalibration.NormalizeAngle(5, 0, 45, 10), 0, 0, "Angle dead zone did not suppress small movement.");
            AssertMotionPlusNear(GyroCalibration.NormalizeAngle(27.5, 0, 45, 10), 0.5, 0.001, "Angle dead zone did not preserve calibrated range.");
            AssertMotionPlusNear(GyroCalibration.NormalizeAngle(-45, 0, 45, 10), -1, 0, "Negative angle calibration was not normalized independently.");

            var firstAssignmentCalibration = GyroCalibration.Default;
            firstAssignmentCalibration.angleRangeX = 30;
            var secondAssignmentCalibration = GyroCalibration.Default;
            secondAssignmentCalibration.angleRangeX = 90;
            AssertMotionPlusNear(
                GyroCalibration.NormalizeAngle(15, 0, firstAssignmentCalibration.angleRangeX),
                0.5,
                0.001,
                "First calibrated assignment source changed unexpectedly.");
            AssertMotionPlusNear(
                GyroCalibration.NormalizeAngle(15, 0, secondAssignmentCalibration.angleRangeX),
                1d / 6d,
                0.001,
                "Second calibrated assignment source changed unexpectedly.");
        }

        private static void AssertGyroCalibrationPreviewState()
        {
            var gyro = ParseMotionPlusSample(0, true);
            AssertMotionPlus(GyroCalibrationWindow.GetReportMode(gyro) == "normal",
                "Calibration preview did not identify normal report mode.");

            gyro.slowY = false;
            AssertMotionPlus(GyroCalibrationWindow.GetReportMode(gyro) == "mixed",
                "Calibration preview did not identify mixed report mode.");

            gyro.slowX = false;
            gyro.slowZ = false;
            AssertMotionPlus(GyroCalibrationWindow.GetReportMode(gyro) == "fast",
                "Calibration preview did not identify fast report mode.");

            gyro.ResetOrientationReference();
            AssertMotionPlus(gyro.HasOrientationReference,
                "Calibration preview reference state was not established.");
            AssertMotionPlusNear(gyro.RelativePitch, 0, 0,
                "Calibration preview reference was not neutral.");

            gyro.PitchAngle = 12;
            gyro.YawAngle = 8;
            gyro.RollAngle = 4;
            gyro.RefreshNormalizedValues();
            AssertMotionPlus(Math.Abs(gyro.RelativePitch) > 0,
                "Calibration preview did not expose movement after recentering.");

            gyro.ClearOrientationReference();
            AssertMotionPlus(!gyro.HasOrientationReference,
                "Calibration preview reference state was not cleared.");
            AssertMotionPlusNear(gyro.RelativePitch, 0, 0,
                "Calibration preview exposed stale relative orientation after reference clear.");
        }

        private static void AssertOrientationPreviewGeometry()
        {
            AssertMotionPlusNear(OrientationPreview.ClampNormalized(-2), -1, 0, "Orientation preview did not clamp negative input.");
            AssertMotionPlusNear(OrientationPreview.ClampNormalized(2), 1, 0, "Orientation preview did not clamp positive input.");

            var captured = OrientationPreview.CaptureNormalizedInputs(2, -2, 0.25);
            AssertMotionPlusNear(captured.Pitch, 1, 0, "Preview pitch input was not clamped independently.");
            AssertMotionPlusNear(captured.Yaw, -1, 0, "Preview yaw input was not clamped independently.");
            AssertMotionPlusNear(captured.Roll, 0.25, 0, "Preview roll input was changed unexpectedly.");

            var neutral = OrientationPreview.CalculateForwardPoint(0, 0, 0);
            var positiveYaw = OrientationPreview.CalculateForwardPoint(0, 1, 0);
            var negativeYaw = OrientationPreview.CalculateForwardPoint(0, -1, 0);
            var positivePitch = OrientationPreview.CalculateForwardPoint(1, 0, 0);
            var negativePitch = OrientationPreview.CalculateForwardPoint(-1, 0, 0);

            AssertMotionPlus(positiveYaw.X > neutral.X, "Orientation preview positive yaw direction was inverted.");
            AssertMotionPlus(negativeYaw.X < neutral.X, "Orientation preview negative yaw direction was inverted.");
            AssertMotionPlus(positivePitch.Y < neutral.Y, "Orientation preview positive pitch direction was inverted.");
            AssertMotionPlus(negativePitch.Y > neutral.Y, "Orientation preview negative pitch direction was inverted.");

            var fullTurn = OrientationPreview.CalculateForwardPointFromAngles(0, 180, 0);
            AssertMotionPlus(Math.Abs(fullTurn.X - neutral.X) > 20, "Absolute yaw did not move beyond the normalized preview range.");
            var wrapped = OrientationPreview.CalculateForwardPointFromAngles(0, 361, 0);
            var oneDegree = OrientationPreview.CalculateForwardPointFromAngles(0, 1, 0);
            AssertMotionPlusNear(wrapped.X, oneDegree.X, 0.001, "Absolute angle geometry did not wrap continuously.");

            var assignmentGyro = ParseMotionPlusSample(100, true);
            var previewInputs = OrientationPreview.CaptureNormalizedInputs(
                assignmentGyro.Pitch,
                assignmentGyro.Yaw,
                assignmentGyro.Roll);
            AssertMotionPlusNear(previewInputs.Pitch, assignmentGyro.Pitch, 0, "Preview pitch diverged from mpAngleX.");
            AssertMotionPlusNear(previewInputs.Yaw, assignmentGyro.Yaw, 0, "Preview yaw diverged from mpAngleY.");
            AssertMotionPlusNear(previewInputs.Roll, assignmentGyro.Roll, 0, "Preview roll diverged from mpAngleZ.");

            var preview = new OrientationPreview
            {
                UseAbsoluteAngles = true,
                Availability = OrientationAvailability.Active,
                PitchAngle = 10,
                YawAngle = 359,
                RollAngle = 20,
                StatusText = string.Empty
            };
            AssertMotionPlus(preview.Availability == OrientationAvailability.Active,
                "Orientation preview did not enter the active state.");
            preview.Availability = OrientationAvailability.Unavailable;
            preview.StatusText = "Motion Plus unavailable";
            AssertMotionPlus(preview.Availability == OrientationAvailability.Unavailable,
                "Orientation preview did not expose the unavailable state.");
            preview.PitchAngle = 11;
            preview.YawAngle = 1;
            preview.RollAngle = 21;
            preview.Availability = OrientationAvailability.Active;
            preview.StatusText = string.Empty;
            AssertMotionPlus(preview.Availability == OrientationAvailability.Active,
                "Orientation preview did not recover to the active state.");
        }

        private static Gyroscope ParseMotionPlusSample(int delta, bool slowMode)
        {
            var gyroscope = new Gyroscope
            {
                centerX = 8192,
                centerY = 8192,
                centerZ = 8192
            };

            int raw = gyroscope.centerX + delta;
            byte[] report =
            {
                0,
                0,
                (byte)raw,
                (byte)(slowMode ? 0x01 : 0x00),
                0,
                (byte)((raw >> 6) & 0xFC)
            };

            gyroscope.Parse(report);
            return gyroscope;
        }

        private static Accelerometer CreateGravitySample(double x, double y, double z)
        {
            return new Accelerometer
            {
                rawX = (int)Math.Round(127 + x * 32),
                rawY = (int)Math.Round(127 + y * 32),
                rawZ = (int)Math.Round(127 + z * 32),
                centerX = 127,
                centerY = 127,
                centerZ = 127,
                minX = 95,
                minY = 95,
                minZ = 95,
                maxX = 159,
                maxY = 159,
                maxZ = 159
            };
        }

        private void EnsureMotionPlus()
        {
            if (!isWiiPlus)
                SwitchType(ControllerType.MotionPlus);
        }
        
        private void button_Click(object sender, RoutedEventArgs e)
        {
            string baseBtn = (sender as FrameworkElement).Tag.ToString();

            if (isPro)
            {
                if (baseBtn == "MINUS") baseBtn = "SELECT";
                if (baseBtn == "PLUS") baseBtn = "START";

                Device.State = ChangeProBoolean("pro" + baseBtn);
            }
            else if (isWiimote)
            {
                Device.State = ChangeWiiBoolean("w" + baseBtn, (Wiimote)Device.State);
            }
            else if (isNunchuk)
            {
                Device.State = ChangeNunBoolean("n" + baseBtn);
            }
            else if (isClassic)
            {
                Device.State = ChangeCcBoolean("cc" + baseBtn);
            }
            else if (isClassicPro)
            {
                if (baseBtn == "MINUS") baseBtn = "SELECT";
                if (baseBtn == "PLUS") baseBtn = "START";

                Device.State = ChangeCcpBoolean("ccp" + baseBtn);
            }
            else if (isGuitar)
            {
                Device.State = ChangeGuitarBoolean("gut" + baseBtn);
            }
            else if (isTaiko)
            {
                Device.State = ChangeTaikoBoolean("tak" + baseBtn);
            }
            else if (isTurnTable)
            {
                Device.State = ChangeTurnTableBoolean("tt" + baseBtn);
            }
            else if (isDrums)
            {
                Device.State = ChangeDrumsBoolean("drm" + baseBtn);
            }
            else if (isGCN)
            {
                Device.State = ChangeGCNBoolean("gcn" + baseBtn);
            }
        }

        private void button_wii_Click(object sender, RoutedEventArgs e)
        {
            string baseBtn = (sender as FrameworkElement).Tag.ToString();

            if (isPro)
            {
                if (baseBtn == "MINUS") baseBtn = "SELECT";
                if (baseBtn == "PLUS") baseBtn = "START";

                Device.State = ChangeProBoolean("pro" + baseBtn);
            }
            else if (isWiimote)
            {
                Device.State = ChangeWiiBoolean("w" + baseBtn, (Wiimote)Device.State);
            }
            else if (isWiiPlus)
            {
                var mp = (WiimotePlus)Device.State;
                mp.wiimote = ChangeWiiBoolean("w" + baseBtn, mp.wiimote);
                Device.State = mp;
            }
            else if (isNunchuk)
            {
                var nun = (Nunchuk)Device.State;
                var wm = nun.wiimote;
                wm = ChangeWiiBoolean("w" + baseBtn, wm);
                nun.wiimote = wm;
                Device.State = nun;
            }
            else if (isClassic)
            {
                var cc = (ClassicController)Device.State;
                var wm = cc.wiimote;
                wm = ChangeWiiBoolean("w" + baseBtn, wm);
                cc.wiimote = wm;
                Device.State = cc;
            }
            else if (isClassicPro)
            {
                var ccp = (ClassicControllerPro)Device.State;
                var wm = ccp.wiimote;
                wm = ChangeWiiBoolean("w" + baseBtn, wm);
                ccp.wiimote = wm;
                Device.State = ccp;
            }
            else if (isGuitar)
            {
                var gut = (Guitar)Device.State;
                var wm = gut.wiimote;
                wm = ChangeWiiBoolean("w" + baseBtn, wm);
                gut.wiimote = wm;
                Device.State = gut;
            }
            else if (isTaiko)
            {
                var tak = (TaikoDrum)Device.State;
                var wm = tak.wiimote;
                wm = ChangeWiiBoolean("w" + baseBtn, wm);
                tak.wiimote = wm;
                Device.State = tak;
            }
            else if (isTurnTable)
            {
                var tt = (TurnTable)Device.State;
                var wm = tt.wiimote;
                wm = ChangeWiiBoolean("w" + baseBtn, wm);
                tt.wiimote = wm;
                Device.State = tt;
            }
            else if (isDrums)
            {
                var drm = (Drums)Device.State;
                var wm = drm.wiimote;
                wm = ChangeWiiBoolean("w" + baseBtn, wm);
                drm.wiimote = wm;
                Device.State = drm;
            }
        }
        
        private void ChangeAnalog(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            float value = (float)Math.Round(e.NewValue, 2);
            string analogInput = (sender as FrameworkElement).Tag.ToString();

            if (isPro)
            {
                Device.State = ChangeProAnalog("pro" + analogInput, value);
            }
            else if (isNunchuk)
            {
                Device.State = ChangeNunAnalog("n" + analogInput, value);
            }
            else if (isClassic)
            {
                Device.State = ChangeCcAnalog("cc" + analogInput, value);
            }
            else if (isClassicPro)
            {
                Device.State = ChangeCcpAnalog("ccp" + analogInput, value);
            }
            else if (isGuitar)
            {
                Device.State = ChangeGuitarAnalog("gut" + analogInput, value);
            }
            else if (isGCN)
            {
                GameCubeAdapter gcn = (GameCubeAdapter)Device.State;
                GameCubeController controller = GetFromSelectedPort(gcn);

                if (analogInput == "LX") analogInput = "JoyX";
                if (analogInput == "LY") analogInput = "JoyY";
                if (analogInput == "RX") analogInput = "CX";
                if (analogInput == "RY") analogInput = "CY";

                Device.State = ChangeGCNAnalog("gcn" + analogInput, value);
            }
            else if (isWiiPlus)
            {
                Device.State = ChangeGyroAnalog("mp" + analogInput, value);
            }
        }

        private void ChangeWiiAnalog(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            float value = (float)Math.Round(e.NewValue, 2);
            string analogInput = (sender as FrameworkElement).Tag.ToString();

            if (isWiimote)
            {
                Device.State = ChangeWiiAnalog("w" + analogInput, value, (Wiimote)Device.State);
            }
            else if (isWiiPlus)
            {
                var mp = (WiimotePlus)Device.State;
                mp.wiimote = ChangeWiiAnalog("w" + analogInput, value, mp.wiimote);
                Device.State = mp;
            }
            else if (isNunchuk)
            {
                var nun = (Nunchuk)Device.State;
                var wm = nun.wiimote;
                wm = ChangeWiiAnalog("w" + analogInput, value, wm);
                nun.wiimote = wm;
                Device.State = nun;
            }
            else if (isClassic)
            {
                var cc = (ClassicController)Device.State;
                var wm = cc.wiimote;
                wm = ChangeWiiAnalog("w" + analogInput, value, wm);
                cc.wiimote = wm;
                Device.State = cc;
            }
            else if (isClassicPro)
            {
                var ccp = (ClassicControllerPro)Device.State;
                var wm = ccp.wiimote;
                wm = ChangeWiiAnalog("w" + analogInput, value, wm);
                ccp.wiimote = wm;
                Device.State = ccp;
            }
            else if (isGuitar)
            {
                var gut = (Guitar)Device.State;
                var wm = gut.wiimote;
                wm = ChangeWiiAnalog("w" + analogInput, value, wm);
                gut.wiimote = wm;
                Device.State = gut;
            }
            else if (isTaiko)
            {
                var tak = (TaikoDrum)Device.State;
                var wm = tak.wiimote;
                wm = ChangeWiiAnalog("w" + analogInput, value, wm);
                tak.wiimote = wm;
                Device.State = tak;
            }
            else if (isTurnTable)
            {
                var tt = (TurnTable)Device.State;
                var wm = tt.wiimote;
                wm = ChangeWiiAnalog("w" + analogInput, value, wm);
                tt.wiimote = wm;
                Device.State = tt;
            }
            else if (isDrums)
            {
                var drm = (Drums)Device.State;
                var wm = drm.wiimote;
                wm = ChangeWiiAnalog("w" + analogInput, value, wm);
                drm.wiimote = wm;
                Device.State = drm;
            }
        }

        #region Analog Modification

        private WiimotePlus ChangeGyroAnalog(string property, float value)
        {
            WiimotePlus mp = (WiimotePlus)Device.State;
            const double simulatedFullSpeed = 380.0;
            const double slowUnitsPerDegree = 8192.0 / 595.0;

            switch (property)
            {
                case "mpGyrX":
                    mp.gyroscope.slowX = true;
                    mp.gyroscope.SpeedAngleX = value * simulatedFullSpeed;
                    mp.gyroscope.rawX = (int)Math.Round(mp.gyroscope.centerX + mp.gyroscope.SpeedAngleX * slowUnitsPerDegree);
                    break;
                case "mpGyrY":
                    mp.gyroscope.slowY = true;
                    mp.gyroscope.SpeedAngleY = value * simulatedFullSpeed;
                    mp.gyroscope.rawY = (int)Math.Round(mp.gyroscope.centerY + mp.gyroscope.SpeedAngleY * slowUnitsPerDegree);
                    break;
                case "mpGyrZ":
                    mp.gyroscope.slowZ = true;
                    mp.gyroscope.SpeedAngleZ = value * simulatedFullSpeed;
                    mp.gyroscope.rawZ = (int)Math.Round(mp.gyroscope.centerZ + mp.gyroscope.SpeedAngleZ * slowUnitsPerDegree);
                    break;
            }

            mp.gyroscope.RefreshNormalizedValues();
            return mp;
        }

        private short CalculateRaw(int min, int max, float value)
        {
            var raw = (max - min) * ((value + 1)/2f) + min;
            return Convert.ToInt16(Math.Round(raw));
        }

        private ProController ChangeProAnalog(string property, float value)
        {
            ProController pro = (ProController)Device.State;

            switch (property)
            {
                case INPUT_NAMES.PRO_CONTROLLER.LX:
                    pro.LJoy.X = value;
                    pro.LJoy.rawX = CalculateRaw(pro.LJoy.minX, pro.LJoy.maxX, value);
                    break;

                case INPUT_NAMES.PRO_CONTROLLER.LY:
                    pro.LJoy.Y = value;
                    pro.LJoy.rawY = CalculateRaw(pro.LJoy.minY, pro.LJoy.maxY, value);
                    break;

                case INPUT_NAMES.PRO_CONTROLLER.RX:
                    pro.RJoy.X = value;
                    pro.RJoy.rawX = CalculateRaw(pro.RJoy.minX, pro.RJoy.maxX, value);
                    break;

                case INPUT_NAMES.PRO_CONTROLLER.RY:
                    pro.RJoy.Y = value;
                    pro.RJoy.rawY = CalculateRaw(pro.RJoy.minY, pro.RJoy.maxY, value);
                    break;
            }

            return pro;
        }

        private Nunchuk ChangeNunAnalog(string property, float value)
        {
            Nunchuk nun = (Nunchuk)Device.State;

            switch (property)
            {
                case INPUT_NAMES.NUNCHUK.JOY_X:
                    nun.joystick.X = value;
                    nun.joystick.rawX = CalculateRaw(nun.joystick.minX, nun.joystick.maxX, value);
                    break;

                case INPUT_NAMES.NUNCHUK.JOY_Y:
                    nun.joystick.Y = value;
                    nun.joystick.rawY = CalculateRaw(nun.joystick.minY, nun.joystick.maxY, value);
                    break;
            }

            return nun;
        }

        private ClassicController ChangeCcAnalog(string property, float value)
        {
            ClassicController cc = (ClassicController)Device.State;

            switch (property)
            {
                case INPUT_NAMES.CLASSIC_CONTROLLER.LX:
                    cc.LJoy.X = value;
                    cc.LJoy.rawX = CalculateRaw(cc.LJoy.minX, cc.LJoy.maxX, value);
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER.LY:
                    cc.LJoy.Y = value;
                    cc.LJoy.rawY = CalculateRaw(cc.LJoy.minY, cc.LJoy.maxY, value);
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER.RX:
                    cc.RJoy.X = value;
                    cc.RJoy.rawX = CalculateRaw(cc.RJoy.minX, cc.RJoy.maxX, value);
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER.RY:
                    cc.RJoy.Y = value;
                    cc.RJoy.rawY = CalculateRaw(cc.RJoy.minY, cc.RJoy.maxY, value);
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER.LT:
                    cc.L.value = value;
                    cc.L.rawValue = (short)((cc.L.max - cc.L.min) * value);
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER.RT:
                    cc.R.value = value;
                    cc.R.rawValue = (short)((cc.R.max - cc.R.min) * value);
                    break;
            }

            return cc;
        }

        private ClassicControllerPro ChangeCcpAnalog(string property, float value)
        {
            ClassicControllerPro ccp = (ClassicControllerPro)Device.State;

            switch (property)
            {
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LX:
                    ccp.LJoy.X = value;
                    ccp.LJoy.rawX = CalculateRaw(ccp.LJoy.minX, ccp.LJoy.maxX, value);
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LY:
                    ccp.LJoy.Y = value;
                    ccp.LJoy.rawY = CalculateRaw(ccp.LJoy.minY, ccp.LJoy.maxY, value);
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RX:
                    ccp.RJoy.X = value;
                    ccp.RJoy.rawX = CalculateRaw(ccp.RJoy.minX, ccp.RJoy.maxX, value);
                    break;

                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RY:
                    ccp.RJoy.Y = value;
                    ccp.RJoy.rawY = CalculateRaw(ccp.RJoy.minY, ccp.RJoy.maxY, value);
                    break;
            }

            return ccp;
        }

        private Guitar ChangeGuitarAnalog(string property, float value)
        {
            Guitar gut = (Guitar)Device.State;

            switch (property)
            {
                case INPUT_NAMES.GUITAR.JOY_X:
                    gut.joystick.X = value;
                    gut.joystick.rawX = CalculateRaw(gut.joystick.minX, gut.joystick.maxX, value);
                    break;

                case INPUT_NAMES.GUITAR.JOY_Y:
                    gut.joystick.Y = value;
                    gut.joystick.rawY = CalculateRaw(gut.joystick.minY, gut.joystick.maxY, value);
                    break;

                case INPUT_NAMES.GUITAR.WHAMMY_BAR:
                    gut.whammyBar.value = value;
                    gut.whammyBar.rawValue = (short)((gut.whammyBar.max - gut.whammyBar.min) * value);
                    break;
            }

            return gut;
        }

        private Wiimote ChangeWiiAnalog(string property, float value, Wiimote wiimote)
        {
            switch(property)
            {
                case INPUT_NAMES.WIIMOTE.ACC_X:
                    wiimote.accelerometer.X = value;
                    wiimote.accelerometer.rawX = CalculateRaw(wiimote.accelerometer.minX, wiimote.accelerometer.maxX, value);
                    break;

                case INPUT_NAMES.WIIMOTE.ACC_Y:
                    wiimote.accelerometer.Y = value;
                    wiimote.accelerometer.rawY = CalculateRaw(wiimote.accelerometer.minY, wiimote.accelerometer.maxY, value);
                    break;

                case INPUT_NAMES.WIIMOTE.ACC_Z:
                    wiimote.accelerometer.Z = value;
                    wiimote.accelerometer.rawZ = CalculateRaw(wiimote.accelerometer.minZ, wiimote.accelerometer.maxZ, value);
                    break;
            }

            return wiimote;
        }

        #endregion

        #region Button Modification

        private ProController ChangeProBoolean(string property)
        {
            ProController pro = (ProController)Device.State;

            switch (property)
            {
                case INPUT_NAMES.PRO_CONTROLLER.A: pro.A = !pro.A; break;
                case INPUT_NAMES.PRO_CONTROLLER.B: pro.B = !pro.B; break;
                case INPUT_NAMES.PRO_CONTROLLER.X: pro.X = !pro.X; break;
                case INPUT_NAMES.PRO_CONTROLLER.Y: pro.Y = !pro.Y; break;
                case INPUT_NAMES.PRO_CONTROLLER.L: pro.L = !pro.L; break;
                case INPUT_NAMES.PRO_CONTROLLER.R: pro.R = !pro.R; break;
                case INPUT_NAMES.PRO_CONTROLLER.ZL: pro.ZL = !pro.ZL; break;
                case INPUT_NAMES.PRO_CONTROLLER.ZR: pro.ZR = !pro.ZR; break;
                case INPUT_NAMES.PRO_CONTROLLER.UP: pro.Up = !pro.Up; break;
                case INPUT_NAMES.PRO_CONTROLLER.DOWN: pro.Down = !pro.Down; break;
                case INPUT_NAMES.PRO_CONTROLLER.LEFT: pro.Left = !pro.Left; break;
                case INPUT_NAMES.PRO_CONTROLLER.RIGHT: pro.Right = !pro.Right; break;
                case INPUT_NAMES.PRO_CONTROLLER.START: pro.Start = !pro.Start; break;
                case INPUT_NAMES.PRO_CONTROLLER.SELECT: pro.Select = !pro.Select; break;
                case INPUT_NAMES.PRO_CONTROLLER.HOME: pro.Home = !pro.Home; break;
                case INPUT_NAMES.PRO_CONTROLLER.LS: pro.LStick = !pro.LStick; break;
                case INPUT_NAMES.PRO_CONTROLLER.RS: pro.RStick = !pro.RStick; break;
            }

            return pro;
        }

        private Wiimote ChangeWiiBoolean(string property, Wiimote wiimote)
        {
            switch (property)
            {
                case INPUT_NAMES.WIIMOTE.A: wiimote.buttons.A = !wiimote.buttons.A; break;
                case INPUT_NAMES.WIIMOTE.B: wiimote.buttons.B = !wiimote.buttons.B; break;
                case INPUT_NAMES.WIIMOTE.UP: wiimote.buttons.Up = !wiimote.buttons.Up; break;
                case INPUT_NAMES.WIIMOTE.DOWN: wiimote.buttons.Down = !wiimote.buttons.Down; break;
                case INPUT_NAMES.WIIMOTE.LEFT: wiimote.buttons.Left = !wiimote.buttons.Left; break;
                case INPUT_NAMES.WIIMOTE.RIGHT: wiimote.buttons.Right = !wiimote.buttons.Right; break;
                case INPUT_NAMES.WIIMOTE.MINUS: wiimote.buttons.Minus = !wiimote.buttons.Minus; break;
                case INPUT_NAMES.WIIMOTE.PLUS: wiimote.buttons.Plus = !wiimote.buttons.Plus; break;
                case INPUT_NAMES.WIIMOTE.HOME: wiimote.buttons.Home = !wiimote.buttons.Home; break;
                case INPUT_NAMES.WIIMOTE.ONE: wiimote.buttons.One = !wiimote.buttons.One; break;
                case INPUT_NAMES.WIIMOTE.TWO: wiimote.buttons.Two = !wiimote.buttons.Two; break;
            }

            return wiimote;
        }

        private Nunchuk ChangeNunBoolean(string property)
        {
            Nunchuk nun = (Nunchuk)Device.State;

            switch (property)
            {
                case INPUT_NAMES.NUNCHUK.C: nun.C = !nun.C; break;
                case INPUT_NAMES.NUNCHUK.Z: nun.Z = !nun.Z; break;
            }

            return nun;
        }

        private ClassicController ChangeCcBoolean(string property)
        {
            ClassicController cc = (ClassicController)Device.State;

            switch (property)
            {
                case INPUT_NAMES.CLASSIC_CONTROLLER.A: cc.A = !cc.A; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.B: cc.B = !cc.B; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.X: cc.X = !cc.X; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.Y: cc.Y = !cc.Y; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.ZL: cc.ZL = !cc.ZL; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.ZR: cc.ZR = !cc.ZR; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.UP: cc.Up = !cc.Up; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.DOWN: cc.Down = !cc.Down; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.LEFT: cc.Left = !cc.Left; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.RIGHT: cc.Right = !cc.Right; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.START: cc.Start = !cc.Start; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.SELECT: cc.Minus = !cc.Minus; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER.HOME: cc.Home = !cc.Home; break;
            }

            return cc;
        }

        private ClassicControllerPro ChangeCcpBoolean(string property)
        {
            ClassicControllerPro ccp = (ClassicControllerPro)Device.State;

            switch (property)
            {
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.A: ccp.A = !ccp.A; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.B: ccp.B = !ccp.B; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.X: ccp.X = !ccp.X; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.Y: ccp.Y = !ccp.Y; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.L: ccp.L = !ccp.L; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.R: ccp.R = !ccp.R; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.ZL: ccp.ZL = !ccp.ZL; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.ZR: ccp.ZR = !ccp.ZR; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.UP: ccp.Up = !ccp.Up; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.DOWN: ccp.Down = !ccp.Down; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.LEFT: ccp.Left = !ccp.Left; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.RIGHT: ccp.Right = !ccp.Right; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.START: ccp.Start = !ccp.Start; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.SELECT: ccp.Minus = !ccp.Minus; break;
                case INPUT_NAMES.CLASSIC_CONTROLLER_PRO.HOME: ccp.Home = !ccp.Home; break;
            }

            return ccp;
        }

        private Guitar ChangeGuitarBoolean(string property)
        {
            Guitar gut = (Guitar)Device.State;

            switch (property)
            {
                case INPUT_NAMES.GUITAR.GREEN: gut.Green = !gut.Green; break;
                case INPUT_NAMES.GUITAR.RED: gut.Red = !gut.Red; break;
                case INPUT_NAMES.GUITAR.YELLOW: gut.Yellow = !gut.Yellow; break;
                case INPUT_NAMES.GUITAR.BLUE: gut.Blue = !gut.Blue; break;
                case INPUT_NAMES.GUITAR.ORANGE: gut.Orange = !gut.Orange; break;
                case INPUT_NAMES.GUITAR.STRUM_UP: gut.StrumUp = !gut.StrumUp; break;
                case INPUT_NAMES.GUITAR.STRUM_DOWN: gut.StrumDown = !gut.StrumDown; break;
                case INPUT_NAMES.GUITAR.PLUS: gut.Plus = !gut.Plus; break;
                case INPUT_NAMES.GUITAR.MINUS: gut.Minus = !gut.Minus; break;
                case INPUT_NAMES.GUITAR.TOUCH_1: gut.T1 = !gut.T1; break;
                case INPUT_NAMES.GUITAR.TOUCH_2: gut.T2 = !gut.T2; break;
                case INPUT_NAMES.GUITAR.TOUCH_3: gut.T3 = !gut.T3; break;
                case INPUT_NAMES.GUITAR.TOUCH_4: gut.T4 = !gut.T4; break;
                case INPUT_NAMES.GUITAR.TOUCH_5: gut.T5 = !gut.T5; break;
            }

            return gut;
        }

        private TaikoDrum ChangeTaikoBoolean(string property)
        {
            TaikoDrum tak = (TaikoDrum)Device.State;

            switch (property)
            {
                case INPUT_NAMES.TAIKO_DRUM.CENTER_LEFT: tak.centerLeft = !tak.centerLeft; break;
                case INPUT_NAMES.TAIKO_DRUM.CENTER_RIGHT: tak.centerRight = !tak.centerRight; break;
                case INPUT_NAMES.TAIKO_DRUM.RIM_LEFT: tak.rimLeft = !tak.rimLeft; break;
                case INPUT_NAMES.TAIKO_DRUM.RIM_RIGHT: tak.rimRight = !tak.rimRight; break;
            }

            return tak;
        }

        private TurnTable ChangeTurnTableBoolean(string property)
        {
            TurnTable tt = (TurnTable)Device.State;

            switch (property)
            {
                case INPUT_NAMES.TURNTABLE.LEFT_GREEN: tt.LeftGreen = !tt.LeftGreen; break;
                case INPUT_NAMES.TURNTABLE.LEFT_RED: tt.LeftRed = !tt.LeftRed; break;
                case INPUT_NAMES.TURNTABLE.LEFT_BLUE: tt.LeftBlue = !tt.LeftBlue; break;
                case INPUT_NAMES.TURNTABLE.RIGHT_GREEN: tt.RightGreen = !tt.RightGreen; break;
                case INPUT_NAMES.TURNTABLE.RIGHT_RED: tt.RightRed = !tt.RightRed; break;
                case INPUT_NAMES.TURNTABLE.RIGHT_BLUE: tt.RightBlue = !tt.RightBlue; break;
                case INPUT_NAMES.TURNTABLE.EUPHORIA: tt.Euphoria = !tt.Euphoria; break;
                case INPUT_NAMES.TURNTABLE.MINUS: tt.Minus = !tt.Minus; break;
                case INPUT_NAMES.TURNTABLE.PLUS: tt.Plus = !tt.Plus; break;
            }

            return tt;
        }

        private Drums ChangeDrumsBoolean(string property)
        {
            Drums drm = (Drums)Device.State;

            switch (property)
            {
                case INPUT_NAMES.DRUMS.RED: drm.Red = !drm.Red; break;
                case INPUT_NAMES.DRUMS.BLUE: drm.Blue = !drm.Blue; break;
                case INPUT_NAMES.DRUMS.GREEN: drm.Green = !drm.Green; break;
                case INPUT_NAMES.DRUMS.YELLOW: drm.Yellow = !drm.Yellow; break;
                case INPUT_NAMES.DRUMS.ORANGE: drm.Orange = !drm.Orange; break;
                case INPUT_NAMES.DRUMS.PEDAL: drm.Pedal = !drm.Pedal; break;
                case INPUT_NAMES.DRUMS.MINUS: drm.Minus = !drm.Minus; break;
                case INPUT_NAMES.DRUMS.PLUS: drm.Plus = !drm.Plus; break;
            }

            return drm;
        }

        private void DRM_AnalogChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (Device == null || !isDrums)
                return;

            string tag = (sender as FrameworkElement)?.Tag as string;
            if (string.IsNullOrEmpty(tag))
                return;

            Drums drm = (Drums)Device.State;
            switch (tag)
            {
                case "Vel":
                    drm.rawVelocity = (byte)Math.Round(e.NewValue);
                    drm.velocity = drm.rawVelocity / 127f;
                    break;
                case "JoyX":
                    drm.joystick.rawX = (int)Math.Round(e.NewValue);
                    drm.joystick.Normalize();
                    break;
                case "JoyY":
                    drm.joystick.rawY = (int)Math.Round(e.NewValue);
                    drm.joystick.Normalize();
                    break;
            }

            Device.State = drm;
        }

        private void TT_StopPlatter_Click(object sender, RoutedEventArgs e)
        {
            ttPlatterSlider.Value = 0;
        }

        private void TT_AnalogChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (Device == null || !isTurnTable)
                return;

            string tag = (sender as FrameworkElement)?.Tag as string;
            if (string.IsNullOrEmpty(tag))
                return;

            TurnTable tt = (TurnTable)Device.State;
            switch (tag)
            {
                case "L":
                    tt.rawLeftPlatter = (int)Math.Round(e.NewValue);
                    tt.leftPlatter = Math.Max(-1f, Math.Min(1f, tt.rawLeftPlatter / 31f));
                    break;
                case "CF":
                    tt.rawCrossfader = (byte)Math.Round(e.NewValue);
                    tt.crossfader = (tt.rawCrossfader - 7.5f) / 7.5f;
                    break;
                case "Dial":
                    byte newDial = (byte)Math.Round(e.NewValue);
                    int delta = newDial - tt.rawEffectsDial;
                    if (delta > 16) delta -= 32;
                    else if (delta < -16) delta += 32;
                    tt.prevEffectsDial = tt.rawEffectsDial;
                    tt.rawEffectsDial = newDial;
                    tt.effectsDial = newDial / 31f;
                    tt.effectsDialDelta = Math.Max(-1f, Math.Min(1f, delta / 4f));
                    break;
                case "JoyX":
                    tt.joystick.rawX = (int)Math.Round(e.NewValue);
                    tt.joystick.Normalize();
                    break;
                case "JoyY":
                    tt.joystick.rawY = (int)Math.Round(e.NewValue);
                    tt.joystick.Normalize();
                    break;
            }

            Device.State = tt;
        }

        #endregion

        #region GCN Modification

        private void PortChanged(object sender, RoutedEventArgs e)
        {
            if (isGCN)
            {
                GameCubeAdapter gcn = (GameCubeAdapter)Device.State;

                gcn.port1Connected = checkGPort1.IsChecked ?? false;
                gcn.port2Connected = checkGPort2.IsChecked ?? false;
                gcn.port3Connected = checkGPort3.IsChecked ?? false;
                gcn.port4Connected = checkGPort4.IsChecked ?? false;

                Device.State = gcn;
            }
        }

        private GameCubeController GetFromSelectedPort(GameCubeAdapter gcn)
        {
            switch (comboGPortSelect.SelectedIndex)
            {
                case 1: return gcn.port2;
                case 2: return gcn.port3;
                case 3: return gcn.port4;
                default: return gcn.port1;
            }
        }

        private GameCubeAdapter ApplyToSelectedPort(GameCubeAdapter gcn, GameCubeController controller)
        {
            switch (comboGPortSelect.SelectedIndex)
            {
                case 1: gcn.port2 = controller; break;
                case 2: gcn.port3 = controller; break;
                case 3: gcn.port4 = controller; break;
                default: gcn.port1 = controller; break;
            }

            return gcn;
        }

        private GameCubeAdapter ChangeGCNBoolean(string property)
        {
            GameCubeAdapter gcn = (GameCubeAdapter)Device.State;
            GameCubeController controller = GetFromSelectedPort(gcn);

            switch (property)
            {
                case INPUT_NAMES.GCN_CONTROLLER.A: controller.A = !controller.A; break;
                case INPUT_NAMES.GCN_CONTROLLER.B: controller.B = !controller.B; break;
                case INPUT_NAMES.GCN_CONTROLLER.X: controller.X = !controller.X; break;
                case INPUT_NAMES.GCN_CONTROLLER.Y: controller.Y = !controller.Y; break;
                case INPUT_NAMES.GCN_CONTROLLER.Z: controller.Z = !controller.Z; break;
                case INPUT_NAMES.GCN_CONTROLLER.UP: controller.Up = !controller.Up; break;
                case INPUT_NAMES.GCN_CONTROLLER.DOWN: controller.Down = !controller.Down; break;
                case INPUT_NAMES.GCN_CONTROLLER.LEFT: controller.Left = !controller.Left; break;
                case INPUT_NAMES.GCN_CONTROLLER.RIGHT: controller.Right = !controller.Right; break;
                case INPUT_NAMES.GCN_CONTROLLER.START: controller.Start = !controller.Start; break;
            }

            switch (comboGPortSelect.SelectedIndex)
            {
                case 1: gcn.port2 = controller; break;
                case 2: gcn.port3 = controller; break;
                case 3: gcn.port4 = controller; break;
                default: gcn.port1 = controller; break;
            }

            return ApplyToSelectedPort(gcn, controller);
        }

        private GameCubeAdapter ChangeGCNAnalog(string property, float value)
        {
            GameCubeAdapter gcn = (GameCubeAdapter)Device.State;
            GameCubeController controller = GetFromSelectedPort(gcn);

            switch (property)
            {
                case INPUT_NAMES.GCN_CONTROLLER.JOY_X:
                    controller.joystick.X = value;
                    controller.joystick.rawX = CalculateRaw(controller.joystick.minX, controller.joystick.maxX, value);
                    break;

                case INPUT_NAMES.GCN_CONTROLLER.JOY_Y:
                    controller.joystick.Y = value;
                    controller.joystick.rawY = CalculateRaw(controller.joystick.minY, controller.joystick.maxY, value);
                    break;

                case INPUT_NAMES.GCN_CONTROLLER.C_X:
                    controller.cStick.X = value;
                    controller.cStick.rawX = CalculateRaw(controller.cStick.minX, controller.joystick.maxX, value);
                    break;

                case INPUT_NAMES.GCN_CONTROLLER.C_Y:
                    controller.cStick.Y = value;
                    controller.cStick.rawY = CalculateRaw(controller.cStick.minX, controller.cStick.maxX, value);
                    break;

                case INPUT_NAMES.GCN_CONTROLLER.L:
                case INPUT_NAMES.GCN_CONTROLLER.LT:
                    controller.L.full = value >= 0.9f;
                    controller.L.value = value;
                    controller.L.rawValue = (short)(value * 255);
                    break;

                case INPUT_NAMES.GCN_CONTROLLER.R:
                case INPUT_NAMES.GCN_CONTROLLER.RT:
                    controller.R.full = value >= 0.9f;
                    controller.R.value = value;
                    controller.R.rawValue = (short)(value * 255);
                    break;
            }

            switch (comboGPortSelect.SelectedIndex)
            {
                case 1: gcn.port2 = controller; break;
                case 2: gcn.port3 = controller; break;
                case 3: gcn.port4 = controller; break;
                default: gcn.port1 = controller; break;
            }

            return ApplyToSelectedPort(gcn, controller);
        }

        #endregion

        #region IR Modification
        private void ChangeIR(string setting, double value)
        {
            Wiimote wiimote;

            if (isWiimote)
            {
                wiimote = (Wiimote)Device.State;
            }
            else if (Device.State is IWiimoteExtension)
            {
                wiimote = ((IWiimoteExtension)Device.State).wiimote;
            }
            else
            {
                return;
            }
            
            switch (setting)
            {
                case "IR_1X":
                    wiimote.irSensor.point1.rawX = CalculateRaw(0, 1023, (float)value);
                    break;

                case "IR_1Y":
                    wiimote.irSensor.point1.rawY = CalculateRaw(0, 767, (float)value);
                    break;

                case "IR_2X":
                    wiimote.irSensor.point2.rawX = CalculateRaw(0, 1023, (float)value);
                    break;

                case "IR_2Y":
                    wiimote.irSensor.point2.rawY = CalculateRaw(0, 767, (float)value);
                    break;

                case "IR_Size":
                    wiimote.irSensor.point1.size = (int)value;
                    wiimote.irSensor.point2.size = (int)value;
                    break;

                case "IR_1V":
                    wiimote.irSensor.point1.visible = value > 0.5 ? true : false;
                    break;

                case "IR_2V":
                    wiimote.irSensor.point2.visible = value > 0.5 ? true : false;
                    break;
            }

            if (isWiimote)
            {
                Device.State = wiimote;
            }
            else
            {
                ((IWiimoteExtension)Device.State).wiimote = wiimote;
            }
        }

        private void IR_UpdateBoolean(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox checkBox)
            {
                ChangeIR(checkBox.Tag.ToString(), (checkBox.IsChecked ?? false) ? 1 : 0);
            }
        }

        private void IR_UpdateDouble(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (sender is Slider slider)
            {
                ChangeIR(slider.Tag.ToString(), slider.Value);
            }
        }
        #endregion

        private void DT_BtnClicked(object sender, RoutedEventArgs e)
        {
            if (isDrawTablet && sender is CheckBox cb)
            {
                var dt = (DrawTablet)Device.State;
                bool pressed = cb.IsChecked ?? false;
                switch (cb.Tag?.ToString())
                {
                    case "Tip": dt.Tip = pressed; break;
                    case "Btn1": dt.Btn1 = pressed; break;
                    case "Btn2": dt.Btn2 = pressed; break;
                }
                Device.State = dt;
            }
        }

        private void DT_AnalogChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (Device != null && isDrawTablet && sender is Slider s)
            {
                var dt = (DrawTablet)Device.State;
                switch (s.Tag?.ToString())
                {
                    case "X": dt.rawX = (int)Math.Round(s.Value); break;
                    case "Y": dt.rawY = (int)Math.Round(s.Value); break;
                    case "P": dt.rawPressure = (int)Math.Round(s.Value); break;
                }
                Device.State = dt;
            }
        }

        private void WiimoteExtensionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            string typeName = (comboExtSelect.SelectedValue as System.Windows.Controls.ComboBoxItem)?.Content as string;
            if (Device != null && !string.IsNullOrEmpty(typeName))
            {
                typeName = typeName.Replace(" ", "");
                ControllerType type = ControllerType.Unknown;
                if (Enum.TryParse<ControllerType>(typeName, out type))
                {
                    Device.ChangeExtension(type);
                    SwitchType(type);
                }
                else if (typeName == "None")
                {
                    Device.ChangeExtension(ControllerType.Wiimote);
                    SwitchType(ControllerType.Wiimote);
                }
            }
        }
    }
}
