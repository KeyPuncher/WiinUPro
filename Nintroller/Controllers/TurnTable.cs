using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace NintrollerLib
{
    public struct TurnTable : INintrollerState, IWiimoteExtension
    {
        public Wiimote wiimote { get; set; }

        public bool LeftGreen, LeftRed, LeftBlue;
        public bool RightGreen, RightRed, RightBlue;
        public bool Euphoria, Minus, Plus;

        public Joystick joystick;

        public int rawLeftPlatter, rawRightPlatter;
        public float leftPlatter, rightPlatter;

        public byte rawCrossfader;
        public float crossfader;

        public byte rawEffectsDial;
        public byte prevEffectsDial;
        public float effectsDial;
        public float effectsDialDelta;

        public void Update(byte[] data)
        {
            // https://wiibrew.org/wiki/Wiimote/Extension_Controllers/DJ_Hero_(Wii)_Turntable
            // Byte 0: RTT<4:3> (7:6), SX<5:0> (5:0)
            // Byte 1: RTT<2:1> (7:6), SY<5:0> (5:0)
            // Byte 2: RTT<0> (7), ED<4:3> (6:5), CS<3:0> (4:1), RTT<5> (0)
            // Byte 3: ED<2:0> (7:5), LTT<4:0> (4:0)
            // Byte 4: LBR (5), B- (4), B+ (2), RBR (1), LTT<5> (0)
            // Byte 5: LBB (7), RBG (5), BE (4), LBG (3), RBB (2)
            // Buttons are active low.

            int offset = Utils.GetExtensionOffset((InputReport)data[0]);

            if (offset > 0 && data.Length > offset + 5)
            {
                byte b0 = data[offset];
                byte b1 = data[offset + 1];
                byte b2 = data[offset + 2];
                byte b3 = data[offset + 3];
                byte b4 = data[offset + 4];
                byte b5 = data[offset + 5];

                joystick.rawX = b0 & 0x3F;
                joystick.rawY = b1 & 0x3F;

                int rtt = ((b2 & 0x01) << 5) | ((b0 & 0xC0) >> 3) | ((b1 & 0xC0) >> 5) | ((b2 & 0x80) >> 7);
                if ((rtt & 0x20) != 0) rtt -= 64;
                rawRightPlatter = rtt;
                rightPlatter = Math.Max(-1f, Math.Min(1f, rtt / 31f));

                int ltt = ((b4 & 0x01) << 5) | (b3 & 0x1F);
                if ((ltt & 0x20) != 0) ltt -= 64;
                rawLeftPlatter = ltt;
                leftPlatter = Math.Max(-1f, Math.Min(1f, ltt / 31f));

                rawCrossfader = (byte)((b2 & 0x1E) >> 1);
                crossfader = (rawCrossfader - 7.5f) / 7.5f;

                byte newDial = (byte)(((b2 & 0x60) >> 2) | ((b3 & 0xE0) >> 5));
                int delta = newDial - prevEffectsDial;
                if (delta > 16) delta -= 32;
                else if (delta < -16) delta += 32;
                prevEffectsDial = rawEffectsDial;
                rawEffectsDial = newDial;
                effectsDial = newDial / 31f;
                effectsDialDelta = Math.Max(-1f, Math.Min(1f, delta / 4f));

                LeftRed    = (b4 & 0x20) == 0;
                Minus      = (b4 & 0x10) == 0;
                Plus       = (b4 & 0x04) == 0;
                RightRed   = (b4 & 0x02) == 0;
                LeftBlue   = (b5 & 0x80) == 0;
                RightGreen = (b5 & 0x20) == 0;
                Euphoria   = (b5 & 0x10) == 0;
                LeftGreen  = (b5 & 0x08) == 0;
                RightBlue  = (b5 & 0x04) == 0;

                joystick.Normalize();
            }

            wiimote = new Wiimote(data, wiimote);
        }

        public float GetValue(string input)
        {
            switch (input)
            {
                case INPUT_NAMES.TURNTABLE.LEFT_GREEN: return LeftGreen ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.LEFT_RED: return LeftRed ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.LEFT_BLUE: return LeftBlue ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.RIGHT_GREEN: return RightGreen ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.RIGHT_RED: return RightRed ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.RIGHT_BLUE: return RightBlue ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.EUPHORIA: return Euphoria ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.MINUS: return Minus ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.PLUS: return Plus ? 1 : 0;
                case INPUT_NAMES.TURNTABLE.LEFT_PLATTER: return leftPlatter;
                case INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CW: return leftPlatter > 0 ? leftPlatter : 0;
                case INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CCW: return leftPlatter < 0 ? -leftPlatter : 0;
                case INPUT_NAMES.TURNTABLE.RIGHT_PLATTER: return rightPlatter;
                case INPUT_NAMES.TURNTABLE.RIGHT_PLATTER_CW: return rightPlatter > 0 ? rightPlatter : 0;
                case INPUT_NAMES.TURNTABLE.RIGHT_PLATTER_CCW: return rightPlatter < 0 ? -rightPlatter : 0;
                case INPUT_NAMES.TURNTABLE.CROSSFADER: return crossfader;
                case INPUT_NAMES.TURNTABLE.CROSSFADER_LEFT: return crossfader < 0 ? -crossfader : 0;
                case INPUT_NAMES.TURNTABLE.CROSSFADER_RIGHT: return crossfader > 0 ? crossfader : 0;
                case INPUT_NAMES.TURNTABLE.EFFECTS_DIAL: return effectsDial;
                case INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CW: return effectsDialDelta > 0 ? effectsDialDelta : 0;
                case INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CCW: return effectsDialDelta < 0 ? -effectsDialDelta : 0;
                case INPUT_NAMES.TURNTABLE.JOY_X: return joystick.X;
                case INPUT_NAMES.TURNTABLE.JOY_Y: return joystick.Y;
                case INPUT_NAMES.TURNTABLE.UP: return joystick.Y > 0 ? joystick.Y : 0;
                case INPUT_NAMES.TURNTABLE.DOWN: return joystick.Y < 0 ? -joystick.Y : 0;
                case INPUT_NAMES.TURNTABLE.LEFT: return joystick.X < 0 ? -joystick.X : 0;
                case INPUT_NAMES.TURNTABLE.RIGHT: return joystick.X > 0 ? joystick.X : 0;
            }

            return wiimote.GetValue(input);
        }

        public void SetCalibration(Calibrations.CalibrationPreset preset)
        {
            wiimote.SetCalibration(preset);

            joystick.centerX = 32;
            joystick.minX = 0;
            joystick.maxX = 63;
            joystick.centerY = 32;
            joystick.minY = 0;
            joystick.maxY = 63;

            switch (preset)
            {
                case Calibrations.CalibrationPreset.Default:
                    joystick.deadX = 2;
                    joystick.deadY = 2;
                    break;
                case Calibrations.CalibrationPreset.Modest:
                    joystick.deadX = 4;
                    joystick.deadY = 4;
                    break;
                case Calibrations.CalibrationPreset.Extra:
                    joystick.deadX = 6;
                    joystick.deadY = 6;
                    break;
                case Calibrations.CalibrationPreset.Minimum:
                    joystick.deadX = 1;
                    joystick.deadY = 1;
                    break;
                case Calibrations.CalibrationPreset.None:
                    joystick.deadX = 0;
                    joystick.deadY = 0;
                    break;
            }
        }

        public void SetCalibration(INintrollerState from)
        {
            if (from.CalibrationEmpty)
                return;

            if (from.GetType() == typeof(TurnTable))
            {
                joystick.Calibrate(((TurnTable)from).joystick);
            }
            else if (from.GetType() == typeof(Wiimote))
            {
                wiimote.SetCalibration(from);
            }
        }

        public void SetCalibration(string calibrationString)
        {
            if (string.IsNullOrEmpty(calibrationString) || !System.Linq.Enumerable.Any(calibrationString, c => c >= '1' && c <= '9'))
                return;

            string[] components = calibrationString.Split(new char[] { ':' });
            foreach (string component in components)
            {
                if (component.StartsWith("joy"))
                {
                    string[] joyConfig = component.Split(new char[] { '|' });
                    for (int j = 1; j < joyConfig.Length; j++)
                    {
                        if (int.TryParse(joyConfig[j], out int value))
                        {
                            switch (j)
                            {
                                case 1: joystick.centerX = value; break;
                                case 2: joystick.minX = value; break;
                                case 3: joystick.maxX = value; break;
                                case 4: joystick.deadX = value; break;
                                case 5: joystick.centerY = value; break;
                                case 6: joystick.minY = value; break;
                                case 7: joystick.maxY = value; break;
                                case 8: joystick.deadY = value; break;
                            }
                        }
                    }
                }
            }
        }

        public string GetCalibrationString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("-tt");
            sb.Append(":joy");
            sb.Append("|"); sb.Append(joystick.centerX);
            sb.Append("|"); sb.Append(joystick.minX);
            sb.Append("|"); sb.Append(joystick.maxX);
            sb.Append("|"); sb.Append(joystick.deadX);
            sb.Append("|"); sb.Append(joystick.centerY);
            sb.Append("|"); sb.Append(joystick.minY);
            sb.Append("|"); sb.Append(joystick.maxY);
            sb.Append("|"); sb.Append(joystick.deadY);
            return sb.ToString();
        }

        public bool CalibrationEmpty
        {
            get { return joystick.maxX == 0 && joystick.maxY == 0; }
        }

        public IEnumerator<KeyValuePair<string, float>> GetEnumerator()
        {
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.LEFT_GREEN, LeftGreen ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.LEFT_RED, LeftRed ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.LEFT_BLUE, LeftBlue ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.RIGHT_GREEN, RightGreen ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.RIGHT_RED, RightRed ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.RIGHT_BLUE, RightBlue ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.EUPHORIA, Euphoria ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.MINUS, Minus ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.PLUS, Plus ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.LEFT_PLATTER, leftPlatter);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CW, leftPlatter > 0 ? leftPlatter : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.LEFT_PLATTER_CCW, leftPlatter < 0 ? -leftPlatter : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.RIGHT_PLATTER, rightPlatter);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.RIGHT_PLATTER_CW, rightPlatter > 0 ? rightPlatter : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.RIGHT_PLATTER_CCW, rightPlatter < 0 ? -rightPlatter : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.CROSSFADER, crossfader);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.CROSSFADER_LEFT, crossfader < 0 ? -crossfader : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.CROSSFADER_RIGHT, crossfader > 0 ? crossfader : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.EFFECTS_DIAL, effectsDial);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CW, effectsDialDelta > 0 ? effectsDialDelta : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.EFFECTS_DIAL_CCW, effectsDialDelta < 0 ? -effectsDialDelta : 0);

            joystick.Normalize();
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.JOY_X, joystick.X);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.JOY_Y, joystick.Y);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.UP, joystick.Y > 0 ? joystick.Y : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.DOWN, joystick.Y < 0 ? -joystick.Y : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.LEFT, joystick.X < 0 ? -joystick.X : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.TURNTABLE.RIGHT, joystick.X > 0 ? joystick.X : 0);

            foreach (var wm in wiimote) yield return wm;
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
