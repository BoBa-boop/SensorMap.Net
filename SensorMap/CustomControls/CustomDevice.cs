using CommunityToolkit.Mvvm.Input;
using HandyControl.Controls;
using ReactiveUI;
using SensorMap.Commands.SensorCommands;
using SensorMap.Interfaces;
using SensorMap.Model;
using SensorMap.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using Control = System.Windows.Controls.Control;
using Cursor = System.Windows.Input.Cursor;
using Cursors = System.Windows.Input.Cursors;
using Image = System.Windows.Controls.Image;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;

namespace SensorMap.CustomControls
{
    [TemplatePart(Name = "PART_Canvas", Type = typeof(Canvas))]
    [TemplatePart(Name = "PART_Device", Type = typeof(Border))]
    [TemplatePart(Name = "PART_RotateHandle", Type = typeof(Border))]
    [TemplatePart(Name = "PART_Address", Type = typeof(TextBlock))]
    public class CustomDevice : Control, ICloneable, IMapElement
    {
        static readonly Cursor RotateCur = new Cursor(Application.GetResourceStream(new Uri("pack://application:,,,/Resources/cursors/rotate.cur")).Stream);
        #region Dependency Properties

        public static RoutedEvent SelectedByUserEvent = EventManager.RegisterRoutedEvent("SelectedByUser", RoutingStrategy.Bubble,
            typeof(RoutedEventHandler), typeof(CustomDevice));

        public double Angle
        {
            get => (double)GetValue(AngleProperty);
            set => SetValue(AngleProperty, value);
        }
        public static readonly DependencyProperty AngleProperty =
            DependencyProperty.Register(nameof(Angle), typeof(double), typeof(CustomDevice), new PropertyMetadata(0.0));
        public bool IsHighlighted
        {
            get { return (bool)GetValue(IsHighlightedProperty); }
            set { SetValue(IsHighlightedProperty, value); }
        }

        public static readonly DependencyProperty IsHighlightedProperty =
            DependencyProperty.Register("IsHighlighted", typeof(bool), typeof(CustomDevice), new PropertyMetadata(false));
        public DeviceAssignment DeviceData
        {
            get { return (DeviceAssignment)GetValue(DeviceProperty); }
            set { SetValue(DeviceProperty, value); }
        }
        public static readonly DependencyProperty DeviceProperty =
            DependencyProperty.Register("Device", typeof(DeviceAssignment), typeof(CustomDevice), new PropertyMetadata(null, DeviceDataChanged));

        MapObject IMapElement.MapData => DeviceData;
        public void SetCustomBounds(Rect bounds) => CustomBounds = bounds;
        public Rect GetCustomBounds() => CustomBounds;
        public FrameworkElement Element => this;

        private static void DeviceDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (CustomDevice)d;
            if (e.NewValue != null && e.NewValue is DeviceAssignment value)
            {
                Rect rect = new Rect(value.X, value.Y, value.Width, value.Height);
                control.CustomBounds = rect;
                control.Angle = value.AngleRotate;
            }
        }

        public SolidColorBrush CustomBackground
        {
            get { return (SolidColorBrush)GetValue(CustomBackgroundProperty); }
            set { SetValue(CustomBackgroundProperty, value); }
        }
        public static readonly DependencyProperty CustomBackgroundProperty =
            DependencyProperty.Register(
                "CustomBackground",
                typeof(SolidColorBrush),
                typeof(CustomDevice),
                new PropertyMetadata(new SolidColorBrush(Colors.LightBlue)));

        public SolidColorBrush CustBorderBrush
        {
            get { return (SolidColorBrush)GetValue(CustBorderBrushProperty); }
            set { SetValue(CustBorderBrushProperty, value); }
        }
        public static readonly DependencyProperty CustBorderBrushProperty =
            DependencyProperty.Register("CustBorderBrush", typeof(SolidColorBrush),
                typeof(CustomDevice),
                new PropertyMetadata(Brushes.Black));

        public bool IsSelected
        {
            get { return (bool)GetValue(IsSelectedProperty); }
            set { SetValue(IsSelectedProperty, value); SelectedChanged(); }
        }
        public static readonly DependencyProperty IsSelectedProperty =
            DependencyProperty.Register("IsSelected", typeof(bool), typeof(CustomDevice), new PropertyMetadata(false));

