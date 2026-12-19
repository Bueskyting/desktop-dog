namespace DesktopDog;

public enum DogState { Idle, Walk, Run, Sit, Sleep, Held, Airborne, Happy, Hot, Chase, Carry }

/// <summary>
/// Something to stand on above the floor: a row of desktop icons, or the top edge of a window.
/// Window identifies the window (0 for icons) and WindowLeft is its left side, so the dog can ride along.
/// </summary>
public readonly record struct Ledge(double Left, double Right, double Top, long Window = 0, double WindowLeft = 0);

/// <summary>Decides what the dog does and where it is. Knows nothing about windows or drawing.</summary>
public sealed class DogBrain(Random random)
{
    const double Gravity = 2400;
    const double WalkSpeed = 48;
    const double RunSpeed = 190;
    const double ChaseSpeed = 360;
    const double CarrySpeed = 220;
    const double MaxThrow = 2600;
    const double MaxStep = 420; // the highest step up onto a neighbouring monitor
    const double MaxRide = 45; // the furthest a window may move in one frame

    double _duration = 2;
    bool _sleepingBecauseAway, _wantsBall;
    Ledge? _ledge;      // what we're standing on; null means the floor
    double? _trip;      // where we're running to on another monitor
    Ledge? _goal;       // what we're about to jump onto
    bool _leaping;      // a jump of our own, so land on our feet instead of bouncing
    bool _toFloor;      // jumping down past any ledges in between

    public DogState State { get; private set; } = DogState.Airborne;
    public double StateTime { get; private set; }

    /// <summary>Position of the point on the ground between the dog's feet.</summary>
    public double X { get; private set; }
    public double Y { get; private set; }
    public double Vx { get; private set; }
    public double Vy { get; private set; }

    /// <summary>1 when facing right, -1 when facing left.</summary>
    public int Facing { get; private set; } = 1;

    /// <summary>Advances with distance travelled, so the feet match the speed.</summary>
    public double WalkPhase { get; private set; }

    /// <summary>The monitor the dog is on.</summary>
    public Yard Yard { get; set; }

    /// <summary>All monitors. The dog can cross wherever two of them touch.</summary>
    public IReadOnlyList<Yard> AllYards
    {
        get => _allYards;
        set
        {
            _allYards = value;
            if (State != DogState.Held) Yard = Yards.Locate(value, Yard, X, Y - 1);
        }
    }
    IReadOnlyList<Yard> _allYards = [];

    /// <summary>How far through a backflip we are, from 0 to 1.</summary>
    public double FlipProgress => _flipping ? Math.Clamp(StateTime * Gravity / (2 * FlipJump), 0, 1) : 0;
    bool _flipping;
    const double FlipJump = 900;
    public double Scale { get; set; } = 1;
    public IReadOnlyList<Ledge> Ledges { get; set; } = [];
    public bool OnLedge => _ledge != null;

    // What the dog can sense.
    public bool UserAway { get; set; }
    public bool PcHot { get; set; }
    public bool BatteryLow { get; set; }

    /// <summary>The ball, while one is out.</summary>
    public Ball? Ball { get; set; }

    /// <summary>Where to bring the ball back to.</summary>
    public double ReturnX { get; set; }

    /// <summary>Raised on touching the ground; the value is how hard, from 0 to 1.</summary>
    public event Action<double>? Landed;
    public event Action? WelcomedBack;
    public event Action? BroughtBack;

    /// <summary>Raised when the dog takes the file it was sent for.</summary>
    public event Action? ItemTaken;
    /// <summary>Raised when the dog is at the bin.</summary>
    public event Action? ItemDelivered;
    public event Action? ErrandCancelled;

    double Ground => _ledge?.Top ?? Yard.Floor;
    double HalfWidth => 62 * Scale;
    double MinX => (Open(-1) ?? Yard).Left + HalfWidth;
    double MaxX => Math.Max(MinX, (Open(1) ?? Yard).Right - HalfWidth);

