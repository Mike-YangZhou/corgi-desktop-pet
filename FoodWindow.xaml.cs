using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CorgiDesktopPet;

public partial class FoodWindow : Window
{
    private readonly Func<Rect, bool> _canFeed;
    private readonly Action<Rect, bool> _drop;
    private bool _dragging;
    private bool _wasOverMouth;
    private Point _mouseDownScreen;
    private Point _windowStart;

    public FoodType FoodType { get; }

    public FoodWindow(FoodType foodType, BitmapSource icon, Func<Rect, bool> canFeed, Action<Rect, bool> drop)
    {
        InitializeComponent();
        FoodType = foodType;
        FoodImage.Source = icon;
        _canFeed = canFeed;
        _drop = drop;
        MouseLeftButtonDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseUp;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _mouseDownScreen = PointToScreen(e.GetPosition(this));
        _windowStart = new Point(Left, Top);
        CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || e.LeftButton != MouseButtonState.Pressed) return;
        var current = PointToScreen(e.GetPosition(this));
        var deviceDelta = current - _mouseDownScreen;
        var source = PresentationSource.FromVisual(this);
        var dipDelta = source?.CompositionTarget?.TransformFromDevice.Transform(deviceDelta) ?? deviceDelta;
        Left = _windowStart.X + dipDelta.X;
        Top = _windowStart.Y + dipDelta.Y;
        var canFeed = _canFeed(Bounds);
        _wasOverMouth |= canFeed;
        GlowBorder.BorderBrush = canFeed ? new SolidColorBrush(Color.FromRgb(255, 190, 45)) : Brushes.Transparent;
        FoodImage.Opacity = canFeed ? 1 : .9;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();
        _drop(Bounds, _wasOverMouth || _canFeed(Bounds));
        e.Handled = true;
    }

    private Rect Bounds => new(Left, Top, Width, Height);
}