        public bool IsEditMode
        {
            get { return (bool)GetValue(IsEditModeProperty); }
            set { SetValue(IsEditModeProperty, value); }
        }
        public static readonly DependencyProperty IsEditModeProperty =
            DependencyProperty.Register("IsEditMode", typeof(bool), typeof(CustomDevice),
                new PropertyMetadata(false, OnIsEditPropertyChanged));

        public bool IsMultiSelection
        {
            get { return (bool)GetValue(IsMultiSelectionProperty); }
            set { SetValue(IsMultiSelectionProperty, value); }
        }
        public static readonly DependencyProperty IsMultiSelectionProperty =
            DependencyProperty.Register("IsMultiSelection", typeof(bool),
                typeof(CustomDevice), new PropertyMetadata(false));

        private static void OnIsEditPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (CustomDevice)d;
            if (e.NewValue != null && e.NewValue is bool value)
            {
                if (control._canvas != null) control.ChangeStateActions();
            }
        }

        public Rect CustomBounds
        {
            get => (Rect)GetValue(BoundsProperty);
            set => SetValue(BoundsProperty, value);
        }
        public static readonly DependencyProperty BoundsProperty = DependencyProperty.Register("CustomBounds", typeof(Rect),
            typeof(CustomDevice), new FrameworkPropertyMetadata(
                new Rect(0, 0, 50, 30),
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnCustomBoundsChanged));

        private static void OnCustomBoundsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var device = (CustomDevice)d;
            var newRect = (Rect)e.NewValue;
            device.CustomBounds = newRect;
        }

        public ICommand TransformCommand
        {
            get { return (ICommand)GetValue(TransformCommandProperty); }
            set { SetValue(TransformCommandProperty, value); }
        }
        public static readonly DependencyProperty TransformCommandProperty =
            DependencyProperty.Register("TransformCommand", typeof(ICommand),
                typeof(CustomDevice),
                new PropertyMetadata(null));

        public CustomDevice? SelectedDevice
        {
            get { return (CustomDevice)GetValue(SelectedDeviceProperty); }
            set { SetValue(SelectedDeviceProperty, value); }
        }
        public static readonly DependencyProperty SelectedDeviceProperty =
            DependencyProperty.Register("SelectedDevice", typeof(CustomDevice),
                typeof(CustomDevice),
                new PropertyMetadata(null));

        public bool IsDragging
        {
            get { return (bool)GetValue(IsDraggingProperty); }
            set { SetValue(IsDraggingProperty, value); }
        }
        public static readonly DependencyProperty IsDraggingProperty =
            DependencyProperty.Register("IsDragging", typeof(bool), typeof(CustomDevice), new PropertyMetadata(false));

        public HitType MouseHitType
        {
            get { return (HitType)GetValue(MouseHitTypeProperty); }
            set { SetValue(MouseHitTypeProperty, value); }
        }
        public static readonly DependencyProperty MouseHitTypeProperty =
            DependencyProperty.Register("MouseHitType", typeof(HitType), typeof(CustomDevice), new PropertyMetadata(HitType.None));

        public bool IsSelectionRectActive
        {
            get { return (bool)GetValue(IsSelectionRectActiveProperty); }
            set { SetValue(IsSelectionRectActiveProperty, value); }
        }
        public static readonly DependencyProperty IsSelectionRectActiveProperty =
            DependencyProperty.Register("IsSelectionRectActive", typeof(bool), typeof(CustomDevice), new PropertyMetadata(false));



        #endregion
        private static CustomDevice? _memorySelectedDevice;
        private readonly ITransformObject _transformService;
        private Point LastPoint;
        private bool IsTransformed = false;
        private Canvas? _canvas;
        private bool _isRotating;
        private FrameworkElement? _rotateHandle;
        Rect Map;
        #region Address
        private TextBlock? _textBlock;
        private enum AddressPlacement { Right, Left, Bottom, Top, Center }
        private AddressPlacement _addressPlacement = AddressPlacement.Right;
        Rect addressRect;
        #endregion
        private Image? _image;
        private bool IsMoving;
        private bool IsContextOpen;

        static CustomDevice()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(CustomDevice), new FrameworkPropertyMetadata(typeof(CustomDevice)));
        }

        public CustomDevice()
        {
            _transformService = new TransformObjectService();
           
            
        }

        private void Unsubscribe()
        {
            MouseDown -= OnMouseDown;
            DetachEditHandlers();
        }

        private void Subscribe()
        {
            Unsubscribe();
            if (_canvas == null) return;
            this.MouseDown += OnMouseDown;
            if (IsEditMode) AttachEditHandlers();

            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Loaded,
                new Action(() => UpdateAddressPosition()));
        }

        private void AttachEditHandlers()
        {
            DetachEditHandlers();
            this.MouseMove += OnDeviceMouseMove;
            if (_canvas == null) return;
            _canvas.MouseMove += OnMouseMove;
            _canvas.MouseUp += OnMouseUp;
            this.MouseLeave += OnMouseLeave;
            if (_rotateHandle != null)
            {
                _rotateHandle.MouseEnter += (s, e) => { Cursor = RotateCur;};
                _rotateHandle.PreviewMouseDown += _rotateHandle_PreviewMouseDown;
                _rotateHandle.PreviewMouseUp += _rotateHandle_PreviewMouseUp;
                _rotateHandle.MouseMove += _rotateHandle_MouseMove;
            }
            
        }

        private void DetachEditHandlers()
        {
            this.MouseMove -= OnDeviceMouseMove;
            MouseLeave -= OnMouseLeave;
            if (_canvas == null) return;
            _canvas!.MouseMove -= OnMouseMove;
            _canvas.MouseUp -= OnMouseUp;
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _canvas = _transformService.GetParentCanvas(this);
            _rotateHandle = GetTemplateChild("PART_RotateHandle") as FrameworkElement;
            _image = _canvas.Children.OfType<Image>().First();
            _textBlock = (TextBlock)GetTemplateChild("PART_Address");
            Subscribe();
            this.Unloaded += (_, _) => Unsubscribe();
        }
        #region rotateObj
        private double _startAngle;
        private void _rotateHandle_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isRotating = true;
            _startAngle = Angle;
            _rotateHandle!.CaptureMouse();
            e.Handled = true;
        }

        private void _rotateHandle_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isRotating || _canvas == null) return;
            var center = new Point(Canvas.GetLeft(this) + CustomBounds.Width / 2,
                                   Canvas.GetTop(this) + CustomBounds.Height / 2);
            var p = e.GetPosition(_canvas);

            double angle = Math.Atan2(p.Y - center.Y, p.X - center.X) * 180 / Math.PI + 90;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                angle = Math.Round(angle / 15) * 15;

            if (!GeometryHelper.FitsInImage(CustomBounds, angle, _image.ActualWidth, _image.ActualHeight)) return;

            Angle = (angle % 360 + 360) % 360;
            e.Handled = true;
        }

        private void _rotateHandle_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isRotating) return;
            _isRotating = false;
            _rotateHandle!.ReleaseMouseCapture();
            e.Handled = true;

            if (Angle != _startAngle)
            {
                var command = new TransformationSensors(
                    new MapObject[] { DeviceData }, new IMapElement[] { this }, p => p);
                if (TransformCommand?.CanExecute(command) == true)
                    TransformCommand.Execute(command);
            }
        }
        #endregion
        #region Address
        private void ChangeAddressPosition()
        {
            if (!IsTransformed && !IsMoving) return;

            ResolveAddressPlacement();
            ApplyAddressPlacement();
        }

        public void UpdateAddressPosition()
        {
            ResolveAddressPlacement();
            ApplyAddressPlacement();
        }

        private void ResolveAddressPlacement()
        {
            if (_textBlock == null || _canvas == null) return;

            double sensorCanvasX = Canvas.GetLeft(this);
            double sensorCanvasY = Canvas.GetTop(this);
            double addrW = _textBlock.ActualWidth > 0 ? _textBlock.ActualWidth : 40;
            double addrH = _textBlock.ActualHeight > 0 ? _textBlock.ActualHeight : 15;

            var candidates = new (AddressPlacement placement, Rect addrRect)[]
            {
                (AddressPlacement.Right, new Rect(
                    sensorCanvasX + CustomBounds.Width + 5,
                    sensorCanvasY + (CustomBounds.Height - addrH) / 2,
                    addrW, addrH)),
                (AddressPlacement.Left, new Rect(
                    sensorCanvasX - addrW - 5,
                    sensorCanvasY + (CustomBounds.Height - addrH) / 2,
                    addrW, addrH)),
                (AddressPlacement.Bottom, new Rect(
                    sensorCanvasX + (CustomBounds.Width - addrW) / 2,
                    sensorCanvasY + CustomBounds.Height + 2,
                    addrW, addrH)),
                (AddressPlacement.Top, new Rect(
                    sensorCanvasX + (CustomBounds.Width - addrW) / 2,
                    sensorCanvasY - addrH - 2,
                    addrW, addrH)),
                (AddressPlacement.Center, new Rect(
                    sensorCanvasX + (CustomBounds.Width - addrW) / 2,
                    sensorCanvasY + (CustomBounds.Height - addrH) / 2,
                    addrW, addrH))
            };

            Rect searchArea = Rect.Union(addressRect, CustomBounds);
            searchArea.Inflate(20, 20);
            addressRect = candidates.Where(pos => pos.placement == _addressPlacement).Select(pos => pos.addrRect).First();
            var devicesInSearchArea = _canvas.Children.OfType<CustomDevice>()
                .Where(s => s != this)
                .Select(s =>
                {

                    var rectToCheck = s._textBlock?.Visibility != Visibility.Collapsed
                        ? Rect.Union(s.GetAddressRectOnCanvas(), s.CustomBounds)
                        : s.CustomBounds;

                    return new { Device = s, CheckRect = rectToCheck };
                })
    .Where(x => x.CheckRect.IntersectsWith(searchArea))
    .Select(x => x.CheckRect).ToList();

            var nearestDevice = devicesInSearchArea
                .Where(s => addressRect.IntersectsWith(s)).FirstOrDefault();


            bool HasCollision(Rect addrRect)
            {
                foreach (var nearDevices in devicesInSearchArea)
                {

                    if (addrRect.IntersectsWith(nearDevices))
                        return true;
                }
                return false;
            }

            if (_addressPlacement == AddressPlacement.Center)
            {
                if (!HasCollision(candidates[0].addrRect))
                {
                    _addressPlacement = AddressPlacement.Right;
                    return;
                }
            }
            else
            {
                var current = candidates.FirstOrDefault(c => c.placement == _addressPlacement);
                if (!HasCollision(current.addrRect))
                    return;
            }
            if (!devicesInSearchArea.Any() || nearestDevice.Width == 0) return;
            foreach (var (placement, addrRect) in candidates)
            {
                if (!HasCollision(addrRect))
                {
                    _addressPlacement = placement;
                    return;
                }
            }

            _addressPlacement = AddressPlacement.Center;
        }
        private void ApplyAddressPlacement()
        {
            if (_textBlock == null) return;

            double addrW = _textBlock.ActualWidth > 0 ? _textBlock.ActualWidth : 40;
            double addrH = _textBlock.ActualHeight > 0 ? _textBlock.ActualHeight : 15;
            double sensorW = CustomBounds.Width;
            double sensorH = CustomBounds.Height;

            switch (_addressPlacement)
            {
                case AddressPlacement.Right:
                    Canvas.SetLeft(_textBlock, sensorW + 5);
                    Canvas.SetTop(_textBlock, (sensorH - addrH) / 2);
                    _textBlock.Opacity = 1;
                    break;
                case AddressPlacement.Left:
                    Canvas.SetLeft(_textBlock, -addrW - 5);
                    Canvas.SetTop(_textBlock, (sensorH - addrH) / 2);
                    _textBlock.Opacity = 1;
                    break;
                case AddressPlacement.Bottom:
                    Canvas.SetLeft(_textBlock, (sensorW - addrW) / 2);
                    Canvas.SetTop(_textBlock, sensorH + 2);
                    _textBlock.Opacity = 1;
                    break;
                case AddressPlacement.Top:
                    Canvas.SetLeft(_textBlock, (sensorW - addrW) / 2);
                    Canvas.SetTop(_textBlock, -addrH - 2);
                    _textBlock.Opacity = 1;
                    break;
                case AddressPlacement.Center:
                    Canvas.SetLeft(_textBlock, (sensorW - addrW) / 2);
                    Canvas.SetTop(_textBlock, (sensorH - addrH) / 2);
                    _textBlock.Opacity = 0.7;
                    break;
            }
            addressRect = new Rect(Canvas.GetLeft(_textBlock) + CustomBounds.X, Canvas.GetTop(_textBlock) + CustomBounds.Y, _textBlock.Width, _textBlock.Height);
            ControlOutOfRangeImage();
        }

        private Rect GetAddressRectOnCanvas()
        {
            if (_textBlock == null) return Rect.Empty;

            double sensorCanvasX = Canvas.GetLeft(this);
            double sensorCanvasY = Canvas.GetTop(this);
            double addrLocalX = Canvas.GetLeft(_textBlock);
            double addrLocalY = Canvas.GetTop(_textBlock);

            return new Rect(
                sensorCanvasX + addrLocalX,
                sensorCanvasY + addrLocalY,
                _textBlock.ActualWidth > 0 ? _textBlock.ActualWidth : 40,
                _textBlock.ActualHeight > 0 ? _textBlock.ActualHeight : 15
            );
        }

        private void ControlOutOfRangeImage()
        {
            if (_textBlock == null) return;
            if (Map.Width == 0) return;

            double sensorCanvasX = Canvas.GetLeft(this);
            double sensorCanvasY = Canvas.GetTop(this);
            double addrLocalX = Canvas.GetLeft(_textBlock);
            double addrLocalY = Canvas.GetTop(_textBlock);
            double addrW = _textBlock.ActualWidth > 0 ? _textBlock.ActualWidth : 40;
            double addrH = _textBlock.ActualHeight > 0 ? _textBlock.ActualHeight : 15;

            double addrAbsX = sensorCanvasX + addrLocalX;
            double addrAbsY = sensorCanvasY + addrLocalY;

            bool moved = false;
            if (addrAbsX < 2)
            {
                _addressPlacement = AddressPlacement.Right;
                moved = true;
            }
            else if (addrAbsX + addrW > Map.Width)
            {
                _addressPlacement = AddressPlacement.Left;
                moved = true;
            }

            if (addrAbsY < 2)
            {
                _addressPlacement = AddressPlacement.Bottom;
                moved = true;
            }
            else if (addrAbsY + addrH > Map.Height)
            {
                _addressPlacement = AddressPlacement.Top;
                moved = true;
            }

            if (moved)
            {
                double sensorW = CustomBounds.Width;
                double sensorH = CustomBounds.Height;
                switch (_addressPlacement)
                {
                    case AddressPlacement.Right:
                        Canvas.SetLeft(_textBlock, sensorW + 5);
                        Canvas.SetTop(_textBlock, (sensorH - addrH) / 2);
                        break;
                    case AddressPlacement.Left:
                        Canvas.SetLeft(_textBlock, -addrW - 5);
                        Canvas.SetTop(_textBlock, (sensorH - addrH) / 2);
                        break;
                    case AddressPlacement.Bottom:
                        Canvas.SetLeft(_textBlock, (sensorW - addrW) / 2);
                        Canvas.SetTop(_textBlock, sensorH + 2);
                        break;
                    case AddressPlacement.Top:
                        Canvas.SetLeft(_textBlock, (sensorW - addrW) / 2);
                        Canvas.SetTop(_textBlock, -addrH - 2);
                        break;
                }
            }
        }
        #endregion
        private void CustomDevice_Unloaded(object sender, RoutedEventArgs e)
        {
            this.MouseDown -= OnMouseDown;
            this.MouseMove -= OnDeviceMouseMove;
            _canvas!.MouseMove -= OnMouseMove;
            _canvas!.MouseUp -= OnMouseUp; 
            MouseLeave -= OnMouseLeave;
            this.Unloaded -= CustomDevice_Unloaded;
            _memorySelectedDevice = null;
        }

        private void ChangeStateActions()
        {
            if (_canvas == null || !IsLoaded) return;

            if (IsEditMode) AttachEditHandlers();
            else { DetachEditHandlers(); this.IsSelected = false; }
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            if (!IsDragging)
            {
                MouseHitType = HitType.None;
                Cursor = _transformService.GetCursorForHitType(HitType.None);
            }
        }

        private void OnDeviceMouseMove(object sender, MouseEventArgs e)
        {
            if(_rotateHandle != null && _rotateHandle.IsMouseOver) return;
            if (this.IsSelected && !IsDragging && !IsSelectionRectActive && !IsContextOpen)
            {
                MouseHitType = HitType.Body;
                Cursor = Cursors.ScrollAll;
            }
            else this.Cursor = Cursors.Arrow;
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (IsDragging == false) return;
            double screenX = Canvas.GetLeft(this);
            double screenY = Canvas.GetTop(this);

            Point worldPoint = _transformService.ScreenToWorld(new Point(screenX, screenY), MapProperties.GetViewMatrix(this));
            var selectedDevices = _canvas!.Children.OfType<CustomDevice>()
                   .Where(x => x.IsSelected).Select(x => x.DeviceData).Cast<MapObject>().ToList();
            var canvasCollection = _canvas.Children.OfType<CustomDevice>()
                .Where(x => selectedDevices.Contains(x.DeviceData)).ToList().Cast<IMapElement>().ToList();
            if (IsMoving)
            {
                var command = new TransformationSensors(selectedDevices, canvasCollection, (x) => _transformService.WorldToScreen(worldPoint, MapProperties.GetViewMatrix(this)));
                TransformCommand.Execute(command);
            }
            e.Handled = true;
            IsDragging = false;
            IsMoving = false;
            IsTransformed = false;
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (SelectedDevice != null)
            {
                if (IsDragging)
                {
                    Point point = Mouse.GetPosition(_canvas);
                    double offset_x = point.X - LastPoint.X;
                    double offset_y = point.Y - LastPoint.Y;

                    foreach (var item in _canvas!.Children.OfType<CustomDevice>().Where(x => x.IsSelected))
                    {
                        double new_x = Canvas.GetLeft(item);
                        double new_y = Canvas.GetTop(item);
                        double new_width = item.CustomBounds.Width;
                        double new_height = item.CustomBounds.Height;

                        if (MouseHitType == HitType.Body && MouseHitType != HitType.None)
                        {
                            new_x += offset_x;
                            new_y += offset_y;
                            IsMoving = true;
                        }
                        
                        if (_image != null && 
                            GeometryHelper.FitsInImage(new Rect(new_x,new_y, new_width,new_height),item.Angle,_image.ActualWidth,_image.ActualHeight))
                        {
                            Canvas.SetLeft(item, new_x);
                            Canvas.SetTop(item, new_y);

                            item.CustomBounds = new Rect(new_x, new_y, new_width, new_height);
                            ChangeAddressPosition();
                            LastPoint = point;
                        }
                    }
                }
            }
        }

       
        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if(IsEditMode && e.LeftButton == MouseButtonState.Pressed)
            {
                if (_memorySelectedDevice != null && _memorySelectedDevice != this && !IsMultiSelection)
                {
                    _memorySelectedDevice.IsSelected = false;
                    _memorySelectedDevice = null;
                    if (SelectedDevice != null)
                    {
                        SelectedDevice.IsSelected = false;
                        SelectedDevice.CustBorderBrush = Brushes.Black;
                    }
                }
                if (MouseHitType != HitType.None)
                {
                    LastPoint = Mouse.GetPosition(_canvas);
                    IsDragging = true;
                }
                SelectedDevice = this;
                _memorySelectedDevice = this;
                IsSelected = true;
                this.Focus();
                if (!IsMultiSelection)
                    RaiseEvent(new RoutedEventArgs(SelectedByUserEvent, SelectedDevice));
                if (_image!=null && _image.Source != null)
                    Map = new Rect(Canvas.GetLeft(_image), Canvas.GetTop(_image), _image.ActualWidth, _image.ActualHeight);
            }
            if (e.RightButton == MouseButtonState.Pressed)
            {
                var pop = new View.DeviceInfo(); 
                IsContextOpen = true;
                var window = new PopupWindow()
                {
                    PopupElement = pop,
                    DataContext = this.DeviceData
                };
                Application.Current.MainWindow.PreviewMouseDown += OnMainWindowClick;

                void OnMainWindowClick(object sender, MouseButtonEventArgs e)=>window.Close();
                window.Show(this, false);
                window.Closed += (_, _) => { Application.Current.MainWindow.PreviewMouseDown -= OnMainWindowClick; IsContextOpen = false; };
                e.Handled = true;
            }
           
        }

        private void SelectedChanged()
        {
            SelectedDevice = this.IsSelected ? this : null;
            if (this.IsSelected) Canvas.SetZIndex(this, 1); else Canvas.SetZIndex(this, 0);
            CustBorderBrush = IsSelected ? Brushes.DarkGreen : Brushes.Black;
        }

        public object Clone()
        {
            return new CustomDevice
            {
                DeviceData = DeviceData,
                CustomBounds = CustomBounds
            };
        }
    }
}