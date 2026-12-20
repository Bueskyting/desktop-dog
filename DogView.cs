using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace DesktopDog;

/// <summary>Puts the dog, its speech bubble and little effects such as hearts on screen.</summary>
public sealed class DogView : FrameworkElement
{
    const double BubbleRoom = 96;
    const double RoomBelow = 22; // for paws and tail when the dog swings from your hand or flips
    static readonly Typeface Font = new("Segoe UI Semibold");
    static readonly Brush BubbleFill = Brushes.White;
    static readonly Brush BubbleInk = new SolidColorBrush(Color.FromRgb(0x3B, 0x2A, 0x24));
    static readonly Pen BubblePen = new(new SolidColorBrush(Color.FromRgb(0x5B, 0x3A, 0x2B)), 2) { LineJoin = PenLineJoin.Round };

    sealed class Particle
    {
        public DogEffect Kind;
        public double X, Y, Vx, Vy, Age, Life, Size;
    }

    readonly Random _random = new();
    readonly List<Particle> _particles = [];
    readonly DogAnimator _animator = new();
    double _untilEffect, _scale = 1, _bubbleLeft, _screenTop;
    int _facing = 1;
    const double TurnTime = 0.2;
    double _turn = 1; // goes between -1 and 1 as the dog turns around, with 0 facing us

    public Outfit Outfit { get; set; }
    public Breed Breed { get; set; }

    /// <summary>The current pose, at this breed's height.</summary>
    Pose Pose => Coat.Of(Breed).Fit(_animator.Pose);

    public string? Speech { get; private set; }
    double _bubbleAge;

    public DogView() => SetScale(1);

    public void SetScale(double scale)
    {
        _scale = scale;
        Width = Math.Max(230, 250 * scale);
        Height = BubbleRoom + (127 + RoomBelow) * scale;
        InvalidateVisual();
    }

    /// <summary>The point between the dog's feet, inside this view.</summary>
    public Point Origin => new(Width / 2, Height - RoomBelow * _scale);

    public void Say(string text)
    {
        Speech = text;
        _bubbleAge = 0;
    }

    public void StopTalking() => Speech = null;

    /// <summary>True if a click landed on the bubble and not on the dog.</summary>
    public bool IsBubble(Point point) => Speech != null && point.Y < BubbleBottom;

    double BubbleBottom => Math.Max(BubbleRoom - 8, Origin.Y + (Pose.HeadY - 48) * _scale);

    /// <summary>Where a ball in the dog's mouth goes, measured from between its feet.</summary>
    public Vector Mouth
    {
        get
        {
            var pose = Pose;
            var mouth = new RotateTransform(pose.HeadRot).Transform(new Point(27, 12));
            return new Vector((pose.HeadX + mouth.X) * _turn * _scale, (pose.HeadY + mouth.Y - _animator.Hop) * _scale);
        }
    }

    public void Land(double impact) => _animator.Land(impact);

    public void ShowHearts()
    {
        for (int i = 0; i < 5; i++)
            Spawn(DogEffect.Heart, -30 + i * 18, -85 - _random.NextDouble() * 12, (i - 2) * 12, -45, 1.3, 1.1);
    }

    public void Update(double dt, DogBrain brain, double dragSpeedX)
    {
        _facing = brain.Facing;
        // In the air there's nothing to push off from, so no turning on the spot.
        if (brain.State is DogState.Airborne or DogState.Held) _turn = _facing;
        else _turn = Math.Clamp(_turn + _facing * 2 * dt / TurnTime, -1, 1);
        _animator.Update(dt, brain, dragSpeedX);

        if (Speech != null)
        {
            _bubbleAge += dt;
            if (_bubbleAge > 4 + Speech.Length * 0.05) Speech = null;
        }

        _untilEffect -= dt;
        if (_untilEffect <= 0)
        {
            var head = Pose;
            if (brain.State == DogState.Sleep)
            {
                Spawn(DogEffect.Zed, head.HeadX + 12, head.HeadY - 26, 9, -16, 2.6, 1.1);
                _untilEffect = 1.5;
            }
            else if (brain.State == DogState.Hot)
            {
                Spawn(DogEffect.Sweat, head.HeadX - 16, head.HeadY - 16, -32, -30, 0.8, 0.9);
                _untilEffect = 0.7;
            }
        }

        foreach (var p in _particles)
        {
            p.Age += dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            if (p.Kind == DogEffect.Sweat) p.Vy += 160 * dt;
        }
        _particles.RemoveAll(p => p.Age >= p.Life);

        // Keep the bubble on screen when the dog is against a wall.
        _bubbleLeft = 0;
        _screenTop = brain.Yard.Top - (brain.Y - Origin.Y);
        double left = brain.X - Width / 2, right = brain.X + Width / 2;
        if (left < brain.Yard.Left) _bubbleLeft = brain.Yard.Left - left;
        else if (right > brain.Yard.Right) _bubbleLeft = brain.Yard.Right - right;

        InvalidateVisual();
    }

