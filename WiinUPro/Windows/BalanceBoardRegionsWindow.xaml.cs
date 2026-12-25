using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using NintrollerLib;
using Path = System.Windows.Shapes.Path;
using IOPath = System.IO.Path;

namespace WiinUPro.Windows
{
    public partial class BalanceBoardRegionsWindow : Window
    {
        public class SavedLayout
        {
            public string Name { get; set; }
            public string FilePath { get; set; }
        }

        private const double BoardW = 580, BoardH = 340, MinSize = 30;

        private static readonly string LayoutDir = IOPath.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WiinUPro", "BalanceLayouts");

        public bool Apply { get; private set; }
        public List<BalanceBoardRegion> Regions { get { return _regions.ToList(); } }
        public BalanceBoard Calibration
        {
            get
            {
                return new BalanceBoard
                {
                    minWeightKg = numMinActive.Value,
                    weightMinKg = numWeightMin.Value,
                    weightMaxKg = Math.Max(numWeightMin.Value + 1, numWeightMax.Value),
                    limitXPos = limitXPos.Value / 100f,
                    limitXNeg = limitXNeg.Value / 100f,
                    limitYPos = limitYPos.Value / 100f,
                    limitYNeg = limitYNeg.Value / 100f,
                    deadXPos = deadXPos.Value / 100f,
                    deadXNeg = deadXNeg.Value / 100f,
                    deadYPos = deadYPos.Value / 100f,
                    deadYNeg = deadYNeg.Value / 100f,
                    antiDeadzone = (float)(sliderAntiDead.Value / 100.0)
                };
            }
        }
        public event Action OnZeroRequested;

        private ObservableCollection<BalanceBoardRegion> _regions;
        private readonly int _backgroundCount;
        private bool _syncing;

        // Drag state
        private BalanceBoardRegion _dragging;
        private bool _resizing;
        private Point _anchor;      // resizing: the fixed corner. moving: mouse offset from center

        private BalanceBoardRegion Selected { get { return lstRegions.SelectedItem as BalanceBoardRegion; } }

        public BalanceBoardRegionsWindow(List<BalanceBoardRegion> current, BalanceBoard? initialBoard = null)
        {
            InitializeComponent();
            cboShape.ItemsSource = Enum.GetValues(typeof(BalanceBoardRegionShape));
            _backgroundCount = boardCanvas.Children.Count;

            if (initialBoard.HasValue)
            {
                var bb = initialBoard.Value;
                numMinActive.Value = (int)Math.Round(bb.EffectiveMinWeightKg);
                numWeightMin.Value = (int)Math.Round(bb.EffectiveWeightMinKg);
                numWeightMax.Value = (int)Math.Round(bb.EffectiveWeightMaxKg);
                limitXPos.Value = (int)Math.Round(bb.EffectiveLimitXPos * 100f);
                limitXNeg.Value = (int)Math.Round(bb.EffectiveLimitXNeg * 100f);
                limitYPos.Value = (int)Math.Round(bb.EffectiveLimitYPos * 100f);
                limitYNeg.Value = (int)Math.Round(bb.EffectiveLimitYNeg * 100f);
                deadXPos.Value = (int)Math.Round(bb.EffectiveDeadXPos * 100f);
                deadXNeg.Value = (int)Math.Round(bb.EffectiveDeadXNeg * 100f);
                deadYPos.Value = (int)Math.Round(bb.EffectiveDeadYPos * 100f);
                deadYNeg.Value = (int)Math.Round(bb.EffectiveDeadYNeg * 100f);
                sliderAntiDead.Value = Math.Round(bb.EffectiveAntiDeadzone * 100f);
            }
            UpdateCalMarks();
            UpdateCalOverlayShapes();

            var source = (current != null && current.Count > 0) ? current : BalanceBoard.GetDefaultRegions();
            _regions = new ObservableCollection<BalanceBoardRegion>(source.Select(CloneRegion));
            lstRegions.ItemsSource = _regions;

            _regions.CollectionChanged += (s, e) => Draw();
            lstRegions.SelectionChanged += (s, e) => SyncSelection();
            cboShape.SelectionChanged += (s, e) => QueueDraw();
            lstColors.SelectionChanged += (s, e) => { QueueDraw(); Dispatcher.BeginInvoke(new Action(() => lstRegions.Items.Refresh())); };
            chkBalance.Checked += BalanceChanged;
            chkBalance.Unchecked += BalanceChanged;
            btnDuplicate.Click += BtnDuplicate_Click;
            btnRotate.Click += (s, e) =>
            {
                if (Selected == null) return;
                Selected.Rotation = (Selected.Rotation + 90) % 360;
                Draw();
            };
            lstBuiltIn.SelectionChanged += BuiltIn_SelectionChanged;
            lstMyLayouts.SelectionChanged += MyLayouts_SelectionChanged;
            lstMyLayouts.AddHandler(Button.ClickEvent, new RoutedEventHandler(DeleteLayout_Click));
            AddHandler(LostFocusEvent, new RoutedEventHandler(NameBox_LostFocus));

            boardCanvas.MouseLeftButtonDown += Board_MouseDown;
            boardCanvas.MouseMove += Board_MouseMove;
            boardCanvas.MouseLeftButtonUp += (s, e) => boardCanvas.ReleaseMouseCapture();
            boardCanvas.LostMouseCapture += (s, e) => _dragging = null;

            RefreshLayouts();
            lstRegions.SelectedIndex = 0;
            Draw();
        }

