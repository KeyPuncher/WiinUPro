using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NintrollerLib
{
    public enum BalanceBoardRegionShape { Rectangle, Ellipse, Arc }
    public enum BalanceBoardActivationMode { CoG, Weight }

    public class BalanceBoardRegion
    {
        public const float DefaultMinKg = 5f;
        public const float DefaultMaxKg = 30f;

        public string Id { get; set; } = "bbR1";
        public string Label { get; set; } = "Region";
        public string ColorHex { get; set; } = "#FF3497DB";
        public bool Enabled { get; set; } = true;
        public BalanceBoardRegionShape Shape { get; set; } = BalanceBoardRegionShape.Rectangle;
        public int Rotation { get; set; } = 0; // 0=TL, 90=TR, 180=BR, 270=BL (for Arc)
        public BalanceBoardActivationMode Mode { get; set; } = BalanceBoardActivationMode.CoG;
        public float X { get; set; }
        public float Y { get; set; }
        public float Width { get; set; } = 0.6f;
        public float Height { get; set; } = 0.6f;
        public float Threshold { get; set; } = 0.15f;
        public float MinKg { get; set; } = DefaultMinKg;
        public float MaxKg { get; set; } = DefaultMaxKg;

        public bool Contains(float px, float py)
        {
            float hw = Math.Max(0.05f, Width * 0.5f);
            float hh = Math.Max(0.05f, Height * 0.5f);
            float dx = (px - X) / hw;
            float dy = (py - Y) / hh;

            if (Shape == BalanceBoardRegionShape.Rectangle)
                return Math.Abs(dx) <= 1f && Math.Abs(dy) <= 1f;

            // Both Ellipse and Arc use elliptical hit testing around the region center
            return (dx * dx + dy * dy) <= 1f;
        }

        public float GetSensorWeightKg(BalanceBoard bb)
        {
            if (X <= 0f && Y >= 0f) return bb.kgTL;
            if (X > 0f && Y >= 0f) return bb.kgTR;
            if (X <= 0f && Y < 0f) return bb.kgBL;
            return bb.kgBR;
        }

        public float GetValue(BalanceBoard bb)
        {
            if (!Enabled || bb.totalKg < bb.EffectiveMinWeightKg)
                return 0f;

            if (Mode == BalanceBoardActivationMode.CoG)
                return Contains(bb.cogX, bb.cogY) ? 1f : 0f;

            float weight = GetSensorWeightKg(bb);
            float minW = Math.Max(0f, MinKg);
            float maxW = Math.Max(minW + 0.1f, MaxKg);
            if (weight < minW)
                return 0f;
            return Math.Max(0f, Math.Min(1f, (weight - minW) / (maxW - minW)));
        }

        public bool IsActive(BalanceBoard bb)
        {
            if (!Enabled || bb.totalKg < bb.EffectiveMinWeightKg)
                return false;

            if (Mode == BalanceBoardActivationMode.CoG)
                return Contains(bb.cogX, bb.cogY);

            return GetSensorWeightKg(bb) >= Math.Max(0f, MinKg);
        }
    }

    public struct BalanceBoard : INintrollerState
    {
        public ushort rawTR, rawBR, rawTL, rawBL;
        public ushort zeroTR, zeroBR, zeroTL, zeroBL;
        public ushort cal0TR, cal0BR, cal0TL, cal0BL;
        public ushort cal17TR, cal17BR, cal17TL, cal17BL;
        public ushort cal34TR, cal34BR, cal34TL, cal34BL;

        public float kgTR, kgBR, kgTL, kgBL;
        public float totalKg, totalLbs;
        public float rawCogX, rawCogY;
        public float cogX, cogY;
        public float minWeightKg;
        public float regionThreshold;
        public float weightMinKg;
        public float weightMaxKg;
        public float balanceDeadzone;
        public float limitXPos, limitXNeg, limitYPos, limitYNeg;
        public float deadXPos, deadXNeg, deadYPos, deadYNeg;
        public float antiDeadzone;
        public bool hasCalibration;
        public List<BalanceBoardRegion> customRegions;

        private bool _zeroed;

        public static List<BalanceBoardRegion> GetDefaultRegions()
        {
            return new List<BalanceBoardRegion>
            {
                new BalanceBoardRegion { Id = INPUT_NAMES.BALANCE_BOARD.CORNER_TL, Label = "Top Left", ColorHex = "#FF3497DB", Enabled = true, Shape = BalanceBoardRegionShape.Arc, Rotation = 0, Mode = BalanceBoardActivationMode.Weight, X = -0.6f, Y = 0.6f, Width = 0.8f, Height = 0.8f, Threshold = 0.15f, MinKg = BalanceBoardRegion.DefaultMinKg, MaxKg = BalanceBoardRegion.DefaultMaxKg },
                new BalanceBoardRegion { Id = INPUT_NAMES.BALANCE_BOARD.CORNER_TR, Label = "Top Right", ColorHex = "#FF2FCC71", Enabled = true, Shape = BalanceBoardRegionShape.Arc, Rotation = 90, Mode = BalanceBoardActivationMode.Weight, X = 0.6f, Y = 0.6f, Width = 0.8f, Height = 0.8f, Threshold = 0.15f, MinKg = BalanceBoardRegion.DefaultMinKg, MaxKg = BalanceBoardRegion.DefaultMaxKg },
                new BalanceBoardRegion { Id = INPUT_NAMES.BALANCE_BOARD.CORNER_BL, Label = "Bottom Left", ColorHex = "#FFE67F23", Enabled = true, Shape = BalanceBoardRegionShape.Arc, Rotation = 270, Mode = BalanceBoardActivationMode.Weight, X = -0.6f, Y = -0.6f, Width = 0.8f, Height = 0.8f, Threshold = 0.15f, MinKg = BalanceBoardRegion.DefaultMinKg, MaxKg = BalanceBoardRegion.DefaultMaxKg },
                new BalanceBoardRegion { Id = INPUT_NAMES.BALANCE_BOARD.CORNER_BR, Label = "Bottom Right", ColorHex = "#FFF1C40F", Enabled = true, Shape = BalanceBoardRegionShape.Arc, Rotation = 180, Mode = BalanceBoardActivationMode.Weight, X = 0.6f, Y = -0.6f, Width = 0.8f, Height = 0.8f, Threshold = 0.15f, MinKg = BalanceBoardRegion.DefaultMinKg, MaxKg = BalanceBoardRegion.DefaultMaxKg }
            };
        }

        public float EffectiveMinWeightKg { get { return minWeightKg > 0f ? minWeightKg : 1.0f; } }
        public float EffectiveRegionThreshold { get { return regionThreshold > 0f ? regionThreshold : 0.15f; } }
        public float EffectiveWeightMinKg { get { return weightMinKg >= 0f ? weightMinKg : 0f; } }
        public float EffectiveWeightMaxKg { get { return weightMaxKg > EffectiveWeightMinKg ? weightMaxKg : Math.Max(EffectiveWeightMinKg + 1f, 150f); } }
        public float EffectiveBalanceDeadzone { get { return Math.Max(0f, Math.Min(0.5f, balanceDeadzone)); } }
        public float EffectiveLimitXPos { get { return limitXPos > 0f ? limitXPos : 1f; } }
        public float EffectiveLimitXNeg { get { return limitXNeg > 0f ? limitXNeg : 1f; } }
        public float EffectiveLimitYPos { get { return limitYPos > 0f ? limitYPos : 1f; } }
        public float EffectiveLimitYNeg { get { return limitYNeg > 0f ? limitYNeg : 1f; } }
        public float EffectiveDeadXPos { get { return deadXPos > 0f ? deadXPos : EffectiveBalanceDeadzone; } }
        public float EffectiveDeadXNeg { get { return deadXNeg > 0f ? deadXNeg : EffectiveBalanceDeadzone; } }
        public float EffectiveDeadYPos { get { return deadYPos > 0f ? deadYPos : EffectiveBalanceDeadzone; } }
        public float EffectiveDeadYNeg { get { return deadYNeg > 0f ? deadYNeg : EffectiveBalanceDeadzone; } }
        public float EffectiveAntiDeadzone { get { return Math.Max(0f, Math.Min(0.5f, antiDeadzone)); } }

        public static float ApplyAxisCalibration(float raw, float deadNeg, float deadPos, float limitNeg, float limitPos, float antiDz)
        {
            float val;
            if (raw >= 0f)
            {
                if (raw <= deadPos) return 0f;
                float span = Math.Max(0.01f, limitPos - deadPos);
                val = Math.Min(1f, (raw - deadPos) / span);
            }
            else
            {
                if (-raw <= deadNeg) return 0f;
                float span = Math.Max(0.01f, limitNeg - deadNeg);
                val = Math.Max(-1f, (raw + deadNeg) / span);
            }

            if (val != 0f && antiDz > 0f)
            {
                float range = 1f - antiDz;
                val = val * range + antiDz * Math.Sign(val);
            }

            return val;
        }

        public float WeightOutput
        {
            get
            {
                if (totalKg < EffectiveMinWeightKg) return 0f;
                float minW = EffectiveWeightMinKg;
                float maxW = EffectiveWeightMaxKg;
                if (totalKg <= minW) return 0f;
                return Math.Max(0f, Math.Min(1f, (totalKg - minW) / (maxW - minW)));
            }
        }

        public bool RegionTL { get { return totalKg >= EffectiveMinWeightKg && kgTL >= BalanceBoardRegion.DefaultMinKg; } }
        public bool RegionTR { get { return totalKg >= EffectiveMinWeightKg && kgTR >= BalanceBoardRegion.DefaultMinKg; } }
        public bool RegionBL { get { return totalKg >= EffectiveMinWeightKg && kgBL >= BalanceBoardRegion.DefaultMinKg; } }
        public bool RegionBR { get { return totalKg >= EffectiveMinWeightKg && kgBR >= BalanceBoardRegion.DefaultMinKg; } }

        public bool SideLeft { get { return totalKg >= EffectiveMinWeightKg && cogX < -EffectiveRegionThreshold; } }
        public bool SideRight { get { return totalKg >= EffectiveMinWeightKg && cogX > EffectiveRegionThreshold; } }
        public bool SideTop { get { return totalKg >= EffectiveMinWeightKg && cogY > EffectiveRegionThreshold; } }
        public bool SideBottom { get { return totalKg >= EffectiveMinWeightKg && cogY < -EffectiveRegionThreshold; } }

        public void Zero()
        {
            zeroTR = rawTR;
            zeroBR = rawBR;
            zeroTL = rawTL;
            zeroBL = rawBL;
            _zeroed = true;
            Recalculate();
        }

        public void Update(byte[] data)
        {
            // Wii Balance Board extension payload (8 bytes, big-endian uint16 per corner):
            // Bytes 0-1: Top Right, 2-3: Bottom Right, 4-5: Top Left, 6-7: Bottom Left
            int offset = Utils.GetExtensionOffset((InputReport)data[0]);
            if (offset > 0 && data.Length >= offset + 8)
            {
                rawTR = (ushort)((data[offset] << 8) | data[offset + 1]);
                rawBR = (ushort)((data[offset + 2] << 8) | data[offset + 3]);
                rawTL = (ushort)((data[offset + 4] << 8) | data[offset + 5]);
                rawBL = (ushort)((data[offset + 6] << 8) | data[offset + 7]);

                if (_zeroed)
                {
                    Recalculate();
                }
                else
                {
                    Zero();
                }
            }
        }

        public void Recalculate()
        {
            ushort zTR = zeroTR > 0 ? zeroTR : cal0TR;
            ushort zBR = zeroBR > 0 ? zeroBR : cal0BR;
            ushort zTL = zeroTL > 0 ? zeroTL : cal0TL;
            ushort zBL = zeroBL > 0 ? zeroBL : cal0BL;

            kgTR = RawToKg(rawTR, zTR, cal0TR, cal17TR, cal34TR);
            kgBR = RawToKg(rawBR, zBR, cal0BR, cal17BR, cal34BR);
            kgTL = RawToKg(rawTL, zTL, cal0TL, cal17TL, cal34TL);
            kgBL = RawToKg(rawBL, zBL, cal0BL, cal17BL, cal34BL);

            totalKg = kgTR + kgBR + kgTL + kgBL;
            totalLbs = totalKg * 2.2046226f;

            if (totalKg >= EffectiveMinWeightKg)
            {
                float left = kgTL + kgBL;
                float right = kgTR + kgBR;
                float top = kgTL + kgTR;
                float bottom = kgBL + kgBR;

                rawCogX = Math.Max(-1f, Math.Min(1f, (right - left) / totalKg));
                rawCogY = Math.Max(-1f, Math.Min(1f, (top - bottom) / totalKg));
                float anti = EffectiveAntiDeadzone;
                cogX = ApplyAxisCalibration(rawCogX, EffectiveDeadXNeg, EffectiveDeadXPos, EffectiveLimitXNeg, EffectiveLimitXPos, anti);
                cogY = ApplyAxisCalibration(rawCogY, EffectiveDeadYNeg, EffectiveDeadYPos, EffectiveLimitYNeg, EffectiveLimitYPos, anti);
            }
            else
            {
                rawCogX = 0f;
                rawCogY = 0f;
                cogX = 0f;
                cogY = 0f;
            }
        }

        private static float RawToKg(ushort raw, ushort zero, ushort c0, ushort c17, ushort c34)
        {
            int delta = raw - zero;
            if (delta <= 0)
                return 0f;

            if (c17 > c0 && c34 > c17)
            {
                int span1 = c17 - c0;
                int span2 = c34 - c17;
                if (delta <= span1)
                    return 17f * delta / span1;
                return 17f + 17f * (delta - span1) / span2;
            }

            // Fallback linear estimate (~100 raw counts per kg on typical boards)
            return delta / 100f;
        }

        public float GetValue(string input)
        {
            switch (input)
            {
                case INPUT_NAMES.BALANCE_BOARD.COG_X: return cogX;
                case INPUT_NAMES.BALANCE_BOARD.COG_Y: return cogY;
                case INPUT_NAMES.BALANCE_BOARD.WEIGHT_KG: return WeightOutput;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_TL: return RegionTL ? 1f : 0f;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_TR: return RegionTR ? 1f : 0f;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_BL: return RegionBL ? 1f : 0f;
                case INPUT_NAMES.BALANCE_BOARD.CORNER_BR: return RegionBR ? 1f : 0f;
                case INPUT_NAMES.BALANCE_BOARD.LEFT: return SideLeft ? 1f : 0f;
                case INPUT_NAMES.BALANCE_BOARD.RIGHT: return SideRight ? 1f : 0f;
                case INPUT_NAMES.BALANCE_BOARD.TOP: return SideTop ? 1f : 0f;
                case INPUT_NAMES.BALANCE_BOARD.BOTTOM: return SideBottom ? 1f : 0f;
            }

            if (customRegions != null)
            {
                foreach (var r in customRegions)
                {
                    if (r.Id == input)
                        return r.GetValue(this);
                }
            }

            return 0f;
        }

        public void SetCalibration(Calibrations.CalibrationPreset preset)
        {
            if (minWeightKg <= 0f) minWeightKg = 1.0f;
            switch (preset)
            {
                case Calibrations.CalibrationPreset.Default:
                    regionThreshold = 0.15f;
                    break;
                case Calibrations.CalibrationPreset.Modest:
                    regionThreshold = 0.25f;
                    break;
                case Calibrations.CalibrationPreset.Extra:
                    regionThreshold = 0.35f;
                    break;
                case Calibrations.CalibrationPreset.Minimum:
                    regionThreshold = 0.08f;
                    break;
                case Calibrations.CalibrationPreset.None:
                    regionThreshold = 0.02f;
                    break;
            }
        }

        public void SetCalibration(INintrollerState from)
        {
            if (from is BalanceBoard other)
            {
                if (other.hasCalibration)
                {
                    cal0TR = other.cal0TR; cal0BR = other.cal0BR; cal0TL = other.cal0TL; cal0BL = other.cal0BL;
                    cal17TR = other.cal17TR; cal17BR = other.cal17BR; cal17TL = other.cal17TL; cal17BL = other.cal17BL;
                    cal34TR = other.cal34TR; cal34BR = other.cal34BR; cal34TL = other.cal34TL; cal34BL = other.cal34BL;
                    hasCalibration = true;
                }
                if (other.zeroTR > 0 || other.zeroBR > 0 || other.zeroTL > 0 || other.zeroBL > 0)
                {
                    zeroTR = other.zeroTR; zeroBR = other.zeroBR; zeroTL = other.zeroTL; zeroBL = other.zeroBL;
                }
                if (other.minWeightKg > 0f) minWeightKg = other.minWeightKg;
                if (other.regionThreshold > 0f) regionThreshold = other.regionThreshold;
                weightMinKg = other.weightMinKg;
                if (other.weightMaxKg > 0f) weightMaxKg = other.weightMaxKg;
                balanceDeadzone = other.balanceDeadzone;
                if (other.limitXPos > 0f) limitXPos = other.limitXPos;
                if (other.limitXNeg > 0f) limitXNeg = other.limitXNeg;
                if (other.limitYPos > 0f) limitYPos = other.limitYPos;
                if (other.limitYNeg > 0f) limitYNeg = other.limitYNeg;
                deadXPos = other.deadXPos;
                deadXNeg = other.deadXNeg;
                deadYPos = other.deadYPos;
                deadYNeg = other.deadYNeg;
                antiDeadzone = other.antiDeadzone;
            }
        }

        public void SetCalibration(string calibrationString)
        {
            if (string.IsNullOrEmpty(calibrationString))
                return;

            string[] parts = calibrationString.Split(':');
            foreach (string part in parts)
            {
                if (part.StartsWith("bb|"))
                {
                    string[] vals = part.Split('|');
                    if (vals.Length >= 3)
                    {
                        if (float.TryParse(vals[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float minW))
                            minWeightKg = minW;
                        if (float.TryParse(vals[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float regT))
                            regionThreshold = regT;
                    }
                    if (vals.Length >= 6)
                    {
                        if (float.TryParse(vals[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float wMin))
                            weightMinKg = wMin;
                        if (float.TryParse(vals[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float wMax))
                            weightMaxKg = wMax;
                        if (float.TryParse(vals[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float dz))
                            balanceDeadzone = dz;
                    }
                }
            }
        }

        public string GetCalibrationString()
        {
            var sb = new StringBuilder();
            sb.Append("bb|");
            sb.Append(EffectiveMinWeightKg.ToString("0.###", CultureInfo.InvariantCulture));
            sb.Append("|");
            sb.Append(EffectiveRegionThreshold.ToString("0.###", CultureInfo.InvariantCulture));
            sb.Append("|");
            sb.Append(EffectiveWeightMinKg.ToString("0.###", CultureInfo.InvariantCulture));
            sb.Append("|");
            sb.Append(EffectiveWeightMaxKg.ToString("0.###", CultureInfo.InvariantCulture));
            sb.Append("|");
            sb.Append(EffectiveBalanceDeadzone.ToString("0.###", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public bool CalibrationEmpty
        {
            get { return false; }
        }

        public IEnumerator<KeyValuePair<string, float>> GetEnumerator()
        {
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.COG_X, cogX);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.COG_Y, cogY);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.WEIGHT_KG, WeightOutput);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.CORNER_TL, RegionTL ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.CORNER_TR, RegionTR ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.CORNER_BL, RegionBL ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.CORNER_BR, RegionBR ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.LEFT, SideLeft ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.RIGHT, SideRight ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.TOP, SideTop ? 1f : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.BALANCE_BOARD.BOTTOM, SideBottom ? 1f : 0f);

            if (customRegions != null)
            {
                foreach (var r in customRegions)
                {
                    if (r.Id != INPUT_NAMES.BALANCE_BOARD.CORNER_TL &&
                        r.Id != INPUT_NAMES.BALANCE_BOARD.CORNER_TR &&
                        r.Id != INPUT_NAMES.BALANCE_BOARD.CORNER_BL &&
                        r.Id != INPUT_NAMES.BALANCE_BOARD.CORNER_BR)
                    {
                        yield return new KeyValuePair<string, float>(r.Id, r.GetValue(this));
                    }
                }
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
