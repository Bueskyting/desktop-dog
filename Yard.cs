namespace DesktopDog;

/// <summary>One monitor's usable area, in WPF units. Floor is its bottom edge, or the top of the taskbar.</summary>
public readonly record struct Yard(double Left, double Top, double Right, double Floor);

/// <summary>Finds the way between monitors.</summary>
public static class Yards
{
    /// <summary>The monitor touching this one on the right (1) or left (-1), at about the given height.</summary>
    public static Yard? Beside(IReadOnlyList<Yard> all, Yard here, int direction, double y)
    {
        Yard? best = null;
        foreach (var other in all)
        {
            double gap = direction > 0 ? other.Left - here.Right : other.Right - here.Left;
            if (Math.Abs(gap) > 3 || other.Top >= here.Floor || other.Floor <= here.Top) continue;
            if (best is not { } current || Away(y, other.Top, other.Floor) < Away(y, current.Top, current.Floor))
                best = other;
        }
        return best;
    }

    /// <summary>The monitor containing a point, or else the nearest one.</summary>
    public static Yard Locate(IReadOnlyList<Yard> all, Yard fallback, double x, double y) =>
        all.Count == 0 ? fallback : all.MinBy(a => Away(x, a.Left, a.Right) + Away(y, a.Top, a.Floor));

    static double Away(double value, double min, double max) => Math.Max(0, Math.Max(min - value, value - max));
}
