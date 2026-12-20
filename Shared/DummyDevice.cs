using System;
using System.Collections.Generic;
using System.IO;
using NintrollerLib;

namespace Shared
{
    public class DummyDevice : Stream
    {
        #region Properties
        public ControllerType DeviceType { get; set; }

        public INintrollerState State { get; set; }

        public InputReport NextReport { get; set; } = InputReport.BtnsOnly;

        public byte RumbleByte { get; set; }

        public byte BatteryLevel { get; set; } = 0xFF;

        public bool BatteryLow { get; set; }

        public bool LED_1 { get; set; }
        public bool LED_2 { get; set; }
        public bool LED_3 { get; set; }
        public bool LED_4 { get; set; }

        public bool MotionPlusExtensionConnected
        {
            get
            {
                WiimotePlus motionPlus;
                return TryGetMotionPlus(out motionPlus) && motionPlus.gyroscope.extensionConnected;
            }
            set
            {
                WiimotePlus motionPlus;
                if (!TryGetMotionPlus(out motionPlus))
                    return;

                motionPlus.gyroscope.extensionConnected = value;
                State = motionPlus;
            }
        }
        #endregion

        protected byte[] _lastReport;
        protected InputReport DataReportMode = InputReport.BtnsOnly;
        protected Queue<InputReport> _nextQueue;
        protected Queue<byte[]> _reportQueue;

        private bool TryGetMotionPlus(out WiimotePlus motionPlus)
        {
            if (State is WiimotePlus)
            {
                motionPlus = (WiimotePlus)State;
                return true;
            }

            motionPlus = default(WiimotePlus);
            return false;
        }

        public DummyDevice(INintrollerState state)
        {
            _nextQueue = new Queue<InputReport>();
            _reportQueue = new Queue<byte[]>();
            
            if (state is ProController)
            {
                DeviceType = ControllerType.ProController;
                ConfigureProController((ProController)state);
            }
            else if (state is WiimotePlus)
            {
                DeviceType = ControllerType.MotionPlus;
                state = ConfigureWiimotePlus((WiimotePlus)state);
            }
            else if (state is Wiimote)
            {
                DeviceType = ControllerType.Wiimote;
                ConfigureWiimote((Wiimote)state);
            }
            else if (state is GameCubeAdapter)
            {
                DeviceType = ControllerType.Other;
                ConfigureGameCubeAdapter((GameCubeAdapter)state);
            }

            State = state;

            // Signal Nintroller to detect the extension type immediately on connect
            _nextQueue.Enqueue(InputReport.Status);
        }

        /// <summary>
        /// Signals Nintroller to re-detect the controller type.
        /// Call this after changing DeviceType or State mid-stream.
        /// </summary>
        public void TriggerStatusReport()
        {
            DataReportMode = InputReport.BtnsOnly;
            _nextQueue.Enqueue(InputReport.Status);
        }

        public void ChangeExtension(ControllerType type)
        {
            if (DeviceType == type)
                return;

            switch (type)
            {
                case ControllerType.Wiimote:
                    if (State is IWiimoteExtension)
                    {
                        var extWm = ((IWiimoteExtension)State).wiimote;
                        extWm = ConfigureWiimote(extWm);
                        ((IWiimoteExtension)State).wiimote = extWm;
                    }
                    else
                    {
                        var wState = new Wiimote();
                        wState.SetCalibration(Calibrations.CalibrationPreset.Default);
                        wState = ConfigureWiimote(wState);
                        State = wState;
                    }
                    break;

                case ControllerType.Nunchuk:
                case ControllerType.NunchukB:
                    var nState = new Nunchuk();
                    nState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    ConfigureNunchuk(nState);
                    nState.wiimote = GetCurrentWiimote();
                    State = nState;
                    break;

                case ControllerType.ClassicController:
                    var cState = new ClassicController();
                    cState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    ConfigureClassicController(cState);
                    cState.wiimote = GetCurrentWiimote();
                    State = cState;
                    break;

                case ControllerType.ClassicControllerPro:
                    var ccpState = new ClassicControllerPro();
                    ccpState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    ConfigureClassicControllerPro(ccpState);
                    ccpState.wiimote = GetCurrentWiimote();
                    State = ccpState;
                    break;

                case ControllerType.Guitar:
                    var guitar = new Guitar();
                    guitar.SetCalibration(Calibrations.CalibrationPreset.Default);
                    ConfigureGuitar(guitar);
                    guitar.wiimote = GetCurrentWiimote();
                    State = guitar;
                    break;

                case ControllerType.TaikoDrum:
                    var takio = new TaikoDrum();
                    takio.SetCalibration(Calibrations.CalibrationPreset.Default);
                    takio.wiimote = GetCurrentWiimote();
                    State = takio;
                    break;

                case ControllerType.TurnTable:
                    var ttState = new TurnTable();
                    ttState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    ttState.joystick.rawX = ttState.joystick.centerX;
                    ttState.joystick.rawY = ttState.joystick.centerY;
                    ttState.joystick.Normalize();
                    ttState.rawCrossfader = 8;
                    ttState.crossfader = (ttState.rawCrossfader - 7.5f) / 7.5f;
                    ttState.wiimote = GetCurrentWiimote();
                    State = ttState;
                    break;

                case ControllerType.Drums:
                    var drmState = new Drums();
                    drmState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    drmState.joystick.rawX = drmState.joystick.centerX;
                    drmState.joystick.rawY = drmState.joystick.centerY;
                    drmState.joystick.Normalize();
                    drmState.wiimote = GetCurrentWiimote();
                    State = drmState;
                    break;

                case ControllerType.DrawTablet:
                    var dtState = new DrawTablet();
                    dtState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    dtState.rawX = 2048;
                    dtState.rawY = 2048;
                    dtState.wiimote = GetCurrentWiimote();
                    State = dtState;
                    break;

                case ControllerType.UDrawTablet:
                    var udtState = new DrawTablet { isUDraw = true };
                    udtState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    udtState.rawX = 2048;
                    udtState.rawY = 2048;
                    udtState.wiimote = GetCurrentWiimote();
                    State = udtState;
                    break;

                case ControllerType.BalanceBoard:
                    var bbState = new BalanceBoard();
                    bbState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    State = bbState;
                    break;

                case ControllerType.MotionPlus:
                    var mpState = new WiimotePlus();
                    mpState.SetCalibration(Calibrations.CalibrationPreset.Default);
                    mpState = ConfigureWiimotePlus(mpState);
                    mpState.wiimote = GetCurrentWiimote();
                    State = mpState;
                    break;

                default:
                    // Invalid
                    return;
            }

            DeviceType = type;
            _nextQueue.Enqueue(InputReport.Status);
        }

