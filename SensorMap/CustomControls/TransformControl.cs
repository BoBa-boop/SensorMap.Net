//using SensorMap.Commands.SensorCommands;
//using SensorMap.Interfaces;
//using SensorMap.Services;
//using System.Drawing;
//using System.Windows;
//using System.Windows.Controls;
//using System.Windows.Input;
//using static System.Net.Mime.MediaTypeNames;
//using Control = System.Windows.Controls.Control;
//using Image = System.Windows.Controls.Image;
//using Point = System.Windows.Point;

//namespace SensorMap.CustomControls
//{
//    public class TransformControl : Control
//    {

//        /// <summary>
//        /// Команда выполнения трансформации объекта
//        /// </summary>
//        public ICommand? TransformCommand
//        {
//            get { return (ICommand)GetValue(TransformCommandProperty); }
//            set { SetValue(TransformCommandProperty, value); }
//        }

//        public static readonly DependencyProperty TransformCommandProperty =
//            DependencyProperty.Register("TransformCommand", typeof(ICommand), typeof(TransformControl), new PropertyMetadata(null));



//        public IMapElement? Target
//        {
//            get { return (IMapElement)GetValue(TargetProperty); }
//            set { SetValue(TargetProperty, value); }
//        }

//        public static readonly DependencyProperty TargetProperty =
//            DependencyProperty.Register("Target", typeof(IMapElement), typeof(TransformControl), new PropertyMetadata(null));


//        public double Angle
//        {
//            get { return (double)GetValue(AngleProperty); }
//            set { SetValue(AngleProperty, value); }
//        }

//        public static readonly DependencyProperty AngleProperty =
//            DependencyProperty.Register("Angle", typeof(double), typeof(TransformControl), new PropertyMetadata(0.0));

//        private static readonly (string part, HitType hit)[] 
//            Parts = 
//            { 
//            ("PART_LeftTopMarker",HitType.UpLeft),
//            ("PART_TopMarker", HitType.Top),
//            ("PART_RightTopMarker",HitType.UpRight),
//            ("PART_RightCenterMarker",HitType.Right),
//            ("PART_RightBottomMarker",HitType.BottomRight),
//            ("PART_BottomMarker",HitType.Bottom),
//            ("PART_LeftBottomMarker",HitType.BottomLeft),
//            ("PART_LeftCenterMarker",HitType.Left)
//        };

//        static TransformControl()
//        {
//            DefaultStyleKeyProperty.OverrideMetadata(typeof(TransformControl), new FrameworkPropertyMetadata(typeof(TransformControl)));
//        }

//        private readonly ITransformObject _service = new TransformObjectService();
//        private readonly Dictionary<FrameworkElement, HitType> _handles = new();
//        private Canvas? _canvas;
//        private HitType _activeHit;
//        private FrameworkElement? _activeHandle;
//        private Point _startPoint;
//        private Rect _startBounds;

//        public TransformControl()
//        {

//        }
//        public override void OnApplyTemplate()
//        {
//            base.OnApplyTemplate();

//            foreach (var h in _handles.Keys)
//            {
//                h.PreviewMouseLeftButtonDown -= Handle_Down;
//                h.PreviewMouseMove -= Handle_Move;
//                h.PreviewMouseLeftButtonUp -= Handle_Up;
//            }

//            _handles.Clear();

//            foreach (var (part,hit) in Parts)
//            {
//                if (GetTemplateChild(part) is not FrameworkElement h) continue;
//                _handles[h] = hit;
//                h.PreviewMouseLeftButtonDown += Handle_Down;
//                h.PreviewMouseMove += Handle_Move;
//                h.PreviewMouseLeftButtonUp += Handle_Up;
//            }
//            UpdateCursor();
//        }

//        private void UpdateCursor()
//        {
//            foreach (var (h,hit) in _handles)
//            {
//                h.Cursor = _service.GetCursorForHitType(hit, Angle);
//            }
//        }

