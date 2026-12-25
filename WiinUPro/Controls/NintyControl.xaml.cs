using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using NintrollerLib;
using Shared;
using Shared.Windows;

namespace WiinUPro
{
    /// <summary>
    /// Interaction logic for NintyControl.xaml
    /// </summary>
    public partial class NintyControl : UserControl, IDeviceControl
    {
        public delegate void TypeUpdate(ControllerType type);
        public event TypeUpdate OnTypeChange;       // Called on extension changes
        public event Action OnDisconnect;           // Called when disconnected
        public event Action<DevicePrefs> OnPrefsChange;
        public event Action<bool[]> OnRumbleSubscriptionChange;

        internal CommonStream _stream;               // Controller stream to the device
        internal Nintroller _nintroller;            // Physical Controller Device
        internal INintyControl _controller;         // Visual Controller Representation
        internal AssignmentCollection _clipboard;   // Assignments to be pasted
        internal string _selectedInput;             // Controller's input to be effected by change
        internal ShiftState _currentState;          // Current shift state being applied
        internal Shared.DeviceInfo _info;           // Info on this device, HID path, Type

        internal ScpDirector _scp;                  // Quick reference to SCP Director
        private DrumsVelocityConfig? _loadedDrumsVelocity;
        internal Dictionary<string, AssignmentCollection>[] _assignments;

        private bool[] _rumbleSubscriptions = new bool[4];
        private int _frameGestureClutchMask;
        private int _lastSentGestureClutchMask;
        private bool _wasSuppressingAssignments;
        private INintrollerState _pendingUiState;
        private int _uiDispatchPending;
        private long _lastUiDispatchTicks;
        private bool _hasActiveConnection = false;
        private DispatcherTimer _batteryTimer;
        private bool _batteryAlarmOn = false;
        private System.Threading.Timer _rumbleTimer;
        private int _rumbleIntensity;
        private bool _rumbleDutyOn;
        private DispatcherTimer _autoPowerOffTimer;
        private DateTime _lastActivityUtc = DateTime.UtcNow;
        private Dictionary<string, float> _lastActivitySnapshot = new Dictionary<string, float>();
        private readonly object _activityLock = new object();

        // IR Sensor Bar position (true = Bar is below the TV, invert Y)
        private bool _IRBarBelow = false;
        
        // For Testing
        internal Shared.DummyDevice _dummy;

        public int ShiftIndex
        {
            get
            {
                return (int)_currentState;
            }
        }

        public ShiftState CurrentShiftState
        {
            get
            {
                return _currentState;
            }
        }

        public bool Connected { get { return _nintroller != null && _nintroller.Connected; } }

        public NintyControl()
        {
            _currentState = ShiftState.None;
            InitializeComponent();
            Loaded += UserControl_Loaded;
            subMenu.Loaded += ContextMenu_Loaded;
        }

        public NintyControl(DeviceInfo deviceInfo) : this()
        {
            _assignments = new[] {
                new Dictionary<string, AssignmentCollection>(),
                new Dictionary<string, AssignmentCollection>(),
                new Dictionary<string, AssignmentCollection>(),
                new Dictionary<string, AssignmentCollection>()
            };

            _info = deviceInfo;
            _scp = ScpDirector.Access;
        }

        public NintyControl(DeviceInfo deviceInfo, CommonStream stream) : this(deviceInfo)
        {
            _stream = stream;
        }

        public DeviceInfo GetDeviceInfo()
        {
            return _info;
        }

        public void ChangeState(ShiftState newState)
        {
            if (_currentState != newState)
            {
                // TODO: This would unpress any keys from all controllers, make it device specific
                KeyboardDirector.Access.Release();
                MouseDirector.Access.Release();
                _currentState = newState;

                _nintroller.SetPlayerLED((int)newState + 1);

                if (!MainWindow.Instance.WindowHidden)
                {
                    Dispatcher.Invoke(new Action(() =>
                     {
                         if (newState == ShiftState.None) _controller.ChangeLEDs(true, false, false, false);
                         else if (newState == ShiftState.Red) _controller.ChangeLEDs(false, true, false, false);
                         else if (newState == ShiftState.Blue) _controller.ChangeLEDs(false, false, true, false);
                         else if (newState == ShiftState.Green) _controller.ChangeLEDs(false, false, false, true);
                     }));
                }
            }
        }

        public bool Connect()
        {
            bool success = false;
            _hasActiveConnection = false;

            if (_info.DevicePath != null && _info.DevicePath.StartsWith("Dummy"))
            {
                if (_info.DevicePath.Contains("GCN"))
                {
                    var dummyGameCubeAdapter = new GameCubeAdapter();
                    dummyGameCubeAdapter.SetCalibration(Calibrations.CalibrationPreset.Default);
                    _dummy = new DummyDevice(dummyGameCubeAdapter);
                    _nintroller = new Nintroller(_dummy, 0x0337);
                }
                else
                {
                    if (_info.DevicePath.Contains("Wiimote"))
                    {
                        _dummy = new DummyDevice(Calibrations.Defaults.WiimoteDefault);
                    }
                    else
                    {
                        _dummy = new DummyDevice(Calibrations.Defaults.ProControllerDefault);
                    }

                    _nintroller = new Nintroller(_dummy, ControllerType.Unknown);
                }

                var dumWin = new Windows.DummyWindow(_dummy);
                dumWin.Show();

                OnDisconnect += () =>
                {
                    dumWin.Close();
                };
            }
            else
            {
                if (_stream == null)
                {
                    _stream = new WinBtStream(_info.DevicePath);
                }

                _nintroller = _info.Type == ControllerType.Other
                    ? new Nintroller(_stream, _info.PID)
                    : new Nintroller(_stream, _info.Type);
            }

            _nintroller.StateUpdate += _nintroller_StateUpdate;
            _nintroller.ExtensionChange += _nintroller_ExtensionChange;
            _nintroller.LowBattery += _nintroller_LowBattery;
            _nintroller.BatteryChange += _nintroller_BatteryChange;
            _nintroller.Disconnected += _nintroller_Disconnected;

            // TODO: Seems OpenConnection() can still succeed on toshiba w/o device connected
            if (_dummy != null || _stream.OpenConnection())
            {
                CreateController(_nintroller.Type);
                _nintroller.BeginReading();

                if (_nintroller.Type != ControllerType.Other)
                {
                    _nintroller.GetStatus();
                    if (_nintroller.Connected)
                        _nintroller.SetPlayerLED(1);
                }

                if (_dummy == null && !_nintroller.Connected)
                {
                    _nintroller.Disconnected -= _nintroller_Disconnected;
                    Disconnect();
                    return false;
                }

                _hasActiveConnection = true;

                // We need a function we can await for the type to come back
                // But the hint type may be present
                if (_controller == null)
                    CreateController(_nintroller.Type);
                
                if (_controller != null)
                {
                    UpdateAlignment();

                    success = true;
                    _nintroller.SetDefaultReportType();
                    StartBatteryTimer();
                }
                else
                {
                    // Controller type not supported or unknown, teardown?
                    //success = false;
                    success = true;
                }

            }
#if DEBUGz
            else
            {
                _controller = new ProControl(Calibrations.Defaults.ProControllerDefault);
                SetupController();
                success = true;
            }
#else
            else
            {
                //MessageBox.Show("Could not connect to device!");
                success = false;
            }
#endif
            return success;
        }

