using System;
using System.Windows;
using NintrollerLib;

namespace WiinUPro.Windows
{
    /// <summary>
    /// Interaction logic for AccelCalibrationWindow.xaml
    /// </summary>
    public partial class AccelCalibrationWindow : Window
    {
        public event Action<Accelerometer> LiveCalibrationPreviewChanged;

        public bool Apply { get; private set; }
        public Accelerometer Calibration => _calibration;
        public string FileName { get; private set; }

        private Accelerometer _calibration;
        private Accelerometer _defaultCalibration;
        private Accelerometer _latestRaw;
        private bool _hasRaw;
        private bool _isLoadingUI;
        private bool _trackingMinMax;

        public AccelCalibrationWindow(Accelerometer defaultCal, Accelerometer prevCalibration, string title = "Accelerometer Calibration", string filename = "")
        {
            _defaultCalibration = defaultCal;
            bool isEmpty = prevCalibration.minX == 0 && prevCalibration.centerX == 0 && prevCalibration.maxX == 0 &&
                           prevCalibration.minY == 0 && prevCalibration.centerY == 0 && prevCalibration.maxY == 0 &&
                           prevCalibration.minZ == 0 && prevCalibration.centerZ == 0 && prevCalibration.maxZ == 0;
            _calibration = isEmpty ? defaultCal : prevCalibration;
            FileName = filename;

            InitializeComponent();
            Title = title;
            LoadToUI(_calibration);
        }

        public void Update(Accelerometer value)
        {
            _latestRaw = value;
            _hasRaw = true;

            if (_trackingMinMax && value.rawX > 0 && value.rawY > 0 && value.rawZ > 0)
            {
                bool changed = false;
                if (value.rawX < _calibration.minX) { _calibration.minX = value.rawX; changed = true; }
                if (value.rawX > _calibration.maxX) { _calibration.maxX = value.rawX; changed = true; }
                if (value.rawY < _calibration.minY) { _calibration.minY = value.rawY; changed = true; }
                if (value.rawY > _calibration.maxY) { _calibration.maxY = value.rawY; changed = true; }
                if (value.rawZ < _calibration.minZ) { _calibration.minZ = value.rawZ; changed = true; }
                if (value.rawZ > _calibration.maxZ) { _calibration.maxZ = value.rawZ; changed = true; }

                if (changed)
                {
                    _calibration.centerX = (_calibration.minX + _calibration.maxX) / 2;
                    _calibration.centerY = (_calibration.minY + _calibration.maxY) / 2;
                    _calibration.centerZ = (_calibration.minZ + _calibration.maxZ) / 2;
                    LoadToUI(_calibration);
                    LiveCalibrationPreviewChanged?.Invoke(_calibration);
                }
            }

            Accelerometer preview = _calibration;
            preview.rawX = value.rawX;
            preview.rawY = value.rawY;
            preview.rawZ = value.rawZ;
            preview.Normalize();

            gaugeLiveX.Value = preview.X;
            gaugeLiveY.Value = -preview.Y;
            gaugeLiveZ.Value = preview.Z;
            lblLiveX.Text = $"Norm: {preview.X:F2}  |  Raw: {value.rawX}";
            lblLiveY.Text = $"Norm: {preview.Y:F2}  |  Raw: {value.rawY}";
            lblLiveZ.Text = $"Norm: {preview.Z:F2}  |  Raw: {value.rawZ}";
        }

        private void LoadToUI(Accelerometer cal)
        {
            _isLoadingUI = true;
            try
            {
                ResetSliderBounds();

                sliderMinX.Value = ClampByte(cal.minX);
                sliderCenterX.Value = ClampByte(cal.centerX);
                sliderMaxX.Value = ClampByte(cal.maxX);
                sliderDeadX.Value = Math.Max(0, Math.Min(40, cal.deadX));

                sliderMinY.Value = ClampByte(cal.minY);
                sliderCenterY.Value = ClampByte(cal.centerY);
                sliderMaxY.Value = ClampByte(cal.maxY);
                sliderDeadY.Value = Math.Max(0, Math.Min(40, cal.deadY));

                sliderMinZ.Value = ClampByte(cal.minZ);
                sliderCenterZ.Value = ClampByte(cal.centerZ);
                sliderMaxZ.Value = ClampByte(cal.maxZ);
                sliderDeadZ.Value = Math.Max(0, Math.Min(40, cal.deadZ));

                UpdateSliderBounds();
                UpdateAxisLabels();
            }
            finally
            {
                _isLoadingUI = false;
            }
        }