//        private void Handle_Move(object sender, System.Windows.Input.MouseEventArgs e)
//        {
//            if (_activeHandle == null || !ReferenceEquals(sender, _activeHandle) || Target == null || _canvas == null) return;
//            Point p = e.GetPosition(_canvas);
//            Rect r = _service.TransformRectangle(_startBounds,_activeHit,p.X - _startPoint.X,p.Y - _startPoint.Y, Angle);

//            SetBounds(r);
//        }

//        private void SetBounds(Rect r)
//        {
//            if (r.IsEmpty) return;
//            {

//                if ((r.Width > 20) && (r.Height > 20))
//                {

//                    Canvas.SetLeft(Target.Element, r.X);
//                    Canvas.SetTop(Target.Element, r.Y);
//                }
//            }
//        }

//        private void Handle_Up(object sender, MouseButtonEventArgs e)
//        {
//            if (_activeHandle == null) return;

//            _activeHandle.ReleaseMouseCapture();
//            _activeHandle = null;
//            e.Handled = true;

//            if (Target != null)
//            {
//                var command = new TransformationSensors(new[] { Target.MapData }, new IMapElement[] { Target }, p => p);
//                if (TransformCommand?.CanExecute(command) == true)
//                {
//                    TransformCommand.Execute(command);
//                }
//            }
//        }



//        private void Handle_Down(object sender, MouseButtonEventArgs e)
//        {
//            if (Target == null) return;
//            _canvas ??= _service.GetParentCanvas(this);
//            if(_canvas == null ) return;
//            _activeHandle = (FrameworkElement)sender;
//            _activeHit = _handles[_activeHandle];
//            _startPoint = e.GetPosition(_canvas);
//            _startBounds = Target.GetCustomBounds();

//            _activeHandle.CaptureMouse();
//            e.Handled = true;
//        }
//    }
//}
using SensorMap.Commands.SensorCommands;
using SensorMap.Interfaces;
using SensorMap.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Control = System.Windows.Controls.Control;
using Image = System.Windows.Controls.Image;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;

namespace SensorMap.CustomControls
{
    public class TransformControl : Control
    {
        public ICommand? TransformCommand
        {
            get => (ICommand?)GetValue(TransformCommandProperty);
            set => SetValue(TransformCommandProperty, value);
        }
        public static readonly DependencyProperty TransformCommandProperty =
            DependencyProperty.Register(nameof(TransformCommand), typeof(ICommand),
                typeof(TransformControl), new PropertyMetadata(null));

        public IMapElement? Target
        {
            get => (IMapElement?)GetValue(TargetProperty);
            set => SetValue(TargetProperty, value);
        }
        public static readonly DependencyProperty TargetProperty =
            DependencyProperty.Register(nameof(Target), typeof(IMapElement),
                typeof(TransformControl), new PropertyMetadata(null));

        public double Angle
        {
            get => (double)GetValue(AngleProperty);
            set => SetValue(AngleProperty, value);
        }
        public static readonly DependencyProperty AngleProperty =
            DependencyProperty.Register(nameof(Angle), typeof(double), typeof(TransformControl),
                new PropertyMetadata(0.0, (d, _) => ((TransformControl)d).UpdateCursor()));

        private static readonly (string part, HitType hit)[] Parts =
        {
            ("PART_LeftTopMarker",     HitType.UpLeft),
            ("PART_TopMarker",         HitType.Top),
            ("PART_RightTopMarker",    HitType.UpRight),
            ("PART_RightCenterMarker", HitType.Right),
            ("PART_RightBottomMarker", HitType.BottomRight),
            ("PART_BottomMarker",      HitType.Bottom),
            ("PART_LeftBottomMarker",  HitType.BottomLeft),
            ("PART_LeftCenterMarker",  HitType.Left)
        };