        #region State Configs

        /// <summary>
        /// Returns a Wiimote sourced from the current State's wiimote (preserving its
        /// calibration), with raw values reset to center. Falls back to WiimoteRaw on
        /// first call before any State exists.
        /// </summary>
        private Wiimote GetCurrentWiimote()
        {
            Wiimote source;
            if (State is Wiimote wm)
                source = wm;
            else if (State is IWiimoteExtension ext)
                source = ext.wiimote;
            else
                source = Calibrations.None.WiimoteRaw;

            return ConfigureWiimote(source); // resets rawX/Y/Z to center, keeps calibration
        }

        public void ConfigureProController(ProController pState)
        {
            pState.LJoy.rawX = (short)pState.LJoy.centerX;
            pState.LJoy.rawY = (short)pState.LJoy.centerY;
            pState.RJoy.rawX = (short)pState.RJoy.centerX;
            pState.RJoy.rawY = (short)pState.RJoy.centerY;
        }

        public Wiimote ConfigureWiimote(Wiimote wState)
        {
            wState.accelerometer.rawX = (short)wState.accelerometer.centerX;
            wState.accelerometer.rawY = (short)wState.accelerometer.centerY;
            wState.accelerometer.rawZ = (short)wState.accelerometer.centerZ;
            return wState;
        }

        public void ConfigureNunchuk(Nunchuk nState)
        {
            nState.joystick.rawX = (short)nState.joystick.centerX;
            nState.joystick.rawY = (short)nState.joystick.centerY;
            nState.accelerometer.rawX = (short)nState.accelerometer.centerX;
            nState.accelerometer.rawY = (short)nState.accelerometer.centerY;
            nState.accelerometer.rawZ = (short)nState.accelerometer.centerZ;
        }

        public void ConfigureClassicController(ClassicController cState)
        {
            cState.LJoy.rawX = (short)cState.LJoy.centerX;
            cState.LJoy.rawY = (short)cState.LJoy.centerY;
            cState.RJoy.rawX = (short)cState.RJoy.centerX;
            cState.RJoy.rawY = (short)cState.RJoy.centerY;
        }

        public void ConfigureClassicControllerPro(ClassicControllerPro ccpState)
        {
            ccpState.LJoy.rawX = (short)ccpState.LJoy.centerX;
            ccpState.LJoy.rawY = (short)ccpState.LJoy.centerY;
            ccpState.RJoy.rawX = (short)ccpState.RJoy.centerX;
            ccpState.RJoy.rawY = (short)ccpState.RJoy.centerY;
        }

        public void ConfigureGuitar(Guitar guitar)
        {
            guitar.joystick.rawX = (short)guitar.joystick.centerX;
            guitar.joystick.rawY = (short)guitar.joystick.centerY;
        }

        public WiimotePlus ConfigureWiimotePlus(WiimotePlus mpState)
        {
            mpState.gyroscope.rawX = mpState.gyroscope.centerX;
            mpState.gyroscope.rawY = mpState.gyroscope.centerY;
            mpState.gyroscope.rawZ = mpState.gyroscope.centerZ;
            mpState.gyroscope.SpeedAngleX = 0;
            mpState.gyroscope.SpeedAngleY = 0;
            mpState.gyroscope.SpeedAngleZ = 0;
            mpState.gyroscope.slowX = true;
            mpState.gyroscope.slowY = true;
            mpState.gyroscope.slowZ = true;
            mpState.gyroscope.extensionConnected = false;
            mpState.gyroscope.RefreshNormalizedValues();
            return mpState;
        }

        public void SetMotionPlusSample(
            int rawX,
            int rawY,
            int rawZ,
            bool slowX,
            bool slowY,
            bool slowZ,
            bool extensionConnected = false)
        {
            WiimotePlus motionPlus;
            if (!TryGetMotionPlus(out motionPlus))
                throw new InvalidOperationException("The dummy device is not using Motion Plus.");

            motionPlus.gyroscope.rawX = rawX;
            motionPlus.gyroscope.rawY = rawY;
            motionPlus.gyroscope.rawZ = rawZ;
            motionPlus.gyroscope.slowX = slowX;
            motionPlus.gyroscope.slowY = slowY;
            motionPlus.gyroscope.slowZ = slowZ;
            motionPlus.gyroscope.extensionConnected = extensionConnected;
            State = motionPlus;
        }

        public void SetMotionPlusVelocity(char axis, double degreesPerSecond)
        {
            WiimotePlus motionPlus;
            if (!TryGetMotionPlus(out motionPlus))
                throw new InvalidOperationException("The dummy device is not using Motion Plus.");

            const double slowUnitsPerDegree = 8192d / 595d;
            int rawX = motionPlus.gyroscope.centerX;
            int rawY = motionPlus.gyroscope.centerY;
            int rawZ = motionPlus.gyroscope.centerZ;
            int rawVelocity = (int)Math.Round(degreesPerSecond * slowUnitsPerDegree);

            switch (char.ToUpperInvariant(axis))
            {
                case 'X': rawX += rawVelocity; break;
                case 'Y': rawY += rawVelocity; break;
                case 'Z': rawZ += rawVelocity; break;
                default: throw new ArgumentOutOfRangeException("axis");
            }

            SetMotionPlusSample(rawX, rawY, rawZ, true, true, true);
            _nextQueue.Enqueue(DataReportMode);
        }