    void Spawn(DogEffect kind, double x, double y, double vx, double vy, double life, double size) =>
        _particles.Add(new Particle { Kind = kind, X = x, Y = y, Vx = vx, Vy = vy, Life = life, Size = size });

    public void Freeze(Pose pose, string? speech = null)
    {
        _animator.Freeze(pose);
        Speech = speech;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var origin = Origin;
        dc.PushTransform(new TranslateTransform(origin.X, origin.Y));
        dc.PushTransform(new RotateTransform(_animator.Swing, 0, -75 * _scale));
        // Side view, slightly narrower while turning; then the front view; then the other side.
        bool front = Math.Abs(_turn) < 0.55;
        double width = front ? 1 : (0.72 + 0.28 * (Math.Abs(_turn) - 0.55) / 0.45) * Math.Sign(_turn);
        dc.PushTransform(new ScaleTransform(width * _scale, _scale));
        dc.PushTransform(new TranslateTransform(0, -_animator.Hop));
        dc.PushTransform(new ScaleTransform(1 + _animator.Squash * 0.16, 1 - _animator.Squash * 0.24));
        if (front) DogArt.DrawFront(dc, _animator, _turn / 0.55, Outfit, Breed);
        else DogArt.Draw(dc, _animator, Outfit, Breed);
        for (int i = 0; i < 5; i++) dc.Pop();

        foreach (var p in _particles)
        {
            double fade = Math.Min(1, (p.Life - p.Age) / (p.Life * 0.4));
            var at = new Point(origin.X + p.X * _facing * _scale, origin.Y + p.Y * _scale);
            DogArt.DrawEffect(dc, p.Kind, at, p.Size * _scale * Math.Min(1, 0.4 + p.Age * 3), fade);
        }

        if (Speech != null) DrawBubble(dc, Speech, origin);
    }

    void DrawBubble(DrawingContext dc, string speech, Point origin)
    {
        var text = new FormattedText(speech, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Font, 13,
            BubbleInk, VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = 145, MaxLineCount = 4, Trimming = TextTrimming.CharacterEllipsis,
        };
        double width = Math.Max(text.Width, 12) + 22, height = text.Height + 14; // wide enough for the pointer
        double bottom = Math.Max(BubbleBottom, _screenTop + height + 3);
        double least = Math.Max(0, _bubbleLeft) + 3, most = Width + Math.Min(0, _bubbleLeft) - width - 3;
        double left = Math.Clamp(origin.X - width / 2 + 20 * _facing, least, Math.Max(least, most));
        double point = Math.Clamp(origin.X + 22 * _facing * _scale, left + 16, left + width - 16);

        var box = new RectangleGeometry(new Rect(left, bottom - height, width, height), 11, 11);
        var pointer = new StreamGeometry();
        using (var g = pointer.Open())
        {
            g.BeginFigure(new Point(point - 6, bottom - 3), true, true);
            g.LineTo(new Point(point + 6, bottom - 3), true, true);
            g.LineTo(new Point(point + 2, bottom + 7), true, true);
        }
        var bubble = Geometry.Combine(box, pointer, GeometryCombineMode.Union, null);
        dc.DrawGeometry(BubbleFill, BubblePen, bubble);
        dc.DrawText(text, new Point(left + 11, bottom - height + 7));
    }
}
