using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace DesktopDog;

/// <summary>The see-through window the dog lives in. It follows the dog around the screen.</summary>
public sealed class DogWindow : OverlayWindow
{
    static readonly TimeSpan Asleep = TimeSpan.FromMilliseconds(66);
    const double StillFrame = 0.015; // about 60 a second is plenty while the dog stays put

    readonly DogView _view = new();
    readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = Asleep };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    TimeSpan _last;
    readonly ManualResetEventSlim _inStep = new(); // set while drawing in step with the screen, not on the slow timer
    volatile bool _closed;

    Vector _grab, _dragSpeed;
    Point _pressedAt, _lastCursor;
    bool _pressed, _dragged;
    double _yardAge = double.MaxValue;
    double _windowsAge;
    List<Ledge> _icons = [], _windows = [];
    BallWindow? _ballWindow;

    public DogBrain Brain { get; } = new(new Random());

    public event Action? Petted;
    public event Action? MenuRequested;

    public DogWindow(double scale)
    {
        Title = "Desktop Dog";
        Content = _view;

        SetScale(scale);
        Brain.Landed += _view.Land;
        Brain.ItemTaken += TakeItem;
        Brain.ItemDelivered += () => _item?.Toss(_binAt);
        Brain.ErrandCancelled += DropItem;
        _timer.Tick += (_, _) => Frame();
        IsVisibleChanged += (_, _) =>
        {
            _last = _clock.Elapsed;
            SetPace(calm: false);
            if (IsVisible) { _ballWindow?.Show(); _item?.Show(); }
            else { _ballWindow?.Hide(); _item?.Hide(); }
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _closed = true;
            _inStep.Set(); // let the thread finish
        };
        new Thread(KeepTime) { IsBackground = true, Name = "Screen refresh" }.Start();
    }

    /// <summary>Moving in step with the screen's own refresh is what makes it look smooth.</summary>
    void SetPace(bool calm)
    {
        bool inStep = IsVisible && !calm;
        _timer.IsEnabled = IsVisible && calm;
        if (inStep) _inStep.Set();
        else _inStep.Reset();
    }

    /// <summary>
    /// Waits for each screen refresh on a thread of its own. WPF's own Rendering event would also keep time,
    /// but it leaves no room for timers and mouse input while it's in use.
    /// </summary>
    void KeepTime()
    {
        int waiting = 0;
        while (true)
        {
            _inStep.Wait();
            if (_closed) return;
            long start = Stopwatch.GetTimestamp();
            if (DwmFlush() != 0 || Stopwatch.GetElapsedTime(start).TotalMilliseconds < 1) Thread.Sleep(4);
            if (Interlocked.Exchange(ref waiting, 1) == 1) continue; // still busy with the last one
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                Volatile.Write(ref waiting, 0);
                if (!_inStep.IsSet || _closed) return;
                if (IsMoving || (_clock.Elapsed - _last).TotalSeconds >= StillFrame) Frame();
            });
        }
    }

    [DllImport("dwmapi.dll")] static extern int DwmFlush();

    bool IsMoving => _pressed || _item != null || Brain.OnErrand
        || Brain.State is DogState.Walk or DogState.Run or DogState.Chase or DogState.Carry or DogState.Airborne or DogState.Held
        || Brain.Ball is { State: BallState.Flying or BallState.InHand };

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DropIn();
    }

    public void SetScale(double scale)
    {
        Brain.Scale = scale;
        _view.SetScale(scale);
        if (Brain.Ball != null) Brain.Ball.Scale = scale;
    }

    /// <summary>Tells the dog where the desktop icons are, in screen pixels.</summary>
    public void SetIcons(List<Ledge> pixels)
    {
        _icons = FromPixels(pixels);
        Brain.Ledges = [.. _icons, .. _windows];
    }

    ItemWindow? _item;
    ImageSource? _itemPicture;
    Point _itemAt, _binAt;
    int _itemCount;

    /// <summary>Raised when a removed file's picture lands in the bin.</summary>
    public event Action? PutInBin;

    public Point MousePosition => CursorPosition();

    public Point FromPixels(PixelSpot spot)
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        return new Point(spot.X / dpi, spot.Y / dpi);
    }

    /// <summary>Sends the dog to carry a file. Without a bin on the desktop, it uses the corner of the screen.</summary>
    public void StartErrand(Point item, Point? bin, ImageSource? picture, int count)
    {
        RefreshYards();
        _itemAt = item;
        _binAt = bin ?? new Point(Brain.Yard.Right - 20, Brain.Yard.Floor - 10);
        (_itemPicture, _itemCount) = (picture, count);
        Brain.StartErrand((_itemAt.X, _itemAt.Y), (_binAt.X, _binAt.Y));
    }

    void TakeItem()
    {
        _item = new ItemWindow(_itemPicture, _itemCount, Brain.Scale, _itemAt);
        _item.InBin += () => { DropItem(); PutInBin?.Invoke(); };
        if (IsVisible) _item.Show();
    }

    void DropItem()
    {
        _item?.Close();
        _item = null;
    }

    public void Wear(Outfit outfit) => _view.Outfit = outfit;

    public void Become(Breed breed) => _view.Breed = breed;

    public bool ClimbWindows { get; set; } = true;

    void LookAtWindows(double dt)
    {
        // Every frame while the dog is off the floor, so it can ride a window; otherwise now and then.
        _windowsAge += dt;
        if (!Brain.OnLedge && Brain.State != DogState.Airborne && _windowsAge < 0.25) return;
        _windowsAge = 0;
        _windows = ClimbWindows ? FromPixels(OpenWindows.FindLedges()) : [];
        Brain.Ledges = [.. _icons, .. _windows];
    }

    List<Ledge> FromPixels(List<Ledge> pixels)
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        return pixels.ConvertAll(l => l with
        {
            Left = l.Left / dpi, Right = l.Right / dpi, Top = l.Top / dpi, WindowLeft = l.WindowLeft / dpi,
        });
    }

    public bool BallIsOut => Brain.Ball != null;

    /// <summary>Drops a ball next to the dog, ready to be thrown.</summary>
    public void BringBall()
    {
        if (Brain.Ball != null) return;
        var ball = new Ball { Scale = Brain.Scale, Yard = Brain.Yard, AllYards = Brain.AllYards };
        ball.PlaceAt(Brain.X + Brain.Facing * 110 * Brain.Scale, Brain.Y - 260);
        Brain.Ball = ball;
        _ballWindow = new BallWindow(ball);
        _ballWindow.Thrown += Brain.Fetch;
        if (IsVisible) _ballWindow.Show();
    }

    public void PutBallAway()
    {
        Brain.Ball = null;
        _ballWindow?.Close();
        _ballWindow = null;
    }

    public void ShowHearts() => _view.ShowHearts();

    public void Say(string text) => _view.Say(text);

    /// <summary>Drops the dog from the top of the screen the mouse is on.</summary>
    public void DropIn()
    {
        var cursor = CursorPosition();
        RefreshYards();
        Brain.PlaceAt(cursor.X, Yards.Locate(Brain.AllYards, Brain.Yard, cursor.X, cursor.Y).Top + 160);
        MoveToDog();
    }

    void Frame()
    {
        var now = _clock.Elapsed;
        // Long gaps happen after sleep or a busy moment; don't let the dog teleport.
        double dt = Math.Min((now - _last).TotalSeconds, 0.05);
        _last = now;
        if (dt <= 0) return;

        if (_pressed) Drag(dt);
        else if ((_yardAge += dt) > 1) RefreshYards();

        MoveBall(dt);
        LookAtWindows(dt);

        // Stand still while being touched, so the dog can't walk out from under the mouse.
        if (!_pressed || _dragged) Brain.Update(dt);
        _view.Update(dt, Brain, _dragSpeed.X);
        MoveToDog();

        if (Brain.Ball is { } ball)
        {
            if (ball.State == BallState.InMouth) ball.MoveTo(Brain.X + _view.Mouth.X, Brain.Y + _view.Mouth.Y);
            _ballWindow?.Follow();
        }

        _item?.Update(dt, new Point(Brain.X + _view.Mouth.X, Brain.Y + _view.Mouth.Y));

        bool calm = Brain.State == DogState.Sleep && (Brain.Ball is null or { State: BallState.Resting });
        SetPace(calm);
    }

    void MoveBall(double dt)
    {
        if (Brain.Ball is not { } ball) return;
        ball.AllYards = Brain.AllYards;
        Brain.ReturnX = CursorPosition().X;
        _ballWindow?.Drag(dt);
        ball.Update(dt);
    }

    void MoveToDog()
    {
        MoveWindow(Brain.X - _view.Origin.X, Brain.Y - _view.Origin.Y);
    }

    void RefreshYards()
    {
        _yardAge = 0;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        Brain.AllYards = WinForms.Screen.AllScreens.Select(s => s.WorkingArea)
            .Select(a => new Yard(a.Left / dpi, a.Top / dpi, a.Right / dpi, a.Bottom / dpi)).ToList();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (_view.IsBubble(e.GetPosition(_view))) { _view.StopTalking(); return; }

        _pressedAt = _lastCursor = CursorPosition();
        _grab = new Vector(Brain.X - _pressedAt.X, Brain.Y - _pressedAt.Y);
        _dragSpeed = default;
        _dragged = false;
        _pressed = CaptureMouse();
    }

    void Drag(double dt)
    {
        var cursor = CursorPosition();
        if (!_dragged)
        {
            // Small movements are a pat, not a pick-up.
            if ((cursor - _pressedAt).Length < 5) return;
            _dragged = true;
            Brain.PickUp();
        }
        _dragSpeed = BlendSpeed(_dragSpeed, cursor - _lastCursor, dt);
        _lastCursor = cursor;
        Brain.MoveHeld(cursor.X + _grab.X, cursor.Y + _grab.Y);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_pressed) return;
        LetGo();
        if (!_dragged) Pet();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_pressed) LetGo();
    }

    void LetGo()
    {
        _pressed = false;
        ReleaseMouseCapture();
        if (_dragged)
        {
            RefreshYards();
            Brain.Release(_dragSpeed.X, _dragSpeed.Y);
        }
        _dragSpeed = default;
    }

    void Pet()
    {
        Brain.Cheer();
        _view.ShowHearts();
        Petted?.Invoke();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        MenuRequested?.Invoke();
    }
}
