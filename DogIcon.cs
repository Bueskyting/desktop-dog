using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopDog;

/// <summary>Makes icons and preview pictures from the same drawing the app uses.</summary>
public static class DogIcon
{
    public static System.Drawing.Icon Create(int size, Breed breed) => new(new MemoryStream(IcoFile(breed, size)));

    public static byte[] IcoFile(Breed breed, params int[] sizes)
    {
        var images = sizes.Select(size => HeadPng(size, breed)).ToArray();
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

    static byte[] HeadPng(int size, Breed breed)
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
            DogArt.Draw(dc, animator, breed: breed);
        }
        return Png(visual, size, size);
    }

    /// <summary>Saves every pose side by side, for checking changes to the drawing.</summary>
    public static void SavePreview(string path)
    {
        (Pose Pose, Outfit Outfit, bool Front)[] looks =
        [
            (Pose.Stand, Outfit.BlueCollar, false), (Pose.Run, Outfit.RedCollar, false), (Pose.Sit, Outfit.Bandana, false),
            (Pose.Sit, Outfit.BlueCollar, true), (Pose.Sleep, Outfit.Crown, false), (Pose.Happy, Outfit.PartyHat, false),
            (Pose.Held, Outfit.RedCollar, false),
        ];
        const int cell = 220;
        var breeds = Enum.GetValues<Breed>();
        int width = cell * looks.Length, height = cell * breeds.Length;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x8F, 0xA9, 0xB8)), null, new Rect(0, 0, width, height));
            for (int row = 0; row < breeds.Length; row++)
                for (int i = 0; i < looks.Length; i++)
                {
                    var animator = new DogAnimator();
                    animator.Freeze(looks[i].Pose);
                    dc.PushTransform(new TranslateTransform(i * cell + (looks[i].Front ? 110 : 98), row * cell + 200));
                    dc.PushTransform(new ScaleTransform(1.45, 1.45));
                    if (looks[i].Front) DogArt.DrawFront(dc, animator, 0, looks[i].Outfit, breeds[row]);
                    else DogArt.Draw(dc, animator, looks[i].Outfit, breeds[row]);
                    dc.Pop();
                    dc.Pop();
                }
        }
        File.WriteAllBytes(path, Png(visual, width, height));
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