    /// <summary>The next monitor, if we can move straight into it at this height.</summary>
    Yard? Open(int direction) =>
        Yards.Beside(AllYards, Yard, direction, Y) is { } next && Y > next.Top && (_leaping || Y <= next.Floor + 4) ? next : null;

    void CrossOver()
    {
        if (X > Yard.Right && Open(1) is { } right) Yard = right;
        else if (X < Yard.Left && Open(-1) is { } left) Yard = left;
    }

    /// <summary>How far we could get on foot, over all connected monitors.</summary>
    (double Min, double Max) Reach()
    {
        Yard Furthest(int direction)
        {
            var at = Yard;
            for (int i = 0; i < AllYards.Count; i++)
            {
                if (Yards.Beside(AllYards, at, direction, at.Floor) is not { } next || at.Floor - next.Floor > MaxStep) break;
                at = next;
            }
            return at;
        }
        double min = Furthest(-1).Left + HalfWidth;
        return (min, Math.Max(min, Furthest(1).Right - HalfWidth));
    }

    /// <summary>Jumps up if the next monitor's floor is higher than this one.</summary>
    bool TryStepUp()
    {
        if (_ledge != null || Yards.Beside(AllYards, Yard, Facing, Y) is not { } next) return false;
        double height = Y - next.Floor;
        double edge = Facing > 0 ? Yard.Right - X : X - Yard.Left;
        if (height is <= 4 or > MaxStep || edge > Math.Max(70, HalfWidth + 5)) return false;

        const double clearance = 30;
        double up = Math.Sqrt(2 * Gravity * (height + clearance));
        double time = up / Gravity + Math.Sqrt(2 * clearance / Gravity);
        Leap(Facing * edge / 0.7 / time, -up, toFloor: true);
        return true;
    }

    public void PlaceAt(double x, double y)
    {
        CancelErrand();
        LoseInterest();
        Y = y;
        Yard = Yards.Locate(AllYards, Yard, x, y);
        X = Math.Clamp(x, MinX, MaxX);
        Y = Math.Min(y, Yard.Floor);
        Vx = Vy = 0;
        Enter(DogState.Airborne, 0);
    }

    enum Errand { None, Going, Carrying }
    Errand _errand;
    (double X, double Y) _itemAt, _binAt;
    double _errandTime;
    bool _reaching; // jumping up at something too high to reach

    public bool OnErrand => _errand != Errand.None;

    /// <summary>Sends the dog to take something from one place to another.</summary>
    public void StartErrand((double X, double Y) item, (double X, double Y) bin)
    {
        LoseInterest();
        _sleepingBecauseAway = false;
        (_itemAt, _binAt, _errand, _errandTime) = (item, bin, Errand.Going, 0);
    }

    void CancelErrand()
    {
        if (_errand == Errand.None) return;
        _errand = Errand.None;
        ErrandCancelled?.Invoke();
    }

    /// <summary>Returns true while there's a job to do.</summary>
    bool RunErrand(double dt)
    {
        if (_errand == Errand.None) return false;
        _errandTime += dt;

        var target = _errand == Errand.Going ? _itemAt : _binAt;
        double gap = target.X - X;
        if (_ledge != null) { HopDown(gap < 0 ? -1 : 1); return true; }

        var gait = _errand == Errand.Going ? DogState.Chase : DogState.Carry;
        if (State != gait) Enter(gait, double.PositiveInfinity);
        if (Math.Abs(gap) > 5) Facing = Math.Sign(gap);

        var (min, max) = Reach();
        bool asCloseAsPossible = Math.Abs(Math.Clamp(target.X, min, max) - X) < 2;
        double reach = 55 * Scale;
        if (Math.Abs(gap) > reach && !asCloseAsPossible && _errandTime < 60)
        {
            Step(Math.Min(ChaseSpeed * Scale * dt, Math.Max(1, Math.Abs(gap) - reach * 0.9)), 26);
            return true;
        }

        double height = Y - target.Y - 45 * Scale;
        if (height > 50 * Scale)
        {
            Leap(0, -Math.Sqrt(2 * Gravity * Math.Min(height, MaxStep)), toFloor: true);
            _reaching = true;
        }
        else TakeOrDrop();
        return true;
    }

