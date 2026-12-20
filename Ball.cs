namespace DesktopDog;

public enum BallState { Resting, Flying, InHand, InMouth }

/// <summary>The tennis ball. X and Y are its centre, in the same units as the dog.</summary>
public sealed class Ball
{
    const double Gravity = 2400;
    const double MaxThrow = 3000;

    public BallState State { get; private set; } = BallState.Flying;
    public double X { get; private set; }
    public double Y { get; private set; }
    public double Vx { get; private set; }
    public double Vy { get; private set; }
    public double Angle { get; private set; }
    public double Scale { get; set; } = 1;
    public Yard Yard { get; set; }

    public IReadOnlyList<Yard> AllYards
    {
        get => _allYards;
        set
        {
            _allYards = value;
            // A monitor was unplugged or its taskbar moved: work out where the ball is now.
            if (value.Count > 0 && !value.Contains(Yard)) Yard = Yards.Locate(value, Yard, X, Y);
        }
    }
    IReadOnlyList<Yard> _allYards = [];

    public double Radius => 10 * Scale;
    double FloorY => Yard.Floor - Radius;

    public void PlaceAt(double x, double y)
    {
        MoveTo(x, y);
        Vx = Vy = 0;
        State = BallState.Flying;
    }

    public void Grab()
    {
        State = BallState.InHand;
        Vx = Vy = 0;
    }

    public void Bite()
    {
        State = BallState.InMouth;
        Vx = Vy = 0;
    }

    /// <summary>Puts the ball somewhere, on whichever monitor that is.</summary>
    public void MoveTo(double x, double y)
    {
        Yard = Yards.Locate(AllYards, Yard, x, y);
        KeepInside(x, y);
    }

    void KeepInside(double x, double y)
    {
        double left = (Open(-1) ?? Yard).Left + Radius, right = (Open(1) ?? Yard).Right - Radius;
        X = Math.Clamp(x, left, Math.Max(left, right));
        Y = Math.Clamp(y, Yard.Top + Radius, Math.Max(Yard.Top + Radius, FloorY));
    }

    /// <summary>The next monitor, if the ball can roll or fly straight into it.</summary>
    Yard? Open(int direction) =>
        Yards.Beside(AllYards, Yard, direction, Y) is { } next && Y > next.Top && Y <= next.Floor + 4 ? next : null;

    public void Throw(double vx, double vy)
    {
        Vx = Math.Clamp(vx, -MaxThrow, MaxThrow);
        Vy = Math.Clamp(vy, -MaxThrow, MaxThrow);
        State = BallState.Flying;
    }

    public void Update(double dt)
    {
        if (State is BallState.InHand or BallState.InMouth) return;
        if (State == BallState.Resting)
        {
            KeepInside(X, Y);
            if (Y < FloorY - 1) State = BallState.Flying; // the floor moved
            return;
        }

        Vy += Gravity * dt;
        double beforeX = X;
        double nextX = X + Vx * dt, nextY = Y + Vy * dt;
        KeepInside(nextX, nextY);
        if (X > Yard.Right && Open(1) is { } next) Yard = next;
        else if (X < Yard.Left && Open(-1) is { } previous) Yard = previous;

        if (X != nextX) Vx = (nextX < X ? 1 : -1) * Math.Abs(Vx) * 0.6;
        if (nextY < Y) Vy = Math.Abs(Vy) * 0.3;
        else if (nextY >= FloorY)
        {
            if (Vy > 160) { Vy *= -0.58; Vx *= 0.85; }
            else
            {
                Vy = 0;
                Vx *= Math.Exp(-1.6 * dt); // rolling
                if (Math.Abs(Vx) < 12) { Vx = 0; State = BallState.Resting; }
            }
        }
        Angle = (Angle + (X - beforeX) / Radius * 180 / Math.PI) % 360;
    }
}
