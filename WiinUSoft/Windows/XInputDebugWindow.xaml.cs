using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;

namespace WiinUSoft
{
    public struct XInputDebugSnapshot
    {
        public bool A, B, X, Y;
        public bool Up, Down, Left, Right;
        public bool LB, RB, LS, RS;
        public bool Start, Back, Guide;

        public float LX, LY, RX, RY;
        public float LT, RT;

        public int RawLX, RawLY, RawRX, RawRY;
        public byte RawLT, RawRT;
    }

    public class XInputDebugRow : INotifyPropertyChanged
    {
        private string value;
        private string raw;
        private bool active;

        public string Name { get; set; }

        public string Value
        {
            get { return value; }
            set
            {
                if (this.value != value)
                {
                    this.value = value;
                    OnPropertyChanged("Value");
                }
            }
        }

        public string Raw
        {
            get { return raw; }
            set
            {
                if (this.raw != value)
                {
                    this.raw = value;
                    OnPropertyChanged("Raw");
                }
            }
        }

        public bool Active
        {
            get { return active; }
            set
            {
                if (this.active != value)
                {
                    this.active = value;
                    OnPropertyChanged("Active");
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            var handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }

    public partial class XInputDebugWindow : Window
    {
        private readonly ObservableCollection<XInputDebugRow> rows = new ObservableCollection<XInputDebugRow>();

        private readonly XInputDebugRow rA, rB, rX, rY;
        private readonly XInputDebugRow rUp, rDown, rLeft, rRight;
        private readonly XInputDebugRow rLB, rRB, rLS, rRS;
        private readonly XInputDebugRow rStart, rBack, rGuide;
        private readonly XInputDebugRow rLT, rRT;
        private readonly XInputDebugRow rLX, rLY, rRX, rRY;

        public XInputDebugWindow(string deviceName)
        {
            InitializeComponent();
            txtDevice.Text = string.IsNullOrWhiteSpace(deviceName)
                ? "Debug Output (Virtual XInput)"
                : "Debug Output - " + deviceName;

            rA     = AddRow("A", "False", "0");
            rB     = AddRow("B", "False", "0");
            rX     = AddRow("X", "False", "0");
            rY     = AddRow("Y", "False", "0");
            rUp    = AddRow("D-Pad Up", "False", "0");
            rDown  = AddRow("D-Pad Down", "False", "0");
            rLeft  = AddRow("D-Pad Left", "False", "0");
            rRight = AddRow("D-Pad Right", "False", "0");
            rLB    = AddRow("LB", "False", "0");
            rRB    = AddRow("RB", "False", "0");
            rLS    = AddRow("LS", "False", "0");
            rRS    = AddRow("RS", "False", "0");
            rStart = AddRow("Start", "False", "0");
            rBack  = AddRow("Back", "False", "0");
            rGuide = AddRow("Guide", "False", "0");
            rLT    = AddRow("LT", "0.00", "0");
            rRT    = AddRow("RT", "0.00", "0");
            rLX    = AddRow("LX", "0.00", "0");
            rLY    = AddRow("LY", "0.00", "0");
            rRX    = AddRow("RX", "0.00", "0");
            rRY    = AddRow("RY", "0.00", "0");

            gridOutputs.ItemsSource = rows;
        }

        private XInputDebugRow AddRow(string name, string value, string raw)
        {
            var row = new XInputDebugRow { Name = name, Value = value, Raw = raw, Active = false };
            rows.Add(row);
            return row;
        }

        public void UpdateSnapshot(XInputDebugSnapshot s)
        {
            SetButton(rA, s.A);
            SetButton(rB, s.B);
            SetButton(rX, s.X);
            SetButton(rY, s.Y);
            SetButton(rUp, s.Up);
            SetButton(rDown, s.Down);
            SetButton(rLeft, s.Left);
            SetButton(rRight, s.Right);
            SetButton(rLB, s.LB);
            SetButton(rRB, s.RB);
            SetButton(rLS, s.LS);
            SetButton(rRS, s.RS);
            SetButton(rStart, s.Start);
            SetButton(rBack, s.Back);
            SetButton(rGuide, s.Guide);

            SetTrigger(rLT, s.LT, s.RawLT);
            SetTrigger(rRT, s.RT, s.RawRT);

            SetAxis(rLX, s.LX, s.RawLX);
            SetAxis(rLY, s.LY, s.RawLY);
            SetAxis(rRX, s.RX, s.RawRX);
            SetAxis(rRY, s.RY, s.RawRY);
        }

        private static void SetButton(XInputDebugRow row, bool pressed)
        {
            row.Value = pressed ? "True" : "False";
            row.Raw = pressed ? "1" : "0";
            row.Active = pressed;
        }

        private static void SetTrigger(XInputDebugRow row, float value, byte raw)
        {
            row.Value = value.ToString("0.00");
            row.Raw = raw.ToString();
            row.Active = raw > 0;
        }

        private static void SetAxis(XInputDebugRow row, float value, int raw)
        {
            row.Value = value.ToString("0.00");
            row.Raw = raw.ToString();
            row.Active = Math.Abs(raw) > 0;
        }
    }
}
