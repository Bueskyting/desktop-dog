namespace DesktopDog;

/// <summary>
/// Where every part of the dog is. Drawn facing right, with the origin on the ground
/// between its feet and y pointing down. Angles are in degrees.
/// </summary>
public record struct Pose
{
    public double BodyX, BodyY, BodyRot;
    public double HeadX, HeadY, HeadRot;
    public double FrontX, FrontY, BackX, BackY;
    public double Haunch;   // 0 to 1: folded back leg, for sitting and lying down
    public double Tail;     // 0 points straight back, 90 straight up
    public double EarBack;  // 0 perky, 1 folded back, negative when flying upwards
    public double Eye;      // 0 closed, 1 open, above 1 surprised
    public double Smile;    // 1 turns closed eyes into happy ones
    public double Tongue;   // 0 to 1

    public static readonly Pose Stand = new()
    {
        BodyX = -4, BodyY = -32, HeadX = 35, HeadY = -60,
        FrontX = 20, BackX = -28, Tail = 50, Eye = 1,
    };

    public static readonly Pose Run = Stand with { HeadX = 40, HeadY = -55, EarBack = 0.8, Tail = 25, Tongue = 0.7 };

    public static readonly Pose Carry = Stand with { HeadX = 37, HeadY = -59, HeadRot = -6, Tail = 70 };

    public static readonly Pose Sit = new()
    {
        BodyX = -5, BodyY = -34, BodyRot = -40, HeadX = 24, HeadY = -79,
        FrontX = 20, BackX = -8, Haunch = 1, Tail = -8, Eye = 1,
    };

    public static readonly Pose Hot = Sit with { Tongue = 1, EarBack = 0.7, Eye = 0.6, HeadRot = -6 };

    public static readonly Pose Sleep = new()
    {
        BodyX = -8, BodyY = -19, HeadX = 34, HeadY = -20, HeadRot = 4,
        FrontX = 52, BackX = -10, Haunch = 0.9, Tail = -5, EarBack = 0.6, Eye = 0,
    };

    public static readonly Pose Happy = Stand with { Tail = 65, Eye = 0, Smile = 1, Tongue = 0.8, HeadRot = -8 };

    public static readonly Pose Held = new()
    {
        BodyX = -2, BodyY = -44, BodyRot = -52, HeadX = 26, HeadY = -86,
        FrontX = 34, FrontY = -34, BackX = -12, BackY = -2, Tail = -35, EarBack = 0.5, Eye = 1.25,
    };

    public static readonly Pose Fly = Stand with
    {
        FrontX = 40, FrontY = -16, BackX = -46, BackY = -14, EarBack = -0.4, Eye = 1.25, Tail = 80, Tongue = 0.4,
    };

    public static Pose Blend(Pose a, Pose b, double t)
    {
        double Mix(double from, double to) => from + (to - from) * t;
        return new Pose
        {
            BodyX = Mix(a.BodyX, b.BodyX), BodyY = Mix(a.BodyY, b.BodyY), BodyRot = Mix(a.BodyRot, b.BodyRot),
            HeadX = Mix(a.HeadX, b.HeadX), HeadY = Mix(a.HeadY, b.HeadY), HeadRot = Mix(a.HeadRot, b.HeadRot),
            FrontX = Mix(a.FrontX, b.FrontX), FrontY = Mix(a.FrontY, b.FrontY),
            BackX = Mix(a.BackX, b.BackX), BackY = Mix(a.BackY, b.BackY),
            Haunch = Mix(a.Haunch, b.Haunch), Tail = Mix(a.Tail, b.Tail), EarBack = Mix(a.EarBack, b.EarBack),
            Eye = Mix(a.Eye, b.Eye), Smile = Mix(a.Smile, b.Smile), Tongue = Mix(a.Tongue, b.Tongue),
        };
    }
}

/// <summary>Turns what the dog is doing into a moving pose.</summary>
public sealed class DogAnimator
{
    Pose _base = Pose.Fly;
    double _time, _stride, _squash, _swing, _nextBlink = 2;

    public Pose Pose { get; private set; } = Pose.Fly;

    /// <summary>Feet offsets for near front, near back, far front, far back.</summary>
    public (double X, double Y)[] Steps { get; } = new (double, double)[4];

    /// <summary>0 normally, rising towards 1 when flattened by a landing.</summary>
    public double Squash => Math.Max(0, _squash);

    /// <summary>Whole-body tilt while being carried or flying.</summary>
    public double Swing => _swing;

    /// <summary>Whole-body hop height.</summary>
    public double Hop { get; private set; }

    public void Land(double impact) => _squash = impact;