        public void UpdateLiveBoard(BalanceBoard bb)
        {
            // Regions tab dot uses the board's current calibrated balance
            double dotX = (bb.cogX + 1.0) / 2.0 * BoardW - 11.0;
            double dotY = (1.0 - bb.cogY) / 2.0 * BoardH - 11.0;
            Canvas.SetLeft(liveBalanceDot, Clamp(dotX, 0, BoardW - 22));
            Canvas.SetTop(liveBalanceDot, Clamp(dotY, 0, BoardH - 22));

            if (Selected != null && Selected.Mode == BalanceBoardActivationMode.Weight)
            {
                float kg = Selected.GetSensorWeightKg(bb);
                lblNow.Text = $"Now: {kg:0.0} kg";
                rawFill.Width = Clamp(kg / 150.0 * 260.0, 0, 260);
                outputFill.Width = Clamp(Selected.GetValue(bb) * 260.0, 0, 260);
            }
            else
            {
                lblNow.Text = $"Now: {bb.totalKg:0.0} kg";
                rawFill.Width = Clamp(bb.totalKg / 150.0 * 260.0, 0, 260);
                outputFill.Width = 0;
            }

            // Calibration tab live preview: red = actual raw, green = calibrated output
            float rawX = 0f, rawY = 0f, outX = 0f, outY = 0f;
            if (bb.totalKg >= numMinActive.Value && bb.totalKg > 0f)
            {
                rawX = bb.rawCogX;
                rawY = bb.rawCogY;
                float anti = (float)(sliderAntiDead.Value / 100.0);
                outX = BalanceBoard.ApplyAxisCalibration(rawX, deadXNeg.Value / 100f, deadXPos.Value / 100f, limitXNeg.Value / 100f, limitXPos.Value / 100f, anti);
                outY = BalanceBoard.ApplyAxisCalibration(rawY, deadYNeg.Value / 100f, deadYPos.Value / 100f, limitYNeg.Value / 100f, limitYPos.Value / 100f, anti);
            }

            Canvas.SetLeft(calRawDot, Clamp(500 + rawX * 500 - 9, 0, 982));
            Canvas.SetTop(calRawDot, Clamp(500 - rawY * 500 - 9, 0, 982));
            Canvas.SetLeft(calOutDot, Clamp(500 + outX * 500 - 14, 0, 972));
            Canvas.SetTop(calOutDot, Clamp(500 - outY * 500 - 14, 0, 972));
            lblCalOut.Text = $"Output: X {Math.Round(outX * 100)}%  Y {Math.Round(outY * 100)}%";

            lblCalWeight.Text = $"Weight: {bb.totalKg:0.0} kg / {bb.totalLbs:0.0} lbs";
            lblCalNow.Text = $"Now: {bb.totalKg:0.0} kg";
            calRawFill.Width = Clamp(bb.totalKg / 150.0 * 300.0, 0, 300);

            float wMin = numWeightMin.Value;
            float wMax = Math.Max(wMin + 1f, numWeightMax.Value);
            float wOut = bb.totalKg < numMinActive.Value ? 0f : (float)Clamp((bb.totalKg - wMin) / (wMax - wMin), 0, 1);
            calOutputFill.Width = wOut * 300.0;
        }