    void TakeOrDrop()
    {
        _reaching = false;
        _errandTime = 0;
        if (_errand == Errand.Going)
        {
            _errand = Errand.Carrying;
            ItemTaken?.Invoke();
        }
        else if (_errand == Errand.Carrying)
        {
            _errand = Errand.None;
            if (State != DogState.Airborne) Enter(DogState.Happy, 2);
            ItemDelivered?.Invoke();
        }
    }

    public void PickUp()
    {
        CancelErrand();
        LoseInterest();
        Enter(DogState.Held, 0);
    }

    /// <summary>Tells the dog the ball was thrown.</summary>
    public void Fetch() => _wantsBall = Ball != null;

    void LoseInterest()
    {
        _wantsBall = false;
        if (Ball?.State == BallState.InMouth) Ball.Throw(Facing * 40, 0);
    }

    public void MoveHeld(double x, double y)
    {
        if (State != DogState.Held) return;
        X = x;
        Y = y;
    }

    public void Release(double vx, double vy)
    {
        if (State != DogState.Held) return;
        Vx = Math.Clamp(vx, -MaxThrow, MaxThrow);
        Vy = Math.Clamp(vy, -MaxThrow, MaxThrow);
        Yard = Yards.Locate(AllYards, Yard, X, Y);
        X = Math.Clamp(X, MinX, MaxX);
        Y = Math.Min(Y, Yard.Floor);
        if (Math.Abs(Vx) > 60) Facing = Math.Sign(Vx);
        Enter(DogState.Airborne, 0);
    }

    public void Cheer(double seconds = 2.2)
    {
        if (State is DogState.Held or DogState.Airborne or DogState.Chase or DogState.Carry) return;
        _sleepingBecauseAway = false;
        Enter(DogState.Happy, seconds);
    }

    public void Flip()
    {
        if (State is DogState.Held or DogState.Airborne or DogState.Chase or DogState.Carry) return;
        _sleepingBecauseAway = false;
        Leap(0, -FlipJump, toFloor: false);
        _flipping = true;
    }

    public void Update(double dt)
    {
        StateTime += dt;

        if (State == DogState.Held) return;
        if (State == DogState.Airborne) { Fly(dt); return; }

        // The taskbar or screen may have moved under us.
        if (_ledge is { } ledge) _ledge = StayOn(ledge);
        CrossOver();
        X = Math.Clamp(X, MinX, MaxX);
        if (Y < Ground - 2) { Vx = Vy = 0; Enter(DogState.Airborne, 0); return; }
        Y = Ground;

        if (RunErrand(dt)) return;

        if (UserAway)
        {
            LoseInterest();
            if (State != DogState.Sleep) Enter(DogState.Sleep, double.PositiveInfinity);
            _sleepingBecauseAway = true;
            return;
        }
        if (_sleepingBecauseAway)
        {
            _sleepingBecauseAway = false;
            Enter(DogState.Happy, 3);
            WelcomedBack?.Invoke();
            return;
        }

        if (PlayFetch(dt)) return;

        if (PcHot && State is not (DogState.Hot or DogState.Happy)) Enter(DogState.Hot, double.PositiveInfinity);
        else if (!PcHot && State == DogState.Hot) Enter(DogState.Sit, 3);

        if (State is DogState.Walk or DogState.Run) Travel(dt);
        if (State != DogState.Airborne && StateTime >= _duration) ChooseNext();
    }