        public void SetMotionPlusStationary()
        {
            WiimotePlus motionPlus;
            if (!TryGetMotionPlus(out motionPlus))
                throw new InvalidOperationException("The dummy device is not using Motion Plus.");

            SetMotionPlusSample(
                motionPlus.gyroscope.centerX,
                motionPlus.gyroscope.centerY,
                motionPlus.gyroscope.centerZ,
                true,
                true,
                true);
            _nextQueue.Enqueue(DataReportMode);
        }

        public void SetMotionPlusDisconnected()
        {
            WiimotePlus motionPlus;
            if (!TryGetMotionPlus(out motionPlus))
                throw new InvalidOperationException("The dummy device is not using Motion Plus.");

            State = motionPlus;
            DataReportMode = InputReport.BtnsOnly;
            _nextQueue.Enqueue(InputReport.BtnsOnly);
        }

        public void ConfigureGameCubeAdapter(GameCubeAdapter gState)
        {
            gState.port1.joystick.rawX = gState.port1.joystick.centerX;
            gState.port1.joystick.rawY = gState.port1.joystick.centerY;
            gState.port1.cStick.rawX = gState.port1.cStick.centerX;
            gState.port1.cStick.rawY = gState.port1.cStick.centerY;
            gState.port2.joystick.rawX = gState.port2.joystick.centerX;
            gState.port2.joystick.rawY = gState.port2.joystick.centerY;
            gState.port2.cStick.rawX = gState.port2.cStick.centerX;
            gState.port2.cStick.rawY = gState.port2.cStick.centerY;
            gState.port3.joystick.rawX = gState.port3.joystick.centerX;
            gState.port3.joystick.rawY = gState.port3.joystick.centerY;
            gState.port3.cStick.rawX = gState.port3.cStick.centerX;
            gState.port3.cStick.rawY = gState.port3.cStick.centerY;
            gState.port4.joystick.rawX = gState.port4.joystick.centerX;
            gState.port4.joystick.rawY = gState.port4.joystick.centerY;
            gState.port4.cStick.rawX = gState.port4.cStick.centerX;
            gState.port4.cStick.rawY = gState.port4.cStick.centerY;
        }
        #endregion

        #region System.IO.Stream Implimentation
        public override bool CanRead { get { return true; } }

        public override bool CanSeek { get { return false; } }

        public override bool CanWrite { get { return true; } }

        public override long Length
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override long Position
        {
            get
            {
                throw new NotImplementedException();
            }

            set
            {
                throw new NotImplementedException();
            }
        }

        public override void Flush()
        {
            
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (DeviceType == ControllerType.Other)
            {
                GameCubeAdapter gcn = (GameCubeAdapter)State;

                Array.Copy(GetGCNController(gcn.port1), 0, buffer, 1, 9);
                Array.Copy(GetGCNController(gcn.port2), 0, buffer, 10, 9);
                Array.Copy(GetGCNController(gcn.port3), 0, buffer, 19, 9);
                Array.Copy(GetGCNController(gcn.port4), 0, buffer, 28, 9);

                buffer[1] |= (byte)(gcn.port1Connected ? 0x10 : 0x00);
                buffer[10] |= (byte)(gcn.port2Connected ? 0x10 : 0x00);
                buffer[19] |= (byte)(gcn.port3Connected ? 0x10 : 0x00);
                buffer[28] |= (byte)(gcn.port4Connected ? 0x10 : 0x00);

                return buffer.Length;
            }

            int value = -1;

            // This won't block since Read is call asynchronously
            while (_reportQueue.Count == 0 && _nextQueue.Count != 0 && (byte)_nextQueue.Peek() < 0x30) ;

            // Set Error
            buffer[4] = 0x00;

            // Assuming we are sending these bytes (# read)
            value = buffer.Length;

            byte[] coreBtns = GetCoreButtons();
            byte[] acc = GetAccelerometer();

            if (_nextQueue.Count > 0)
                NextReport = _nextQueue.Dequeue();
            else
                NextReport = DataReportMode;

            if (_reportQueue.Count > 0)
                _lastReport = _reportQueue.Dequeue();
            else
                _lastReport = null;

            switch (NextReport)
            {
                case InputReport.Status: // 20 BB BB LF 00 00 VV
                    // 20 - Status type
                    buffer[0] = (byte)InputReport.Status;

                    // BB BB - Core Buttons
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];

                    // F - Flags: Battery Low, Extension, Speaker Enabled, IR Sensor Enabled
                    buffer[3] = (byte)(BatteryLow ? 0x01 : 0x00);
                    buffer[3] += (byte)(DeviceType != ControllerType.Wiimote ? 0x02 : 0x00);
                    //buffer[3] += (byte)(Speaker ? 0x04 : 0x00);
                    //buffer[3] += (byte)(IRSensor ? 0x08 : 0x00);

                    // L - LEDs
                    buffer[3] += (byte)(LED_1 ? 0x10 : 0x00);
                    buffer[3] += (byte)(LED_2 ? 0x20 : 0x00);
                    buffer[3] += (byte)(LED_3 ? 0x40 : 0x00);
                    buffer[3] += (byte)(LED_4 ? 0x80 : 0x00);

                    // VV - Battery Level
                    buffer[6] = BatteryLevel;
                    break;

                case InputReport.ReadMem: // 21 BB BB SE AA AA DD DD DD DD DD DD DD DD DD DD DD DD DD DD DD DD
                    // 21 - Read Memory
                    buffer[0] = 0x21;

                    // BB BB - Core Buttons
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];

                    // E - Error Code
                    buffer[3] = 0x00;

                    // S - Data Size
                    buffer[3] += 0xF0;

                    // AA AA - Last 4 bytes of the requested address
                    //buffer[4] = _lastReport[3];
                    //buffer[5] = _lastReport[4];

                    // DD - Data bytes padded to 16