        private void ResetSliderBounds()
        {
            sliderMinX.Minimum = 0; sliderMinX.Maximum = 255;
            sliderCenterX.Minimum = 0; sliderCenterX.Maximum = 255;
            sliderMaxX.Minimum = 0; sliderMaxX.Maximum = 255;
            sliderDeadX.Minimum = 0; sliderDeadX.Maximum = 40;

            sliderMinY.Minimum = 0; sliderMinY.Maximum = 255;
            sliderCenterY.Minimum = 0; sliderCenterY.Maximum = 255;
            sliderMaxY.Minimum = 0; sliderMaxY.Maximum = 255;
            sliderDeadY.Minimum = 0; sliderDeadY.Maximum = 40;

            sliderMinZ.Minimum = 0; sliderMinZ.Maximum = 255;
            sliderCenterZ.Minimum = 0; sliderCenterZ.Maximum = 255;
            sliderMaxZ.Minimum = 0; sliderMaxZ.Maximum = 255;
            sliderDeadZ.Minimum = 0; sliderDeadZ.Maximum = 40;
        }

        private void UpdateSliderBounds()
        {
            UpdateAxisBounds(sliderMinX, sliderCenterX, sliderMaxX, sliderDeadX);
            UpdateAxisBounds(sliderMinY, sliderCenterY, sliderMaxY, sliderDeadY);
            UpdateAxisBounds(sliderMinZ, sliderCenterZ, sliderMaxZ, sliderDeadZ);
        }

        private static void UpdateAxisBounds(System.Windows.Controls.Slider sMin, System.Windows.Controls.Slider sCenter, System.Windows.Controls.Slider sMax, System.Windows.Controls.Slider sDead)
        {
            int min = (int)sMin.Value;
            int center = (int)sCenter.Value;
            int max = (int)sMax.Value;
            int dead = (int)sDead.Value;

            int minMax = Math.Max(0, center - dead - 1);
            int centerMin = Math.Min(255, min + dead + 1);
            int centerMax = Math.Max(centerMin, max - dead - 1);
            int maxMin = Math.Min(255, center + dead + 1);
            int deadMax = Math.Max(0, Math.Min(40, Math.Min(center - min, max - center) - 1));

            sMin.Minimum = 0;
            sMin.Maximum = minMax;
            sCenter.Minimum = centerMin;
            sCenter.Maximum = centerMax;
            sMax.Minimum = maxMin;
            sMax.Maximum = 255;
            sDead.Minimum = 0;
            sDead.Maximum = deadMax;
        }

        private static int ClampByte(int val)
        {
            return Math.Max(0, Math.Min(255, val));
        }

        private void UpdateAxisLabels()
        {
            lblMinX.Text = $"Min: {(int)sliderMinX.Value}";
            lblCenterX.Text = $"Center: {(int)sliderCenterX.Value}";
            lblMaxX.Text = $"Max: {(int)sliderMaxX.Value}";
            lblDeadX.Text = $"Deadzone: {(int)sliderDeadX.Value}";

            lblMinY.Text = $"Min: {(int)sliderMinY.Value}";
            lblCenterY.Text = $"Center: {(int)sliderCenterY.Value}";
            lblMaxY.Text = $"Max: {(int)sliderMaxY.Value}";
            lblDeadY.Text = $"Deadzone: {(int)sliderDeadY.Value}";

            lblMinZ.Text = $"Min: {(int)sliderMinZ.Value}";
            lblCenterZ.Text = $"Center: {(int)sliderCenterZ.Value}";
            lblMaxZ.Text = $"Max: {(int)sliderMaxZ.Value}";
            lblDeadZ.Text = $"Deadzone: {(int)sliderDeadZ.Value}";
        }