    /// <summary>Returns true while the ball has the dog's full attention.</summary>
    bool PlayFetch(double dt)
    {
        // Jumping between monitors interrupts the walk back.
        if (Ball?.State == BallState.InMouth && State != DogState.Carry) Enter(DogState.Carry, double.PositiveInfinity);
        if (State == DogState.Carry)
        {
            if (Ball?.State == BallState.InMouth) { CarryBack(dt); return true; }
            Enter(DogState.Sit, 2); // someone took it
        }
        if (Ball is null || Ball.State == BallState.InHand)
        {
            _wantsBall = false;
            if (State == DogState.Chase) Enter(DogState.Sit, 2);
            if (Ball is null || State == DogState.Happy) return false;

            // Sit and stare at the ball in your hand.
            if (State != DogState.Sit) Enter(DogState.Sit, 2);
            if (Math.Abs(Ball.X - X) > 15 * Scale) Facing = Math.Sign(Ball.X - X);
            return true;
        }
        if (!_wantsBall) return false;

        double gap = Ball.X - X;
        if (_ledge != null) { HopDown(gap < 0 ? -1 : 1); return true; }
        if (State != DogState.Chase) Enter(DogState.Chase, double.PositiveInfinity);
        if (Math.Abs(gap) > 15 * Scale) Facing = Math.Sign(gap);

        double reach = 56 * Scale;
        bool low = Math.Abs(Ball.Y - Y) < 45 * Scale;
        if (StateTime > 40) { _wantsBall = false; Enter(DogState.Sit, 3); return true; } // can't get to it
        if (Math.Abs(gap) <= reach && low)
        {
            _wantsBall = false;
            Ball.Bite();
            Enter(DogState.Carry, double.PositiveInfinity);
        }
        else if (Math.Abs(gap) > reach * 0.8)
            Step(Math.Min(ChaseSpeed * Scale * dt, Math.Abs(gap) - reach * 0.7), 26);
        return true;
    }

    void CarryBack(double dt)
    {
        var (min, max) = Reach();
        double gap = Math.Clamp(ReturnX, min, max) - X;
        // After a while, drop it anyway instead of following a busy mouse around forever.
        if (Math.Abs(gap) < 50 * Scale || StateTime > 30)
        {
            Ball!.Throw(Facing * 40, 0);
            Enter(DogState.Happy, 1.8);
            BroughtBack?.Invoke();
            return;
        }
        Facing = Math.Sign(gap);
        Step(CarrySpeed * Scale * dt, 17);
    }

    void Step(double distance, double stride)
    {
        if (TryStepUp()) return;
        X = Math.Clamp(X + distance * Facing, MinX, MaxX);
        WalkPhase += distance / (Scale * stride);
    }

    void Travel(double dt)
    {
        if (_goal is { } goal && HeadFor(goal)) return;

        if (_trip is { } trip)
        {
            if (Math.Abs(trip - X) < 10) { Enter(DogState.Sit, 3); return; }
            Facing = Math.Sign(trip - X);
        }
        if (TryStepUp()) return;

        double step = (State == DogState.Run ? RunSpeed : WalkSpeed) * Scale * dt;
        X += step * Facing;
        WalkPhase += step / (Scale * (State == DogState.Run ? 22 : 8.5));
        if (X <= MinX) { X = MinX; Facing = 1; }
        else if (X >= MaxX) { X = MaxX; Facing = -1; }

        if (_ledge is not { } ledge) return;
        double edge = 8 * Scale;
        // Stop and look over the edge for a while, instead of pacing up and down.
        if (X < ledge.Left + edge && Facing < 0) { X = Math.Min(X + step, ledge.Left + edge); Pause(); }
        else if (X > ledge.Right - edge && Facing > 0) { X = Math.Max(X - step, ledge.Right - edge); Pause(); }
    }

    void Pause()
    {
        if (random.NextDouble() < 0.6) Enter(DogState.Sit, Between(6, 16));
        else Enter(DogState.Idle, Between(2, 5));
    }

