namespace NintrollerLib
{
    public struct AccelerometerFactoryCalibration
    {
        public bool IsValid;
        public int CenterX, CenterY, CenterZ;
        public int OneGX, OneGY, OneGZ;
    }

    public struct GyroscopeFactoryCalibration
    {
        public bool IsValid;
        public ushort FastYawZero, FastRollZero, FastPitchZero;
        public ushort FastYawScale, FastRollScale, FastPitchScale;
        public byte FastDegreesDiv6;
        public ushort SlowYawZero, SlowRollZero, SlowPitchZero;
        public ushort SlowYawScale, SlowRollScale, SlowPitchScale;
        public byte SlowDegreesDiv6;
    }

    public struct FactoryCalibration
    {
        public AccelerometerFactoryCalibration Accelerometer;
        public GyroscopeFactoryCalibration Gyroscope;
    }
}