    public void Update(double dt, DogBrain brain, double dragSpeedX)
    {
        _time += dt;
        double Ease(double rate) => 1 - Math.Exp(-rate * dt);

        var target = brain.State switch
        {
            DogState.Run or DogState.Chase => Pose.Run,
            DogState.Carry => Pose.Carry,
            DogState.Sit => Pose.Sit,
            DogState.Sleep => Pose.Sleep,
            DogState.Held => Pose.Held,
            DogState.Airborne => Pose.Fly,
            DogState.Happy => Pose.Happy,
            DogState.Hot => Pose.Hot,
            _ => Pose.Stand,
        };
        _base = Pose.Blend(_base, target, Ease(brain.State is DogState.Held or DogState.Airborne ? 16 : 8));

        double stride = brain.State switch { DogState.Walk => 1, DogState.Carry => 1.3, DogState.Run or DogState.Chase => 2, _ => 0 };
        _stride += (stride - _stride) * Ease(10);
        _squash -= _squash * Ease(9);

        double tilt = brain.State switch
        {
            DogState.Held => Math.Clamp(dragSpeedX * 0.03, -40, 40),
            DogState.Airborne => Math.Clamp(brain.Vy * 0.012, -18, 18) * brain.Facing,
            _ => 0,
        };
        if (brain.FlipProgress > 0) _swing = -360 * brain.FlipProgress * brain.Facing;
        else
        {
            if (Math.Abs(_swing) > 180) _swing -= 360 * Math.Sign(_swing); // a full turn is no turn
            _swing += (tilt - _swing) * Ease(9);
        }

        var pose = _base;
        double breath = Math.Sin(_time * (brain.State == DogState.Sleep ? 1.8 : 2.6));
        pose.BodyY -= breath * 0.6;
        pose.HeadY -= breath * 0.9;

        // Legs: a trot moves diagonal pairs together, a gallop moves front and back pairs.
        double reach = _stride <= 1 ? 8 * _stride : 8 + 13 * (_stride - 1);
        double lift = _stride <= 1 ? 5 * _stride : 5 + 5 * (_stride - 1);
        double gallop = Math.Clamp(_stride - 1, 0, 1);
        Span<double> trotPhase = [0, Math.PI, Math.PI, 0];
        Span<double> gallopPhase = [0, Math.PI, 0.6, Math.PI + 0.6];
        for (int i = 0; i < 4; i++)
        {
            double phase = brain.WalkPhase + trotPhase[i] + (gallopPhase[i] - trotPhase[i]) * gallop;
            Steps[i] = (-Math.Cos(phase) * reach, -Math.Max(0, Math.Sin(phase)) * lift);
        }
        // A trot bobs twice per stride, a gallop rocks once. Both are smooth curves, without a jolt at the bottom.
        double bob = (1 - Math.Cos(2 * brain.WalkPhase)) * 0.8 * Math.Min(_stride, 1) * (1 - gallop)
            + (1 + Math.Sin(brain.WalkPhase)) * 1.7 * gallop;
        pose.BodyY -= bob;
        pose.HeadY -= bob * 1.15;
        pose.BodyRot += Math.Sin(brain.WalkPhase + 0.8) * 5 * gallop;

        Hop = 0;
        switch (brain.State)
        {
            case DogState.Happy:
                Hop = Math.Abs(Math.Sin(brain.StateTime * 9)) * 9;
                pose.Tail += Math.Sin(_time * 26) * 32;
                break;
            case DogState.Hot:
                double pant = Math.Sin(_time * 20);
                pose.BodyY += pant * 0.8;
                pose.HeadY += pant * 1.3;
                pose.Tongue += pant * 0.12;
                break;
            case DogState.Held:
                for (int i = 0; i < 4; i++)
                    Steps[i] = (Math.Sin(_time * 11 + i * 1.7) * 4, Math.Cos(_time * 11 + i * 1.7) * 2);
                break;
            case DogState.Sit:
                // Look around now and then, with a slow tail sweep.
                pose.HeadRot += Math.Sin(brain.StateTime * 0.9) * 7;
                pose.Tail += Math.Sin(_time * 7) * 12;
                break;
            case DogState.Walk or DogState.Run or DogState.Idle or DogState.Chase or DogState.Carry:
                pose.Tail += Math.Sin(_time * 12) * 16;
                break;
        }

        if (_time > _nextBlink + 0.13) _nextBlink = _time + 2 + (_time * 7.3 % 3);
        else if (_time > _nextBlink) pose.Eye = 0;

        Pose = pose;
    }

    /// <summary>Jumps straight to a still pose; used for the tray icon and previews.</summary>
    public void Freeze(Pose pose)
    {
        _base = Pose = pose;
        _squash = _swing = _stride = Hop = 0;
        Array.Clear(Steps);
    }
}