        static TransformControl()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(TransformControl),
                new FrameworkPropertyMetadata(typeof(TransformControl)));
        }

        private readonly ITransformObject _service = new TransformObjectService();
        private readonly Dictionary<FrameworkElement, HitType> _handles = new();
        private Canvas? _canvas;
        private HitType _activeHit;
        private Image? _image;
        private FrameworkElement? _activeHandle;
        private Point _startPoint;
        private Rect _startBounds;
        private bool _changed;
        private bool isCaptured;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            foreach (var h in _handles.Keys)
            {
                h.PreviewMouseLeftButtonDown -= Handle_Down;
                h.PreviewMouseMove -= Handle_Move;
                h.PreviewMouseLeftButtonUp -= Handle_Up;
            }
            _handles.Clear();

            foreach (var (part, hit) in Parts)
            {
                if (GetTemplateChild(part) is not FrameworkElement h) continue;
                _handles[h] = hit;
                h.PreviewMouseLeftButtonDown += Handle_Down;
                h.PreviewMouseMove += Handle_Move;
                h.PreviewMouseLeftButtonUp += Handle_Up;
            }
            UpdateCursor();
        }

        private void UpdateCursor()
        {
            foreach (var (h, hit) in _handles)
                h.Cursor = _service.GetCursorForHitType(hit, Angle);
        }

        private void Handle_Down(object sender, MouseButtonEventArgs e)
        {
            if (Target == null) return;
            _canvas = Target.Element.Parent as Canvas;
            if (_canvas == null) return;
            _image = _canvas.Children.OfType<Image>().FirstOrDefault();
            _activeHandle = (FrameworkElement)sender;
            _activeHit = _handles[_activeHandle];
            _startPoint = e.GetPosition(_canvas);
            _startBounds = Target.GetCustomBounds();
            _changed = false;

            isCaptured = _activeHandle.CaptureMouse();
            e.Handled = true;
        }

        private void Handle_Move(object sender, MouseEventArgs e)
        {
            if (_activeHandle == null || !ReferenceEquals(sender, _activeHandle)
                || Target == null || _canvas == null || isCaptured==false) return;

            Point p = e.GetPosition(_canvas);
            Rect r = _service.TransformRectangle(_startBounds, _activeHit,
                                                 p.X - _startPoint.X, p.Y - _startPoint.Y, Angle);

            if (r.IsEmpty || r.Width <= 40 || r.Height <= 20) return;
            if(_image==null) return;
            if (!GeometryHelper.FitsInImage(r, Angle, _image.ActualWidth, _image.ActualHeight)) return;
            //bool Hor_Border_Not_Intersect = r.X > 2 && r.X < _image.ActualWidth - r.Width;
            //bool Ver_Border_Not_Intersect = r.Y > 2 && r.Y < _image.ActualHeight - r.Height;
            //if ((Hor_Border_Not_Intersect && Ver_Border_Not_Intersect)==false) return;
            Canvas.SetLeft(Target.Element, r.X);
            Canvas.SetTop(Target.Element, r.Y);
            Target.SetCustomBounds(r);
            _changed = true;

            e.Handled = true;
        }

        private void Handle_Up(object sender, MouseButtonEventArgs e)
        {
            if (_activeHandle == null) return;

            _activeHandle.ReleaseMouseCapture();
            isCaptured = false;
            _activeHandle = null;
            e.Handled = true;

            if (_changed && Target != null)
            {
                var command = new TransformationSensors(
                    new[] { Target.MapData }, new IMapElement[] { Target }, p => p);

                if (TransformCommand?.CanExecute(command) == true)
                    TransformCommand.Execute(command);
            }
            _changed = false;
        }
    }
    public static class GeometryHelper
    {
        public static Rect GetRotatedBounds(Rect r, double angleDeg)
        {
            if(angleDeg %360 ==0) return r;

            double rad = angleDeg * Math.PI / 180;
            double cos = Math.Abs(Math.Cos(rad));
            double sin = Math.Abs(Math.Sin(rad));

            double w = r.Width * cos + r.Height * sin;
            double h = r.Width * sin + r.Height*cos;
            double cx = r.X + r.Width / 2;
            double cy = r.Y + r.Height / 2;

            return new Rect(cx - w/2,cy - h/2, w, h);
        }

        public static bool FitsInImage(Rect r, double angleDeg, double width, double height)
        {
            var b = GetRotatedBounds(r, angleDeg);
            return b.Left > 2 && b.Top > 2 && b.Right < width && b.Bottom < height;
        }
    }
}