        private void CalSetting_Changed(int value)
        {
            UpdateCalMarks();
            UpdateCalOverlayShapes();
        }

        private void AntiDead_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (lblAntiDead != null)
                lblAntiDead.Text = $"{Math.Round(sliderAntiDead.Value)} %";
            UpdateCalOverlayShapes();
        }

        private void UpdateCalOverlayShapes()
        {
            if (calLimitBox == null || calDeadBox == null || calAntiCircle == null || sliderAntiDead == null) return;
            if (limitXPos == null || limitXNeg == null || limitYPos == null || limitYNeg == null) return;
            if (deadXPos == null || deadXNeg == null || deadYPos == null || deadYNeg == null) return;

            double left = 500 - limitXNeg.Value * 5;
            double right = 500 + limitXPos.Value * 5;
            double top = 500 - limitYPos.Value * 5;
            double bottom = 500 + limitYNeg.Value * 5;
            calLimitBox.Width = Math.Max(2, right - left);
            calLimitBox.Height = Math.Max(2, bottom - top);
            Canvas.SetLeft(calLimitBox, left);
            Canvas.SetTop(calLimitBox, top);

            double dLeft = 500 - deadXNeg.Value * 5;
            double dRight = 500 + deadXPos.Value * 5;
            double dTop = 500 - deadYPos.Value * 5;
            double dBottom = 500 + deadYNeg.Value * 5;
            calDeadBox.Width = Math.Max(0, dRight - dLeft);
            calDeadBox.Height = Math.Max(0, dBottom - dTop);
            Canvas.SetLeft(calDeadBox, dLeft);
            Canvas.SetTop(calDeadBox, dTop);

            double anti = sliderAntiDead.Value * 10;
            calAntiCircle.Width = anti;
            calAntiCircle.Height = anti;
            Canvas.SetLeft(calAntiCircle, 500 - anti / 2);
            Canvas.SetTop(calAntiCircle, 500 - anti / 2);
        }

        private void UpdateCalMarks()
        {
            if (calMinMark == null || calMaxMark == null || numWeightMin == null || numWeightMax == null) return;
            Canvas.SetLeft(calMinMark, Clamp(numWeightMin.Value / 150.0 * 300.0, 0, 297));
            Canvas.SetLeft(calMaxMark, Clamp(numWeightMax.Value / 150.0 * 300.0, 0, 297));
        }

        private void BtnZero_Click(object sender, RoutedEventArgs e)
        {
            OnZeroRequested?.Invoke();
        }

        private void PressureBounds_Changed(int value)
        {
            if (_syncing || Selected == null) return;
            Selected.MinKg = numMin.Value;
            Selected.MaxKg = numMax.Value;
            UpdatePressureMarks();
        }

        private void UpdatePressureMarks()
        {
            Canvas.SetLeft(minMark, Clamp(numMin.Value / 150.0 * 260.0, 0, 257));
            Canvas.SetLeft(maxMark, Clamp(numMax.Value / 150.0 * 260.0, 0, 257));
        }

        private void RegionEnabled_Click(object sender, RoutedEventArgs e)
        {
            Draw();
        }

        private static BalanceBoardRegion CloneRegion(BalanceBoardRegion r)
        {
            return new BalanceBoardRegion
            {
                Id = r.Id,
                Label = r.Label,
                ColorHex = r.ColorHex,
                Enabled = r.Enabled,
                Shape = r.Shape,
                Rotation = r.Rotation,
                Mode = r.Mode,
                X = r.X,
                Y = r.Y,
                Width = r.Width,
                Height = r.Height,
                Threshold = r.Threshold,
                MinKg = r.MinKg,
                MaxKg = r.MaxKg
            };
        }

        private string NextId()
        {
            int i = 1;
            while (_regions.Any(r => r.Id == "bbR" + i)) i++;
            return "bbR" + i;
        }

