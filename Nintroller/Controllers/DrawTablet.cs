using System;
using System.Collections;
using System.Collections.Generic;

namespace NintrollerLib
{
    public struct DrawTablet : INintrollerState, IWiimoteExtension
    {
        public Wiimote wiimote { get; set; }

        public bool isUDraw;
        public int rawX, rawY;
        public float X, Y;
        public int rawPressure;
        public float pressure;
        public bool Tip, Btn1, Btn2;

        public void Update(byte[] data)
        {
            // Drawsome Tablet (0xFF00A4200013): https://wiibrew.org/wiki/Drawsome_Tablet
            // uDraw GameTablet (0xFF00A4200112): https://wiibrew.org/wiki/UDraw_GameTablet
            // Byte 0: X<7:0>
            // Byte 1: Y<7:0>
            // Byte 2: Y<11:8> (upper nibble), X<11:8> (lower nibble)
            // Byte 3: Pressure<7:0>
            // Byte 4: 0xFF (unused)
            // Byte 5 (Drawsome): 1 1 1 1 1 tip Btn1 Btn2 (active low)
            // Byte 5 (uDraw):    1 1 1 1 1 P8  Btn2 Btn1 (buttons active low, P8 is 9th pressure bit)
            int offset = Utils.GetExtensionOffset((InputReport)data[0]);

            if (offset > 0 && data.Length > offset + 5)
            {
                byte b0 = data[offset];
                byte b1 = data[offset + 1];
                byte b2 = data[offset + 2];
                byte b3 = data[offset + 3];
                byte b5 = data[offset + 5];

                rawX = b0 | ((b2 & 0x0F) << 8);
                rawY = b1 | ((b2 & 0xF0) << 4);

                X = Math.Max(-1f, Math.Min(1f, (rawX - 2048f) / 2047f));
                Y = Math.Max(-1f, Math.Min(1f, (rawY - 2048f) / 2047f));

                if (isUDraw)
                {
                    rawPressure = b3 | ((b5 & 0x04) << 6);
                    pressure = Math.Max(0f, Math.Min(1f, rawPressure / 511f));
                    Btn2 = (b5 & 0x02) == 0;
                    Btn1 = (b5 & 0x01) == 0;
                    Tip = rawPressure > 0;
                }
                else
                {
                    rawPressure = b3;
                    pressure = rawPressure / 255f;
                    Tip = (b5 & 0x04) == 0;
                    Btn1 = (b5 & 0x02) == 0;
                    Btn2 = (b5 & 0x01) == 0;
                }
            }

            wiimote = new Wiimote(data, wiimote);
        }

        public float GetValue(string input)
        {
            switch (input)
            {
                case INPUT_NAMES.DRAW_TABLET.X: return X;
                case INPUT_NAMES.DRAW_TABLET.Y: return Y;
                case INPUT_NAMES.DRAW_TABLET.PRESSURE: return pressure;
                case INPUT_NAMES.DRAW_TABLET.TIP: return Tip ? 1f : 0f;
                case INPUT_NAMES.DRAW_TABLET.BTN1: return Btn1 ? 1f : 0f;
                case INPUT_NAMES.DRAW_TABLET.BTN2: return Btn2 ? 1f : 0f;
            }

            return wiimote.GetValue(input);
        }

        public void SetCalibration(Calibrations.CalibrationPreset preset)
        {
            var wm = wiimote;
            wm.SetCalibration(preset);
            wiimote = wm;
        }

        public void SetCalibration(INintrollerState from)
        {
            if (from.CalibrationEmpty)
                return;

            if (from.GetType() == typeof(Wiimote))
            {
                var wm = wiimote;
                wm.SetCalibration(from);
                wiimote = wm;
            }
        }

        public void SetCalibration(string calibrationString)
        {
        }

        public string GetCalibrationString()
        {
            return string.Empty;
        }

        public bool CalibrationEmpty
        {
            get { return wiimote.CalibrationEmpty; }
        }

        public IEnumerator<KeyValuePair<string, float>> GetEnumerator()
        {
            foreach (var input in wiimote)
                yield return input;

            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRAW_TABLET.X, X);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRAW_TABLET.Y, Y);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRAW_TABLET.PRESSURE, pressure);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRAW_TABLET.TIP, Tip ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRAW_TABLET.BTN1, Btn1 ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRAW_TABLET.BTN2, Btn2 ? 1f : 0f);
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
