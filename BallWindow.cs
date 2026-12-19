using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace DesktopDog;

/// <summary>Shows the ball and lets the mouse grab and throw it.</summary>
public sealed class BallWindow : OverlayWindow
{
    sealed class BallView(Ball ball) : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc) =>
            DogArt.DrawBall(dc, new Point(Width / 2, Height / 2), ball.Radius, ball.Angle);
    }

    readonly Ball _ball;
    readonly BallView _view;
    Vector _grab, _speed;
    Point _lastCursor, _pressedAt;
    bool _holding;

    /// <summary>Raised when the user lets go of the ball.</summary>
    public event Action? Thrown;

    public BallWindow(Ball ball)
    {
        Title = "Desktop Dog Ball";
        _ball = ball;
        _view = new BallView(ball);
        Content = _view;
        Follow();
    }

    /// <summary>Call every frame, before the ball moves.</summary>
    public void Drag(double dt)
    {
        if (!_holding) return;
        var cursor = CursorPosition();
        _speed = BlendSpeed(_speed, cursor - _lastCursor, dt);
        _lastCursor = cursor;
        _ball.MoveTo(cursor.X + _grab.X, cursor.Y + _grab.Y);
    }

    /// <summary>Call every frame, after the ball has moved.</summary>
    public void Follow()
    {
        double size = Math.Ceiling(_ball.Radius * 2 + 6);
        if (_view.Width != size) _view.Width = _view.Height = size;
        MoveWindow(_ball.X - size / 2, _ball.Y - size / 2);
        _view.InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _pressedAt = _lastCursor = CursorPosition();
        _grab = new Vector(_ball.X - _pressedAt.X, _ball.Y - _pressedAt.Y);
        _speed = default;
        if (!CaptureMouse()) return;
        _holding = true;
        _ball.Grab();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        // A plain click is a small toss, for anyone who doesn't feel like throwing.
        if (_holding && (CursorPosition() - _pressedAt).Length < 5)
            _speed = new Vector(Random.Shared.Next(2) == 0 ? -700 : 700, -900);
        LetGo();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        LetGo();
    }

    void LetGo()
    {
        if (!_holding) return;
        _holding = false;
        ReleaseMouseCapture();
        _ball.Throw(_speed.X, _speed.Y);
        Thrown?.Invoke();
    }
}