    /// <summary>Walks towards a ledge and jumps once close enough. Returns true when it jumped or gave up.</summary>
    bool HeadFor(Ledge goal)
    {
        if (!Ledges.Contains(goal)) { _goal = null; Enter(DogState.Sit, 2); return true; } // it was moved

        double gap = LandingSpot(goal) - X;
        if (Math.Abs(gap) > 1) Facing = Math.Sign(gap);
        bool atEdge = _ledge is { } here && (Facing > 0 ? X > here.Right - 14 * Scale : X < here.Left + 14 * Scale);
        if (Math.Abs(gap) > 130 && !atEdge) return false;

        // Aim so the top of the jump clears the ledge by a little, then comes down on it.
        double clearance = 30;
        double rise = Math.Max(Y - goal.Top, 0) + clearance;
        double up = Math.Sqrt(2 * Gravity * rise);
        double time = up / Gravity + Math.Sqrt(2 * (goal.Top - (Y - rise)) / Gravity);
        Leap(gap / time, -up, toFloor: false);
        return true;
    }

    double LandingSpot(Ledge ledge)
    {
        double margin = Math.Min(16 * Scale, (ledge.Right - ledge.Left) / 2);
        return Math.Clamp(Math.Clamp(X, ledge.Left + margin, ledge.Right - margin), MinX, MaxX);
    }

    void HopDown(int direction) => Leap(direction * 170, -420, toFloor: true);

    void Leap(double vx, double vy, bool toFloor)
    {
        if (Math.Abs(vx) > 5) Facing = Math.Sign(vx);
        Enter(DogState.Airborne, 0);
        Vx = vx;
        Vy = vy;
        _leaping = true;
        _toFloor = toFloor;
    }

    /// <summary>Keeps standing on a ledge that may have moved. Null means it's gone from under us.</summary>
    Ledge? StayOn(Ledge ledge)
    {
        if (ledge.Window == 0) return LedgeUnder(X, Y, 3);

        foreach (var now in Ledges)
        {
            if (now.Window != ledge.Window) continue;
            double dx = now.WindowLeft - ledge.WindowLeft, dy = now.Top - ledge.Top;
            // Ride along with a gentle move, but not with a yank.
            if (Math.Abs(dx) > MaxRide || Math.Abs(dy) > MaxRide || !IsOver(now, X + dx)) continue;
            X += dx;
            Y = now.Top;
            return now;
        }
        return null;
    }

    Ledge? LedgeUnder(double x, double y, double tolerance)
    {
        foreach (var ledge in Ledges)
            if (Math.Abs(ledge.Top - y) <= tolerance && IsOver(ledge, x)) return ledge;
        return null;
    }

    bool IsOver(Ledge ledge, double x) =>
        x >= ledge.Left - 6 * Scale && x <= ledge.Right + 6 * Scale
        && ledge.Top >= Yard.Top + 125 * Scale   // needs headroom below the top of the screen
        && ledge.Top < Yard.Floor - 10;

    bool TryClimb()
    {
        var reachable = Ledges.Where(l => l != _ledge && l.Right > Yard.Left && l.Left < Yard.Right
            && IsOver(l, LandingSpot(l))
            && Y - l.Top is < 420 and > -420 && Math.Abs(Y - l.Top) > 15
            && (_ledge == null || Math.Abs(LandingSpot(l) - X) < 320)).ToList();
        if (reachable.Count == 0) return false;

        // A few windows shouldn't lose out to many rows of icons.
        bool window = random.NextDouble() < 0.5;
        var favourites = reachable.Where(l => l.Window != 0 == window).ToList();
        if (favourites.Count > 0) reachable = favourites;
        Enter(DogState.Run, 12);
        _goal = reachable[random.Next(reachable.Count)];
        return true;
    }