        private static BalanceBoardRegion MakeRegion(string id, string label, string color, float x, float y, float w, float h)
        {
            return new BalanceBoardRegion
            {
                Id = id,
                Label = label,
                ColorHex = color,
                Shape = BalanceBoardRegionShape.Rectangle,
                Mode = BalanceBoardActivationMode.CoG,
                X = x,
                Y = y,
                Width = w,
                Height = h,
                Threshold = 0.15f
            };
        }

        private void ReplaceRegions(IEnumerable<BalanceBoardRegion> source)
        {
            var copy = source.Select(CloneRegion).ToList();
            _regions.Clear();
            foreach (var r in copy)
                _regions.Add(r);
            gridRegions_Refresh();
        }

        private void gridRegions_Refresh()
        {
            lstRegions.SelectedIndex = 0;
        }

        #region Board drawing and dragging

        private static Rect ToPixels(BalanceBoardRegion r)
        {
            double w = r.Width / 2 * BoardW, h = r.Height / 2 * BoardH;
            return new Rect((r.X + 1) / 2 * BoardW - w / 2, (1 - r.Y) / 2 * BoardH - h / 2, w, h);
        }

        private static void FromPixels(BalanceBoardRegion r, Rect px)
        {
            r.X = (float)((px.X + px.Width / 2) / BoardW * 2 - 1);
            r.Y = (float)(1 - (px.Y + px.Height / 2) / BoardH * 2);
            r.Width = (float)(px.Width / BoardW * 2);
            r.Height = (float)(px.Height / BoardH * 2);
        }

        public static Geometry ShapeFor(BalanceBoardRegion r, Rect px)
        {
            if (r.Shape == BalanceBoardRegionShape.Ellipse)
                return new EllipseGeometry(px);

            if (r.Shape != BalanceBoardRegionShape.Arc)
                return new RectangleGeometry(px);

            // Quarter ellipse using explicit Rotation (0=TL, 90=TR, 180=BR, 270=BL) so dragging across center never auto-flips it
            int rot = ((r.Rotation % 360) + 360) % 360;
            bool left = rot == 0 || rot == 270;
            bool top = rot == 0 || rot == 90;
            var corner = new Point(left ? px.Left : px.Right, top ? px.Top : px.Bottom);
            var alongX = new Point(left ? px.Right : px.Left, corner.Y);
            var alongY = new Point(corner.X, top ? px.Bottom : px.Top);
            var sweep = left == top ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;

            var figure = new PathFigure { StartPoint = corner, IsClosed = true };
            figure.Segments.Add(new LineSegment(alongX, true));
            figure.Segments.Add(new ArcSegment(alongY, px.Size, 0, false, sweep, true));
            return new PathGeometry(new[] { figure });
        }

        private static Color ParseColor(string hex)
        {
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch (Exception) { return Colors.Gray; }
        }

        private void QueueDraw()
        {
            // Lets the two-way bindings update the region first
            Dispatcher.BeginInvoke(new Action(Draw));
        }

        private void Draw()
        {
            while (boardCanvas.Children.Count > _backgroundCount)
                boardCanvas.Children.RemoveAt(_backgroundCount);

            foreach (var r in _regions)
            {
                var px = ToPixels(r);
                var color = r.Enabled ? ParseColor(r.ColorHex) : Color.FromRgb(0x90, 0x98, 0x9E);
                byte alpha = r.Enabled ? (byte)(r == Selected ? 190 : 90) : (byte)35;
                boardCanvas.Children.Add(new Path
                {
                    Data = ShapeFor(r, px),
                    Fill = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B)),
                    Stroke = new SolidColorBrush(r.Enabled ? color : Color.FromArgb(140, 120, 128, 134)),
                    StrokeThickness = r.Enabled ? 2 : 1,
                    Tag = r,
                    Cursor = Cursors.SizeAll
                });

                var label = new TextBlock
                {
                    Text = r.Label,
                    Width = px.Width,
                    TextAlignment = TextAlignment.Center,
                    FontWeight = FontWeights.Bold,
                    Opacity = r.Enabled ? 1.0 : 0.45,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(label, px.X);
                Canvas.SetTop(label, px.Y + px.Height / 2 - 8);
                boardCanvas.Children.Add(label);
            }

            if (Selected == null) return;

