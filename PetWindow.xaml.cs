using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CorgiDesktopPet;

public partial class PetWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(60) };
    private readonly Random _random = new();
    private readonly PetSettings _settings;
    private readonly BitmapSource[,] _frames = new BitmapSource[4, 4];
    private readonly BitmapSource[,] _extraFrames = new BitmapSource[4, 4];
    private readonly BitmapSource[,] _feedingFrames = new BitmapSource[4, 4];
    private readonly BitmapSource[] _foodIcons = new BitmapSource[3];
    private PetState _state = PetState.Idle;
    private int _stateTicks;
    private int _stateDurationTicks = 60;
    private int _idleTicks;
    private int _direction = 1;
    private double _moveX = 1;
    private double _moveY;
    private PetState _lastActivity = PetState.Idle;
    private FoodWindow? _foodWindow;
    private System.Windows.Controls.MenuItem? _fullnessMenu;
    private bool _dragging;
    private bool _closing;
    private System.Windows.Point _mouseDownScreen;
    private System.Windows.Point _windowStart;

    public PetWindow()
    {
        InitializeComponent();
        _settings = SettingsStore.Load();
        Topmost = _settings.Topmost;
        ApplySize(_settings.Size, false);
        LoadFrames("pack://application:,,,/Assets/corgi-sprites-clean.png", _frames);
        LoadFrames("pack://application:,,,/Assets/corgi-extra-sprites-clean.png", _extraFrames);
        LoadFrames("pack://application:,,,/Assets/corgi-feeding-sprites-clean.png", _feedingFrames);
        LoadFoodIcons();
        ApplyFullnessDecay();
        SetState(PetState.Walking);
        BuildContextMenu();
        Loaded += OnLoaded;
        Closing += OnClosing;
        PetSurface.MouseLeftButtonDown += OnMouseDown;
        PetSurface.MouseMove += OnMouseMove;
        PetSurface.MouseLeftButtonUp += OnMouseUp;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private static void LoadFrames(string resourceUri, BitmapSource[,] destination)
    {
        var atlas = new BitmapImage();
        atlas.BeginInit(); atlas.UriSource = new Uri(resourceUri, UriKind.Absolute); atlas.CacheOption = BitmapCacheOption.OnLoad; atlas.EndInit(); atlas.Freeze();
        for (var row = 0; row < 4; row++)
        for (var col = 0; col < 4; col++)
        {
            var x1 = (int)Math.Round(col * atlas.PixelWidth / 4d);
            var x2 = (int)Math.Round((col + 1) * atlas.PixelWidth / 4d);
            var y1 = (int)Math.Round(row * atlas.PixelHeight / 4d);
            var y2 = (int)Math.Round((row + 1) * atlas.PixelHeight / 4d);
            var crop = new CroppedBitmap(atlas, new Int32Rect(x1, y1, x2 - x1, y2 - y1));
            crop.Freeze(); destination[row, col] = crop;
        }
    }

    private void LoadFoodIcons()
    {
        var atlas = new BitmapImage();
        atlas.BeginInit();
        atlas.UriSource = new Uri("pack://application:,,,/Assets/food-icons.png", UriKind.Absolute);
        atlas.CacheOption = BitmapCacheOption.OnLoad;
        atlas.EndInit(); atlas.Freeze();
        for (var index = 0; index < 3; index++)
        {
            var left = (int)Math.Round(index * atlas.PixelWidth / 3d);
            var right = (int)Math.Round((index + 1) * atlas.PixelWidth / 3d);
            var crop = new CroppedBitmap(atlas, new Int32Rect(left, 0, right - left, atlas.PixelHeight));
            crop.Freeze(); _foodIcons[index] = crop;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_settings.Left is double left && _settings.Top is double top)
        { Left = left; Top = top; }
        else ResetPosition(false);
        ClampToCurrentScreen();
    }

    private void BuildContextMenu()
    {
        var menu = new System.Windows.Controls.ContextMenu();
        var pause = new System.Windows.Controls.MenuItem { Header = _settings.Paused ? "继续活动" : "暂停活动" };
        pause.Click += (_, _) => { _settings.Paused = !_settings.Paused; pause.Header = _settings.Paused ? "继续活动" : "暂停活动"; SetState(PetState.Idle); Save(); };
        var topmost = new System.Windows.Controls.MenuItem { Header = "始终置顶", IsCheckable = true, IsChecked = Topmost };
        topmost.Click += (_, _) => { Topmost = topmost.IsChecked; _settings.Topmost = Topmost; if (_foodWindow is not null) _foodWindow.Topmost = Topmost; Save(); };
        _fullnessMenu = new System.Windows.Controls.MenuItem { IsEnabled = false };
        UpdateFullnessMenu();
        var foodMenu = new System.Windows.Controls.MenuItem { Header = "拿出食物" };
        foreach (var (label, type) in new[] { ("狗粮（+35）", FoodType.Kibble), ("肉骨头（+30）", FoodType.Bone), ("小饼干（+15）", FoodType.Biscuit) })
        {
            var item = new System.Windows.Controls.MenuItem { Header = label };
            item.Click += (_, _) => SpawnFood(type);
            foodMenu.Items.Add(item);
        }
        var sizes = new System.Windows.Controls.MenuItem { Header = "桌宠大小" };
        foreach (var (label, size) in new[] { ("小（120px）", PetSize.Small), ("中（180px）", PetSize.Medium), ("大（240px）", PetSize.Large) })
        {
            var item = new System.Windows.Controls.MenuItem { Header = label, IsCheckable = true, IsChecked = _settings.Size == size };
            item.Click += (_, _) => { ApplySize(size, true); foreach (System.Windows.Controls.MenuItem sibling in sizes.Items) sibling.IsChecked = ReferenceEquals(sibling, item); };
            sizes.Items.Add(item);
        }
        var reset = new System.Windows.Controls.MenuItem { Header = "恢复默认位置" };
        reset.Click += (_, _) => ResetPosition(true);
        var exit = new System.Windows.Controls.MenuItem { Header = "退出柯基" };
        exit.Click += (_, _) => ExitApplication();
        menu.Items.Add(_fullnessMenu); menu.Items.Add(foodMenu);
        menu.Items.Add(new System.Windows.Controls.Separator());
        menu.Items.Add(pause); menu.Items.Add(topmost); menu.Items.Add(sizes);
        menu.Items.Add(new System.Windows.Controls.Separator()); menu.Items.Add(reset);
        menu.Items.Add(new System.Windows.Controls.Separator()); menu.Items.Add(exit);
        PetSurface.ContextMenu = menu;
        menu.Opened += (_, _) => { ApplyFullnessDecay(); UpdateFullnessMenu(); };
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_dragging) { BobTransform.Y = 0; ShowFrame(3, 3); return; }
        if (_settings.Paused && !IsFeedingState(_state)) { BobTransform.Y = 0; ShowFrame(0, 0); return; }
        _stateTicks++; _idleTicks++;
        if (_stateTicks % 100 == 0) { ApplyFullnessDecay(); UpdateFullnessMenu(); }
        UpdateMotion();
        UpdateFeedingOverlay();
        switch (_state)
        {
            case PetState.Idle:
                var idleCycle = _idleTicks % 240;
                // Most of the time the corgi rests naturally. Breathing and blinking are brief accents.
                ShowFrame(0, idleCycle is >= 80 and < 88 ? 1 : idleCycle is >= 170 and < 174 ? 2 : 0);
                if (_idleTicks > 260 && _stateTicks >= _stateDurationTicks) SetState(_random.Next(2) == 0 ? PetState.Lying : PetState.CurlNap);
                else if (_stateTicks >= _stateDurationTicks) SetState(PickRandomActivity());
                break;
            case PetState.Walking:
                ShowFrame(1, (_stateTicks / 2) % 4); MoveStep();
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Wagging:
                ShowFrame(2, (_stateTicks / 4) % 2);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.HeadTilt:
                ShowFrame(2, 2);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Happy:
                ShowFrame(2, 3);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Lying:
                ShowFrame(3, 0);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Sleeping);
                break;
            case PetState.Sleeping:
                ShowFrame(3, 1);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Waking);
                break;
            case PetState.Waking:
                ShowFrame(3, 2);
                if (_stateTicks >= _stateDurationTicks) { _idleTicks = 0; SetState(PetState.Idle); }
                break;
            case PetState.Sitting:
                ShowExtraFrame(0, 0);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Looking:
                ShowExtraFrame(0, (_stateTicks / 5) % 2 + 1);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Surprised:
                ShowExtraFrame(0, 3);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.PlayingBow:
                ShowExtraFrame(1, (_stateTicks / 6) % 2);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Hopping:
                ShowExtraFrame(1, (_stateTicks / 4) % 2 + 2);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Scratching:
                ShowExtraFrame(2, (_stateTicks / 5) % 2);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Rolling:
                ShowExtraFrame(2, (_stateTicks / 7) % 2 + 2);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.OfferingPaw:
                ShowExtraFrame(3, 0);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.Shy:
                ShowExtraFrame(3, 1);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Idle);
                break;
            case PetState.CurlNap:
                ShowExtraFrame(3, 3);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Waking);
                break;
            case PetState.SmellingFood:
                ShowFeedingFrame(0, (_stateTicks / 5) % 2 + 1);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Eating);
                break;
            case PetState.Eating:
                ShowFeedingFrame((_stateTicks / 5) % 2, (_stateTicks / 5) % 2 == 0 ? 3 : 0);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Chewing);
                break;
            case PetState.Chewing:
                ShowFeedingFrame(1, (_stateTicks / 4) % 2 + 2);
                if (_stateTicks >= _stateDurationTicks) SetState(PetState.Licking);
                break;
            case PetState.Licking:
                ShowFeedingFrame(2, (_stateTicks / 5) % 2 + 1);
                if (_stateTicks >= _stateDurationTicks) SetState(_settings.Paused ? PetState.Idle : PickRandomActivity());
                break;
        }
    }

    private void MoveStep()
    {
        var bounds = GetCurrentWorkArea();
        Left += _moveX * 1.15;
        Top += _moveY * 1.15;
        if (Left < bounds.Left) { Left = bounds.Left; _moveX = Math.Abs(_moveX); }
        if (Left + Width > bounds.Right) { Left = bounds.Right - Width; _moveX = -Math.Abs(_moveX); }
        if (Top < bounds.Top) { Top = bounds.Top; _moveY = Math.Abs(_moveY); }
        if (Top + Height > bounds.Bottom) { Top = bounds.Bottom - Height; _moveY = -Math.Abs(_moveY); }
        if (Math.Abs(_moveX) > 0.08) _direction = _moveX >= 0 ? 1 : -1;
        FacingTransform.ScaleX = _direction;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        Wake(); _mouseDownScreen = PointToScreen(e.GetPosition(this)); _windowStart = new System.Windows.Point(Left, Top);
        _dragging = true; SetState(PetState.Dragging); PetSurface.CaptureMouse(); e.Handled = true;
    }

    private void OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_dragging || e.LeftButton != MouseButtonState.Pressed) return;
        var current = PointToScreen(e.GetPosition(this));
        var deviceDelta = current - _mouseDownScreen;
        var source = PresentationSource.FromVisual(this);
        var dipDelta = source?.CompositionTarget?.TransformFromDevice.Transform(deviceDelta) ?? deviceDelta;
        Left = _windowStart.X + dipDelta.X;
        Top = _windowStart.Y + dipDelta.Y;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        var current = PointToScreen(e.GetPosition(this));
        var wasClick = (current - _mouseDownScreen).Length < 7;
        _dragging = false; PetSurface.ReleaseMouseCapture(); ClampToCurrentScreen(); Save();
        SetState(wasClick ? new[] { PetState.Wagging, PetState.HeadTilt, PetState.Happy, PetState.OfferingPaw, PetState.Surprised }[_random.Next(5)] : PetState.Idle);
        e.Handled = true;
    }

    private void Wake() { _idleTicks = 0; if (_state is PetState.Sleeping or PetState.Lying or PetState.CurlNap) SetState(PetState.Waking); }
    private static bool IsFeedingState(PetState state) => state is PetState.SmellingFood or PetState.Eating or PetState.Chewing or PetState.Licking;

    private void SpawnFood(FoodType type)
    {
        _foodWindow?.Close();
        var iconIndex = type switch { FoodType.Kibble => 0, FoodType.Bone => 1, _ => 2 };
        FoodWindow? window = null;
        window = new FoodWindow(type, _foodIcons[iconIndex], IsMouthHit, (_, wasAccepted) =>
        {
            window?.Close();
            if (ReferenceEquals(_foodWindow, window)) _foodWindow = null;
            if (wasAccepted) BeginFeeding(type);
        })
        {
            Owner = this,
            Topmost = Topmost
        };
        var size = Math.Clamp(Width * .42, 58, 90);
        window.Width = size; window.Height = size;
        var bounds = GetCurrentWorkArea();
        window.Left = Math.Clamp(_direction >= 0 ? Left + Width * .72 : Left - size * .3, bounds.Left, bounds.Right - size);
        window.Top = Math.Clamp(Top + Height * .58, bounds.Top, bounds.Bottom - size);
        window.Closed += (_, _) => { if (ReferenceEquals(_foodWindow, window)) _foodWindow = null; };
        _foodWindow = window;
        window.Show();
    }

    private bool IsMouthHit(Rect foodBounds)
    {
        var mouth = new Point(Left + Width * (_direction >= 0 ? .70 : .30), Top + Height * .43);
        var hitArea = new Rect(mouth.X - Width * .30, mouth.Y - Height * .25, Width * .60, Height * .50);
        return hitArea.IntersectsWith(foodBounds);
    }

    private void BeginFeeding(FoodType type)
    {
        ApplyFullnessDecay();
        _settings.Fullness = Math.Min(100, _settings.Fullness + type switch
        {
            FoodType.Kibble => 35,
            FoodType.Bone => 30,
            _ => 15
        });
        _settings.LastFullnessUpdateUtc = DateTime.UtcNow;
        UpdateFullnessMenu();
        Save();
        var iconIndex = type switch { FoodType.Kibble => 0, FoodType.Bone => 1, _ => 2 };
        FoodOverlay.Source = _foodIcons[iconIndex];
        FoodOverlay.Width = Height * .36;
        FoodOverlay.Height = Height * .36;
        FoodOverlay.Opacity = 1;
        FoodOverlay.Visibility = Visibility.Visible;
        SetState(PetState.SmellingFood);
    }

    private void ApplyFullnessDecay()
    {
        var now = DateTime.UtcNow;
        var last = _settings.LastFullnessUpdateUtc;
        if (last == default || last > now) last = now;
        var elapsedHours = Math.Max(0, (now - last).TotalHours);
        _settings.Fullness = Math.Clamp(_settings.Fullness - elapsedHours * 50, 0, 100);
        _settings.LastFullnessUpdateUtc = now;
    }

    private void UpdateFullnessMenu()
    {
        if (_fullnessMenu is not null)
            _fullnessMenu.Header = $"饱腹度：{Math.Round(_settings.Fullness):0}%";
    }

    private PetState PickRandomActivity()
    {
        PetState[] activities =
        {
            PetState.Walking, PetState.Walking, PetState.Walking, PetState.Walking,
            PetState.Walking, PetState.Walking, PetState.Walking, PetState.Walking,
            PetState.Walking, PetState.Walking, PetState.Walking, PetState.Walking,
            PetState.Wagging, PetState.HeadTilt,
            PetState.Happy, PetState.Sitting, PetState.Looking, PetState.Surprised,
            PetState.PlayingBow, PetState.Hopping, PetState.Scratching, PetState.Rolling,
            PetState.OfferingPaw, PetState.Shy
        };
        PetState selected;
        do selected = activities[_random.Next(activities.Length)];
        while (selected == _lastActivity && activities.Length > 1);
        _lastActivity = selected;
        return selected;
    }

    private void SetState(PetState state)
    {
        var wasFeeding = IsFeedingState(_state);
        // Idle is reserved for an explicit pause. During normal operation, actions flow continuously.
        if (state == PetState.Idle && !_settings.Paused)
            state = PickRandomActivity();
        _state = state; _stateTicks = 0;
        if (wasFeeding && !IsFeedingState(state))
            FoodOverlay.Visibility = Visibility.Collapsed;
        if (IsFeedingState(state))
        {
            _stateDurationTicks = 15; // Four stages total about 3.6 seconds.
        }
        else if (state == PetState.Walking)
        {
            var angle = _random.NextDouble() * Math.PI * 2;
            _moveX = Math.Cos(angle);
            _moveY = Math.Sin(angle);
            _direction = _moveX >= 0 ? 1 : -1;
            _stateDurationTicks = _random.Next(200, 401); // 12-24 seconds.
        }
        else
        {
            _stateDurationTicks = 33; // 33 x 60 ms = 1.98 seconds.
        }
    }

    private void UpdateMotion()
    {
        BobTransform.Y = _state switch
        {
            PetState.Walking => Math.Sin(_stateTicks * Math.PI / 4) * 1.8,
            PetState.Hopping => -Math.Abs(Math.Sin(_stateTicks * Math.PI / 8)) * 5.0,
            PetState.Wagging or PetState.Happy => Math.Sin(_stateTicks * Math.PI / 12) * 0.8,
            _ => 0
        };
    }

    private void UpdateFeedingOverlay()
    {
        if (_state is not (PetState.SmellingFood or PetState.Eating))
        {
            if (_state is PetState.Chewing or PetState.Licking)
                FoodOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        FoodOverlay.Visibility = Visibility.Visible;
        var progress = Math.Clamp(_stateTicks / (double)Math.Max(1, _stateDurationTicks), 0, 1);
        var horizontal = _state == PetState.SmellingFood ? .30 - progress * .12 : .18;
        FoodOverlayTransform.X = _direction * Width * horizontal;
        FoodOverlayTransform.Y = -Height * .08;
        FoodOverlay.Opacity = _state == PetState.Eating ? 1 - progress : 1;
    }
    private void ShowFrame(int row, int col) { PetImage.Source = _frames[row, col]; }
    private void ShowExtraFrame(int row, int col) { PetImage.Source = _extraFrames[row, col]; }
    private void ShowFeedingFrame(int row, int col) { PetImage.Source = _feedingFrames[row, col]; }

    private void ApplySize(PetSize size, bool save)
    {
        _settings.Size = size;
        Height = size switch { PetSize.Small => 120, PetSize.Large => 240, _ => 180 };
        Width = Height;
        if (FoodOverlay.Visibility == Visibility.Visible)
            FoodOverlay.Width = FoodOverlay.Height = Height * .36;
        if (IsLoaded) ClampToCurrentScreen();
        if (save) Save();
    }

    private void ClampToCurrentScreen()
    {
        var b = GetCurrentWorkArea();
        Left = Math.Min(Math.Max(Left, b.Left), b.Right - Width);
        Top = Math.Min(Math.Max(Top, b.Top), b.Bottom - Height);
    }

    private void ResetPosition(bool save)
    {
        var b = GetCurrentWorkArea();
        Left = b.Right - Width - 28; Top = b.Bottom - Height - 18;
        if (save) Save();
    }

    private Rect GetCurrentWorkArea()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return SystemParameters.WorkArea;

        var monitor = MonitorFromWindow(handle, 2); // nearest monitor
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return SystemParameters.WorkArea;

        var source = PresentationSource.FromVisual(this);
        var fromDevice = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var topLeft = fromDevice.Transform(new System.Windows.Point(info.Work.Left, info.Work.Top));
        var bottomRight = fromDevice.Transform(new System.Windows.Point(info.Work.Right, info.Work.Bottom));
        return new Rect(topLeft, bottomRight);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    private void Save()
    {
        _settings.Left = Left; _settings.Top = Top; _settings.Topmost = Topmost;
        SettingsStore.Save(_settings);
    }

    public void WakeAndShow()
    {
        Show(); Topmost = true; Activate(); Topmost = _settings.Topmost; Wake();
    }

    private void ExitApplication()
    {
        _closing = true; _timer.Stop(); _foodWindow?.Close(); ApplyFullnessDecay(); Save(); Close(); System.Windows.Application.Current.Shutdown();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_closing) { e.Cancel = true; Hide(); return; }
        _timer.Stop(); Save();
    }
}