        public void Disconnect()
        {
            _hasActiveConnection = false;

            if (_nintroller == null)
                return;

            StopRumbleTimer();
            _nintroller.RumbleEnabled = false;
            _nintroller.StopReading();

            _nintroller.StateUpdate -= _nintroller_StateUpdate;
            _nintroller.ExtensionChange -= _nintroller_ExtensionChange;
            _nintroller.LowBattery -= _nintroller_LowBattery;
            _nintroller.BatteryChange -= _nintroller_BatteryChange;
            _nintroller.Disconnected -= _nintroller_Disconnected;

            if (_batteryTimer != null)
            {
                _batteryTimer.Stop();
            }

            if (_autoPowerOffTimer != null)
            {
                _autoPowerOffTimer.Stop();
            }

            lock (_activityLock)
            {
                _lastActivitySnapshot.Clear();
            }

            if (_stream != null)
                _stream.Close();

            if (_dummy != null)
                _dummy.Close();

            if (_controller != null)
            {
                _controller.OnChangeLEDs -= SetLeds;
                _controller.OnInputSelected -= InputSelected;
                _controller.OnInputRightClick -= InputOpenMenu;
                _controller.OnQuickAssign -= QuickAssignment;
                _controller.OnRemoveInputs -= RemoveAssignments;
                (_controller as UserControl).Loaded -= NintyControl_Loaded;

                if (_controller is WiiControl)
                {
                    ((WiiControl)_controller).OnJoystickCalibrated -= _nintroller_JoystickCalibrated;
                    ((WiiControl)_controller).OnTriggerCalibrated -= _nintroller_TriggerCalibrated;
                    ((WiiControl)_controller).OnIRCalibrated -= _nintroller_IRCalibrated;
                    ((WiiControl)_controller).OnGyroCalibrated -= _nintroller_GyroCalibrated;
                    ((WiiControl)_controller).OnGyroPreviewCalibrated -= _nintroller_GyroPreviewCalibrated;
                    ((WiiControl)_controller).OnAccCalibrated -= _nintroller_AccCalibrated;
                    ((WiiControl)_controller).OnAccPreviewCalibrated -= _nintroller_AccPreviewCalibrated;
                    ((WiiControl)_controller).OnGyroReset -= HandleGyroReset;
                    ((WiiControl)_controller).OnGyroInitialize -= _nintroller.InitializeMotionPlus;
                    ((WiiControl)_controller).OnGyroRezero -= _nintroller.RezeroMotionPlus;
                }

                if (_controller is GameCubeControl)
                {
                    ((GameCubeControl)_controller).OnSelectedPortChanged -= GameCubeSelectedPortChanged;
                }
            }

            _view.Child = null;
            _controller = null;

            if (AppPrefs.Instance.autoAddXInputDevices)
            {
                DisconnectXInput();
            }

            OnDisconnect?.Invoke();
        }

        private void DisconnectXInput()
        {
            // Only disconnect if associated with exactly 1 device.
            int count = 0;
            int index = 0;
            for (int i = 0; i < _rumbleSubscriptions.Length; i++)
            {
                if (_rumbleSubscriptions[i])
                {
                    count += 1;
                    index = i;
                }
            }

            if (count == 1)
            {
                ScpDirector.Access.DisconnectDevice((ScpDirector.XInput_Device)(index + 1));
            }
        }

        public void AddRumble(bool state)
        {
            // TODO: Consider when one is turned off while another is still on
            _nintroller.RumbleEnabled = state;
        }

        public void ResetMotionPlusOrientation()
        {
            ResetMotionPlusOrientation(null);
        }

        public void ResetMotionPlusOrientation(GyroResetMode? mode)
        {
            if (_nintroller != null)
                _nintroller.ResetMotionPlusOrientation(mode);
        }

        public void ZeroBalanceBoard()
        {
            if (_nintroller != null)
                _nintroller.ZeroBalanceBoard();
        }

        public void AddGestureClutchMask(int mask)
        {
            _frameGestureClutchMask |= mask;
        }

        public string[] GetMotionPlusGestureNames()
        {
            var names = new string[GyroCalibration.GestureSlotCount];
            GyroCalibration cal = _nintroller != null
                ? _nintroller.StoredCalibrations.MotionPlusCalibration.gyroCalibration
                : GyroCalibration.Default;

            for (int i = 0; i < names.Length; i++)
            {
                var tpl = cal.GetGestureSlot(i);
                names[i] = (tpl != null && !string.IsNullOrWhiteSpace(tpl.Name))
                    ? tpl.Name
                    : "Gesture " + (i + 1);
            }
            return names;
        }

        private void HandleGyroReset(GyroResetMode? mode)
        {
            ResetMotionPlusOrientation(mode);
        }

