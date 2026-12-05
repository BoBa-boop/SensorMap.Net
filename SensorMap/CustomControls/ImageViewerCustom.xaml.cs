using HandyControl.Controls;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Application = System.Windows.Application;
using Cursors = System.Windows.Input.Cursors;
using Point = System.Windows.Point;
using Window = System.Windows.Window;

namespace SensorMap.CustomControls
{
    /// <summary>
    /// Логика взаимодействия для ImageViewerCustom.xaml
    /// </summary>
    public partial class ImageViewerCustom : HandyControl.Controls.Window
    {
        private const double MinScale = 0.05, MaxScale = 50, ZoomStep = 1.15;

        private double _scale = 1;
        private double _angle;
        private bool _autoFit = true;
        private bool _panning;
        private Point _panStart;
        private Vector _panOrigin;
        private readonly byte[]? _originalBytes;   
        private bool _canSave; 

        /// <summary>Новое изображение после сохранения; null, если не сохраняли</summary>
        public byte[]? SavedBytes { get; private set; }
        private bool HasRotation => _angle % 360 != 0;
        public ImageViewerCustom(ImageSource source, byte[]? originalBytes = null)
        {
            InitializeComponent();
            Img.Source = source;
            Img.Width = source.Width;
            Img.Height = source.Height; 
            _originalBytes = originalBytes;
            Owner = Application.Current?.MainWindow is { IsLoaded: true } w && w != this ? w : null;
        }

        #region Фабрика и показ
        public static ImageSource? FromBytes(byte[]? data)
        {
            if (data == null || data.Length == 0) return null;
            try
            {
                using var ms = new MemoryStream(data);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        public static void Show(byte[]? data, string title = "Просмотр") => Show(FromBytes(data), title);

        public static void Show(ImageSource? image, string title = "Просмотр")
        {
            if (image == null || image.Width <= 0 || image.Height <= 0)
            {
                Growl.Warning("Изображение отсутствует или повреждено");
                return;
            }
            new ImageViewerCustom(image) { Title = title }.ShowDialog();
        }
        private BitmapSource? CreateRotated()
        {
            if (Img.Source is not BitmapSource src) return null;
            var rotated = new TransformedBitmap(src, new RotateTransform(_angle)); 
            rotated.Freeze();
            return rotated;
        }

        private string DetectFormat()
        {
            var d = _originalBytes;
            if (d == null || d.Length < 4) return ".png";
            if (d[0] == 0xFF && d[1] == 0xD8) return ".jpg";
            if (d[0] == 0x42 && d[1] == 0x4D) return ".bmp";
            return ".png";
        }
        private byte[] Encode(BitmapSource bmp, string format)
        {
            BitmapEncoder enc = format switch
            {
                ".jpg" => new JpegBitmapEncoder { QualityLevel = 92 },
                ".bmp" => new BmpBitmapEncoder(),
                _ => new PngBitmapEncoder()
            };
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }
        #endregion

        #region Геометрия

        private Point HostCenter => new(Host.ActualWidth / 2, Host.ActualHeight / 2);

        private void CenterImage()
        {
            Canvas.SetLeft(Img, (Host.ActualWidth - Img.Width) / 2);
            Canvas.SetTop(Img, (Host.ActualHeight - Img.Height) / 2);
        }

        private void Fit()
        {
            if (Host.ActualWidth < 1 || Host.ActualHeight < 1) return;

            bool swapped = (int)(_angle / 90) % 2 != 0;      // при 90°/270° ширина и высота меняются местами
            double w = swapped ? Img.Height : Img.Width;
            double h = swapped ? Img.Width : Img.Height;

            double k = Math.Min(Host.ActualWidth / w, Host.ActualHeight / h);
            k = Math.Clamp(Math.Min(k, 1), MinScale, MaxScale);   // маленькие картинки не растягиваем

            Move.X = Move.Y = 0;
            SetScale(k);
            _autoFit = true;
        }

        private void SetScale(double k)
        {
            _scale = k;
            Scale.ScaleX = Scale.ScaleY = k;
            UpdateInfo();
        }

        private void Zoom(double factor, Point anchor)
        {
            double newK = Math.Clamp(_scale * factor, MinScale, MaxScale);
            double f = newK / _scale;
            if (Math.Abs(f - 1) < 1e-9) return;

            Vector s = anchor - HostCenter;                  // позиция курсора относительно центра
            Move.X = s.X * (1 - f) + Move.X * f;
            Move.Y = s.Y * (1 - f) + Move.Y * f;

            SetScale(newK);
            _autoFit = false;
        }

        private void Rotate(int delta)
        {
            _angle = (_angle + delta + 360) % 360;
            Rot.Angle = _angle;
            if (_autoFit) Fit(); else UpdateInfo();
        }

        private void UpdateInfo()
        {
            string size = Img.Source is BitmapSource b ? $"{b.PixelWidth}×{b.PixelHeight} px   " : "";
            Info.Text = $"{size}{_scale:P0}   {_angle:0}°";
        }

        #endregion

        #region Мышь

        private void Host_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            CenterImage();
            if (_autoFit) Fit();
        }

        private void Host_MouseWheel(object sender, MouseWheelEventArgs e) =>
            Zoom(e.Delta > 0 ? ZoomStep : 1 / ZoomStep, e.GetPosition(Host));

        private void Host_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)                           // двойной клик: вписать <-> 100%
            {
                if (_autoFit) { Move.X = Move.Y = 0; SetScale(1); _autoFit = false; }
                else Fit();
                return;
            }
            _panning = true;
            _panStart = e.GetPosition(Host);
            _panOrigin = new Vector(Move.X, Move.Y);
            Host.CaptureMouse();
            Host.Cursor = Cursors.SizeAll;
        }