        private void ReadFromUI()
        {
            _calibration.minX = (int)sliderMinX.Value;
            _calibration.centerX = (int)sliderCenterX.Value;
            _calibration.maxX = (int)sliderMaxX.Value;
            _calibration.deadX = (int)sliderDeadX.Value;

            _calibration.minY = (int)sliderMinY.Value;
            _calibration.centerY = (int)sliderCenterY.Value;
            _calibration.maxY = (int)sliderMaxY.Value;
            _calibration.deadY = (int)sliderDeadY.Value;

            _calibration.minZ = (int)sliderMinZ.Value;
            _calibration.centerZ = (int)sliderCenterZ.Value;
            _calibration.maxZ = (int)sliderMaxZ.Value;
            _calibration.deadZ = (int)sliderDeadZ.Value;
        }

        private void AxisSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized) return;
            if (_isLoadingUI)
            {
                UpdateAxisLabels();
                return;
            }

            _isLoadingUI = true;
            try
            {
                UpdateSliderBounds();
                UpdateAxisLabels();
            }
            finally
            {
                _isLoadingUI = false;
            }

            ReadFromUI();
            LiveCalibrationPreviewChanged?.Invoke(_calibration);
            if (_hasRaw) Update(_latestRaw);
        }

        private void BtnLevelXY_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasRaw) return;

            _trackingMinMax = false;
            btnTrackMinMax.IsChecked = false;
            _calibration.centerX = _latestRaw.rawX;
            _calibration.centerY = _latestRaw.rawY;
            LoadToUI(_calibration);
            LiveCalibrationPreviewChanged?.Invoke(_calibration);
            Update(_latestRaw);
        }

        private void BtnTrackMinMax_Click(object sender, RoutedEventArgs e)
        {
            _trackingMinMax = btnTrackMinMax.IsChecked ?? false;
            if (_trackingMinMax && _hasRaw && _latestRaw.rawX > 0 && _latestRaw.rawY > 0 && _latestRaw.rawZ > 0)
            {
                _calibration.minX = _calibration.maxX = _latestRaw.rawX;
                _calibration.minY = _calibration.maxY = _latestRaw.rawY;
                _calibration.minZ = _calibration.maxZ = _latestRaw.rawZ;
            }
        }

        private void BtnResetDefaults_Click(object sender, RoutedEventArgs e)
        {
            _trackingMinMax = false;
            btnTrackMinMax.IsChecked = false;
            _calibration.Calibrate(_defaultCalibration);
            LoadToUI(_calibration);
            LiveCalibrationPreviewChanged?.Invoke(_calibration);
            if (_hasRaw) Update(_latestRaw);
        }

        private bool ValidateCalibration()
        {
            ReadFromUI();
            if (_calibration.minX + _calibration.deadX >= _calibration.centerX ||
                _calibration.maxX - _calibration.deadX <= _calibration.centerX ||
                _calibration.minY + _calibration.deadY >= _calibration.centerY ||
                _calibration.maxY - _calibration.deadY <= _calibration.centerY ||
                _calibration.minZ + _calibration.deadZ >= _calibration.centerZ ||
                _calibration.maxZ - _calibration.deadZ <= _calibration.centerZ)
            {
                MessageBox.Show(
                    "For each axis, Center must be strictly between (Min + Deadzone) and (Max - Deadzone).",
                    "Invalid accelerometer calibration",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }
            return true;
        }

        private void BtnAccept_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateCalibration()) return;
            Apply = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateCalibration()) return;

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = string.IsNullOrEmpty(FileName) ? "accel_calibration" : FileName,
                DefaultExt = ".acc",
                Filter = App.ACC_CAL_FILTER
            };

            if (dialog.ShowDialog() == true && App.SaveToFile(dialog.FileName, _calibration))
            {
                FileName = dialog.FileName;
            }
        }

        private void BtnLoad_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                FileName = string.IsNullOrEmpty(FileName) ? "accel_calibration" : FileName,
                DefaultExt = ".acc",
                Filter = App.ACC_CAL_FILTER
            };

            if (dialog.ShowDialog() == true && dialog.CheckFileExists &&
                App.LoadFromFile(dialog.FileName, out Accelerometer loaded))
            {
                _calibration.Calibrate(loaded);
                FileName = dialog.FileName;
                LoadToUI(_calibration);
                LiveCalibrationPreviewChanged?.Invoke(_calibration);
                if (_hasRaw) Update(_latestRaw);
            }
        }
    }
}