        private void LoadCalibrations(DevicePrefs prefs)
        {
            ProController proCalibration = Calibrations.Defaults.ProControllerDefault;
            Wiimote wmCalibration = Calibrations.Defaults.WiimoteDefault;
            Nunchuk nunCalibration = Calibrations.Defaults.NunchukDefault;
            ClassicController ccCalibration = Calibrations.Defaults.ClassicControllerDefault;
            ClassicControllerPro ccpCalibration = Calibrations.Defaults.ClassicControllerProDefault;
            Guitar gutCalibration = Calibrations.Defaults.GuitarDefault;
            GameCubeAdapter gcnCalibration = new GameCubeAdapter(true)
            {
                port1 = Calibrations.Defaults.GameCubeControllerDefault,
                port2 = Calibrations.Defaults.GameCubeControllerDefault,
                port3 = Calibrations.Defaults.GameCubeControllerDefault,
                port4 = Calibrations.Defaults.GameCubeControllerDefault,
            };
            GyroCalibration gyroCalibration = GyroCalibration.Default;
            
            foreach (var calibrationFile in prefs.calibrationFiles)
            {
                switch (calibrationFile.Key)
                {
                    case App.CAL_NUN_JOYSTICK:
                    case App.CAL_CC_LJOYSTICK:
                    case App.CAL_CC_RJOYSTICK:
                    case App.CAL_CCP_LJOYSTICK:
                    case App.CAL_CCP_RJOYSTICK:
                    case App.CAL_PRO_LJOYSTICK:
                    case App.CAL_PRO_RJOYSTICK:
                    case App.CAL_GUT_JOYSTICK:
                    case "1_joy":
                    case "2_joy":
                    case "3_joy":
                    case "4_joy":
                    case "1_cStk":
                    case "2_cStk":
                    case "3_cStk":
                    case "4_cStk":
                        Joystick joystick;
                        if (App.LoadFromFile<Joystick>(calibrationFile.Value, out joystick))
                        {
                            if (calibrationFile.Key == App.CAL_NUN_JOYSTICK) nunCalibration.joystick = joystick;
                            else if (calibrationFile.Key == App.CAL_CC_LJOYSTICK) ccCalibration.LJoy = joystick;
                            else if (calibrationFile.Key == App.CAL_CC_RJOYSTICK) ccCalibration.RJoy = joystick;
                            else if (calibrationFile.Key == App.CAL_CCP_LJOYSTICK) ccpCalibration.LJoy = joystick;
                            else if (calibrationFile.Key == App.CAL_CCP_RJOYSTICK) ccpCalibration.RJoy = joystick;
                            else if (calibrationFile.Key == App.CAL_PRO_LJOYSTICK) proCalibration.LJoy = joystick;
                            else if (calibrationFile.Key == App.CAL_PRO_RJOYSTICK) proCalibration.RJoy = joystick;
                            else if (calibrationFile.Key == App.CAL_GUT_JOYSTICK) gutCalibration.joystick = joystick;
                            else if (calibrationFile.Key == "1_joy") gcnCalibration.port1.joystick = joystick;
                            else if (calibrationFile.Key == "2_joy") gcnCalibration.port2.joystick = joystick;
                            else if (calibrationFile.Key == "3_joy") gcnCalibration.port3.joystick = joystick;
                            else if (calibrationFile.Key == "4_joy") gcnCalibration.port4.joystick = joystick;
                            else if (calibrationFile.Key == "1_cStk") gcnCalibration.port1.cStick = joystick;
                            else if (calibrationFile.Key == "2_cStk") gcnCalibration.port2.cStick = joystick;
                            else if (calibrationFile.Key == "3_cStk") gcnCalibration.port3.cStick = joystick;
                            else if (calibrationFile.Key == "4_cStk") gcnCalibration.port4.cStick = joystick;
                        }
                        break;

                    case App.CAL_CC_LTRIGGER:
                    case App.CAL_CC_RTRIGGER:
                    case App.CAL_GUT_WHAMMY:
                    case App.CAL_GCN_LTRIGGER:
                    case App.CAL_GCN_RTRIGGER:
                    case "1_L":
                    case "2_L":
                    case "3_L":
                    case "4_L":
                    case "1_R":
                    case "2_R":
                    case "3_R":
                    case "4_R":
                        NintrollerLib.Trigger trigger;
                        if (App.LoadFromFile<NintrollerLib.Trigger>(calibrationFile.Value, out trigger))
                        {
                            if (calibrationFile.Key == App.CAL_CC_LTRIGGER) ccCalibration.L = trigger;
                            else if (calibrationFile.Key == App.CAL_CC_RTRIGGER) ccCalibration.R = trigger;
                            else if (calibrationFile.Key == App.CAL_GUT_WHAMMY) gutCalibration.whammyBar = trigger;
                            else if (calibrationFile.Key == App.CAL_GCN_LTRIGGER || calibrationFile.Key == "1_L") gcnCalibration.port1.L = trigger;
                            else if (calibrationFile.Key == "2_L") gcnCalibration.port2.L = trigger;
                            else if (calibrationFile.Key == "3_L") gcnCalibration.port3.L = trigger;
                            else if (calibrationFile.Key == "4_L") gcnCalibration.port4.L = trigger;
                            else if (calibrationFile.Key == App.CAL_GCN_RTRIGGER || calibrationFile.Key == "1_R") gcnCalibration.port1.R = trigger;
                            else if (calibrationFile.Key == "2_R") gcnCalibration.port2.R = trigger;
                            else if (calibrationFile.Key == "3_R") gcnCalibration.port3.R = trigger;
                            else if (calibrationFile.Key == "4_R") gcnCalibration.port4.R = trigger;
                        }
                        break;

                    case App.CAL_WII_IR:
                        Windows.IRCalibration ir;
                        if (App.LoadFromFile<Windows.IRCalibration>(calibrationFile.Value, out ir))
                        {
                            wmCalibration.irSensor.deadArea = ir.deadzone;
                            wmCalibration.irSensor.leftBounds = ir.leftBounds;
                            wmCalibration.irSensor.rightBounds = ir.rightBounds;
                            wmCalibration.irSensor.topBounds = ir.topBounds;
                            wmCalibration.irSensor.bottomBounds = ir.bottomBounds;
                            wmCalibration.irSensor.offscreenBehavior = ir.offscreenBehavior;
                            wmCalibration.irSensor.minimumVisiblePoints = ir.minVisiblePoints;
                            _IRBarBelow = ir.sensorBarBelow;
                        }
                        break;

                    case App.CAL_WII_GYRO:
                        GyroCalibration loadedGyro;
                        if (App.LoadFromFile<GyroCalibration>(calibrationFile.Value, out loadedGyro))
                            gyroCalibration = loadedGyro;
                        break;

                    case App.CAL_WII_ACC:
                        Accelerometer loadedWiiAcc;
                        if (App.LoadFromFile<Accelerometer>(calibrationFile.Value, out loadedWiiAcc))
                            wmCalibration.accelerometer.Calibrate(loadedWiiAcc);
                        break;

                    case App.CAL_NUN_ACC:
                        Accelerometer loadedNunAcc;
                        if (App.LoadFromFile<Accelerometer>(calibrationFile.Value, out loadedNunAcc))
                            nunCalibration.accelerometer.Calibrate(loadedNunAcc);
                        break;

                    case App.CAL_DRM_VELOCITY:
                        DrumsVelocityConfig loadedVel;
                        if (App.LoadFromFile<DrumsVelocityConfig>(calibrationFile.Value, out loadedVel))
                        {
                            _nintroller.SetDrumsVelocityThresholds(loadedVel.medium, loadedVel.hard);
                            _loadedDrumsVelocity = loadedVel;
                        }
                        break;
                }
            }

            _nintroller.SetCalibration(proCalibration);
            _nintroller.SetCalibration(wmCalibration);
            _nintroller.SetCalibration(nunCalibration);
            _nintroller.SetCalibration(ccCalibration);
            _nintroller.SetCalibration(ccpCalibration);
            _nintroller.SetCalibration(gutCalibration);
            _nintroller.SetCalibration(gcnCalibration);
            _nintroller.SetCalibration(gyroCalibration);
        }