        private void Host_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_panning) return;
            Vector d = e.GetPosition(Host) - _panStart;
            Move.X = _panOrigin.X + d.X;
            Move.Y = _panOrigin.Y + d.Y;
        }

        private void Host_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _panning = false;
            Host.ReleaseMouseCapture();
            Host.Cursor = Cursors.Arrow;
        }

        #endregion

        #region Кнопки и клавиши

        private void ZoomIn_Click(object s, RoutedEventArgs e) => Zoom(ZoomStep, HostCenter);
        private void ZoomOut_Click(object s, RoutedEventArgs e) => Zoom(1 / ZoomStep, HostCenter);
        private void Fit_Click(object s, RoutedEventArgs e) => Fit();
        private void Actual_Click(object s, RoutedEventArgs e) => Zoom(1 / _scale, HostCenter);

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            switch (e.Key)
            {
                case Key.Escape: Close(); break;
                case Key.Add: case Key.OemPlus: Zoom(ZoomStep, HostCenter); break;
                case Key.Subtract: case Key.OemMinus: Zoom(1 / ZoomStep, HostCenter); break;
                case Key.R: Rotate(90); break;
                case Key.L: Rotate(-90); break;
                case Key.D0 when ctrl: Fit(); break;
                case Key.D1 when ctrl: Zoom(1 / _scale, HostCenter); break;
                default: return;
            }
            e.Handled = true;
        }

        private void RotateLeft_Click(object s, RoutedEventArgs e) => Rotate(-90);
        private void RotateRight_Click(object s, RoutedEventArgs e) => Rotate(90);

        private void SaveAs_Click(object s, RoutedEventArgs e)
        {
            var bmp = HasRotation ? CreateRotated() : Img.Source as BitmapSource;
            if (bmp == null) return;

            var format = DetectFormat();
            var dlg = new SaveFileDialog
            {
                Filter = "PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg|BMP (*.bmp)|*.bmp",
                FilterIndex = format == ".jpg" ? 2 : format == ".bmp" ? 3 : 1,
                FileName = "image"
            };
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.Cancel) return;

            var ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
            File.WriteAllBytes(dlg.FileName, Encode(bmp, ext is ".jpg" or ".jpeg" ? ".jpg" : ext));
        }
        #endregion
    }
}