                    var typeBytes = BitConverter.GetBytes((long)DeviceType);
                    buffer[6] = typeBytes[5];
                    buffer[7] = typeBytes[4];
                    buffer[8] = typeBytes[3];
                    buffer[9] = typeBytes[2];
                    buffer[10] = typeBytes[1];
                    buffer[11] = typeBytes[0];
                    
                    if (_lastReport.Length >= 4 && _lastReport[4] == 250)
                    {
                        //NextReport = DataReportMode;
                        _nextQueue.Enqueue(DataReportMode);
                    }
                    break;

                case InputReport.Acknowledge: // 22 BB BB RR EE
                    // 22 - Acknowledge Report
                    buffer[0] = 0x22;

                    // BB BB - Core Buttons
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];

                    // RR - Output Report that is being acknowledged

                    // EE - Error Code
                    buffer[4] = 0x00;
                    break;

                case InputReport.BtnsOnly: // 30 BB BB
                    buffer[0] = 0x30;
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];
                    break;

                case InputReport.BtnsAcc: // 31 BB BB AA AA AA
                    buffer[0] = 0x31;
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];
                    buffer[3] = acc[0];
                    buffer[4] = acc[1];
                    buffer[5] = acc[2];
                    break;

                case InputReport.BtnsExt: // 32 BB BB EE EE EE EE EE EE EE EE
                    buffer[0] = 0x32;
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];
                    Array.Copy(GetExtension(), 0, buffer, 3, 8);
                    break;

                case InputReport.BtnsAccIR: // 33 BB BB AA AA AA II II II II II II II II II II II II
                    buffer[0] = 0x33;
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];
                    buffer[3] = acc[0];
                    buffer[4] = acc[1];
                    buffer[5] = acc[2];
                    Array.Copy(GetExtendedIR(), 0, buffer, 6, 12);
                    break;

                case InputReport.BtnsExtB: // 34 BB BB EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE 
                    buffer[0] = 0x34;
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];
                    Array.Copy(GetExtension(), 0, buffer, 3, 19);
                    break;

                case InputReport.BtnsAccExt: // 35 BB BB AA AA AA EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE
                    buffer[0] = 0x35;
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];
                    buffer[3] = acc[0];
                    buffer[4] = acc[1];
                    buffer[5] = acc[2];
                    Array.Copy(GetExtension(), 0, buffer, 6, 16);
                    break;

                case InputReport.BtnsIRExt: // 36 BB BB II II II II II II II II II II EE EE EE EE EE EE EE EE EE
                    buffer[0] = 0x36;
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];
                    Array.Copy(GetBasicIR(), 0, buffer, 3, 10);
                    Array.Copy(GetExtension(), 0, buffer, 13, 9);
                    break;

                case InputReport.BtnsAccIRExt: // 37 BB BB AA AA AA II II II II II II II II II II EE EE EE EE EE EE
                    buffer[0] = 0x37;
                    buffer[1] = coreBtns[0];
                    buffer[2] = coreBtns[1];
                    buffer[3] = acc[0];
                    buffer[4] = acc[1];
                    buffer[5] = acc[2];
                    Array.Copy(GetBasicIR(), 0, buffer, 6, 10);
                    Array.Copy(GetExtension(), 0, buffer, 16, 6);
                    break;

                case InputReport.ExtOnly: // 3d EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE EE
                    buffer[0] = 0x3D;
                    Array.Copy(GetExtension(), 0, buffer, 1, 21);
                    break;
            }

            _lastReport = null;

            return value;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotImplementedException();
        }

        public override void SetLength(long value)
        {
            throw new NotImplementedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            //_lastReport = buffer;
            _reportQueue.Enqueue(buffer);
            OutputReport output = (OutputReport)buffer[0];

            switch (output)
            {
                case OutputReport.StatusRequest:
                    //NextReport = InputReport.Status;
                    _nextQueue.Enqueue(InputReport.Status);
                    RumbleByte = buffer[1];
                    break;

                case OutputReport.ReadMemory: // 21 BB BB SE AA AA DD DD DD DD DD DD DD DD DD DD DD DD DD DD DD DD
                    //if (NextReport != InputReport.ReadMem)
                    if (!_nextQueue.Contains(InputReport.ReadMem))
                    {
                        // Extension Step A
                        //NextReport = InputReport.ReadMem;
                        _nextQueue.Enqueue(InputReport.ReadMem);
                    }
                    else
                    {
                        // Extension Step B
                    }
                    break;

                case OutputReport.LEDs: // 11 LL
                    //NextReport = InputReport.Acknowledge;
                    _nextQueue.Enqueue(InputReport.Acknowledge);
                    LED_1 = (buffer[1] & 0x10) != 0x00;
                    LED_2 = (buffer[1] & 0x20) != 0x00;
                    LED_3 = (buffer[1] & 0x30) != 0x00;
                    LED_4 = (buffer[1] & 0x40) != 0x00;
                    break;

                case OutputReport.DataReportMode: // 12 TT MM
                    DataReportMode = (InputReport)buffer[2];
                    //if ((byte)NextReport >= 0x30)
                    //{
                    //    NextReport = DataReportMode;
                    //}
                    if (_nextQueue.Count == 0 || (byte)_nextQueue.Peek() >= 0x30)
                    {
                        _nextQueue.Enqueue(DataReportMode);
                    }
                    break;
            }
        }
        #endregion

        #region Get Input Bytes
        protected byte[] GetCoreButtons()
        {
            byte[] buf = new byte[2];

            var buttons = new CoreButtons();

            switch (DeviceType)
            {
                case ControllerType.ProController:
                    var p = (ProController)State;
                    buttons.A = p.A;
                    buttons.B = p.B;
                    buttons.Plus = p.Plus;
                    buttons.Minus = p.Minus;
                    buttons.Home = p.Home;
                    buttons.Up = p.Up;
                    buttons.Down = p.Down;
                    buttons.Left = p.Left;
                    buttons.Right = p.Right;
                    break;

                case ControllerType.Wiimote:
                    buttons = ((Wiimote)State).buttons;
                    break;

                case ControllerType.Nunchuk:
                case ControllerType.NunchukB:
                case ControllerType.ClassicController:
                case ControllerType.ClassicControllerPro:
                case ControllerType.MotionPlus:
                case ControllerType.MotionPlusCC:
                case ControllerType.MotionPlusNunchuk:
                case ControllerType.Guitar:
                case ControllerType.TaikoDrum:
                case ControllerType.TurnTable:
                case ControllerType.Drums:
                case ControllerType.DrawTablet:
                case ControllerType.UDrawTablet:
                    buttons = ((IWiimoteExtension)State).wiimote.buttons;
                    break;
            }

            buf[0] |= (byte)(buttons.Left  ? 0x01 : 0x00);
            buf[0] |= (byte)(buttons.Right ? 0x02 : 0x00);
            buf[0] |= (byte)(buttons.Down  ? 0x04 : 0x00);
            buf[0] |= (byte)(buttons.Up    ? 0x08 : 0x00);
            buf[0] |= (byte)(buttons.Plus  ? 0x10 : 0x00);

            buf[1] |= (byte)(buttons.Two   ? 0x01 : 0x00);
            buf[1] |= (byte)(buttons.One   ? 0x02 : 0x00);
            buf[1] |= (byte)(buttons.B     ? 0x04 : 0x00);
            buf[1] |= (byte)(buttons.A     ? 0x08 : 0x00);
            buf[1] |= (byte)(buttons.Minus ? 0x10 : 0x00);
            buf[1] |= (byte)(buttons.Home  ? 0x80 : 0x00);

            return buf;
        }

        protected byte[] GetAccelerometer()
        {
            byte[] buf = new byte[3];
            Accelerometer acc;

            switch (DeviceType)
            {
                case ControllerType.Wiimote:
                    acc = ((Wiimote)State).accelerometer;
                    break;

                case ControllerType.Nunchuk:
                case ControllerType.NunchukB:
                case ControllerType.ClassicController:
                case ControllerType.ClassicControllerPro:
                case ControllerType.MotionPlus:
                case ControllerType.MotionPlusCC:
                case ControllerType.MotionPlusNunchuk:
                case ControllerType.Guitar:
                case ControllerType.TaikoDrum:
                case ControllerType.TurnTable:
                case ControllerType.Drums:
                case ControllerType.DrawTablet:
                case ControllerType.UDrawTablet:
                    acc = ((IWiimoteExtension)State).wiimote.accelerometer;
                    break;

                default:
                    return buf;
            }

            buf[0] = (byte)acc.rawX;
            buf[1] = (byte)acc.rawY;
            buf[2] = (byte)acc.rawZ;

            return buf;
        }

        protected byte[] GetBasicIR()
        {
            byte[] buf = new byte[10];
            IR ir = default;

            switch (DeviceType)
            {
                case ControllerType.Wiimote:
                    ir = ((Wiimote)State).irSensor;
                    break;

                case ControllerType.Nunchuk:
                case ControllerType.NunchukB:
                case ControllerType.ClassicController:
                case ControllerType.ClassicControllerPro:
                case ControllerType.MotionPlus:
                case ControllerType.MotionPlusCC:
                case ControllerType.MotionPlusNunchuk:
                case ControllerType.TurnTable:
                case ControllerType.Drums:
                case ControllerType.DrawTablet:
                case ControllerType.UDrawTablet:
                    //case ControllerType.Guitar:
                    //case ControllerType.TaikoDrum:
                    ir = ((IWiimoteExtension)State).wiimote.irSensor;
                    break;

                default:
                    return buf;
            }

            Array.Copy(GetBasicIRPacket(ir.point1, ir.point2), 0, buf, 0, 5);
            Array.Copy(GetBasicIRPacket(ir.point3, ir.point4), 0, buf, 5, 5);

            return buf;
        }

        private byte[] GetBasicIRPacket(IRPoint pointA, IRPoint pointB)
        {
            byte[] buf = new byte[5];

            if (pointA.visible)
            {
                buf[0] = (byte)(pointA.rawX & 0xFF);
                buf[1] = (byte)(pointA.rawY & 0xFF);
                buf[2] |= (byte)((pointA.rawY & 0b11_0000_0000) >> 2);
                buf[2] |= (byte)((pointA.rawX & 0b11_0000_0000) >> 4);
            }
            else
            {
                buf[0] = 0xFF;
                buf[1] = 0xFF;
                buf[2] = 0xF0;
            }

            if (pointB.visible)
            {
                buf[2] |= (byte)((pointB.rawY & 0b11_0000_0000) >> 6);
                buf[2] |= (byte)((pointB.rawX & 0b11_0000_0000) >> 8);
                buf[3] = (byte)(pointB.rawX & 0xFF);
                buf[4] = (byte)(pointB.rawY & 0xFF);
            }
            else
            {
                buf[2] |= 0x0F;
                buf[3] = 0xFF;
                buf[4] = 0xFF;
            }

            return buf;
        }

        protected byte[] GetExtendedIR()
        {
            byte[] buf = new byte[12];
            IR ir = default;

            switch (DeviceType)
            {
                case ControllerType.Wiimote:
                    ir = ((Wiimote)State).irSensor;
                    break;

                case ControllerType.Nunchuk:
                case ControllerType.NunchukB:
                case ControllerType.ClassicController:
                case ControllerType.ClassicControllerPro:
                case ControllerType.MotionPlus:
                case ControllerType.MotionPlusCC:
                case ControllerType.MotionPlusNunchuk:
                case ControllerType.TurnTable:
                case ControllerType.Drums:
                case ControllerType.DrawTablet:
                case ControllerType.UDrawTablet:
                    //case ControllerType.Guitar:
                    //case ControllerType.TaikoDrum:
                    ir = ((IWiimoteExtension)State).wiimote.irSensor;
                    break;

                default:
                    return buf;
            }

            Array.Copy(GetExtendedIRPoint(ir.point1), 0, buf, 0, 3);
            Array.Copy(GetExtendedIRPoint(ir.point2), 0, buf, 3, 3);
            Array.Copy(GetExtendedIRPoint(ir.point3), 0, buf, 6, 3);
            Array.Copy(GetExtendedIRPoint(ir.point4), 0, buf, 9, 3);

            return buf;
        }

        private byte[] GetExtendedIRPoint(IRPoint point)
        {
            byte[] buf = new byte[3];

            if (point.visible)
            {
                buf[0] = (byte)(point.rawX & 0xFF);
                buf[1] = (byte)(point.rawY & 0xFF);
                buf[2] |= (byte)((point.rawY & 0b11_0000_0000) >> 2);
                buf[2] |= (byte)((point.rawX & 0b11_0000_0000) >> 4);
                buf[2] |= (byte)(point.size & 0x0F);
            }
            else
            {
                buf[0] = 0xFF;
                buf[1] = 0xFF;
                buf[2] = 0xFF;
            }

            return buf;
        }

        protected byte[] GetFullIR()
        {
            byte[] buf = new byte[18];

            var extended = GetExtendedIR();

            Array.Copy(extended, 0, buf, 0, 3);
            Array.Copy(extended, 3, buf, 9, 3);
            Array.Copy(extended, 6, buf, 18, 3);
            Array.Copy(extended, 9, buf, 27, 3);

            // TODO: X & Y min/max & intensity setting for each point

            return buf;
        }

        protected byte[] GetExtension()
        {
            byte[] buf = new byte[21];
            
            if (DeviceType == ControllerType.ProController)
            {
                var pro = (ProController)State;

                var lx = BitConverter.GetBytes(pro.LJoy.rawX);
                var ly = BitConverter.GetBytes(pro.LJoy.rawY);
                var rx = BitConverter.GetBytes(pro.RJoy.rawX);
                var ry = BitConverter.GetBytes(pro.RJoy.rawY);

                buf[0] = lx[0];
                buf[1] = lx[1];
                buf[2] = rx[0];
                buf[3] = rx[1];
                buf[4] = ly[0];
                buf[5] = ly[1];
                buf[6] = ry[0];
                buf[7] = ry[1];

                buf[8] = 0x00;
                buf[8] += (byte)(!pro.R     ? 0x02 : 0x00);
                buf[8] += (byte)(!pro.Plus  ? 0x04 : 0x00);
                buf[8] += (byte)(!pro.Home  ? 0x08 : 0x00);
                buf[8] += (byte)(!pro.Minus ? 0x10 : 0x00);
                buf[8] += (byte)(!pro.L     ? 0x20 : 0x00);
                buf[8] += (byte)(!pro.Down  ? 0x40 : 0x00);
                buf[8] += (byte)(!pro.Right ? 0x80 : 0x00);

                buf[9] = 0x00;
                buf[9] += (byte)(!pro.Up   ? 0x01 : 0x00);
                buf[9] += (byte)(!pro.Left ? 0x02 : 0x00);
                buf[9] += (byte)(!pro.ZR   ? 0x04 : 0x00);
                buf[9] += (byte)(!pro.X    ? 0x08 : 0x00);
                buf[9] += (byte)(!pro.A    ? 0x10 : 0x00);
                buf[9] += (byte)(!pro.Y    ? 0x20 : 0x00);
                buf[9] += (byte)(!pro.B    ? 0x40 : 0x00);
                buf[9] += (byte)(!pro.ZL   ? 0x80 : 0x00);

                buf[10] = 0x00;
                buf[10] += (byte)(!pro.RStick       ? 0x01 : 0x00);
                buf[10] += (byte)(!pro.LStick       ? 0x02 : 0x00);
                buf[10] += (byte)(!pro.charging     ? 0x04 : 0x00);
                buf[10] += (byte)(!pro.usbConnected ? 0x08 : 0x00);
            }
            else if (DeviceType == ControllerType.Nunchuk || DeviceType == ControllerType.NunchukB)
            {
                var nun = (Nunchuk)State;

                var x = BitConverter.GetBytes(nun.joystick.rawX);
                var y = BitConverter.GetBytes(nun.joystick.rawY);

                buf[0] = x[0];
                buf[1] = y[0];

                // Generate Accelerometer bytes

                buf[5] = 0x00;
                buf[5] += (byte)(!nun.Z ? 0x01 : 0x00);
                buf[5] += (byte)(!nun.C ? 0x02 : 0x00);
            }
            else if (DeviceType == ControllerType.ClassicController)
            {
                var cc = (ClassicController)State;

                var lx = BitConverter.GetBytes(cc.LJoy.rawX);
                var ly = BitConverter.GetBytes(cc.LJoy.rawY);
                var rx = BitConverter.GetBytes(cc.RJoy.rawX);
                var ry = BitConverter.GetBytes(cc.RJoy.rawY);
                var l = BitConverter.GetBytes(cc.L.rawValue);
                var r = BitConverter.GetBytes(cc.R.rawValue);

                buf[0] = (byte)(lx[0] + (rx[0] << 3 & 0xC0));
                buf[1] = (byte)(ly[0] + (rx[0] << 5 & 0xC0));
                buf[2] = (byte)(ry[0] + (rx[0] << 7 & 0x80) + (l[0] << 2 & 0x60));
                buf[3] = (byte)(r[0] + (l[0] << 5 & 0xE0));

                buf[4] = 0x01;
                buf[4] += (byte)(!cc.RFull ? 0x02 : 0x00);
                buf[4] += (byte)(!cc.Plus ? 0x04 : 0x00);
                buf[4] += (byte)(!cc.Home ? 0x08 : 0x00);

                buf[4] += (byte)(!cc.Minus ? 0x10 : 0x00);
                buf[4] += (byte)(!cc.LFull ? 0x20 : 0x00);
                buf[4] += (byte)(!cc.Down ? 0x40 : 0x00);
                buf[4] += (byte)(!cc.Right ? 0x80 : 0x00);

                buf[5] = 0x00;
                buf[5] += (byte)(!cc.Up ? 0x01 : 0x00);
                buf[5] += (byte)(!cc.Left ? 0x02 : 0x00);
                buf[5] += (byte)(!cc.ZR ? 0x04 : 0x00);
                buf[5] += (byte)(!cc.X ? 0x08 : 0x00);
                buf[5] += (byte)(!cc.A ? 0x10 : 0x00);
                buf[5] += (byte)(!cc.Y ? 0x20 : 0x00);
                buf[5] += (byte)(!cc.B ? 0x40 : 0x00);
                buf[5] += (byte)(!cc.ZL ? 0x80 : 0x00);
            }
            else if (DeviceType == ControllerType.ClassicControllerPro)
            {
                var ccp = (ClassicControllerPro)State;

                var lx = BitConverter.GetBytes(ccp.LJoy.rawX);
                var ly = BitConverter.GetBytes(ccp.LJoy.rawY);
                var rx = BitConverter.GetBytes(ccp.RJoy.rawX);
                var ry = BitConverter.GetBytes(ccp.RJoy.rawY);

                buf[0] = (byte)(lx[0] + (rx[0] << 3 & 0xC0));
                buf[1] = (byte)(ly[0] + (rx[0] << 5 & 0xC0));
                buf[2] = (byte)(ry[0] + (rx[0] << 7 & 0x80));

                buf[4] = 0x01;
                buf[4] += (byte)(!ccp.R ? 0x02 : 0x00);
                buf[4] += (byte)(!ccp.Plus ? 0x04 : 0x00);
                buf[4] += (byte)(!ccp.Home ? 0x08 : 0x00);
                buf[4] += (byte)(!ccp.Minus ? 0x10 : 0x00);
                buf[4] += (byte)(!ccp.L ? 0x20 : 0x00);
                buf[4] += (byte)(!ccp.Down ? 0x40 : 0x00);
                buf[4] += (byte)(!ccp.Right ? 0x80 : 0x00);

                buf[5] = 0x00;
                buf[5] += (byte)(!ccp.Up ? 0x01 : 0x00);
                buf[5] += (byte)(!ccp.Left ? 0x02 : 0x00);
                buf[5] += (byte)(!ccp.ZR ? 0x04 : 0x00);
                buf[5] += (byte)(!ccp.X ? 0x08 : 0x00);
                buf[5] += (byte)(!ccp.A ? 0x10 : 0x00);
                buf[5] += (byte)(!ccp.Y ? 0x20 : 0x00);
                buf[5] += (byte)(!ccp.B ? 0x40 : 0x00);
                buf[5] += (byte)(!ccp.ZL ? 0x80 : 0x00);
            }
            else if (DeviceType == ControllerType.Guitar)
            {
                var g = (Guitar)State;

                var x = BitConverter.GetBytes(g.joystick.rawX);
                var y = BitConverter.GetBytes(g.joystick.rawY);

                buf[0] = (byte)(x[0] + 0xC0);
                buf[1] = (byte)(y[0] + 0xC0);

                // Toucbar
                buf[2] = 0x00;
                if (g.T5)
                {
                    if (g.T4)
                        buf[2] = 0x1A;
                    else
                        buf[2] = 0x1F;
                }
                else if (g.T4)
                {
                    if (g.T3)
                        buf[2] = 0x14;
                    else
                        buf[2] = 0x17;
                }
                else if (g.T3)
                {
                    if (g.T2)
                        buf[2] = 0x0C;
                    else
                        buf[2] = 0x12;
                }
                else if (g.T2)
                {
                    if (g.T1)
                        buf[2] = 0x07;
                    else
                        buf[2] = 0x0A;
                }
                else if (g.T1)
                {
                    buf[2] = 0x04;
                }

                // Whammy bar
                buf[3] = BitConverter.GetBytes(g.whammyBar.rawValue)[0];

                buf[4] = 0xAB;
                buf[4] += (byte)(!g.Plus ? 0x04 : 0x00);
                buf[4] += (byte)(!g.Minus ? 0x10 : 0x00);
                buf[4] += (byte)(!g.StrumDown ? 0x40 : 0x00);

                buf[5] = 0x06;
                buf[5] += (byte)(!g.StrumUp ? 0x01 : 0x00);
                buf[5] += (byte)(!g.Yellow ? 0x08 : 0x00);
                buf[5] += (byte)(!g.Green ? 0x10 : 0x00);
                buf[5] += (byte)(!g.Blue ? 0x20 : 0x00);
                buf[5] += (byte)(!g.Red ? 0x40 : 0x00);
                buf[5] += (byte)(!g.Orange ? 0x80 : 0x00);
            }
            else if (DeviceType == ControllerType.MotionPlus)
            {
                var mp = (WiimotePlus)State;
                buf[0] = (byte)(mp.gyroscope.rawY & 0xFF);
                buf[1] = (byte)(mp.gyroscope.rawZ & 0xFF);
                buf[2] = (byte)(mp.gyroscope.rawX & 0xFF);
                buf[3] = (byte)(((mp.gyroscope.rawY >> 6) & 0xFC) | (mp.gyroscope.slowY ? 0x02 : 0x00) | (mp.gyroscope.slowX ? 0x01 : 0x00));
                buf[4] = (byte)(((mp.gyroscope.rawZ >> 6) & 0xFC) | (mp.gyroscope.slowZ ? 0x02 : 0x00) | (!mp.gyroscope.extensionConnected ? 0x01 : 0x00));
                buf[5] = (byte)(((mp.gyroscope.rawX >> 6) & 0xFC) | 0x02);
            }
            else if (DeviceType == ControllerType.TaikoDrum)
            {
                var tak = (TaikoDrum)State;

                buf[0] = 0x87;
                buf[0] += (byte)(!tak.rimRight ? 0x08 : 0x00);
                buf[0] += (byte)(!tak.centerRight ? 0x10 : 0x00);
                buf[0] += (byte)(!tak.rimLeft ? 0x20 : 0x00);
                buf[0] += (byte)(!tak.centerLeft ? 0x40 : 0x00);
            }
            else if (DeviceType == ControllerType.TurnTable)
            {
                var tt = (TurnTable)State;

                int rtt = tt.rawRightPlatter & 0x3F;
                int ltt = tt.rawLeftPlatter & 0x3F;
                int ed = tt.rawEffectsDial & 0x1F;
                int cs = tt.rawCrossfader & 0x0F;

                buf[0] = (byte)(((rtt & 0x18) << 3) | (tt.joystick.rawX & 0x3F));
                buf[1] = (byte)(((rtt & 0x06) << 5) | (tt.joystick.rawY & 0x3F));
                buf[2] = (byte)(((rtt & 0x01) << 7) | ((ed & 0x18) << 2) | (cs << 1) | ((rtt & 0x20) >> 5));
                buf[3] = (byte)(((ed & 0x07) << 5) | (ltt & 0x1F));

                buf[4] = (byte)((ltt & 0x20) >> 5);
                if (!tt.LeftRed) buf[4] |= 0x20;
                if (!tt.Minus) buf[4] |= 0x10;
                if (!tt.Plus) buf[4] |= 0x04;
                if (!tt.RightRed) buf[4] |= 0x02;

                buf[5] = 0x00;
                if (!tt.LeftBlue) buf[5] |= 0x80;
                if (!tt.RightGreen) buf[5] |= 0x20;
                if (!tt.Euphoria) buf[5] |= 0x10;
                if (!tt.LeftGreen) buf[5] |= 0x08;
                if (!tt.RightBlue) buf[5] |= 0x04;
            }
            else if (DeviceType == ControllerType.Drums)
            {
                var drm = (Drums)State;
                int vel = drm.rawVelocity & 0x7F;

                buf[0] = (byte)(drm.joystick.rawX & 0x3F);
                buf[1] = (byte)(drm.joystick.rawY & 0x3F);
                buf[2] = (byte)((vel & 0x08) >> 3);
                buf[3] = (byte)(((vel & 0x70) << 1) | ((vel & 0x04) >> 2));

                buf[4] = (byte)(0x6A | ((vel & 0x02) << 6) | (vel & 0x01));
                if (!drm.Minus) buf[4] |= 0x10;
                if (!drm.Plus) buf[4] |= 0x04;

                buf[5] = 0x03;
                if (!drm.Orange) buf[5] |= 0x80;
                if (!drm.Red) buf[5] |= 0x40;
                if (!drm.Yellow) buf[5] |= 0x20;
                if (!drm.Green) buf[5] |= 0x10;
                if (!drm.Blue) buf[5] |= 0x08;
                if (!drm.Pedal) buf[5] |= 0x04;
            }
            else if (DeviceType == ControllerType.DrawTablet || DeviceType == ControllerType.UDrawTablet)
            {
                var dt = (DrawTablet)State;
                int x = Math.Max(0, Math.Min(4095, dt.rawX));
                int y = Math.Max(0, Math.Min(4095, dt.rawY));

                buf[0] = (byte)(x & 0xFF);
                buf[1] = (byte)(y & 0xFF);
                buf[2] = (byte)(((y >> 4) & 0xF0) | ((x >> 8) & 0x0F));
                buf[4] = 0xFF;

                if (DeviceType == ControllerType.UDrawTablet)
                {
                    int p = Math.Max(0, Math.Min(511, dt.rawPressure));
                    buf[3] = (byte)(p & 0xFF);
                    buf[5] = (byte)(0xF8 | ((p >> 6) & 0x04));
                    if (!dt.Btn2) buf[5] |= 0x02;
                    if (!dt.Btn1) buf[5] |= 0x01;
                }
                else
                {
                    buf[3] = (byte)Math.Max(0, Math.Min(255, dt.rawPressure));
                    buf[5] = 0xF8;
                    if (!dt.Tip) buf[5] |= 0x04;
                    if (!dt.Btn1) buf[5] |= 0x02;
                    if (!dt.Btn2) buf[5] |= 0x01;
                }
            }
            else if (DeviceType == ControllerType.BalanceBoard)
            {
                var bb = (BalanceBoard)State;
                buf[0] = (byte)(bb.rawTR >> 8);
                buf[1] = (byte)(bb.rawTR & 0xFF);
                buf[2] = (byte)(bb.rawBR >> 8);
                buf[3] = (byte)(bb.rawBR & 0xFF);
                buf[4] = (byte)(bb.rawTL >> 8);
                buf[5] = (byte)(bb.rawTL & 0xFF);
                buf[6] = (byte)(bb.rawBL >> 8);
                buf[7] = (byte)(bb.rawBL & 0xFF);
            }

            return buf;
        }

        protected byte[] GetGCNController(GameCubeController controller)
        {
            byte[] buf = new byte[9];

            buf[1] |= (byte)(controller.A ? 0x01 : 0x00);
            buf[1] |= (byte)(controller.B ? 0x02 : 0x00);
            buf[1] |= (byte)(controller.X ? 0x04 : 0x00);
            buf[1] |= (byte)(controller.Y ? 0x08 : 0x00);
            buf[1] |= (byte)(controller.Left ? 0x10 : 0x00);
            buf[1] |= (byte)(controller.Right ? 0x20 : 0x00);
            buf[1] |= (byte)(controller.Down ? 0x40 : 0x00);
            buf[1] |= (byte)(controller.Up ? 0x80 : 0x00);

            buf[2] |= (byte)(controller.Start ? 0x01 : 0x00);
            buf[2] |= (byte)(controller.Z ? 0x02 : 0x00);
            buf[2] |= (byte)(controller.R.full ? 0x04 : 0x00);
            buf[2] |= (byte)(controller.L.full ? 0x08 : 0x00);

            buf[3] = (byte)controller.joystick.rawX;
            buf[4] = (byte)controller.joystick.rawY;
            buf[5] = (byte)controller.cStick.rawX;
            buf[6] = (byte)controller.cStick.rawY;
            buf[7] = (byte)controller.L.rawValue;
            buf[8] = (byte)controller.R.rawValue;

            return buf;
        }
        #endregion
    }
}