    void Fly(double dt)
    {
        double before = Y;
        Vy += Gravity * dt;
        X += Vx * dt;
        Y += Vy * dt;
        CrossOver();

        if (X < MinX) { X = MinX; Vx = Math.Abs(Vx) * 0.5; Facing = 1; }
        else if (X > MaxX) { X = MaxX; Vx = -Math.Abs(Vx) * 0.5; Facing = -1; }

        double ceiling = Yard.Top + 100 * Scale;
        if (Y < ceiling && Vy < 0) { Y = Math.Min(ceiling, Yard.Floor); Vy = 0; }

        if (_reaching && Vy >= 0) TakeOrDrop();

        // Ledges only catch us on the way down.
        Ledge? caught = null;
        if (Vy > 0 && !_toFloor)
            foreach (var ledge in Ledges)
                if (before <= ledge.Top + 0.5 && Y >= ledge.Top && IsOver(ledge, X) && !(caught?.Top <= ledge.Top))
                    caught = ledge;

        if (caught == null && Y < Yard.Floor) return;

        Y = caught?.Top ?? Yard.Floor;
        Landed?.Invoke(Math.Clamp(Vy / 1800, 0.15, 1));
        if (Vy > 650 && !_leaping)
        {
            Vy *= -0.32;
            Vx *= 0.6;
            return;
        }
        Vx = Vy = 0;
        Enter(DogState.Idle, 0.8);
        _ledge = caught;
    }

    void ChooseNext()
    {
        if (State == DogState.Sleep && random.NextDouble() < 0.6) { Enter(DogState.Sit, Between(2, 4)); return; }

        double roll = random.NextDouble();
        if (BatteryLow)
        {
            // Saving energy, just like the PC.
            if (roll < 0.6) Enter(DogState.Sleep, Between(20, 45));
            else if (roll < 0.85) Enter(DogState.Sit, Between(5, 10));
            else Wander(DogState.Walk, Between(2, 4));
            return;
        }

        if (random.NextDouble() < 0.3 && TryClimb()) return;
        if (_ledge == null && random.NextDouble() < 0.12 && TryVisit()) return;
        if (_ledge != null && random.NextDouble() < 0.3) { HopDown(Facing); return; }

        if (roll < 0.40) Wander(DogState.Walk, Between(3, 9));
        else if (roll < 0.48) Wander(DogState.Run, Between(1.5, 3.5));
        else if (roll < 0.75) Enter(DogState.Sit, Between(5, 14));
        else if (roll < 0.90) Enter(DogState.Idle, Between(2, 5));
        else Enter(DogState.Sleep, Between(15, 40));
    }

    /// <summary>Runs over to another monitor, if there is one.</summary>
    bool TryVisit()
    {
        var (min, max) = Reach();
        double here = Math.Max(0, Yard.Left + HalfWidth - min), there = Math.Max(0, max - (Yard.Right - HalfWidth));
        if (here + there < 200) return false;
        double pick = random.NextDouble() * (here + there);
        double target = pick < here ? min + pick : Yard.Right - HalfWidth + (pick - here);
        Enter(DogState.Run, 60);
        _trip = target;
        return true;
    }

    void Wander(DogState gait, double seconds)
    {
        if (random.NextDouble() < 0.4) Facing = -Facing;
        // Don't set off straight into a wall.
        if (_ledge is { } ledge) Facing = X < (ledge.Left + ledge.Right) / 2 ? 1 : -1;
        else if (X - MinX < 60) Facing = 1;
        else if (MaxX - X < 60) Facing = -1;
        Enter(gait, seconds);
    }

    void Enter(DogState state, double seconds)
    {
        State = state;
        StateTime = 0;
        _duration = seconds;
        _goal = null;
        _trip = null;
        _flipping = false;
        _reaching = false;
        if (state is DogState.Airborne or DogState.Held) { _ledge = null; _leaping = _toFloor = false; }
    }

    double Between(double min, double max) => min + random.NextDouble() * (max - min);
}
