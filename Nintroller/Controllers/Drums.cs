using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace NintrollerLib
{
    public struct Drums : INintrollerState, IWiimoteExtension
    {
        public Wiimote wiimote { get; set; }

        public bool Red, Blue, Green, Yellow, Orange, Pedal;
        public bool Minus, Plus;
        public byte rawVelocity;
        public float velocity;
        public float mediumThreshold;
        public float hardThreshold;
        public Joystick joystick;

        public float EffectiveMediumThreshold { get { return mediumThreshold > 0f ? mediumThreshold : 0.33f; } }
        public float EffectiveHardThreshold { get { return hardThreshold > 0f ? hardThreshold : 0.66f; } }
        public bool IsSoftHit { get { return velocity > 0f && velocity < EffectiveMediumThreshold; } }
        public bool IsMediumHit { get { return velocity >= EffectiveMediumThreshold && velocity < EffectiveHardThreshold; } }
        public bool IsHardHit { get { return velocity >= EffectiveHardThreshold; } }

        public void Update(byte[] data)
        {
            // https://wiibrew.org/wiki/Wiimote/Extension_Controllers/Guitar_Hero_World_Tour_(Wii)_Drums
            // Unencrypted bytes:
            // Byte 0: SX<5:0> (5:0)
            // Byte 1: SY<5:0> (5:0)
            // Byte 2: MIDI Note<6:0> (7:1), Velocity<3> (0)
            // Byte 3: Velocity<6:4> (7:5), Channel<3:0> (4:1), Velocity<2> (0)
            // Byte 4: Velocity<1> (7), B- (4), B+ (2), Velocity<0> (0)
            // Byte 5: O (7), R (6), Y (5), G (4), B (3), Bass (2)
            // Digital pads/buttons are active low.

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

                int vel = ((b3 & 0xE0) >> 1) |
                          ((b2 & 0x01) << 3) |
                          ((b3 & 0x01) << 2) |
                          ((b4 & 0x80) >> 6) |
                          (b4 & 0x01);
                rawVelocity = (byte)(vel & 0x7F);
                velocity = rawVelocity / 127f;

                Minus  = (b4 & 0x10) == 0;
                Plus   = (b4 & 0x04) == 0;

                Orange = (b5 & 0x80) == 0;
                Red    = (b5 & 0x40) == 0;
                Yellow = (b5 & 0x20) == 0;
                Green  = (b5 & 0x10) == 0;
                Blue   = (b5 & 0x08) == 0;
                Pedal  = (b5 & 0x04) == 0;

                joystick.Normalize();
            }

            wiimote = new Wiimote(data, wiimote);
        }

        public float GetValue(string input)
        {
            switch (input)
            {
                case INPUT_NAMES.DRUMS.RED: return Red ? 1 : 0;
                case INPUT_NAMES.DRUMS.RED_SOFT: return Red && IsSoftHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.RED_MED: return Red && IsMediumHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.RED_HARD: return Red && IsHardHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.BLUE: return Blue ? 1 : 0;
                case INPUT_NAMES.DRUMS.BLUE_SOFT: return Blue && IsSoftHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.BLUE_MED: return Blue && IsMediumHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.BLUE_HARD: return Blue && IsHardHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.GREEN: return Green ? 1 : 0;
                case INPUT_NAMES.DRUMS.GREEN_SOFT: return Green && IsSoftHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.GREEN_MED: return Green && IsMediumHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.GREEN_HARD: return Green && IsHardHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.YELLOW: return Yellow ? 1 : 0;
                case INPUT_NAMES.DRUMS.YELLOW_SOFT: return Yellow && IsSoftHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.YELLOW_MED: return Yellow && IsMediumHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.YELLOW_HARD: return Yellow && IsHardHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.ORANGE: return Orange ? 1 : 0;
                case INPUT_NAMES.DRUMS.ORANGE_SOFT: return Orange && IsSoftHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.ORANGE_MED: return Orange && IsMediumHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.ORANGE_HARD: return Orange && IsHardHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.PEDAL: return Pedal ? 1 : 0;
                case INPUT_NAMES.DRUMS.PEDAL_SOFT: return Pedal && IsSoftHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.PEDAL_MED: return Pedal && IsMediumHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.PEDAL_HARD: return Pedal && IsHardHit ? 1 : 0;
                case INPUT_NAMES.DRUMS.MINUS: return Minus ? 1 : 0;
                case INPUT_NAMES.DRUMS.PLUS: return Plus ? 1 : 0;
                case INPUT_NAMES.DRUMS.VELOCITY: return velocity;
                case INPUT_NAMES.DRUMS.JOY_X: return joystick.X;
                case INPUT_NAMES.DRUMS.JOY_Y: return joystick.Y;
                case INPUT_NAMES.DRUMS.UP: return joystick.Y > 0 ? joystick.Y : 0;
                case INPUT_NAMES.DRUMS.DOWN: return joystick.Y < 0 ? -joystick.Y : 0;
                case INPUT_NAMES.DRUMS.LEFT: return joystick.X < 0 ? -joystick.X : 0;
                case INPUT_NAMES.DRUMS.RIGHT: return joystick.X > 0 ? joystick.X : 0;
            }

            return wiimote.GetValue(input);
        }

        public void SetCalibration(Calibrations.CalibrationPreset preset)
        {
            var wm = wiimote;
            wm.SetCalibration(preset);
            wiimote = wm;

            joystick.centerX = 32;
            joystick.minX = 0;
            joystick.maxX = 63;
            joystick.centerY = 32;
            joystick.minY = 0;
            joystick.maxY = 63;

            if (mediumThreshold <= 0f) mediumThreshold = 0.33f;
            if (hardThreshold <= 0f) hardThreshold = 0.66f;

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

            if (from.GetType() == typeof(Drums))
            {
                var other = (Drums)from;
                joystick.Calibrate(other.joystick);
                if (other.mediumThreshold > 0f) mediumThreshold = other.mediumThreshold;
                if (other.hardThreshold > 0f) hardThreshold = other.hardThreshold;
            }
            else if (from.GetType() == typeof(Wiimote))
            {
                var wm = wiimote;
                wm.SetCalibration(from);
                wiimote = wm;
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
                else if (component.StartsWith("vel"))
                {
                    string[] velConfig = component.Split(new char[] { '|' });
                    if (velConfig.Length > 1 && float.TryParse(velConfig[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float med))
                        mediumThreshold = med;
                    if (velConfig.Length > 2 && float.TryParse(velConfig[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hard))
                        hardThreshold = hard;
                }
            }
        }

        public string GetCalibrationString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("-drm");
            sb.Append(":joy");
            sb.Append("|"); sb.Append(joystick.centerX);
            sb.Append("|"); sb.Append(joystick.minX);
            sb.Append("|"); sb.Append(joystick.maxX);
            sb.Append("|"); sb.Append(joystick.deadX);
            sb.Append("|"); sb.Append(joystick.centerY);
            sb.Append("|"); sb.Append(joystick.minY);
            sb.Append("|"); sb.Append(joystick.maxY);
            sb.Append("|"); sb.Append(joystick.deadY);
            sb.Append(":vel");
            sb.Append("|"); sb.Append(EffectiveMediumThreshold.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            sb.Append("|"); sb.Append(EffectiveHardThreshold.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public bool CalibrationEmpty
        {
            get { return joystick.maxX == 0 && joystick.maxY == 0; }
        }

        public IEnumerator<KeyValuePair<string, float>> GetEnumerator()
        {
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.RED, Red ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.RED_SOFT, Red && IsSoftHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.RED_MED, Red && IsMediumHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.RED_HARD, Red && IsHardHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.BLUE, Blue ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.BLUE_SOFT, Blue && IsSoftHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.BLUE_MED, Blue && IsMediumHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.BLUE_HARD, Blue && IsHardHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.GREEN, Green ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.GREEN_SOFT, Green && IsSoftHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.GREEN_MED, Green && IsMediumHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.GREEN_HARD, Green && IsHardHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.YELLOW, Yellow ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.YELLOW_SOFT, Yellow && IsSoftHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.YELLOW_MED, Yellow && IsMediumHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.YELLOW_HARD, Yellow && IsHardHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.ORANGE, Orange ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.ORANGE_SOFT, Orange && IsSoftHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.ORANGE_MED, Orange && IsMediumHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.ORANGE_HARD, Orange && IsHardHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.PEDAL, Pedal ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.PEDAL_SOFT, Pedal && IsSoftHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.PEDAL_MED, Pedal && IsMediumHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.PEDAL_HARD, Pedal && IsHardHit ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.MINUS, Minus ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.PLUS, Plus ? 1 : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.VELOCITY, velocity);

            joystick.Normalize();
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.JOY_X, joystick.X);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.JOY_Y, joystick.Y);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.UP, joystick.Y > 0 ? joystick.Y : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.DOWN, joystick.Y < 0 ? -joystick.Y : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.LEFT, joystick.X < 0 ? -joystick.X : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.DRUMS.RIGHT, joystick.X > 0 ? joystick.X : 0);

            foreach (var wm in wiimote) yield return wm;
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
