using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace NintrollerLib
{
    /// <summary>
    /// Used to represent a Nintendo controller
    /// </summary>
    public class Nintroller : IDisposable
    {
        #region Members
        // Events
        /// <summary>
        /// Called with updated controller input states.
        /// </summary>
        public event EventHandler<NintrollerStateEventArgs>     StateUpdate     = delegate { };
        /// <summary>
        /// Called when an extension change is detected in the controller.
        /// </summary>
        public event EventHandler<NintrollerExtensionEventArgs> ExtensionChange = delegate { };
        /// <summary>
        /// Called when the controller's battery get low.
        /// </summary>
        public event EventHandler<LowBatteryEventArgs>          LowBattery      = delegate
{ };
        public event EventHandler<BatteryChangeEventArgs>       BatteryChange   = delegate
{ };
        /// <summary>
        /// Called when the connection loss is detected.
        /// </summary>
        public event EventHandler<DisconnectedEventArgs>        Disconnected    = delegate { };

        /// <summary>
        /// Meant for Debugging. Reports the raw data before parsing.
        /// </summary>
        public event Action<byte[]> RawUpdate = null;

        // General
        private bool               _connected                   = false;
        private bool               _proControllerUSupport       = false;
        private INintrollerState   _state                       = new Wiimote();
        private CalibrationStorage _calibrations                = new CalibrationStorage();
        private ControllerType     _currentType                 = ControllerType.Unknown;
        private ControllerType     _forceType                   = ControllerType.Unknown;
        private IRCamMode          _irMode                      = IRCamMode.Off;
        private IRCamSensitivity   _irSensitivity               = IRCamSensitivity.Level3;
        private byte               _rumbleBit                   = 0x00;
        private byte  _battery    = 0x00;
        private bool  _batteryLow = false;
        private int   _lastBatteryPercent = -1;
        private bool               _led1, _led2, _led3, _led4;

        // Read/Writing Variables
        private Stream           _stream;                    // Read and Write Stream
        private int              _streamSize = Constants.REPORT_LENGTH;
        private bool             _reading    = false;        // true if actively reading
        private readonly object  _readingObj = new object(); // for locking/blocking
        private readonly object  _stateSync  = new object(); // guards state struct updates/resets
        private readonly ManualResetEvent _readCompleted = new ManualResetEvent(true);
        
        // help with parsing Reports
        private AcknowledgementType _ackType    = AcknowledgementType.NA;
        private bool _motionPlusInitializationPending;
        private ControllerType _motionPlusActivationType;
        private bool _wiimoteCalibrationRequested;
        private FactoryCalibration _factoryCalibration;
        private StatusType          _statusType = StatusType.Unknown;
        private ReadReportType      _readType   = ReadReportType.Unknown;
        #endregion

        #region Properties

        /// <summary>
        /// True if the controller is open to communication.
        /// </summary>
        public bool Connected { get { return _connected; } }
        /// <summary>
        /// The data stream to the controller.
        /// </summary>
        public Stream DataStream { get { return _stream; } }
        /// <summary>
        /// The type of controller this has been identified as
        /// </summary>
        public ControllerType Type { get { return _currentType; } }
        /// <summary>
        /// True if no connection has yet been established, and the vendor product code
        /// does not uniquely identify the type of controller (WiiPro vs. Wiimote 0x330)
        /// </summary>
        public bool IsControllerTypeAmbiguous { get; set; }
        /// <summary>
        /// The calibration settings applied to the respective controller types.
        /// </summary>
        public CalibrationStorage StoredCalibrations { get { return _calibrations; } }

        /// <summary>
        /// Gets or Sets the current IR Camera Mode.
        /// (will turn the camera on or off)
        /// </summary>
        public IRCamMode IRMode
        {
            get { return _irMode; }
            set
            {
                if (_irMode != value)
                {
                    switch (_currentType)
                    {
                        case ControllerType.Wiimote:
                            // this can be set to any mode
                            _irMode = value;
                            
                            if (value == IRCamMode.Off)
                            {
                                DisableIR();
                            }
                            else
                            {
                                EnableIR();
                            }
                            break;

                        case ControllerType.ClassicController:
                        case ControllerType.ClassicControllerPro:
                        case ControllerType.Nunchuk:
                        case ControllerType.NunchukB:
                        case ControllerType.TaikoDrum:
                            // only certian modes can be set
                            if (value == IRCamMode.Off)
                            {
                                _irMode = value;
                                DisableIR();
                            }
                            else if (value != IRCamMode.Full) // we won't use Full
                            {
                                _irMode = value;
                                EnableIR();
                            }
                            break;

                        default:
                            // do nothing, IR usage is invalid
                            break;
                    }
                }
            }
        }
        /// <summary>
        /// Gets or Sets the IR Sensitivity Mode.
        /// (Only set if the IR Camera is On)
        /// </summary>
        public IRCamSensitivity IRSensitivity
        {
            get { return _irSensitivity; }
            set
            {
                if (_irSensitivity != value && _irMode != IRCamMode.Off)
                {
                    switch (_currentType)
                    {
                        case ControllerType.Wiimote:
                        case ControllerType.ClassicController:
                        case ControllerType.ClassicControllerPro:
                        case ControllerType.Nunchuk:
                        case ControllerType.NunchukB:
                        case ControllerType.TaikoDrum:
                            _irSensitivity = value;
                            EnableIR();
                            break;

                        default:
                            // do nothing
                            break;
                    }
                }
            }
        }

        /// <summary>
        /// Gets or Sets the controller's force feedback
        /// </summary>
        public bool RumbleEnabled
        {
            get
            {
                return _rumbleBit == 0x01;
            }
            set
            {
                _rumbleBit = (byte)(value ? 0x01 : 0x00);
                ApplyLEDs();
            }
        }

        /// <summary>
        /// Gets or Sets the LED in position 1
        /// </summary>
        public bool Led1
        {
            get
            {
                return _led1;
            }
            set
            {
                if (_led1 != value)
                {
                    _led1 = value;
                    ApplyLEDs();
                }
            }
        }
        /// <summary>
        /// Gets or Sets the LED in position 2
        /// </summary>
        public bool Led2
        {
            get
            {
                return _led2;
            }
            set
            {
                if (_led2 != value)
                {
                    _led2 = value;
                    ApplyLEDs();
                }
            }
        }
        /// <summary>
        /// Gets or Sets the LED in position 3
        /// </summary>
        public bool Led3
        {
            get
            {
                return _led3;
            }
            set
            {
                if (_led3 != value)
                {
                    _led3 = value;
                    ApplyLEDs();
                }
            }
        }
        /// <summary>
        /// Gets or Sets the LED in position 4
        /// </summary>
        public bool Led4
        {
            get
            {
                return _led4;
            }
            set
            {
                if (_led4 != value)
                {
                    _led4 = value;
                    ApplyLEDs();
                }
            }
        }
        /// <summary>
        /// The controller's current approximate battery level.
        /// </summary>
        public BatteryStatus BatteryLevel
        {
            get
            {
                if (_batteryLow)
                {
                    return BatteryStatus.VeryLow;
                }
                else
                {
                    // Calculate the approximate battery level based on the controller type
                    if (_currentType == ControllerType.ProController)
                    {
                        var level = 2f * ((float)_battery - 205f);

                        if (level > 90f)
                            return BatteryStatus.VeryHigh;
                        else if (level > 80f)
                            return BatteryStatus.High;
                        else if (level > 70f)
                            return BatteryStatus.Medium;
                        else if (level > 60f)
                            return BatteryStatus.Low;
                        else
                            return BatteryStatus.VeryLow;
                    }
                    else
                    {
                        var level = 100f * (float)_battery / 192f;

                        if (level > 80f)
                            return BatteryStatus.VeryHigh;
                        else if (level > 60f)
                            return BatteryStatus.High;
                        else if (level > 40f)
                            return BatteryStatus.Medium;
                        else if (level > 20f)
                            return BatteryStatus.Low;
                        else
                            return BatteryStatus.VeryLow;
                    }
                }
            }
        }

        /// <summary>
        /// The approximate battery level as a percentage (0-100).
        /// Only as up to date as the last Status report received.
        /// </summary>
        public int BatteryPercent
        {
            get
            {
                int percent;

                if (_currentType == ControllerType.ProController)
                {
                    percent = (int)(2f * ((float)_battery - 205f));
                }
                else
                {
                    percent = (int)(100f * (float)_battery / 192f);
                }

                return Math.Max(0, Math.Min(100, percent));
            }
        }

        #endregion

        #region Necessities

        /// <summary>
        /// Creates an instance using the provided data stream.
        /// </summary>
        /// <param name="dataStream">Stream to the controller.</param>
        public Nintroller(Stream dataStream)
        {
            _state = null;
            _stream = dataStream;
        }

        /// <summary>
        /// Creates an instance using the provided data stream and expected controller type.
        /// </summary>
        /// <param name="dataStream">Stream to the controller.</param>
        /// <param name="hintType">Expected type of the controller.</param>
        public Nintroller(Stream dataStream, ControllerType hintType) : this(dataStream)
        {
            _currentType = hintType;
            if(hintType==ControllerType.ProController)
            {
                this.IsControllerTypeAmbiguous = true;
                _proControllerUSupport = true;
            }
        }

        /// <summary>
        /// Creates an instance using the provided data stream and uses the PID to help identify the controller.
        /// </summary>
        /// <param name="dataStream">Stream to the controller.</param>
        /// <param name="pid">The Product ID of the device.</param>
        public Nintroller(Stream dataStream, string pid) : this(dataStream)
        {
            if (pid == Constants.PID3.ToString("X4"))
            {
                _streamSize = Constants.REPORT_LENGTH_GCN;
                _currentType = ControllerType.Other;
                _state = new GameCubeAdapter(true);

                if (_calibrations.GameCubeAdapterCalibration.CalibrationEmpty)
                {
                    _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                }
                else
                {
                    _state.SetCalibration(_calibrations.GameCubeAdapterCalibration);
                }
            }
        }

        /// <summary>
        /// Creates an instance using the provided data stream and uses the PID to help identify the controller.
        /// </summary>
        /// <param name="dataStream">Stream to the controller.</param>
        /// <param name="pid">The Product ID of the device.</param>
        public Nintroller(Stream dataStream, short pid) : this(dataStream, pid.ToString("X4")) { }
        
        /// <summary>
        /// Disposes
        /// </summary>
        public void Dispose()
        {
            StopReading();
            GC.SuppressFinalize(this);

            if (_stream != null)
                _stream.Close();
        }

        internal static void Log(string message)
        {
            #if DEBUG
            Debug.WriteLine(message);
            #endif
        }

        #endregion

        #region Connectivity
        
        /// <summary>
        /// Opens a connection stream to the device.
        /// (Reading is not yet started)
        /// </summary>
        /// <returns>Success</returns>
        [Obsolete("Open the stream instead then use BeginReading instead.")]
        public bool Connect()
        {
            try
            {
                _connected = _stream != null && _stream.CanRead && _stream.CanWrite;
                Log("Connected to device");
            }
            catch (Exception ex)
            {
                Log("Error Connecting to device: " + ex.Message);
            }

            return _connected;
        }
        
        /// <summary>
        /// Closes the connection stream to the device.
        /// </summary>
        [Obsolete("Use StopReading instead and then close the stream.")]
        public void Disconnect()
        {
            _reading = false;

            if (_stream != null)
                _stream.Close();

            _connected = false;

            Log("Disconnected device");
        }

        #endregion

        #region Data Requesting
        /// <summary>
        /// Starts asynchronously recieving data from the device.
        /// </summary>
        public void BeginReading()
        {
            _connected = true;
            
            // kickoff the reading process if it hasn't started already
            if (!_reading && _stream != null)
            {
                _reading = true;
                ReadAsync();
            }
        }

        /// <summary>
        /// Sends a status request to the device.
        /// </summary>
        public void GetStatus()
        {
            byte[] buffer = new byte[2];

            buffer[0] = (byte)OutputReport.StatusRequest;
            buffer[1] = _rumbleBit;

            SendData(buffer);
        }

        /// <summary>
        /// Changes the device's reporting type.
        /// </summary>
        /// <param name="reportType">The report type to set to.</param>
        /// <param name="continuous">If data should be sent repeatingly or only on changes.</param>
        public void SetReportType(InputReport reportType, bool continuous = false)
        {
            if (reportType == InputReport.Acknowledge ||
                reportType == InputReport.ReadMem ||
                reportType == InputReport.Status)
            {
                Log("Can't Set the report type to: " + reportType.ToString());
            }
            else
            {
                ApplyReportingType(reportType, continuous);
            }
        }

        /// <summary>
        /// Changes the device's reporting type based on the controller type.
        /// </summary>
        public void SetDefaultReportType()
        {
            var type = _forceType == ControllerType.Unknown ? _currentType : _forceType;
            var report = InputReport.ExtOnly;

            switch (type)
            {
                case ControllerType.Wiimote:
                    report = InputReport.BtnsAccIR;
                    break;

                case ControllerType.MotionPlus:
                case ControllerType.MotionPlusNunchuk:
                    // Adding IR doesn't seem to work with the motion plus.
                    report = InputReport.BtnsAccExt;
                    break;

                case ControllerType.Nunchuk:
                case ControllerType.NunchukB:
                case ControllerType.ClassicController:
                case ControllerType.ClassicControllerPro:
                case ControllerType.MotionPlusCC:
                case ControllerType.Guitar:
                case ControllerType.Drums:
                case ControllerType.TurnTable:
                case ControllerType.TaikoDrum:
                case ControllerType.DrawTablet:
                case ControllerType.UDrawTablet:
                    report = InputReport.BtnsAccExt;
                    break;

                case ControllerType.ProController:
                case ControllerType.BalanceBoard:
                default:
                    report = InputReport.ExtOnly;
                    break;
            }

            SetReportType(report, true);
        }

        // Performs an asynchronous read
        private void ReadAsync()
        {
            if (_stream != null && _stream.CanRead)
            {
                IAsyncResult ar = null;
                System.Threading.WaitHandle wh = null;

                lock (_readingObj)
                {
                    byte[] readResult = new byte[_streamSize];
                    
                    try
                    {
                        _readCompleted.Reset();
                        ar = _stream.BeginRead(readResult, 0, readResult.Length, RecieveDataAsync, readResult);
                        wh = ar.AsyncWaitHandle;
                    }
                    catch (ObjectDisposedException)
                    {
                        Log("Can't read, the stream was disposed");
                        _readCompleted.Set();
                    }
                    catch (IOException e)
                    {
                        Log("Error Begining Read, is it not connected?");
                        _readCompleted.Set();
                        StopReading();
                        Disconnected?.Invoke(this, new DisconnectedEventArgs(e));
                    }
                }

                // Wait 3 seconds for a response in the background
                System.Threading.Tasks.Task t = new System.Threading.Tasks.Task(() =>
                {
                    try
                    {
                        // TODO: Might be a bug here. Use 'Rumble On Press' on A button then tap it repeatedly.
                        if (wh != null && !wh.SafeWaitHandle.IsClosed && !wh.WaitOne(3000))
                        {
                            // If read is not completed send a status report to check connection status
                            if (_reading && _connected)
                                GetStatus();
                        }
                    }
                    catch (ObjectDisposedException)
                    {
                        if (_reading && _connected)
                            Log("Read wait handle was disposed while the controller was active");
                    }
                });
                t.Start();
            }
        }

        // Recieve Data from reading the stream
        private void RecieveDataAsync (IAsyncResult data)
        {
            bool restartReading = false;

            try
            {
                // Convert the result
                byte[] result = data.AsyncState as byte[];

                // Must be called for each BeginRead()
                _stream.EndRead(data);

                RawUpdate?.Invoke(result);

                if (_currentType == ControllerType.Other)
                {
                    ParseOtherReport(result);
                }
                else
                {
                    ParseReport(result);
                }

                // Wait for the callback before restarting the read.
                restartReading = _reading;
            }
            catch (OperationCanceledException)
            {
                Log("Async Read Was Cancelled");
            }
            catch (IOException e)
            {
                Log("IO Error, is the device not connected?");
                if (_reading || _connected)
                {
                    StopReading(false);
                    Disconnected?.Invoke(this, new DisconnectedEventArgs(e));
                }
            }
            catch (ObjectDisposedException)
            {
                Log("Async read completed after the stream was closed");
            }
            finally
            {
                _readCompleted.Set();
            }

            if (restartReading)
                ReadAsync();
        }

        // Request data from the device's memory
        private void ReadMemory(int address, short size)
        {
            byte[] buffer = new byte[7];

            buffer[0] = (byte)OutputReport.ReadMemory;

            buffer[1] = (byte)(((address & 0xFF000000) >> 24) | _rumbleBit);
            buffer[2] = (byte) ((address & 0x00FF0000) >> 16);
            buffer[3] = (byte) ((address & 0x0000FF00) >>  8);
            buffer[4] = (byte)  (address & 0x000000FF);

            buffer[5] = (byte)((size & 0xFF00) >> 8);
            buffer[6] = (byte) (size & 0xFF);

            SendData(buffer);
        }

        private void ReadMemory(int address, byte[] data)
        {
            byte[] buffer = new byte[Constants.REPORT_LENGTH];

            buffer[0] = (byte)OutputReport.ReadMemory;

            buffer[1] = (byte)(((address & 0xFF000000) >> 24) | _rumbleBit);
            buffer[2] = (byte)((address & 0x00FF0000) >> 16);
            buffer[3] = (byte)((address & 0x0000FF00) >> 8);
            buffer[4] = (byte)(address & 0x000000FF);
            buffer[5] = (byte)data.Length;

            Array.Copy(data, 0, buffer, 6, Math.Min(data.Length, 16));

            SendData(buffer);
        }

        private static ushort ReadUInt16BigEndian(byte[] data, int offset)
        {
            return (ushort)((data[offset] << 8) | data[offset + 1]);
        }

        private static ushort ReadMotionPlusCalibrationValue(byte[] data, int offset)
        {
            // Calibration is stored at 16-bit precision; streamed gyro values
            // contain the same values at 14-bit precision.
            return (ushort)(ReadUInt16BigEndian(data, offset) >> 2);
        }

        // Read calibration from the controller
        private void GetCalibration()
        {
            // TODO: Test (possibly move)
            // don't attempt on Pro Controllers
            ReadMemory(0x0016, 7);
        }

        // Sets the reporting mode type
        private void ApplyReportingType(InputReport reportType, bool continuous = false)
        {
            byte[] buffer = new byte[3];

            buffer[0] = (byte)OutputReport.DataReportMode;
            buffer[1] = (byte)((continuous ? 0x04 : 0x00) | _rumbleBit);
            buffer[2] = (byte)reportType;

            SendData(buffer);
        }
        #endregion

        #region Data Sending
        // sends bytes to the device
        private void SendData(byte[] report)
        {
            if (_currentType == ControllerType.Other)
            {
                Log("Not going to use this method to send Wii data to other devices!");
            }

            if (!_connected)
            {
                Log("Can't Send data, we are not connected!");
                return;
            }
            
            try
            {
                _stream.Write(report, 0, report.Length);
            }
            catch (Exception ex)
            {
                Log("Error while writing to the stream: " + ex.Message);
                if (ex is IOException || ex is OperationCanceledException || ex is ObjectDisposedException)
                {
                    if (_reading || _connected)
                    {
                        StopReading(false);
                        Disconnected?.Invoke(this, new DisconnectedEventArgs(ex));
                    }
                }
            }
        }

        // writes bytes to the device's memory
        private void WriteToMemory(int address, byte[] data)
        {
            byte[] buffer = new byte[Constants.REPORT_LENGTH];

            buffer[0] = (byte)OutputReport.WriteMemory;
            buffer[1] = (byte)(((address & 0xFF000000) >> 24) | _rumbleBit);
            buffer[2] = (byte) ((address & 0x00FF0000) >> 16);
            buffer[3] = (byte) ((address & 0x0000FF00) >>  8);
            buffer[4] = (byte)  (address & 0x000000FF);
            buffer[5] = (byte)data.Length;

            Array.Copy(data, 0, buffer, 6, Math.Min(data.Length, 16));

            SendData(buffer);
        }

        // set's the device's LEDs and Rumble states
        private void ApplyLEDs()
        {
            byte[] buffer = new byte[2];

            buffer[0] = (byte)OutputReport.LEDs;
            buffer[1] = (byte)
            (
                (_led1 ? 0x10 : 0x00) |
                (_led2 ? 0x20 : 0x00) |
                (_led3 ? 0x40 : 0x00) |
                (_led4 ? 0x80 : 0x00) |
                (_rumbleBit)
            );

            SendData(buffer);
        }
        #endregion

        #region Data Parsing

        private void ParseReport(byte[] report)
        {
            InputReport input = (InputReport)report[0];
            bool error = (report[4] & 0x0F) == 0x03;

            switch(input)
            {
                #region Status Reports
                case InputReport.Status:
                    #region Parse Status
                    Log("Status Report");
                    Log(BitConverter.ToString(report));
                    // core buttons can be parsed if desired

                    switch (_statusType)
                    {
                        case StatusType.Requested:
                            //
                            break;

                        case StatusType.IR_Enable:
                            EnableIR();
                            break;

                        case StatusType.Unknown:
                        default:
                            // Battery Level
                            _battery = report[6];
                            bool lowBattery = (report[3] & 0x01) != 0;
                            
                            if (lowBattery && !_batteryLow)
                            {
                                //LowBattery(this, BatteryStatus.VeryLow);
                                LowBattery(this, new LowBatteryEventArgs(BatteryStatus.VeryLow));
                            }

                            _batteryLow = lowBattery;

                            int batteryPercent = BatteryPercent;
                            if (batteryPercent > 0 && batteryPercent != _lastBatteryPercent)
                            {
                                _lastBatteryPercent = batteryPercent;
                                BatteryChange(this, new BatteryChangeEventArgs(batteryPercent));
                            }

                            // LED
                            // TODO: LED Check - we probably don't want this one
                            //_led1 = (report[3] & 0x10) != 0;
                            //_led2 = (report[3] & 0x20) != 0;
                            //_led3 = (report[3] & 0x40) != 0;
                            //_led4 = (report[3] & 0x80) != 0;

                            // Extension/Type
                            // Not relyable for Pro Controller U
                            if (!_wiimoteCalibrationRequested)
                            {
                                _wiimoteCalibrationRequested = true;
                                _readType = ReadReportType.WiimoteCalibration;
                                ReadMemory(0x0016, 7);
                                break;
                            }

                            bool ext = (report[3] & 0x02) != 0;
                            if (_motionPlusInitializationPending ||
                                _currentType == ControllerType.MotionPlus ||
                                _currentType == ControllerType.MotionPlusNunchuk ||
                                _currentType == ControllerType.MotionPlusCC)
                            {
                                break;
                            }

                            if (ext || _proControllerUSupport)
                            {
                                //lock (_readingObj)
                                //{
                                    _readType = ReadReportType.Extension_A;
                                    ReadMemory(Constants.REGISTER_EXTENSION_TYPE_2, 1);
                                // 16-04-A4-00-F0-01-55-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00
                                // 16-04-A4-00-FB-01-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00
                                //}
                            }
                            else if (_currentType != ControllerType.Wiimote)
                            {
                                _currentType = ControllerType.Wiimote;
                                _state = new Wiimote();
                                if (_calibrations.WiimoteCalibration.CalibrationEmpty)
                                {
                                    _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                }
                                else
                                {
                                    _state.SetCalibration(_calibrations.WiimoteCalibration);
                                }
                                _state.Update(report);

                                // and Fire Event
                                //ExtensionChange(this, _currentType);
                                ExtensionChange(this, new NintrollerExtensionEventArgs(_currentType));

                                // and set report
                                SetReportType(InputReport.BtnsAccIR);

                                // IR camera on by default
                                _irMode = IRCamMode.Basic;
                                EnableIR();
                            }
                            break;
                    }
                    #endregion
                    break;

                case InputReport.ReadMem:
                    #region Parse ReadMem
                    Log("Read Memory Report | " + _readType.ToString());
                    Log(BitConverter.ToString(report));

                    bool noError = (report[3] & 0xF) == 0;
                    if (!noError)
                        Log("Possible ReadMem Error: " + (report[3] & 0x0F).ToString());

                    switch(_readType)
                    {
                        case ReadReportType.WiimoteCalibration:
                            if (noError && report.Length >= 13)
                            {
                                _factoryCalibration.Accelerometer = new AccelerometerFactoryCalibration
                                {
                                    IsValid = true,
                                    CenterX = report[6],
                                    CenterY = report[7],
                                    CenterZ = report[8],
                                    OneGX = report[10],
                                    OneGY = report[11],
                                    OneGZ = report[12]
                                };
                                if (_factoryCalibration.Accelerometer.OneGX == _factoryCalibration.Accelerometer.CenterX ||
                                    _factoryCalibration.Accelerometer.OneGY == _factoryCalibration.Accelerometer.CenterY ||
                                    _factoryCalibration.Accelerometer.OneGZ == _factoryCalibration.Accelerometer.CenterZ)
                                {
                                    _factoryCalibration.Accelerometer.IsValid = false;
                                }
                            }
                            GetStatus();
                            break;

                        case ReadReportType.Extension_A:
                            // Initialize
                            lock (_readingObj)
                            {
                                // TODO: Can report[0] ever be equal to 0x04 here? Considering it has to be 0x21 to get here...
                                if (report[0] != 0x04)
                                {
                                    WriteToMemory(Constants.REGISTER_EXTENSION_INIT_1, new byte[] { 0x55 });
                                    WriteToMemory(Constants.REGISTER_EXTENSION_INIT_2, new byte[] { 0x00 });
                                }
                            }

                            _readType = ReadReportType.Extension_B;
                            ReadMemory(Constants.REGISTER_EXTENSION_TYPE, 6);
                            break;

                        case ReadReportType.Extension_B:
                            if (report.Length < 6)
                            {
                                _readType = ReadReportType.Unknown;
                                Log("Report length not long enough for Extension_B");
                                return;
                            }

                            byte[] r = new byte[6];
                            Array.Copy(report, 6, r, 0, 6);

                            long type = 
                                ((long)r[0] << 40) | 
                                ((long)r[1] << 32) | 
                                ((long)r[2] << 24) | 
                                ((long)r[3] << 16) | 
                                ((long)r[4] <<  8) | r[5];

                            bool typeChange = false;
                            ControllerType newType = ControllerType.PartiallyInserted;

                            if (_currentType != (ControllerType)type || _state == null)
                            {
                                typeChange = true;
                                newType = (ControllerType)type;
                            }
                            else if (_forceType != ControllerType.Unknown &&
                                     _forceType != ControllerType.PartiallyInserted &&
                                     _currentType != _forceType)
                            {
                                typeChange = true;
                                newType = _forceType;
                            }

                            if (typeChange)
                            {
                                Log("Controller type: " + newType.ToString());
                                // TODO: Check parsing after applying a report type (Pro is working, CC is not)
                                InputReport applyReport = InputReport.BtnsOnly;
                                bool continuiousReporting = true;

                                switch(newType)
                                {
                                    case ControllerType.InactiveMotionPlus:
                                    case ControllerType.InactiveMotionPlusB:
                                    case ControllerType.InactiveMotionPlusNC:
                                    case ControllerType.InactiveMotionPlusCC:
                                        // TODO: Perhaps not the right thing to do, there's no error handling so could get stuck in retrying, also may not want to activate it.
                                        StartMotionPlus(newType);
                                        return;

                                    case ControllerType.Wiimote:
                                        _state = new Wiimote();
                                        applyReport = InputReport.BtnsAccIR;
                                        _irMode = IRCamMode.Basic;
                                        EnableIR();
                                        break;

                                    case ControllerType.ProController:
                                        _state = new ProController();
                                        if (_calibrations.ProCalibration.CalibrationEmpty)
                                        {
                                            _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        }
                                        else
                                        {
                                            _state.SetCalibration(_calibrations.ProCalibration);
                                        }
                                        applyReport = InputReport.ExtOnly;
                                        break;

                                    case ControllerType.BalanceBoard:
                                        var bb = new BalanceBoard();
                                        bb.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        _state = bb;
                                        applyReport = InputReport.ExtOnly;
                                        break;

                                    case ControllerType.Nunchuk:
                                    case ControllerType.NunchukB:
                                        _state = new Nunchuk(_calibrations.WiimoteCalibration);

                                        if (_calibrations.NunchukCalibration.CalibrationEmpty)
                                        {
                                            _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        }
                                        else
                                        {
                                            _state.SetCalibration(_calibrations.NunchukCalibration);
                                        }

                                        if (_irMode == IRCamMode.Off)
                                        {
                                            applyReport = InputReport.BtnsAccExt;
                                        }
                                        else
                                        {
                                            applyReport = InputReport.BtnsAccIRExt;
                                        }
                                        break;

                                    case ControllerType.ClassicController:
                                        _state = new ClassicController(_calibrations.WiimoteCalibration);

                                        if (_calibrations.ClassicCalibration.CalibrationEmpty)
                                        {
                                            _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        }
                                        else
                                        {
                                            _state.SetCalibration(_calibrations.ClassicCalibration);
                                        }

                                        if (_irMode == IRCamMode.Off)
                                        {
                                            applyReport = InputReport.BtnsExt;
                                        }
                                        else
                                        {
                                            applyReport = InputReport.BtnsAccIRExt;
                                        }
                                        break;

                                    case ControllerType.ClassicControllerPro:
                                        _state = new ClassicControllerPro(_calibrations.WiimoteCalibration);

                                        if (_calibrations.ClassicProCalibration.CalibrationEmpty)
                                        {
                                            _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        }
                                        else
                                        {
                                            _state.SetCalibration(_calibrations.ClassicProCalibration);
                                        }

                                        if (_irMode == IRCamMode.Off)
                                        {
                                            applyReport = InputReport.BtnsAccExt;
                                        }
                                        else
                                        {
                                            applyReport = InputReport.BtnsAccIRExt;
                                        }
                                        break;

                                    case ControllerType.MotionPlus:
                                        var motionPlus = new WiimotePlus(_calibrations.WiimoteCalibration);
                                        ApplyFactoryCalibration(ref motionPlus);
                                        _state = motionPlus;

                                        if (_calibrations.MotionPlusCalibration.CalibrationEmpty)
                                        {
                                            _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                            motionPlus = (WiimotePlus)_state;
                                            if (_calibrations.MotionPlusCalibration.gyroCalibration.speedMaxX > 0)
                                                motionPlus.SetCalibration(_calibrations.MotionPlusCalibration.gyroCalibration);
                                            motionPlus.gyroscope.BeginRestCalibration(45);
                                            _state = motionPlus;
                                        }
                                        else
                                        {
                                            _state.SetCalibration(_calibrations.MotionPlusCalibration);
                                        }

                                        if (_irMode == IRCamMode.Off)
                                        {
                                            applyReport = InputReport.BtnsAccExt;
                                        }
                                        else
                                        {
                                            applyReport = InputReport.BtnsAccIRExt;
                                        }
                                        break;

                                    case ControllerType.MotionPlusNunchuk:
                                        var motionPlusNunchuk = new WiimotePlus(_calibrations.WiimoteCalibration);
                                        ApplyFactoryCalibration(ref motionPlusNunchuk);
                                        motionPlusNunchuk.SetPassthroughMode(true);
                                        _state = motionPlusNunchuk;
                                        if (_calibrations.MotionPlusCalibration.CalibrationEmpty)
                                        {
                                            _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                            motionPlusNunchuk = (WiimotePlus)_state;
                                            if (_calibrations.MotionPlusCalibration.gyroCalibration.speedMaxX > 0)
                                                motionPlusNunchuk.SetCalibration(_calibrations.MotionPlusCalibration.gyroCalibration);
                                            motionPlusNunchuk.gyroscope.BeginRestCalibration(45);
                                            _state = motionPlusNunchuk;
                                        }
                                        else
                                            _state.SetCalibration(_calibrations.MotionPlusCalibration);
                                        applyReport = _irMode == IRCamMode.Off
                                            ? InputReport.BtnsAccExt
                                            : InputReport.BtnsAccIRExt;
                                        break;

                                    case ControllerType.MotionPlusCC:
                                        var motionPlusClassic = new WiimotePlus(_calibrations.WiimoteCalibration);
                                        ApplyFactoryCalibration(ref motionPlusClassic);
                                        motionPlusClassic.SetPassthroughMode(true);
                                        _state = motionPlusClassic;
                                        if (_calibrations.MotionPlusCalibration.CalibrationEmpty)
                                        {
                                            _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                            motionPlusClassic = (WiimotePlus)_state;
                                            if (_calibrations.MotionPlusCalibration.gyroCalibration.speedMaxX > 0)
                                                motionPlusClassic.SetCalibration(_calibrations.MotionPlusCalibration.gyroCalibration);
                                            motionPlusClassic.gyroscope.BeginRestCalibration(45);
                                            _state = motionPlusClassic;
                                        }
                                        else
                                            _state.SetCalibration(_calibrations.MotionPlusCalibration);
                                        applyReport = _irMode == IRCamMode.Off
                                            ? InputReport.BtnsAccExt
                                            : InputReport.BtnsAccIRExt;
                                        break;

                                    case ControllerType.Guitar:
                                        _state = new Guitar();
                                        if (_calibrations.GuitarCalibration.CalibrationEmpty)
                                        {
                                            _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        }
                                        else
                                        {
                                            _state.SetCalibration(_calibrations.GuitarCalibration);
                                        }
                                        applyReport = InputReport.BtnsAccExt;
                                        break;

                                    case ControllerType.TaikoDrum:
                                        _state = new TaikoDrum();
                                        if (_irMode == IRCamMode.Off)
                                        {
                                            applyReport = InputReport.BtnsAccExt;
                                        }
                                        else
                                        {
                                            applyReport = InputReport.BtnsAccIRExt;
                                        }
                                        break;

                                    case ControllerType.TurnTable:
                                        var tt = new TurnTable();
                                        tt.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        _state = tt;
                                        applyReport = InputReport.BtnsAccExt;
                                        break;

                                    case ControllerType.Drums:
                                        var drm = new Drums();
                                        drm.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        _state = drm;
                                        applyReport = InputReport.BtnsAccExt;
                                        break;

                                    case ControllerType.DrawTablet:
                                        var dt = new DrawTablet();
                                        dt.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        _state = dt;
                                        applyReport = InputReport.BtnsAccExt;
                                        break;

                                    case ControllerType.UDrawTablet:
                                        var udt = new DrawTablet { isUDraw = true };
                                        udt.SetCalibration(Calibrations.CalibrationPreset.Default);
                                        _state = udt;
                                        applyReport = InputReport.BtnsAccExt;
                                        break;

                                    case ControllerType.PartiallyInserted:
                                        // try again
                                        GetStatus();
                                        return;

                                    default:
                                        Log("Unhandled controller type");
                                        break;
                                }

                                // Set calibration for Wiimote
                                if (_state is Wiimote)
                                {
                                    if (_calibrations.WiimoteCalibration.CalibrationEmpty)
                                    {
                                        _state.SetCalibration(Calibrations.CalibrationPreset.Default);
                                    }
                                    else
                                    {
                                        _state.SetCalibration(_calibrations.WiimoteCalibration);
                                    }
                                }
                                else if (_state is IWiimoteExtension)
                                {
                                    if (_calibrations.WiimoteCalibration.CalibrationEmpty)
                                    {
                                        ((IWiimoteExtension)_state).wiimote.SetCalibration(Calibrations.CalibrationPreset.Default);
                                    }
                                    else
                                    {
                                        ((IWiimoteExtension)_state).wiimote.SetCalibration(_calibrations.WiimoteCalibration);
                                    }
                                }

                                _currentType = newType;

                                // TODO: Get calibration if PID != 330

                                // Fire ExtensionChange event
                                //ExtensionChange(this, _currentType);
                                ExtensionChange(this, new NintrollerExtensionEventArgs(_currentType));
                                
                                // set Report
                                ApplyReportingType(applyReport, continuiousReporting);

                                if (newType == ControllerType.BalanceBoard)
                                {
                                    _readType = ReadReportType.BalanceBoardCalibrationA;
                                    ReadMemory(0x04A40024, 16);
                                }
                            }
                            break;

                        case ReadReportType.BalanceBoardCalibrationA:
                            if (!noError || report.Length < 22)
                                Log("Balance Board calibration part A read failed");
                            else if (_state is BalanceBoard bbA)
                            {
                                bbA.cal0TR = (ushort)((report[6] << 8) | report[7]);
                                bbA.cal0BR = (ushort)((report[8] << 8) | report[9]);
                                bbA.cal0TL = (ushort)((report[10] << 8) | report[11]);
                                bbA.cal0BL = (ushort)((report[12] << 8) | report[13]);
                                bbA.cal17TR = (ushort)((report[14] << 8) | report[15]);
                                bbA.cal17BR = (ushort)((report[16] << 8) | report[17]);
                                bbA.cal17TL = (ushort)((report[18] << 8) | report[19]);
                                bbA.cal17BL = (ushort)((report[20] << 8) | report[21]);
                                bbA.Recalculate();
                                _state = bbA;
                            }
                            _readType = ReadReportType.BalanceBoardCalibrationB;
                            ReadMemory(0x04A40034, 8);
                            break;

                        case ReadReportType.BalanceBoardCalibrationB:
                            if (!noError || report.Length < 14)
                                Log("Balance Board calibration part B read failed");
                            else if (_state is BalanceBoard bbB)
                            {
                                bbB.cal34TR = (ushort)((report[6] << 8) | report[7]);
                                bbB.cal34BR = (ushort)((report[8] << 8) | report[9]);
                                bbB.cal34TL = (ushort)((report[10] << 8) | report[11]);
                                bbB.cal34BL = (ushort)((report[12] << 8) | report[13]);
                                bbB.hasCalibration = bbB.cal17TR > bbB.cal0TR && bbB.cal34TR > bbB.cal17TR;
                                bbB.Recalculate();
                                _state = bbB;
                                Log("Balance Board factory calibration loaded");
                            }
                            _readType = ReadReportType.Unknown;
                            break;

                        case ReadReportType.MotionPlusIdentify:
                            if (!noError || report.Length < 12)
                            {
                                Log("Motion Plus identification read failed");
                                _motionPlusInitializationPending = false;
                                _readType = ReadReportType.Unknown;
                                break;
                            }

                            byte[] motionPlusId = new byte[6];
                            Array.Copy(report, 6, motionPlusId, 0, motionPlusId.Length);

                            bool inactive = motionPlusId[0] == 0x00 &&
                                motionPlusId[1] == 0x00 &&
                                motionPlusId[2] == 0xA6 &&
                                motionPlusId[3] == 0x20 &&
                                motionPlusId[5] == 0x05;

                            bool active = (motionPlusId[0] == 0x00 || motionPlusId[0] == 0x01) &&
                                motionPlusId[1] == 0x00 &&
                                motionPlusId[2] == 0xA4 &&
                                motionPlusId[3] == 0x20 &&
                                motionPlusId[5] == 0x05;

                            if (inactive)
                            {
                                StartMotionPlus(ControllerType.InactiveWiimotePlus);
                            }
                            else if (active)
                            {
                                ControllerType activeType = motionPlusId[4] == 0x05
                                    ? ControllerType.MotionPlusNunchuk
                                    : motionPlusId[4] == 0x07
                                        ? ControllerType.MotionPlusCC
                                        : ControllerType.MotionPlus;
                                _motionPlusActivationType = activeType;
                                _readType = ReadReportType.MotionPlusActiveIdentify;
                                ReadMemory(Constants.REGISTER_EXTENSION_TYPE, 6);
                            }
                            else
                            {
                                Log("Unexpected Motion Plus identification: " +
                                    BitConverter.ToString(motionPlusId));
                                _motionPlusInitializationPending = false;
                                _readType = ReadReportType.Unknown;
                            }
                            break;

                        case ReadReportType.MotionPlusActiveIdentify:
                            if (!noError || report.Length < 12 ||
                                report[8] != 0xA4 || report[9] != 0x20 || report[11] != 0x05)
                            {
                                Log("Active Motion Plus bank unavailable; attempting direct activation");
                                StartMotionPlus(_motionPlusActivationType == ControllerType.MotionPlusNunchuk
                                    ? ControllerType.InactiveMotionPlusNC
                                    : _motionPlusActivationType == ControllerType.MotionPlusCC
                                        ? ControllerType.InactiveMotionPlusCC
                                        : ControllerType.InactiveWiimotePlus);
                                break;
                            }

                            Log("Verified active Motion Plus identifier at A400FA");
                            CompleteMotionPlusInitialization(_motionPlusActivationType);
                            break;

                        case ReadReportType.MotionPlusCalibration:
                            // Allow Motion Plus initialization to settle.
                            if (!noError)
                                Log("Motion Plus calibration read failed; continuing activation");
                            else if (report.Length >= 19)
                            {
                                _factoryCalibration.Gyroscope.FastYawZero = ReadMotionPlusCalibrationValue(report, 6);
                                _factoryCalibration.Gyroscope.FastRollZero = ReadMotionPlusCalibrationValue(report, 8);
                                _factoryCalibration.Gyroscope.FastPitchZero = ReadMotionPlusCalibrationValue(report, 10);
                                _factoryCalibration.Gyroscope.FastYawScale = ReadMotionPlusCalibrationValue(report, 12);
                                _factoryCalibration.Gyroscope.FastRollScale = ReadMotionPlusCalibrationValue(report, 14);
                                _factoryCalibration.Gyroscope.FastPitchScale = ReadMotionPlusCalibrationValue(report, 16);
                                _factoryCalibration.Gyroscope.FastDegreesDiv6 = report[18];
                            }

                            _readType = ReadReportType.MotionPlusCalibrationB;
                            ReadMemory(0x04A60030, 16);
                            break;

                        case ReadReportType.MotionPlusCalibrationB:
                            if (!noError)
                                Log("Motion Plus second calibration read failed; continuing activation");
                            else if (report.Length >= 19)
                            {
                                _factoryCalibration.Gyroscope.SlowYawZero = ReadMotionPlusCalibrationValue(report, 6);
                                _factoryCalibration.Gyroscope.SlowRollZero = ReadMotionPlusCalibrationValue(report, 8);
                                _factoryCalibration.Gyroscope.SlowPitchZero = ReadMotionPlusCalibrationValue(report, 10);
                                _factoryCalibration.Gyroscope.SlowYawScale = ReadMotionPlusCalibrationValue(report, 12);
                                _factoryCalibration.Gyroscope.SlowRollScale = ReadMotionPlusCalibrationValue(report, 14);
                                _factoryCalibration.Gyroscope.SlowPitchScale = ReadMotionPlusCalibrationValue(report, 16);
                                _factoryCalibration.Gyroscope.SlowDegreesDiv6 = report[18];
                                _factoryCalibration.Gyroscope.IsValid =
                                    _factoryCalibration.Gyroscope.FastDegreesDiv6 > 0 &&
                                    _factoryCalibration.Gyroscope.SlowDegreesDiv6 > 0;
                            }

                            _readType = ReadReportType.Unknown;
                            _ackType = AcknowledgementType.MotionPlusInit;
                            WriteToMemory(Constants.REGISTER_MOTIONPLUS_INIT,
                                new byte[] { _motionPlusActivationType == ControllerType.MotionPlusNunchuk ? (byte)0x05 :
                                             _motionPlusActivationType == ControllerType.MotionPlusCC ? (byte)0x07 : (byte)0x04 });
                            break;

                        default:
                            Log("Unrecognized Read Memory report");
                            break;
                    }
                    #endregion
                    break;

                case InputReport.Acknowledge:
                    #region Parse Acknowledgement
                    Log("Output Acknowledged");

                    if (report[4] == 0x03)
                    {
                        Log("Possible Error with Operation");
                        Log(BitConverter.ToString(report));
                        return;
                    }

                    switch (_ackType)
                    {
                        case AcknowledgementType.NA:
                            #region Default Acknowledgement
                            Log("Acknowledgement Report");
                            Log(BitConverter.ToString(report));
                            // Core buttons can be parsed here
                            // 20 BB BB LF 00 00 VV
                            // 20 = Acknowledgement Report
                            // BB BB = Core Buttons
                            // LF = LED Status & Flags
                            //     0x01 = Battery very low
                            //     0x02 = Extension connected
                            //     0x04 = Speaker enabled
                            //     0x08 = IR camera enabled
                            //     0x10 = LED 1
                            //     0x20 = LED 2
                            //     0x40 = LED 3
                            //     0x80 = LED 4
                            // VV = current battery level

                            // Gather Flags
                            _batteryLow    = (report[3] & 0x01) == 1;
                            bool extension = (report[3] & 0x02) == 1;
                            bool speaker   = (report[3] & 0x04) == 1;
                            bool irOn      = (report[3] & 0x08) == 1;
                            
                            // Gather LEDs
                            // TODO: LED Check - we may want this one
                            //_led1 = (report[3] & 0x10) == 1;
                            //_led2 = (report[3] & 0x20) == 1;
                            //_led3 = (report[3] & 0x40) == 1;
                            //_led4 = (report[3] & 0x80) == 1;

                            //if (extension)
                            //{
                            //    _readType = ReadReportType.Extension_A;
                            //    ReadMemory(Constants.REGISTER_EXTENSION_TYPE_2, 1);
                            //}
                            //else if (_currentType != ControllerType.Wiimote)
                            //{
                            //    _currentType = ControllerType.Wiimote;
                            //    _state = new Wiimote();
                            //    _state.Update(report);
                            //
                            //    // Fire event
                            //    ExtensionChange(this, new NintrollerExtensionEventArgs(_currentType));
                            //
                            //    // and set report
                            //    SetReportType(InputReport.BtnsAccIR);
                            //}
                            #endregion
                            break;

                        case AcknowledgementType.MotionPlusEnable:
                            _readType = ReadReportType.MotionPlusCalibration;
                            ReadMemory(0x04A60020, 16);
                            break;

                        case AcknowledgementType.MotionPlusDeactivate:
                            _ackType = AcknowledgementType.MotionPlusStandardInit;
                            WriteToMemory(Constants.REGISTER_EXTENSION_INIT_2, new byte[] { 0x00 });
                            break;

                        case AcknowledgementType.MotionPlusStandardInit:
                            _readType = ReadReportType.MotionPlusIdentify;
                            ReadMemory(Constants.REGISTER_MOTIONPLUS_ID, 6);
                            break;

                        case AcknowledgementType.MotionPlusInit:
                            _ackType = AcknowledgementType.NA;
                            CompleteMotionPlusInitialization(_motionPlusActivationType);
                            break;

                        case AcknowledgementType.IR_Step1:
                            #region IR Step 1
                            byte[] sensitivityBlock1 = null;
                            
                            switch (_irSensitivity)
                            {
                                case IRCamSensitivity.Custom:
                                    sensitivityBlock1 = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x90, 0x00, 0xC0 };
                                    break;

                                case IRCamSensitivity.CustomHigh:
                                    sensitivityBlock1 = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x90, 0x00, 0x41 };
                                    break;

                                case IRCamSensitivity.CustomMax:
                                    sensitivityBlock1 = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00, 0x0C };
                                    break;

                                case IRCamSensitivity.Level1:
                                    sensitivityBlock1 = new byte[] { 0x02, 0x00, 0x00, 0x71, 0x01, 0x00, 0x64, 0x00, 0xFE };
                                    break;
                                    
                                case IRCamSensitivity.Level2:
                                    sensitivityBlock1 = new byte[] { 0x02, 0x00, 0x00, 0x71, 0x01, 0x00, 0x96, 0x00, 0xB4 };
                                    break;

                                case IRCamSensitivity.Level4:
                                    sensitivityBlock1 = new byte[] { 0x02, 0x00, 0x00, 0x71, 0x01, 0x00, 0xc8, 0x00, 0x36 };
                                    break;

                                case IRCamSensitivity.Level5:
                                    sensitivityBlock1 = new byte[] { 0x07, 0x00, 0x00, 0x71, 0x01, 0x00, 0x72, 0x00, 0x20 };
                                    break;

                                case IRCamSensitivity.Level3:
                                default:
                                    sensitivityBlock1 = new byte[] { 0x02, 0x00, 0x00, 0x71, 0x01, 0x00, 0xaa, 0x00, 0x64 };
                                    break;
                            }

                            _ackType = AcknowledgementType.IR_Step2;
                            WriteToMemory(Constants.REGISTER_IR_SENSITIVITY_1, sensitivityBlock1);
                            #endregion
                            break;

                        case AcknowledgementType.IR_Step2:
                            #region IR Step 2
                            byte[] sensitivityBlock2 = null;
                            
                            switch (_irSensitivity)
                            {
                                case IRCamSensitivity.Custom:
                                    sensitivityBlock2 = new byte[] { 0x40, 0x00 };
                                    break;

                                case IRCamSensitivity.CustomHigh:
                                    sensitivityBlock2 = new byte[] { 0x40, 0x00 };
                                    break;

                                case IRCamSensitivity.CustomMax:
                                    sensitivityBlock2 = new byte[] { 0x00, 0x00 };
                                    break;

                                case IRCamSensitivity.Level1:
                                    sensitivityBlock2 = new byte[] { 0xFD, 0x05 };
                                    break;
                                    
                                case IRCamSensitivity.Level2:
                                    sensitivityBlock2 = new byte[] { 0xB3, 0x04 };
                                    break;

                                case IRCamSensitivity.Level4:
                                    sensitivityBlock2 = new byte[] { 0x35, 0x03 };
                                    break;

                                case IRCamSensitivity.Level5:
                                    sensitivityBlock2 = new byte[] { 0x1F, 0x03 };
                                    break;

                                case IRCamSensitivity.Level3:
                                default:
                                    sensitivityBlock2 = new byte[] { 0x63, 0x03 };
                                    break;
                            }

                            _ackType = AcknowledgementType.IR_Step3;
                            WriteToMemory(Constants.REGISTER_IR_SENSITIVITY_2, sensitivityBlock2);
                            #endregion
                            break;

                        case AcknowledgementType.IR_Step3:
                            _ackType = AcknowledgementType.IR_Step4;
                            WriteToMemory(Constants.REGISTER_IR_MODE, new byte[] { (byte)_irMode });
                            break;

                        case AcknowledgementType.IR_Step4:
                            _ackType = AcknowledgementType.IR_Step5;
                            WriteToMemory(Constants.REGISTER_IR, new byte[] { 0x08 });
                            break;

                        case AcknowledgementType.IR_Step5:
                            #region Final IR Step
                            Log("IR Camera Enabled");
                            _ackType = AcknowledgementType.NA;

                            switch (_irMode)
                            {
                                case IRCamMode.Off:
                                    SetReportType(InputReport.BtnsAccExt);
                                    break;

                                case IRCamMode.Basic:
                                    SetReportType(InputReport.BtnsAccIRExt);
                                    break;

                                case IRCamMode.Wide:
                                    SetReportType(InputReport.BtnsAccIR);
                                    break;

                                case IRCamMode.Full:
                                    // not a supported report type right now
                                    SetReportType(InputReport.BtnsIRExt);
                                    break;
                            }
                            #endregion
                            break;

                        default:
                            Log("Unhandled acknowledgement");
                            _ackType = AcknowledgementType.NA;
                            Log(BitConverter.ToString(report));
                            break;
                    }
                    #endregion
                    break;
                #endregion

                #region Data Reports
                case InputReport.BtnsOnly:
                case InputReport.BtnsAcc:
                case InputReport.BtnsExt:
                case InputReport.BtnsAccIR:
                case InputReport.BtnsExtB:
                case InputReport.BtnsAccExt:
                case InputReport.BtnsIRExt:
                case InputReport.BtnsAccIRExt:
                case InputReport.ExtOnly:
                    if (_state != null)
                    {
                        NintrollerStateEventArgs arg;
                        lock (_stateSync)
                        {
                            _state.Update(report);
                            arg = new NintrollerStateEventArgs(_currentType, _state, BatteryLevel);
                        }

                        try
                        {
                            // got an access violation here once
                            //StateUpdate(this, arg);

                            // let's try not including the sender
                            StateUpdate(null, arg);
                        }
                        catch (Exception ex)
                        {
#if DEBUG
                            Debug.WriteLine("State Update Exception: " + ex.Message);
#endif
                        }
                    }
                    break;
                #endregion

                default:
                    Log("Unexpected Report type: " + input.ToString("x"));
                    break;
            }
        }

        private void ParseOtherReport(byte[] report)
        {
            NintrollerStateEventArgs arg;
            lock (_stateSync)
            {
                _state.Update(report);
                arg = new NintrollerStateEventArgs(_currentType, _state, BatteryLevel);
            }
            StateUpdate?.Invoke(null, arg);
        }

        #endregion

        #region General

        internal static float Normalize(int raw, int min, int center, int max)
        {
            if (raw == center) return 0;

            float actual = raw - center;
            float range = 0;

            if (raw > center)
            {
                range = max - center;
            }
            else
            {
                range = center - min;
            }

            if (range <= 0) return 0;

            return actual / range;
        }
        
        internal static float Normalize(int raw, int min, int center, int max, int dead)
        {
            float actual = 0;
            float range = 0;

            if (Math.Abs(center - raw) <= dead)
            {
                return 0f;
            }
            else
            {
                if (raw > center)
                {
                    actual = raw - (center + dead);
                    range = max - (center + dead);
                }
                else if (raw < center)
                {
                    actual = raw - (center - dead);
                    range = (center - dead) - min;
                }
            }

            if (range <= 0)
                return 0f;

            return actual / range;
        }

        internal static float Normalize(int raw, int min, int center, int max, int deadP, int deadN)
        {
            float actual = 0;
            float range = 0;
            
            if (raw - center <= deadP && raw - center >= deadN)
            {
                return 0f;
            }
            else
            {
                if (raw > center)
                {
                    actual = raw - (center + deadP);
                    range = max - (center + deadP);
                }
                else if (raw < center)
                {
                    actual = raw - deadN - center;
                    range = (center + deadN) - min;
                }
            }

            if (range <= 0)
                return 0f;

            return actual / range;
        }

        internal static float Normalize(float raw, float min, float center, float max, float dead)
        {
            float availableRange = 0f;
            float actualValue = 0f;

            if (Math.Abs(center - raw) < dead)
            {
                return 0f;
            }
            else if (raw - center > 0)
            {
                availableRange = max - (center + dead);
                actualValue = raw - (center + dead);

                return (actualValue / availableRange);
            }
            else
            {
                availableRange = center - dead - min;
                actualValue = raw - center;

                return (actualValue / availableRange) - 1f;
            }
        }

        private void EnableIR()
        {
            byte[] buffer = new byte[2];
            
            buffer[0] = (byte)OutputReport.IREnable;
            buffer[1] = (byte)(0x04);
            SendData(buffer);

            buffer[0] = (byte)OutputReport.IREnable2;
            buffer[1] = (byte)(0x04);
            SendData(buffer);

            _ackType = AcknowledgementType.IR_Step1;
            WriteToMemory(Constants.REGISTER_IR, new byte[] { 0x08 });
            // continue other steps in Acknowledgement Reporting
        }

        private void DisableIR()
        {
            byte[] buffer = new byte[2];
            
            buffer[0] = (byte)OutputReport.IREnable;
            buffer[1] = (byte)(0x00);
            SendData(buffer);

            buffer[0] = (byte)OutputReport.IREnable2;
            buffer[1] = (byte)(0x00);
            SendData(buffer);

            // TODO: Check if we need to monitor the acknowledgment report
        }

        private void ResetMotionPlusForInitialization(ControllerType type)
        {
            _motionPlusInitializationPending = true;
            _motionPlusActivationType = type == ControllerType.MotionPlusNunchuk
                ? ControllerType.MotionPlusNunchuk
                : type == ControllerType.MotionPlusCC
                    ? ControllerType.MotionPlusCC
                    : ControllerType.MotionPlus;
            _ackType = AcknowledgementType.MotionPlusDeactivate;
            WriteToMemory(Constants.REGISTER_EXTENSION_INIT_1, new byte[] { 0x55 });
        }

        private void StartMotionPlus(ControllerType type)
        {
            _motionPlusInitializationPending = true;
            _motionPlusActivationType = type == ControllerType.InactiveMotionPlusNC
                ? ControllerType.MotionPlusNunchuk
                : type == ControllerType.InactiveMotionPlusCC
                    ? ControllerType.MotionPlusCC
                    : ControllerType.MotionPlus;
            _ackType = AcknowledgementType.MotionPlusEnable;
            // Enable the Motion Plus extension interface before activation.
            WriteToMemory(Constants.REGISTER_MOTIONPLUS_EXT, new byte[] { 0x55 });
        }

        private void CompleteMotionPlusInitialization(ControllerType type)
        {
            _motionPlusInitializationPending = false;
            _readType = ReadReportType.Unknown;
            _currentType = type == ControllerType.Unknown
                ? ControllerType.MotionPlus
                : type;

            var motionPlus = new WiimotePlus(_calibrations.WiimoteCalibration);
            ApplyFactoryCalibration(ref motionPlus);
            if (_currentType == ControllerType.MotionPlusNunchuk ||
                _currentType == ControllerType.MotionPlusCC)
                motionPlus.SetPassthroughMode(true);

            _state = motionPlus;
            if (!_calibrations.MotionPlusCalibration.CalibrationEmpty)
                _state.SetCalibration(_calibrations.MotionPlusCalibration);

            motionPlus = (WiimotePlus)_state;
            if (_calibrations.MotionPlusCalibration.CalibrationEmpty &&
                _calibrations.MotionPlusCalibration.gyroCalibration.speedMaxX > 0)
                motionPlus.SetCalibration(_calibrations.MotionPlusCalibration.gyroCalibration);
            motionPlus.gyroscope.BeginRestCalibration(60);
            _state = motionPlus;

            ExtensionChange(this, new NintrollerExtensionEventArgs(_currentType));
            SetDefaultReportType();
        }

        private void ApplyFactoryCalibration(ref WiimotePlus motionPlus)
        {
            if (_factoryCalibration.Accelerometer.IsValid)
            {
                motionPlus.SetFactoryAccelerometerCalibration(
                    _factoryCalibration.Accelerometer);
            }
            if (_factoryCalibration.Gyroscope.IsValid)
            {
                motionPlus.gyroscope.SetFactoryGyroscopeCalibration(
                    _factoryCalibration.Gyroscope);
            }
        }

        public void InitializeMotionPlus()
        {
            if (_currentType == ControllerType.Wiimote)
            {
                _motionPlusInitializationPending = true;
                _readType = ReadReportType.MotionPlusIdentify;
                ReadMemory(Constants.REGISTER_MOTIONPLUS_ID, 6);
                return;
            }

            switch (_currentType)
            {
                case ControllerType.InactiveWiimotePlus:
                case ControllerType.InactiveMotionPlus:
                case ControllerType.InactiveMotionPlusB:
                case ControllerType.InactiveMotionPlusNC:
                case ControllerType.InactiveMotionPlusCC:
                    StartMotionPlus(_currentType);
                    break;
                case ControllerType.MotionPlus:
                case ControllerType.MotionPlusNunchuk:
                case ControllerType.MotionPlusCC:
                    ResetMotionPlusForInitialization(_currentType);
                    break;
                default:
                    return;
            }
        }

        public void RezeroMotionPlus()
        {
            lock (_stateSync)
            {
                if (_state is WiimotePlus)
                {
                    WiimotePlus motionPlus = (WiimotePlus)_state;
                    motionPlus.BeginRestCalibration(45);
                    _state = motionPlus;
                }
            }
        }

        /// <summary>
        /// Sets the LEDs to a reversed binary display.
        /// </summary>
        /// <param name="bin">Decimal binary value to use (0 - 15).</param>
        public void SetBinaryLEDs(int bin)
        {
            _led1 = (bin & 0x01) > 0;
            _led2 = (bin & 0x02) > 0;
            _led3 = (bin & 0x04) > 0;
            _led4 = (bin & 0x08) > 0;

            ApplyLEDs();
        }

        /// <summary>
        /// Sets the LEDs to correspond with the player number.
        /// (e.g. 1 = 1st LED &amp; 4 = 4th LED)
        /// </summary>
        /// <param name="num">Player LED to set (0 - 15)</param>
        public void SetPlayerLED(int num)
        {
            // 1st LED
            if (num == 1 || num == 5 || num == 8 || num == 10 || num == 11 || num > 12)
                _led1 = true;
            else
                _led1 = false;

            // 2nd LED
            if (num == 2 || num == 5 || num == 6 || num == 9 || num == 11 || num == 12 || num > 13)
                _led2 = true;
            else
                _led2 = false;

            // 3rd LED
            if (num == 3 || num == 6 || num == 7 || num == 8 || num == 11 || num == 12 || num == 13 || num == 15)
                _led3 = true;
            else
                _led3 = false;

            // 4th LED
            if (num == 4 || num == 7 || num == 9 || num == 10 || num > 11)
                _led4 = true;
            else
                _led4 = false;

            ApplyLEDs();
        }

        /// <summary>
        /// Forces the controller to be read as the provided type.
        /// </summary>
        /// <param name="type">Type to be parsed as. Setting it to Unknown or Partially Inserted clears it.</param>
        public void ForceControllerType(ControllerType type)
        {
            _forceType = type;

            if (_connected)
            {
                GetStatus();
            }
        }

        /// <summary>
        /// Stop reading from the device
        /// </summary>
        public void StopReading()
        {
            StopReading(true);
        }

        private void StopReading(bool waitForRead)
        {
            bool wasConnected;
            lock (_readingObj)
            {
                wasConnected = _connected;
                _reading = false;
                _connected = false;
                _lastBatteryPercent = -1;
            }

            if (wasConnected && _stream != null && _currentType != ControllerType.Other)
            {
                try
                {
                    if (_irMode != IRCamMode.Off)
                    {
                        _irMode = IRCamMode.Off;
                        DisableIR();
                    }

                    _rumbleBit = 0x00;
                    SetReportType(InputReport.BtnsOnly, false);
                }
                catch (Exception ex)
                {
                    Log("Error resetting report type on disconnect: " + ex.Message);
                }
            }

            // Wait for the pending read callback before closing the stream.
            if (_stream != null)
                _stream.Close();

            if (waitForRead)
                _readCompleted.WaitOne(3000);
        }

        #endregion

        #region Calibration

        /// <summary>
        /// Sets the device's calibrations based on a preset.
        /// </summary>
        /// <param name="preset">Preset to be used.</param>
        public void SetCalibration(Calibrations.CalibrationPreset preset)
        {
            if (_state != null)
                _state.SetCalibration(preset);

            if (_calibrations != null)
                _calibrations.SetCalibrations(preset);
        }
        /// <summary>
        /// Sets the device's calibrations based on a string.
        /// </summary>
        /// <param name="calibrationStorageString">Calibration storage string to use.</param>
        public void SetCalibration(string calibrationStorageString)
        {
            _calibrations.SetCalibrations(calibrationStorageString);
            
            // TODO: apply 
        }
        /// <summary>
        /// Sets the controller calibration for the Wiimote
        /// </summary>
        /// <param name="wiimoteCalibration">The Wiimote Struct with the calibration values to use</param>
        public void SetCalibration(Wiimote wiimoteCalibration)
        {
            _calibrations.WiimoteCalibration = wiimoteCalibration;

            if (_state != null && (
                _currentType == ControllerType.Wiimote ||
                _currentType == ControllerType.Nunchuk ||
                _currentType == ControllerType.NunchukB ||
                _currentType == ControllerType.ClassicController ||
                _currentType == ControllerType.ClassicControllerPro ||
                _currentType == ControllerType.Guitar ||
                _currentType == ControllerType.Drums ||
                _currentType == ControllerType.DrawTablet ||
                _currentType == ControllerType.UDrawTablet ||
                _currentType == ControllerType.TurnTable))
            {
                _state.SetCalibration(wiimoteCalibration);
            }
            else if (_state is WiimotePlus)
            {
                lock (_stateSync)
                {
                    if (_state is WiimotePlus)
                    {
                        WiimotePlus mp = (WiimotePlus)_state;
                        mp.SetCalibration((INintrollerState)wiimoteCalibration);
                        _state = mp;
                    }
                }
            }

        }

        public void SetCalibration(GyroCalibration gyroCalibration)
        {
            lock (_stateSync)
            {
                _calibrations.MotionPlusCalibration.SetCalibration(gyroCalibration);

                if (_state is WiimotePlus)
                {
                    WiimotePlus motionPlus = (WiimotePlus)_state;
                    motionPlus.SetCalibration(gyroCalibration);
                    _state = motionPlus;
                }
            }
        }

        public void ResetMotionPlusOrientation()
        {
            ResetMotionPlusOrientation(null);
        }

        public void ResetMotionPlusOrientation(GyroResetMode? mode)
        {
            lock (_stateSync)
            {
                if (_state is WiimotePlus)
                {
                    WiimotePlus motionPlus = (WiimotePlus)_state;
                    if (mode.HasValue)
                        motionPlus.ResetOrientationReference(mode.Value);
                    else
                        motionPlus.ResetOrientationReference();
                    _state = motionPlus;
                }
            }
        }

        public void SetMotionPlusGestureClutchMask(int mask)
        {
            lock (_stateSync)
            {
                if (_state is WiimotePlus)
                {
                    WiimotePlus motionPlus = (WiimotePlus)_state;
                    motionPlus.SetGestureClutchMask(mask);
                    _state = motionPlus;
                }
            }
        }
        /// <summary>
        /// Sets the controller calibration for the Nunchuk
        /// </summary>
        /// <param name="nunchukCalibration">The Nunchuk Struct with the calibration values to use</param>
        public void SetCalibration(Nunchuk nunchukCalibration)
        {
            _calibrations.NunchukCalibration = nunchukCalibration;

            if (_currentType == ControllerType.Nunchuk || _currentType == ControllerType.NunchukB)
            {
                _state.SetCalibration(nunchukCalibration);
            }
        }
        /// <summary>
        /// Sets the controller calibration for the Classic Controller
        /// </summary>
        /// <param name="classicCalibration">The ClassicController Struct with the calibration values to use</param>
        public void SetCalibration(ClassicController classicCalibration)
        {
            _calibrations.ClassicCalibration = classicCalibration;

            if (_currentType == ControllerType.ClassicController)
            {
                _state.SetCalibration(classicCalibration);
            }
        }
        /// <summary>
        /// Sets the controller calibration for the Classic Controller Pro
        /// </summary>
        /// <param name="classicProCalibration">The ClassicControllerPro Struct with the calibration values to use</param>
        public void SetCalibration(ClassicControllerPro classicProCalibration)
        {
            _calibrations.ClassicProCalibration = classicProCalibration;

            if (_currentType == ControllerType.ClassicControllerPro)
            {
                _state.SetCalibration(classicProCalibration);
            }
        }
        /// <summary>
        /// Sets the controller calibration for the Pro Controller
        /// </summary>
        /// <param name="proCalibration">The ProController Struct with the calibration values to use</param>
        public void SetCalibration(ProController proCalibration)
        {
            _calibrations.ProCalibration = proCalibration;

            if (_state != null && _currentType == ControllerType.ProController)
            {
                _state.SetCalibration(proCalibration);
            }
        }
        public void SetCalibration(Guitar gutCalibration)
        {
            _calibrations.GuitarCalibration = gutCalibration;

            if (_state != null && _currentType == ControllerType.Guitar)
            {
                _state.SetCalibration(gutCalibration);
            }
        }

        /// <summary>
        /// Zeroes (tares) the Wii Balance Board using its current raw sensor readings.
        /// </summary>
        public void ZeroBalanceBoard()
        {
            if (_state is BalanceBoard bb)
            {
                bb.Zero();
                _state = bb;
            }
        }

        /// <summary>
        /// Sets the configurable activation regions for the Wii Balance Board.
        /// </summary>
        public void SetBalanceBoardRegions(List<BalanceBoardRegion> regions)
        {
            if (_state is BalanceBoard bb)
            {
                bb.customRegions = regions;
                _state = bb;
            }
        }

        /// <summary>
        /// Sets Balance Board calibration settings (active weight, deadzone, and analog weight output range).
        /// </summary>
        public void SetBalanceBoardCalibration(BalanceBoard cal)
        {
            if (_state is BalanceBoard bb)
            {
                bb.minWeightKg = Math.Max(0f, cal.minWeightKg);
                bb.weightMinKg = Math.Max(0f, cal.weightMinKg);
                bb.weightMaxKg = Math.Max(bb.weightMinKg + 1f, cal.weightMaxKg);
                bb.limitXPos = cal.limitXPos > 0f ? cal.limitXPos : 1f;
                bb.limitXNeg = cal.limitXNeg > 0f ? cal.limitXNeg : 1f;
                bb.limitYPos = cal.limitYPos > 0f ? cal.limitYPos : 1f;
                bb.limitYNeg = cal.limitYNeg > 0f ? cal.limitYNeg : 1f;
                bb.deadXPos = Math.Max(0f, Math.Min(0.5f, cal.deadXPos));
                bb.deadXNeg = Math.Max(0f, Math.Min(0.5f, cal.deadXNeg));
                bb.deadYPos = Math.Max(0f, Math.Min(0.5f, cal.deadYPos));
                bb.deadYNeg = Math.Max(0f, Math.Min(0.5f, cal.deadYNeg));
                bb.antiDeadzone = Math.Max(0f, Math.Min(0.5f, cal.antiDeadzone));
                bb.Recalculate();
                _state = bb;
            }
        }

        /// <summary>
        /// Sets the extension-wide velocity thresholds for Guitar Hero / Band Hero Drums.
        /// </summary>
        public void SetDrumsVelocityThresholds(float medium, float hard)
        {
            if (_state is Drums drm)
            {
                drm.mediumThreshold = Math.Max(0.01f, Math.Min(0.98f, medium));
                drm.hardThreshold = Math.Max(drm.mediumThreshold + 0.01f, Math.Min(1f, hard));
                _state = drm;
            }
        }
        /// <summary>
        /// Sets the calibrations for the GameCube Adapter
        /// </summary>
        /// <param name="gcnCalibration">The GameCubeAdapter Struct with the calibration values to use</param>
        public void SetCalibration(GameCubeAdapter gcnCalibration)
        {
            _calibrations.GameCubeAdapterCalibration = gcnCalibration;

            if (_state != null && _currentType == ControllerType.Other)
            {
                _state.SetCalibration(gcnCalibration);
            }
        }


        #endregion
    }

    #region New Event Args

    /// <summary>
    /// Class for controller state update.
    /// </summary>
    public class NintrollerStateEventArgs : EventArgs
    {
        /// <summary>
        /// The controller type being updated.
        /// </summary>
        public ControllerType controllerType;
        /// <summary>
        /// The controller's updated state.
        /// </summary>
        public INintrollerState state;
        /// <summary>
        /// The controller's last known battery level.
        /// </summary>
        public BatteryStatus batteryLevel;
        /// <summary>
        /// Create the event argument with provided parameters.
        /// </summary>
        /// <param name="type">The controller type.</param>
        /// <param name="newState">The updated controller state.</param>
        /// <param name="battery">The controller's last known battery level.</param>
        public NintrollerStateEventArgs(ControllerType type, INintrollerState newState, BatteryStatus battery)
        {
            controllerType = type;
            state          = newState;
            batteryLevel   = battery;
        }
    }

    /// <summary>
    /// Class for extension change event.
    /// </summary>
    public class NintrollerExtensionEventArgs : EventArgs
    {
        /// <summary>
        /// The updated controller type.
        /// </summary>
        public ControllerType controllerType;

        /// <summary>
        /// Create an instance with the provided new type.
        /// </summary>
        /// <param name="type">The new type of the controller</param>
        public NintrollerExtensionEventArgs(ControllerType type)
        {
            controllerType = type;
        }
    }

    /// <summary>
    /// Class for low battery event.
    /// </summary>
    public class LowBatteryEventArgs : EventArgs
    {
        /// <summary>
        /// The current battery level of the controller.
        /// </summary>
        public BatteryStatus batteryLevel;

        /// <summary>
        /// Create an instance with the changed battery level.
        /// </summary>
        /// <param name="level">Current battery level of the controller.</param>
        public LowBatteryEventArgs(BatteryStatus level)
        {
            batteryLevel = level;
        }
    }

    /// <summary>
    /// Class for battery level change event.
    /// </summary>
    public class BatteryChangeEventArgs : EventArgs
    {
        /// <summary>
        /// The current battery level as a percentage (0-100).
        /// </summary>
        public int percent;

        /// <summary>
        /// Create an instance with the changed battery percentage.
        /// </summary>
        /// <param name="batteryPercent">Current battery percentage.</param>
        public BatteryChangeEventArgs(int batteryPercent)
        {
            percent = batteryPercent;
        }
    }

    /// <summary>
    /// Class for disconnected event.
    /// </summary>
    public class DisconnectedEventArgs : EventArgs
    {
        /// <summary>
        /// Exception thrown if applicable.
        /// </summary>
        public Exception error;

        /// <summary>
        /// Creates instance using provided exception.
        /// </summary>
        /// <param name="err">Exception thrown when disconnect detected.</param>
        public DisconnectedEventArgs(Exception err)
        {
            error = err;
        }
    }

    #endregion

}