            var box = ToPixels(Selected);
            var outline = new Rectangle
            {
                Width = box.Width,
                Height = box.Height,
                Stroke = Brushes.Black,
                StrokeDashArray = new DoubleCollection { 4, 2 },
                IsHitTestVisible = false
            };
            Canvas.SetLeft(outline, box.X);
            Canvas.SetTop(outline, box.Y);
            boardCanvas.Children.Add(outline);

            AddHandle(box.TopLeft, box.BottomRight, Cursors.SizeNWSE);
            AddHandle(box.BottomRight, box.TopLeft, Cursors.SizeNWSE);
            AddHandle(box.TopRight, box.BottomLeft, Cursors.SizeNESW);
            AddHandle(box.BottomLeft, box.TopRight, Cursors.SizeNESW);
        }

        private void AddHandle(Point at, Point opposite, Cursor cursor)
        {
            var handle = new Rectangle
            {
                Width = 14,
                Height = 14,
                Fill = Brushes.White,
                Stroke = Brushes.Black,
                Cursor = cursor,
                Tag = opposite
            };
            Canvas.SetLeft(handle, at.X - 7);
            Canvas.SetTop(handle, at.Y - 7);
            boardCanvas.Children.Add(handle);
        }

        private void Board_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var element = e.OriginalSource as FrameworkElement;
            if (element == null) return;

            var mouse = e.GetPosition(boardCanvas);
            if (element.Tag is Point && Selected != null)
            {
                _dragging = Selected;
                _resizing = true;
                _anchor = (Point)element.Tag;
            }
            else if (element.Tag is BalanceBoardRegion)
            {
                var region = (BalanceBoardRegion)element.Tag;
                lstRegions.SelectedItem = region;
                var px = ToPixels(region);
                _dragging = region;
                _resizing = false;
                _anchor = new Point(mouse.X - (px.X + px.Width / 2), mouse.Y - (px.Y + px.Height / 2));
            }
            else return;

            boardCanvas.CaptureMouse();
        }

        private void Board_MouseMove(object sender, MouseEventArgs e)
        {
            if (_dragging == null) return;

            var mouse = e.GetPosition(boardCanvas);
            var px = ToPixels(_dragging);

            if (_resizing)
            {
                var p = new Point(Clamp(mouse.X, 0, BoardW), Clamp(mouse.Y, 0, BoardH));
                px = new Rect(_anchor, p);
                if (px.Width < MinSize || px.Height < MinSize) return;
            }
            else
            {
                px.X = Clamp(mouse.X - _anchor.X - px.Width / 2, 0, BoardW - px.Width);
                px.Y = Clamp(mouse.Y - _anchor.Y - px.Height / 2, 0, BoardH - px.Height);
            }

            FromPixels(_dragging, px);
            Draw();
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        #endregion

        #region Selected region

        private void SyncSelection()
        {
            _syncing = true;
            if (Selected != null)
            {
                chkBalance.IsChecked = Selected.Mode == BalanceBoardActivationMode.CoG;
                numMin.Value = (int)Math.Round(Selected.MinKg);
                numMax.Value = (int)Math.Round(Selected.MaxKg);
                UpdatePressureMarks();
            }
            else
            {
                chkBalance.IsChecked = false;
            }
            _syncing = false;
            QueueDraw();
        }

        private void BalanceChanged(object sender, RoutedEventArgs e)
        {
            if (_syncing || Selected == null) return;

            Selected.Mode = chkBalance.IsChecked == true
                ? BalanceBoardActivationMode.CoG
                : BalanceBoardActivationMode.Weight;
        }

        private void NameBox_LostFocus(object sender, RoutedEventArgs e)
        {
            var box = e.OriginalSource as TextBox;
            if (box == null || !(box.DataContext is BalanceBoardRegion)) return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                lstRegions.Items.Refresh();
                Draw();
            }));
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var region = MakeRegion(NextId(), "Region " + (_regions.Count + 1), "#FF9B59B6", 0f, 0f, 0.6f, 0.6f);
            _regions.Add(region);
            lstRegions.SelectedItem = region;
        }

        private void BtnDuplicate_Click(object sender, RoutedEventArgs e)
        {
            if (Selected == null) return;

            var copy = CloneRegion(Selected);
            copy.Id = NextId();
            copy.Label = MakeCopyLabel(Selected.Label);

            // Nudge toward the middle so the copy is visible
            copy.X += copy.X > 0 ? -0.1f : 0.1f;
            copy.Y += copy.Y > 0 ? -0.1f : 0.1f;

            _regions.Add(copy);
            lstRegions.SelectedItem = copy;
        }

        private string MakeCopyLabel(string label)
        {
            string baseLabel = System.Text.RegularExpressions.Regex.Replace(label ?? "Region", @"\s+copy(\s+\d+)?$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
            string candidate = baseLabel + " copy";
            int n = 2;
            while (_regions.Any(r => string.Equals(r.Label, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                candidate = baseLabel + " copy " + n;
                n++;
            }
            return candidate;
        }

        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (Selected != null)
                _regions.Remove(Selected);
        }

        #endregion

        #region Layouts and files

        private void RefreshLayouts()
        {
            lstMyLayouts.ItemsSource = Directory.Exists(LayoutDir)
                ? Directory.GetFiles(LayoutDir, "*.bbr")
                    .Select(f => new SavedLayout { Name = IOPath.GetFileNameWithoutExtension(f), FilePath = f })
                    .ToList()
                : new List<SavedLayout>();
        }

        private void BuiltIn_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var item = lstBuiltIn.SelectedItem;
            if (item == null) return;

            if (item == itemCorners)
            {
                ReplaceRegions(BalanceBoard.GetDefaultRegions());
            }
            else if (item == itemLean)
            {
                ReplaceRegions(new[]
                {
                    MakeRegion("bbFwd", "Forward", "#FF3497DB", 0f, 0.62f, 0.62f, 0.53f),
                    MakeRegion("bbBack", "Back", "#FFE67F23", 0f, -0.62f, 0.62f, 0.53f),
                    MakeRegion("bbLeft", "Left", "#FF2FCC71", -0.67f, 0f, 0.52f, 0.71f),
                    MakeRegion("bbRight", "Right", "#FFF1C40F", 0.67f, 0f, 0.52f, 0.71f)
                });
            }
            else
            {
                ReplaceRegions(new[]
                {
                    MakeRegion("bbFootL", "Left foot", "#FF3497DB", -0.48f, 0f, 0.83f, 1.65f),
                    MakeRegion("bbFootR", "Right foot", "#FF2FCC71", 0.48f, 0f, 0.83f, 1.65f)
                });
            }

            lstBuiltIn.SelectedIndex = -1;
            tabs.SelectedIndex = 0;
        }

        private void MyLayouts_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var layout = lstMyLayouts.SelectedItem as SavedLayout;
            if (layout == null) return;

            if (LoadRegions(layout.FilePath))
                tabs.SelectedIndex = 0;
            lstMyLayouts.SelectedIndex = -1;
        }

        private void DeleteLayout_Click(object sender, RoutedEventArgs e)
        {
            var button = e.OriginalSource as Button;
            var layout = button == null ? null : button.Tag as SavedLayout;
            if (layout == null) return;

            e.Handled = true;
            if (MessageBox.Show(this, "Delete \"" + layout.Name + "\"?", "Delete layout",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            try { File.Delete(layout.FilePath); }
            catch (Exception ex) { MessageBox.Show(this, "Couldn't delete the layout: " + ex.Message); }
            RefreshLayouts();
        }

        private bool LoadRegions(string path)
        {
            List<BalanceBoardRegion> loaded;
            if (!App.LoadFromFile<List<BalanceBoardRegion>>(path, out loaded) || loaded == null)
                return false;

            ReplaceRegions(loaded);
            return true;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(LayoutDir);
            var dlg = new SaveFileDialog
            {
                InitialDirectory = LayoutDir,
                FileName = "My layout",
                DefaultExt = ".bbr",
                Filter = "Balance Board Regions|*.bbr"
            };
            if (dlg.ShowDialog() == true)
            {
                App.SaveToFile(dlg.FileName, _regions.ToList());
                RefreshLayouts();
            }
        }

        private void BtnLoad_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                DefaultExt = ".bbr",
                Filter = "Balance Board Regions|*.bbr"
            };
            if (dlg.ShowDialog() == true && dlg.CheckFileExists)
                LoadRegions(dlg.FileName);
        }

        #endregion

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BtnAccept_Click(object sender, RoutedEventArgs e)
        {
            Apply = true;
            Close();
        }
    }
}