        // This attribute will allow Access Violation exceptions to be caught in try/catch
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
        private void CreateController(ControllerType type)
        {
            var prefs = AppPrefs.Instance.GetDevicePreferences(_info.DevicePath);
            if (prefs != null) LoadCalibrations(prefs);

            switch (type)
            {
                case ControllerType.ProController:
                    _controller = new ProControl(_info.DeviceID);
                    ((ProControl)_controller).OnJoyCalibrated += _nintroller_JoystickCalibrated;
                    break;

                case ControllerType.BalanceBoard:
                    _controller = new BalanceBoardControl(_info.DeviceID);
                    ((BalanceBoardControl)_controller).OnZeroRequested += _nintroller.ZeroBalanceBoard;
                    ((BalanceBoardControl)_controller).OnRegionsChanged += _nintroller.SetBalanceBoardRegions;
                    ((BalanceBoardControl)_controller).OnCalibrationChanged += _nintroller.SetBalanceBoardCalibration;
                    break;

                case ControllerType.Wiimote:
                case ControllerType.PartiallyInserted:
                case ControllerType.MotionPlus:
                case ControllerType.MotionPlusNunchuk:
                case ControllerType.MotionPlusCC:
                case ControllerType.Nunchuk:
                case ControllerType.NunchukB:
                case ControllerType.ClassicController:
                case ControllerType.ClassicControllerPro:
                case ControllerType.Guitar:
                case ControllerType.Drums:
                case ControllerType.DrawTablet:
                case ControllerType.UDrawTablet:
                case ControllerType.TaikoDrum:
                case ControllerType.TurnTable:
                    ResetAssignments();
                    _controller = new WiiControl(_info.DeviceID);
                    ((WiiControl)_controller).OnChangeCameraMode += (mode) =>
                    {
                        _nintroller.IRMode = mode;
                    };
                    ((WiiControl)_controller).OnChangeCameraSensitivty += (sen) =>
                    {
                        _nintroller.IRSensitivity = sen;
                    };
                    ((WiiControl)_controller).OnJoystickCalibrated += _nintroller_JoystickCalibrated;
                    ((WiiControl)_controller).OnTriggerCalibrated += _nintroller_TriggerCalibrated;
                    ((WiiControl)_controller).OnIRCalibrated += _nintroller_IRCalibrated;
                    ((WiiControl)_controller).OnGyroCalibrated += _nintroller_GyroCalibrated;
                    ((WiiControl)_controller).OnGyroPreviewCalibrated += _nintroller_GyroPreviewCalibrated;
                    ((WiiControl)_controller).OnAccCalibrated += _nintroller_AccCalibrated;
                    ((WiiControl)_controller).OnAccPreviewCalibrated += _nintroller_AccPreviewCalibrated;
                    ((WiiControl)_controller).OnGyroReset += HandleGyroReset;
                    ((WiiControl)_controller).OnGyroInitialize += _nintroller.InitializeMotionPlus;
                    ((WiiControl)_controller).OnGyroRezero += _nintroller.RezeroMotionPlus;
                    ((WiiControl)_controller).OnDrumsVelocityChanged += _nintroller.SetDrumsVelocityThresholds;
                    ((WiiControl)_controller).OnDrumsVelocitySaved += (med, hard, file) =>
                    {
                        _nintroller.SetDrumsVelocityThresholds(med, hard);
                        AppPrefs.Instance.PromptToSaveCalibration(_info.DevicePath, App.CAL_DRM_VELOCITY, file);
                    };
                    if (_loadedDrumsVelocity.HasValue)
                    {
                        ((WiiControl)_controller).SetDrumsVelocityUI(_loadedDrumsVelocity.Value.medium, _loadedDrumsVelocity.Value.hard);
                    }
                    break;

                case ControllerType.Other:
                    if (_info.PID == "0337")
                    {
                        _controller = new GameCubeControl(_info.DeviceID);
                        ((GameCubeControl)_controller).OnJoyCalibrated += _nintroller_JoystickCalibrated;
                        ((GameCubeControl)_controller).OnTriggerCalibrated += _nintroller_TriggerCalibrated;
                        ((GameCubeControl)_controller).OnSelectedPortChanged += GameCubeSelectedPortChanged;
                    }
                    break;
            }

            if (_controller != null)
            {
                if (_controller is WiiControl wc)
                {
                    wc.IRBarBelow = _IRBarBelow;
                    wc.ShowMotionPlusInitialization();
                }

                _controller.ChangeLEDs(_nintroller.Led1, _nintroller.Led2, _nintroller.Led3, _nintroller.Led4);
                _controller.OnChangeLEDs += SetLeds;
                _controller.OnInputSelected += InputSelected;
                _controller.OnInputRightClick += InputOpenMenu;
                _controller.OnQuickAssign += QuickAssignment;
                _controller.OnRemoveInputs += RemoveAssignments;
                if (!(_controller as UserControl).IsLoaded)
                {
                    (_controller as UserControl).Loaded += NintyControl_Loaded;
                }
            }
            RefreshToolTips();
        }

        private void NintyControl_Loaded(object sender, RoutedEventArgs e)
        {
            Globalization.ApplyTranslations(_controller as UserControl);
        }

        private void UpdateAlignment()
        {
            if (_controller != null)
            {
                _view.Child = _controller as UserControl;
                ((UserControl)_view.Child).HorizontalAlignment = HorizontalAlignment.Left;
                ((UserControl)_view.Child).VerticalAlignment = VerticalAlignment.Top;
                Globalization.ApplyTranslations(_view);
            }
        }

        public void LoadProfile(string fileName)
        {
            AssignmentProfile loadedProfile = null;

            if (!App.LoadFromFile<AssignmentProfile>(fileName, out loadedProfile))
            {
                var c = MessageBox.Show(
                    Globalization.TranslateFormat("Calibration_Load_Error_Msg", fileName),
                    Globalization.Translate("Calibration_Load_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
            
            if (loadedProfile != null)
            {
                _assignments = loadedProfile.ToAssignmentArray(this);

                // Reads rumble device settings
                for (byte i = 0; i < 4; i++)
                {
                    if (loadedProfile.RumbleDevices[i])
                    {
                        ScpDirector.Access.SubscribeToRumble((ScpDirector.XInput_Device)(i + 1), ApplyRumble);
                    }
                    else if (_rumbleSubscriptions[i])
                    {
                        ScpDirector.Access.UnSubscribeToRumble((ScpDirector.XInput_Device)(i + 1), ApplyRumble);
                    }
                }

                _rumbleSubscriptions = loadedProfile.RumbleDevices;
                OnRumbleSubscriptionChange?.Invoke(_rumbleSubscriptions);
                RefreshToolTips();
            }
        }

        public void ResetAssignments()
        {
            // Reset any currently triggered assignments
            _nintroller_StateUpdate(_nintroller, new NintrollerStateEventArgs(_nintroller.Type, Calibrations.Defaults.NunchukDefault, BatteryStatus.High));
            _nintroller_StateUpdate(_nintroller, new NintrollerStateEventArgs(_nintroller.Type, Calibrations.Defaults.ClassicControllerDefault, BatteryStatus.High));
            _nintroller_StateUpdate(_nintroller, new NintrollerStateEventArgs(_nintroller.Type, Calibrations.Defaults.ClassicControllerProDefault, BatteryStatus.High));
            _nintroller_StateUpdate(_nintroller, new NintrollerStateEventArgs(_nintroller.Type, Calibrations.Defaults.GuitarDefault, BatteryStatus.High));
        }

        #region Nintroller Events
        private void _nintroller_LowBattery(object sender, LowBatteryEventArgs e)
        {
            var mode = AppPrefs.Instance.lowBatteryAlertMode;
            if (mode == LowBatteryAlertMode.Hardware || mode == LowBatteryAlertMode.PercentageAndHardware)
            {
                SoundBatteryAlarm();
            }
        }

        private void _nintroller_BatteryChange(object sender, BatteryChangeEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                batteryLabel.Text = string.Format("{0}: {1}%", Globalization.Translate("Device_Battery"), e.percent);
                batteryLabel.Foreground = e.percent <= AppPrefs.Instance.lowBatteryThreshold
                    ? System.Windows.Media.Brushes.Red
                    : (System.Windows.Media.Brush)FindResource("TextBody");
            }));

            var mode = AppPrefs.Instance.lowBatteryAlertMode;
            if (mode != LowBatteryAlertMode.Percentage && mode != LowBatteryAlertMode.PercentageAndHardware)
            {
                _batteryAlarmOn = false;
                return;
            }

            int threshold = AppPrefs.Instance.lowBatteryThreshold;

            // Sound the alarm when the battery gets low, only once until it recovers
            if (e.percent <= threshold && !_batteryAlarmOn)
            {
                _batteryAlarmOn = true;
                SoundBatteryAlarm();
            }
            else if (e.percent > threshold + 5)
            {
                _batteryAlarmOn = false;
            }
        }

