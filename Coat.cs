using System.Windows;
using System.Windows.Media;

namespace DesktopDog;

/// <summary>What makes a breed look like itself: colours, markings, ears and length of leg.</summary>
public sealed class Coat
{
    public required Brush Fur { get; init; }
    public required Brush FurShade { get; init; }
    /// <summary>The line around the thigh, which has to show up against the fur.</summary>
    public required Brush Crease { get; init; }
    public required Brush Outline { get; init; }
    public required Brush Ear { get; init; }
    public required Brush Muzzle { get; init; }
    public required Brush Sock { get; init; }
    public required Brush SockShade { get; init; }
    public required Brush Chest { get; init; }
    public required Size ChestSize { get; init; }
    public required Size SnoutSize { get; init; }

    // Markings that not every breed has.
    public Brush? Belly { get; init; }
    public Brush? Rump { get; init; }
    public Brush? Blaze { get; init; }
    public Brush? TailTip { get; init; }
    public Brush? Brow { get; init; }
    public Brush? EyeRim { get; init; }
    /// <summary>A darker back and top of the head.</summary>
    public Brush? Saddle { get; init; }

    public required Pen Lash { get; init; }

    /// <summary>Hanging ears, from the side and from the front. Null means pointed ears.</summary>
    public Geometry? FloppyEar { get; init; }
    public Geometry? FloppyEarFront { get; init; }

    /// <summary>Size of pointed ears, compared to a corgi's big ones.</summary>
    public double EarSize { get; init; } = 1;

    /// <summary>The tail curls up over the back.</summary>
    public bool CurledTail { get; init; }

    /// <summary>How much longer the legs are than a corgi's.</summary>
    public double ExtraLeg { get; init; }

    /// <summary>The poses are made for a corgi; this stands taller breeds up.</summary>
    public Pose Fit(Pose pose)
    {
        double lift = ExtraLeg * (1 - pose.Haunch);
        return pose with { BodyY = pose.BodyY - lift, HeadY = pose.HeadY - lift };
    }

    public static Coat Of(Breed breed) => breed switch
    {
        Breed.Labrador => Labrador,
        Breed.Rottweiler => Rottweiler,
        Breed.Hachiko => Hachiko,
        _ => Corgi,
    };

    static readonly Coat Corgi = new()
    {
        Fur = DogArt.Paint("#EFA04B"), FurShade = DogArt.Paint("#D1803A"), Crease = DogArt.Paint("#D1803A"),
        Outline = DogArt.Paint("#5B3A2B"), Ear = DogArt.Paint("#EFA04B"),
        Muzzle = DogArt.Paint("#FFF9F0"), Sock = DogArt.Paint("#FFF9F0"), SockShade = DogArt.Paint("#E8DCCB"),
        Chest = DogArt.Paint("#FFF9F0"), ChestSize = new Size(17, 20), SnoutSize = new Size(13.5, 9.5),
        Belly = DogArt.Paint("#FFF9F0"), Rump = DogArt.Paint("#FFF9F0"), Blaze = DogArt.Paint("#FFF9F0"), TailTip = DogArt.Paint("#FFF9F0"),
        Lash = DogArt.Line(DogArt.Paint("#3B2A24"), 2),
    };

    static readonly Coat Labrador = new()
    {
        Fur = DogArt.Paint("#EECB8B"), FurShade = DogArt.Paint("#CFA663"), Crease = DogArt.Paint("#CFA663"),
        Outline = DogArt.Paint("#6B4A2E"), Ear = DogArt.Paint("#D9AE68"),
        Muzzle = DogArt.Paint("#FAE8C6"), Sock = DogArt.Paint("#F6DDAD"), SockShade = DogArt.Paint("#D9B679"),
        Chest = DogArt.Paint("#FAE8C6"), ChestSize = new Size(14, 18), SnoutSize = new Size(14.5, 11),
        Belly = DogArt.Paint("#F6DDAD"),
        Lash = DogArt.Line(DogArt.Paint("#3B2A24"), 2),
        FloppyEar = DogArt.Shape("M -14,-14 C -6,-19 2,-16 3,-10 C 3,0 -2,11 -9,12 C -17,12 -21,-4 -14,-14 Z"),
        FloppyEarFront = DogArt.Shape("M -11,-14 C -20,-18 -31,-9 -29,4 C -28,13 -21,12 -18,5 C -16,-1 -14,-6 -11,-14 Z"),
        ExtraLeg = 9,
    };

    static readonly Coat Rottweiler = new()
    {
        // The outline is lighter than the coat, so a black dog still shows up on a dark desktop.
        Fur = DogArt.Paint("#3D3735"), FurShade = DogArt.Paint("#2A2524"), Crease = DogArt.Paint("#6E605A"),
        Outline = DogArt.Paint("#957A69"), Ear = DogArt.Paint("#2E2927"),
        Muzzle = DogArt.Paint("#C97A40"), Sock = DogArt.Paint("#C97A40"), SockShade = DogArt.Paint("#9F5E30"),
        Chest = DogArt.Paint("#C97A40"), ChestSize = new Size(11, 9), SnoutSize = new Size(14, 11),
        Brow = DogArt.Paint("#C97A40"), EyeRim = DogArt.Paint("#E0A060"),
        Lash = DogArt.Line(DogArt.Paint("#E0A060"), 2),
        FloppyEar = DogArt.Shape("M -13,-15 C -5,-20 4,-17 4,-12 C 3,-4 -2,5 -8,5 C -14,4 -17,-7 -13,-15 Z"),
        FloppyEarFront = DogArt.Shape("M -9,-15 C -18,-20 -29,-13 -28,-3 C -27,4 -21,3 -18,-3 C -16,-7 -13,-10 -9,-15 Z"),
        ExtraLeg = 8,
    };

    /// <summary>A cream Akita, like the dog who waited at Shibuya station.</summary>
    static readonly Coat Hachiko = new()
    {
        Fur = DogArt.Paint("#F8EAD0"), FurShade = DogArt.Paint("#DDC39A"), Crease = DogArt.Paint("#D3B487"),
        Outline = DogArt.Paint("#6B4A35"), Ear = DogArt.Paint("#E2B078"),
        Muzzle = DogArt.Paint("#FFFBF4"), Sock = DogArt.Paint("#FFFBF4"), SockShade = DogArt.Paint("#E6D8C2"),
        Chest = DogArt.Paint("#FFFBF4"), ChestSize = new Size(16, 20), SnoutSize = new Size(13, 10.5),
        Belly = DogArt.Paint("#FFFBF4"), Blaze = DogArt.Paint("#FFFBF4"), TailTip = DogArt.Paint("#FFFBF4"),
        Saddle = DogArt.Paint("#E2B078"),
        Lash = DogArt.Line(DogArt.Paint("#3B2A24"), 2),
        EarSize = 0.68, CurledTail = true,
        ExtraLeg = 10,
    };
}
