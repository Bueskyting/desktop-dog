using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopDog;

/// <summary>Makes icons and preview pictures from the same drawing the app uses.</summary>
public static class DogIcon
{
    public static System.Drawing.Icon Create(int size) => new(new MemoryStream(IcoFile(size)));

    public static byte[] IcoFile(params int[] sizes)
    {
        var images = sizes.Select(HeadPng).ToArray();
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0);
        writer.Write((ushort)1); // icon
        writer.Write((ushort)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            writer.Write((byte)sizes[i]); // 256 wraps to 0, which is what the format wants
            writer.Write((byte)sizes[i]);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) writer.Write(image);
        writer.Flush();
        return stream.ToArray();
    }

    static byte[] HeadPng(int size)
    {
        var animator = new DogAnimator();
        animator.Freeze(Pose.Sit with { Tongue = 0.7 });
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            // Crop to the head.
            double zoom = size / 68.0;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, size, size)));
            dc.PushTransform(new ScaleTransform(zoom, zoom));
            dc.PushTransform(new TranslateTransform(5, 122));
            DogArt.Draw(dc, animator);
        }
        return Png(visual, size, size);
    }

    /// <summary>Saves every pose side by side, for checking changes to the drawing.</summary>
    public static void SavePreview(string path)
    {
        (string Name, Pose Pose)[] poses =
        [
            ("Stand", Pose.Stand), ("Run", Pose.Run), ("Sit", Pose.Sit), ("Hot", Pose.Hot),
            ("Sleep", Pose.Sleep), ("Happy", Pose.Happy), ("Held", Pose.Held), ("Fly", Pose.Fly),
        ];
        Outfit[] outfits = [Outfit.BlueCollar, Outfit.RedCollar, Outfit.Bandana, Outfit.PartyHat, Outfit.Crown, Outfit.Bandana, Outfit.PartyHat, Outfit.Crown];
        const int cell = 300;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x8F, 0xA9, 0xB8)), null, new Rect(0, 0, cell * 4, cell * 2));
            for (int i = 0; i < poses.Length; i++)
            {
                var animator = new DogAnimator();
                animator.Freeze(poses[i].Pose);
                dc.PushTransform(new TranslateTransform(i % 4 * cell + 140, i / 4 * cell + 270));
                dc.PushTransform(new ScaleTransform(1.9, 1.9));
                dc.DrawLine(new Pen(Brushes.White, 0.5), new Point(-70, 0), new Point(80, 0));
                DogArt.Draw(dc, animator, outfits[i]);
                dc.Pop();
                dc.Pop();
            }
        }
        File.WriteAllBytes(path, Png(visual, cell * 4, cell * 2));
    }

    static byte[] Png(Visual visual, int width, int height)
    {
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
