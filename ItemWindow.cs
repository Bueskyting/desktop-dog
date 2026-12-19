using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopDog;

/// <summary>The picture of a file on its way to the bin: into the dog's mouth, carried, then tossed.</summary>
public sealed class ItemWindow : OverlayWindow
{
    sealed class ItemView : FrameworkElement
    {
        public ImageSource? Picture;
        public double Size;
        public int Count;

        protected override void OnRender(DrawingContext dc)
        {
            double side = Width / 2 + 2, left = (Width - Size) / 2, top = (Height - Size) / 2;
            for (int i = Math.Min(Count, 3) - 1; i >= 0; i--) // several files show as a small pile
            {
                var place = new Rect(left + i * 3, top - i * 3, Size, Size);
                if (Picture != null) dc.DrawImage(Picture, place);
                else dc.DrawRoundedRectangle(Brushes.White, new Pen(Brushes.SlateGray, 1.5), Rect.Inflate(place, -side / 8, -1), 2, 2);
            }
        }
    }

    enum Stage { Grabbed, Carried, Tossed, Done }

    const double GrabTime = 0.3, TossTime = 0.5;
    readonly ItemView _view = new();
    readonly double _fullSize;
    Stage _stage = Stage.Grabbed;
    Point _from, _to, _at;
    double _time;

    public event Action? InBin;

    public ItemWindow(ImageSource? picture, int count, double scale, Point from)
    {
        Title = "Desktop Dog Item";
        IsHitTestVisible = false;
        _fullSize = 34 * scale;
        _from = from;
        _view.Picture = picture;
        _view.Count = count;
        _view.Width = _view.Height = _fullSize + 14;
        Content = _view;
        Place(from, 1);
    }

    public void Toss(Point bin)
    {
        _from = _at;
        _to = bin;
        _time = 0;
        _stage = Stage.Tossed;
    }

    public void Update(double dt, Point mouth)
    {
        _time += dt;
        switch (_stage)
        {
            case Stage.Grabbed:
                double t = Math.Min(1, _time / GrabTime);
                Place(_from + (mouth - _from) * t, 1);
                if (t >= 1) _stage = Stage.Carried;
                break;
            case Stage.Carried:
                Place(mouth, 1);
                break;
            case Stage.Tossed:
                double s = Math.Min(1, _time / TossTime);
                var at = _from + (_to - _from) * s;
                at.Y -= Math.Sin(s * Math.PI) * 50;
                Place(at, 1 - 0.6 * s);
                if (s < 1) break;
                _stage = Stage.Done;
                InBin?.Invoke();
                break;
        }
    }

    void Place(Point center, double size)
    {
        _at = center;
        _view.Size = _fullSize * size;
        _view.InvalidateVisual();
        MoveWindow(center.X - _view.Width / 2, center.Y - _view.Height / 2);
    }

    /// <summary>The picture Explorer shows for a file. Null if there is none.</summary>
    public static ImageSource? PictureOf(string path)
    {
        var info = new FileInfo();
        const uint icon = 0x100;
        if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<FileInfo>(), icon) == IntPtr.Zero || info.Icon == IntPtr.Zero) return null;
        try
        {
            var picture = Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            picture.Freeze();
            return picture;
        }
        finally { DestroyIcon(info.Icon); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileInfo
    {
        public IntPtr Icon;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")]
    static extern IntPtr SHGetFileInfo(string path, uint attributes, ref FileInfo info, uint size, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
}