        private void SoundBatteryAlarm()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                // Beeping alarm so the user knows the controller is about to die
                System.Threading.Tasks.Task.Factory.StartNew(() =>
                {
                    for (int i = 0; i < 3; ++i)
                    {
                        try { Console.Beep(1400, 350); }
                        catch (Exception) { }
                        System.Threading.Thread.Sleep(150);
                    }
                });

                System.Speech.Synthesis.SpeechSynthesizer s = new System.Speech.Synthesis.SpeechSynthesizer();
                s.SelectVoiceByHints(System.Speech.Synthesis.VoiceGender.Female);
                s.SpeakAsync(Globalization.Translate("Alert_Battery_Low"));
            }));
        }

        private void StartBatteryTimer()
        {
            if (_dummy != null)
            {
                return;
            }

            if (_batteryTimer == null)
            {
                _batteryTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background);
                _batteryTimer.Tick += (s, e) =>
                {
                    if (_batteryTimer.Interval != TimeSpan.FromSeconds(30))
                    {
                        _batteryTimer.Interval = TimeSpan.FromSeconds(30);
                    }

                    // Periodic status request keeps the battery level up to date
                    if (_nintroller != null)
                    {
                        _nintroller.GetStatus();
                    }
                };
            }

            _batteryTimer.Interval = TimeSpan.FromSeconds(2);
            _batteryTimer.Start();

            lock (_activityLock)
            {
                _lastActivitySnapshot.Clear();
                _lastActivityUtc = DateTime.UtcNow;
            }

            if (_autoPowerOffTimer == null)
            {
                _autoPowerOffTimer = new DispatcherTimer(DispatcherPriority.Background);
                _autoPowerOffTimer.Interval = TimeSpan.FromSeconds(10);
                _autoPowerOffTimer.Tick += (s, e) =>
                {
                    if (!_hasActiveConnection || !Connected || !AppPrefs.Instance.autoPowerOffEnabled)
                    {
                        _lastActivityUtc = DateTime.UtcNow;
                        return;
                    }

                    int timeoutMinutes = Math.Max(1, AppPrefs.Instance.autoPowerOffMinutes);
                    DateTime lastActive;
                    lock (_activityLock)
                    {
                        lastActive = _lastActivityUtc;
                    }

                    if ((DateTime.UtcNow - lastActive).TotalMinutes >= timeoutMinutes)
                    {
                        Disconnect();
                    }
                };
            }

            _autoPowerOffTimer.Start();
        }

        private void _nintroller_Disconnected(object sender, DisconnectedEventArgs e)
        {
            var disconnectedNintroller = sender as Nintroller;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_hasActiveConnection || !ReferenceEquals(disconnectedNintroller, _nintroller))
                    return;

                Disconnect();

                if (!AppPrefs.Instance.suppressConnectionLost)
                    MessageBox.Show("Lost Controller Connection");
            }));
        }

        private void _nintroller_ExtensionChange(object sender, NintrollerExtensionEventArgs e)
        {
            OnTypeChange?.Invoke(e.controllerType);

            // Handle the extension change
            Dispatcher.Invoke(new Action(() =>
            {
                CreateController(e.controllerType);

                if (_controller != null)
                {
                    UpdateAlignment();
                }
                else if (e.controllerType != ControllerType.FalseState)
                {
                    MessageBox.Show("Device or Extension not supported.");
                }
            }));
        }

        private static float GetActivityThreshold(string inputKey)
        {
            if (string.IsNullOrEmpty(inputKey))
                return float.MaxValue;

            if (inputKey.EndsWith("Connected", StringComparison.Ordinal))
                return float.MaxValue;

            if (inputKey.IndexOf("mpSpeed", StringComparison.OrdinalIgnoreCase) >= 0)
                return 25f;

            if (inputKey.IndexOf("mpAngle", StringComparison.OrdinalIgnoreCase) >= 0)
                return 0.15f;

            if (inputKey.IndexOf("Acc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("Tilt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("Pitch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("Roll", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("Yaw", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0)
                return 0.20f;

            if (inputKey.IndexOf("Joy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("C_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("IR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("LT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("RT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                inputKey.IndexOf("Whammy", StringComparison.OrdinalIgnoreCase) >= 0)
                return 0.10f;

            return 0.5f;
        }

        private void TrackControllerActivity(INintrollerState state)
        {
            if (!AppPrefs.Instance.autoPowerOffEnabled)
                return;

            lock (_activityLock)
            {
                bool initial = _lastActivitySnapshot.Count == 0;
                bool active = false;

                foreach (var input in state)
                {
                    float threshold = GetActivityThreshold(input.Key);
                    if (threshold == float.MaxValue)
                        continue;

                    if (initial || !_lastActivitySnapshot.TryGetValue(input.Key, out float prev))
                    {
                        _lastActivitySnapshot[input.Key] = input.Value;
                        continue;
                    }

                    if (Math.Abs(input.Value - prev) > threshold)
                    {
                        _lastActivitySnapshot[input.Key] = input.Value;
                        active = true;
                    }
                }

                if (initial || active)
                {
                    _lastActivityUtc = DateTime.UtcNow;
                }
            }
        }

        private void _nintroller_StateUpdate(object sender, NintrollerStateEventArgs e)
        {
            TrackControllerActivity(e.state);

            // Use the input to apply assignments.
            // This should only be done if not modifying the assignments
            //_controller.ApplyInput(e.state);
            bool suppressing = _controller is WiiControl wc && wc.IsSuppressingAssignments;
            _frameGestureClutchMask = 0;

            if (suppressing)
            {
                if (!_wasSuppressingAssignments && _assignments != null)
                {
                    foreach (var collection in _assignments[ShiftIndex].Values)
                        collection.ApplyAll(0f);
                }
                _wasSuppressingAssignments = true;
                if (_lastSentGestureClutchMask != 0)
                {
                    _lastSentGestureClutchMask = 0;
                    _nintroller?.SetMotionPlusGestureClutchMask(0);
                }
            }
            else
            {
                _wasSuppressingAssignments = false;
                if (_assignments != null)
                {
                    foreach (var input in e.state.ToArray())
                    {
                        //System.Diagnostics.Debug.WriteLine(string.Format("{0} :\t\t{1}", input.Key, input.Value));
                        float value = input.Value;

                        // Sensor Bar below the TV: the pointer behaves inverted vertically
                        if (_IRBarBelow && (input.Key == INPUT_NAMES.WIIMOTE.IR_Y || input.Key == INPUT_NAMES.WIIMOTE.IR_Y_NoDZ))
                        {
                            value = -value;
                        }

                        if (_assignments[ShiftIndex].ContainsKey(input.Key))
                        {
                            _assignments[ShiftIndex][input.Key].ApplyAll(value);
                        }
                    }
                }
                if (_frameGestureClutchMask != _lastSentGestureClutchMask)
                {
                    _lastSentGestureClutchMask = _frameGestureClutchMask;
                    _nintroller?.SetMotionPlusGestureClutchMask(_frameGestureClutchMask);
                }
            }

            // Send any XInput changes
            //ScpDirector.Access.ApplyAll();
            // TODO: only update devices this controller is emulating
            _scp.ApplyAll();

            // Send VJoy Changes
            VJoyDirector.Access.ApplyAll();

            // Visual should only be updated if tab is in view, throttled & coalesced so HID packets cannot flood the UI thread.
            if (!MainWindow.Instance.WindowHidden)
            {
                Interlocked.Exchange(ref _pendingUiState, e.state);
                long nowTicks = Stopwatch.GetTimestamp();
                long minIntervalTicks = Stopwatch.Frequency / 60;
                if (nowTicks - Interlocked.Read(ref _lastUiDispatchTicks) >= minIntervalTicks &&
                    Interlocked.CompareExchange(ref _uiDispatchPending, 1, 0) == 0)
                {
                    Interlocked.Exchange(ref _lastUiDispatchTicks, nowTicks);
                    Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
                    {
                        try
                        {
                            var latest = Interlocked.Exchange(ref _pendingUiState, null);
                            if (latest != null && _controller != null && MainWindow.CurrentTab == this)
                            {
                                _controller.UpdateVisual(latest);
                            }
                        }
                        finally
                        {
                            Interlocked.Exchange(ref _uiDispatchPending, 0);
                        }
                    }));
                }
            }
        }

        private void _nintroller_JoystickCalibrated(Joystick calibration, string target, string file = "")
        {
            switch (target)
            {
                case App.CAL_NUN_JOYSTICK:
                    var nCal = _nintroller.StoredCalibrations.NunchukCalibration;
                    nCal.joystick = calibration;
                    _nintroller.SetCalibration(nCal);
                    break;

                case App.CAL_CC_LJOYSTICK:
                case App.CAL_CC_RJOYSTICK:
                    var ccCal = _nintroller.StoredCalibrations.ClassicCalibration;
                    if (target.EndsWith("L")) ccCal.LJoy = calibration;
                    else ccCal.RJoy = calibration;
                    _nintroller.SetCalibration(ccCal);
                    break;

                case App.CAL_CCP_LJOYSTICK:
                case App.CAL_CCP_RJOYSTICK:
                    var ccpCal = _nintroller.StoredCalibrations.ClassicProCalibration;
                    if (target.EndsWith("L")) ccpCal.LJoy = calibration;
                    else ccpCal.RJoy = calibration;
                    _nintroller.SetCalibration(ccpCal);
                    break;

                case App.CAL_PRO_LJOYSTICK:
                case App.CAL_PRO_RJOYSTICK:
                    var proCal = _nintroller.StoredCalibrations.ProCalibration;
                    if (target.EndsWith("L")) proCal.LJoy = calibration;
                    else proCal.RJoy = calibration;
                    _nintroller.SetCalibration(proCal);
                    break;

                case "1_joy":
                case "2_joy":
                case "3_joy":
                case "4_joy":
                case "1_cStk":
                case "2_cStk":
                case "3_cStk":
                case "4_cStk":
                    var gcnJoyCal = _nintroller.StoredCalibrations.GameCubeAdapterCalibration;
                    if (gcnJoyCal.CalibrationEmpty)
                    {
                        gcnJoyCal.port1 = Calibrations.Defaults.GameCubeControllerDefault;
                        gcnJoyCal.port2 = Calibrations.Defaults.GameCubeControllerDefault;
                        gcnJoyCal.port3 = Calibrations.Defaults.GameCubeControllerDefault;
                        gcnJoyCal.port4 = Calibrations.Defaults.GameCubeControllerDefault;
                    }
                    if (target == "1_joy") gcnJoyCal.port1.joystick = calibration;
                    else if (target == "2_joy") gcnJoyCal.port2.joystick = calibration;
                    else if (target == "3_joy") gcnJoyCal.port3.joystick = calibration;
                    else if (target == "4_joy") gcnJoyCal.port4.joystick = calibration;
                    else if (target == "1_cStk") gcnJoyCal.port1.cStick = calibration;
                    else if (target == "2_cStk") gcnJoyCal.port2.cStick = calibration;
                    else if (target == "3_cStk") gcnJoyCal.port3.cStick = calibration;
                    else if (target == "4_cStk") gcnJoyCal.port4.cStick = calibration;
                    _nintroller.SetCalibration(gcnJoyCal);
                    break;
            }

            AppPrefs.Instance.PromptToSaveCalibration(_info.DevicePath, target, file);
        }

        private void _nintroller_TriggerCalibrated(NintrollerLib.Trigger calibration, string target, string file = "")
        {
            switch (target)
            {
                case "ccLT":
                    var lCal = _nintroller.StoredCalibrations.ClassicCalibration;
                    lCal.L = calibration;
                    _nintroller.SetCalibration(lCal);
                    break;

                case "ccRT":
                    var rCal = _nintroller.StoredCalibrations.ClassicCalibration;
                    rCal.R = calibration;
                    _nintroller.SetCalibration(rCal);
                    break;

                case "1_L":
                case "2_L":
                case "3_L":
                case "4_L":
                case "1_R":
                case "2_R":
                case "3_R":
                case "4_R":
                    var gcnTrigCal = _nintroller.StoredCalibrations.GameCubeAdapterCalibration;
                    if (gcnTrigCal.CalibrationEmpty)
                    {
                        gcnTrigCal.port1 = Calibrations.Defaults.GameCubeControllerDefault;
                        gcnTrigCal.port2 = Calibrations.Defaults.GameCubeControllerDefault;
                        gcnTrigCal.port3 = Calibrations.Defaults.GameCubeControllerDefault;
                        gcnTrigCal.port4 = Calibrations.Defaults.GameCubeControllerDefault;
                    }
                    if (target == "1_L") gcnTrigCal.port1.L = calibration;
                    else if (target == "2_L") gcnTrigCal.port2.L = calibration;
                    else if (target == "3_L") gcnTrigCal.port3.L = calibration;
                    else if (target == "4_L") gcnTrigCal.port4.L = calibration;
                    else if (target == "1_R") gcnTrigCal.port1.R = calibration;
                    else if (target == "2_R") gcnTrigCal.port2.R = calibration;
                    else if (target == "3_R") gcnTrigCal.port3.R = calibration;
                    else if (target == "4_R") gcnTrigCal.port4.R = calibration;
                    _nintroller.SetCalibration(gcnTrigCal);
                    break;
            }

            AppPrefs.Instance.PromptToSaveCalibration(_info.DevicePath, target, file);
        }

        private void _nintroller_IRCalibrated(Windows.IRCalibration calibration, string file = "")
        {
            var wmCal = _nintroller.StoredCalibrations.WiimoteCalibration;
            wmCal.irSensor.deadArea = calibration.deadzone;
            wmCal.irSensor.leftBounds = calibration.leftBounds;
            wmCal.irSensor.rightBounds = calibration.rightBounds;
            wmCal.irSensor.topBounds = calibration.topBounds;
            wmCal.irSensor.bottomBounds = calibration.bottomBounds;
            wmCal.irSensor.offscreenBehavior = calibration.offscreenBehavior;
            wmCal.irSensor.minimumVisiblePoints = calibration.minVisiblePoints;
            _nintroller.SetCalibration(wmCal);

            _IRBarBelow = calibration.sensorBarBelow;
            if (_controller is WiiControl wc)
            {
                wc.IRBarBelow = _IRBarBelow;
            }

            AppPrefs.Instance.PromptToSaveCalibration(_info.DevicePath, App.CAL_WII_IR, file);
        }

        private void _nintroller_GyroCalibrated(GyroCalibration calibration, string file)
        {
            _nintroller.SetCalibration(calibration);
            AppPrefs.Instance.PromptToSaveCalibration(_info.DevicePath, App.CAL_WII_GYRO, file);
        }

        private void _nintroller_GyroPreviewCalibrated(GyroCalibration calibration)
        {
            _nintroller.SetCalibration(calibration);
        }

        private void _nintroller_AccCalibrated(Accelerometer calibration, string target, string file = "")
        {
            ApplyAccelerometerCalibration(calibration, target);
            AppPrefs.Instance.PromptToSaveCalibration(_info.DevicePath, target, file);
        }

        private void _nintroller_AccPreviewCalibrated(Accelerometer calibration, string target)
        {
            ApplyAccelerometerCalibration(calibration, target);
        }

        private void ApplyAccelerometerCalibration(Accelerometer calibration, string target)
        {
            switch (target)
            {
                case App.CAL_WII_ACC:
                    var wmCal = _nintroller.StoredCalibrations.WiimoteCalibration;
                    wmCal.accelerometer.Calibrate(calibration);
                    _nintroller.SetCalibration(wmCal);
                    break;

                case App.CAL_NUN_ACC:
                    var nunCal = _nintroller.StoredCalibrations.NunchukCalibration;
                    nunCal.accelerometer.Calibrate(calibration);
                    _nintroller.SetCalibration(nunCal);
                    break;
            }
        }

        private void GameCubeSelectedPortChanged(int obj)
        {
            RefreshToolTips();
        }
        #endregion

        #region GUI Events
        private void btnConnect_Click(object sender, RoutedEventArgs e)
        {
            // Note: Code below was commented out because it was moved to Extension Change event
            // The idea here is that we change controls when the device type is discovered or changed
            // For Wiimote extensions, the type should be passed to the WiimoteControl.
            // If connection fails we inform the user and re-enable the Connect button.
            // If the controller type is unknown or not supported, the user has the option to
            // disconnect from the controller and the control element should look disabled

            //bool success = false;

            // We can set the sharing mode type, None fixes Dark Souls and may work on Windows 10 now.
            //if (_dummy == null)
            //    _stream.SharingMode = System.IO.FileShare.None;

            var didConnect = Connect();

            //btnDisconnect.IsEnabled = didConnect;
            //btnConnect.IsEnabled = !didConnect;

            //if (success)
            //{
            //    btnDisconnect.IsEnabled = true;
            //}
            //else
            //{
            //    MessageBox.Show("Could not connect to device!");
            //    btnConnect.IsEnabled = true;
            //}
        }

        private void btnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            //btnDisconnect.IsEnabled = false;
            Disconnect();
            //btnConnect.IsEnabled = true;
        }

        private void btnSave_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog();
            dialog.FileName = _nintroller.Type.ToString() + "_profile";
            dialog.DefaultExt = ".wup";
            dialog.Filter = App.PROFILE_FILTER;

            bool? doSave = dialog.ShowDialog();

            if (doSave == true)
            {
                AssignmentProfile profile = new AssignmentProfile(_assignments);
                profile.RumbleDevices = _rumbleSubscriptions;
                App.SaveToFile<AssignmentProfile>(dialog.FileName, profile);
            }
        }

        private void btnLoad_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.FileName = _nintroller.Type.ToString() + "_profile";
            dialog.DefaultExt = ".wup";
            dialog.Filter = App.PROFILE_FILTER;

            bool? doLoad = dialog.ShowDialog();

            if (doLoad == true && dialog.CheckFileExists)
            {
                LoadProfile(dialog.FileName);
            }
        }

        private void btnAddRumble_Click(object sender, RoutedEventArgs e)
        {
            var win = new Windows.RumbleWindow(_rumbleSubscriptions);
            win.ShowDialog();

            for (byte i = 0; i < 4; i++)
            {
                if (win.Result[i])
                {
                    ScpDirector.Access.SubscribeToRumble((ScpDirector.XInput_Device)(i + 1), ApplyRumble);
                }
                else if (_rumbleSubscriptions[i])
                {
                    ScpDirector.Access.UnSubscribeToRumble((ScpDirector.XInput_Device)(i + 1), ApplyRumble);
                }
            }

            _rumbleSubscriptions = win.Result;
            OnRumbleSubscriptionChange?.Invoke(_rumbleSubscriptions);
        }

        private void btnPrefs_Click(object sender, RoutedEventArgs e)
        {
            var prefs = AppPrefs.Instance.GetDevicePreferences(_info.DevicePath);
            if (prefs == null)
            {
                prefs = new DevicePrefs()
                {
                    deviceId = _info.DeviceID,
                    nickname = _nintroller.Type.ToString()
                };
            }

            var win = new Windows.DevicePrefsWindow(prefs, _nintroller.Type);
            win.ShowDialog();

            if (win.DoSave)
            {
                AppPrefs.Instance.SaveDevicePrefs(win.Preferences);
                OnPrefsChange?.Invoke(win.Preferences);
            }

            win = null;
        }

        private void AssignMenu_Click(object sender, RoutedEventArgs e)
        {
            InputSelected(_selectedInput);
        }

        private void CopyMenu_Click(object sender, RoutedEventArgs e)
        {
            if (_assignments[dropShift.SelectedIndex].ContainsKey(_selectedInput))
            {
                _clipboard = _assignments[dropShift.SelectedIndex][_selectedInput];
            }
        }

        private void PasteMenu_Click(object sender, RoutedEventArgs e)
        {
            if (_assignments[dropShift.SelectedIndex].ContainsKey(_selectedInput))
            {
                _assignments[dropShift.SelectedIndex][_selectedInput] = _clipboard;
            }
            else
            {
                _assignments[dropShift.SelectedIndex].Add(_selectedInput, _clipboard);
            }
        }

        private void ClearMenu_Click(object sender, RoutedEventArgs e)
        {
            if (_assignments[dropShift.SelectedIndex].ContainsKey(_selectedInput))
            {
                _assignments[dropShift.SelectedIndex].Remove(_selectedInput);
            }
        }
        #endregion

        #region Control Events
        private void SetLeds(bool[] values)
        {
            if (_nintroller != null && (values ?? new bool[0]).Length == 4)
            {
                _nintroller.Led1 = values[0];
                _nintroller.Led2 = values[1];
                _nintroller.Led3 = values[2];
                _nintroller.Led4 = values[3];
            }
        }

        private void InputSelected(string key)
        {
            InputsWindow win;
            int targetShiftIndex = dropShift.SelectedIndex;

            if (_assignments[targetShiftIndex].ContainsKey(key))
            {
                win = new InputsWindow(this, _assignments[targetShiftIndex][key]);
            }
            else
            {
                win = new InputsWindow(this);
            }

            win.ShowDialog();

            if (!win.Apply) return;

            if (_assignments[targetShiftIndex].ContainsKey(key))
            {
                // If replacing an assignment with a Shift in it, clear others that were set from the code below
                var priorShift = _assignments[targetShiftIndex][key].GetShift();
                if (priorShift != null)
                {
                    if (priorShift.Toggles)
                    {
                        foreach (var state in priorShift.ToggleStates)
                        {
                            if ((int)state != targetShiftIndex)
                            {
                                _assignments[(int)state].Remove(key);
                            }
                        }
                    }
                    else if ((int)priorShift.TargetState != targetShiftIndex)
                    {
                        _assignments[(int)priorShift.TargetState].Remove(key);
                    }
                }

                _assignments[targetShiftIndex][key] = win.Result;
            }
            else
            {
                _assignments[targetShiftIndex].Add(key, win.Result);
            }

            // Shift assignments need to be the same on each ShiftIndex
            var resultShift = win.Result.GetShift();

            if (resultShift != null)
            {
                if (resultShift.Toggles)
                {
                    foreach (var state in resultShift.ToggleStates)
                    {
                        InputSet(state, key, win.Result);
                    }
                }
                else
                {
                    InputSet(resultShift.TargetState, key, win.Result);
                }
            }

            _controller?.SetInputTooltip(key, win.Result.ToString());
        }

        private void InputSet(ShiftState shift, string key, AssignmentCollection assignments)
        {
            if (_assignments[(int)shift].ContainsKey(key))
            {
                _assignments[(int)shift][key] = assignments;
            }
            else
            {
                _assignments[(int)shift].Add(key, assignments);
            }

            if (dropShift.SelectedIndex == (int)shift)
            {
                _controller?.SetInputTooltip(key, assignments.ToString());
            }
        }

        private void InputOpenMenu(string e)
        {
            _selectedInput = e;
            subMenu.IsOpen = true;
        }

        private void QuickAssignment(Dictionary<string, AssignmentCollection> assignments)
        {
            foreach (var item in assignments)
            {
                if (_assignments[dropShift.SelectedIndex].ContainsKey(item.Key))
                {
                    _assignments[dropShift.SelectedIndex][item.Key] = item.Value;
                }
                else
                {
                    _assignments[dropShift.SelectedIndex].Add(item.Key, item.Value);
                }

                _controller?.SetInputTooltip(item.Key, item.Value.ToString());
            }
        }

        private void RemoveAssignments(string[] list)
        {
            foreach (var item in list)
            {
                if (_assignments[dropShift.SelectedIndex].ContainsKey(item))
                    _assignments[dropShift.SelectedIndex].Remove(item);

                _controller?.SetInputTooltip(item, Globalization.Translate("Input_Unset"));
            }
        }
        
        private void StopRumbleTimer()
        {
            if (_rumbleTimer != null)
            {
                _rumbleTimer.Dispose();
                _rumbleTimer = null;
            }
            _rumbleDutyOn = false;
        }

        private void RumbleTimerCallback(object state)
        {
            if (_nintroller == null || !_hasActiveConnection)
            {
                StopRumbleTimer();
                return;
            }

            int intensity = _rumbleIntensity;
            if (intensity <= 0)
            {
                StopRumbleTimer();
                _nintroller.RumbleEnabled = false;
                return;
            }

            const int cycleMs = 60;
            int onMs = Math.Max(10, Math.Min(cycleMs - 10, intensity * cycleMs / 255));
            int offMs = cycleMs - onMs;

            _rumbleDutyOn = !_rumbleDutyOn;
            _nintroller.RumbleEnabled = _rumbleDutyOn;
            _rumbleTimer?.Change(_rumbleDutyOn ? onMs : offMs, System.Threading.Timeout.Infinite);
        }

        private void ApplyRumble(byte leftMotor, byte rightMotor)
        {
            if (_nintroller == null)
                return;

            int intensity = Math.Max(leftMotor, rightMotor);
            _rumbleIntensity = intensity;

            if (intensity == 0)
            {
                StopRumbleTimer();
                _nintroller.RumbleEnabled = false;
            }
            else if (intensity >= 245)
            {
                StopRumbleTimer();
                _nintroller.RumbleEnabled = true;
            }
            else if (_rumbleTimer == null)
            {
                const int cycleMs = 60;
                int onMs = Math.Max(10, Math.Min(cycleMs - 10, intensity * cycleMs / 255));
                _rumbleDutyOn = true;
                _nintroller.RumbleEnabled = true;
                _rumbleTimer = new System.Threading.Timer(RumbleTimerCallback, null, onMs, System.Threading.Timeout.Infinite);
            }
        }
        #endregion

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            // Wait to translate this when the children are availble.
            // (Loaded gets called when the control is created and again when the tab is clicked)
            if (VisualTreeHelper.GetChildrenCount(this) > 0)
            {
                Loaded -= UserControl_Loaded;
                Globalization.ApplyTranslations(this);
            }
        }

        private void ContextMenu_Loaded(object sender, RoutedEventArgs e)
        {
            subMenu.Loaded -= ContextMenu_Loaded;
            Globalization.ApplyTranslations(sender as ContextMenu);
        }

        private void dropShift_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_assignments != null)
            {
                RefreshToolTips();
            }
        }

        private void RefreshToolTips()
        {
            if (_controller != null && _assignments != null && dropShift != null)
            {
                _controller.ClearTooltips();

                int index = dropShift.SelectedIndex;
                if (index >= 0 && index < _assignments.Length && _assignments[index] != null)
                {
                    foreach (var assignment in _assignments[index])
                    {
                        _controller.SetInputTooltip(assignment.Key, assignment.Value?.ToString() ?? "");
                    }
                }
            }
        }
    }

    public interface INintyControl : IBaseControl
    {
        event Delegates.BoolArrDel OnChangeLEDs;
        void ApplyInput(INintrollerState state); // TODO: I have forgotten what I want to use this for
        void UpdateVisual(INintrollerState state);
        void ChangeLEDs(bool one, bool two, bool three, bool four);
        void SetInputTooltip(string inputName, string tooltip);
        void ClearTooltips();
    }
}