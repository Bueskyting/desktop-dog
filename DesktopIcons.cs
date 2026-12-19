using System.Runtime.InteropServices;
using System.Text;

namespace DesktopDog;

/// <summary>The middle of an icon, in screen pixels.</summary>
public readonly record struct PixelSpot(double X, double Y);

/// <summary>
/// Finds where the desktop icons are. For climbing only positions are read; names are only compared
/// when the dog is asked to remove a file.
/// </summary>
public static class DesktopIcons
{
    /// <summary>Returns rows of icons as ledges, in screen pixels. Call from a background STA thread.</summary>
    public static List<Ledge> FindLedges()
    {
        var icons = new List<Ledge>();
        bool ok = ForEachIcon((_, _, x, y, size) =>
        {
            // Icons behind an open window are not somewhere to stand.
            if (DesktopShowsAt(x + size / 2, y + size * 4 / 5))
                icons.Add(new Ledge(x, x + size, y + size * 0.32)); // folder pictures start about a third of the way down
        });
        return ok ? Join(icons) : [];
    }

    /// <summary>Finds a file's icon and the Recycle Bin on the desktop. Call from a background STA thread.</summary>
    public static (PixelSpot? File, PixelSpot? Bin) FindSpots(string path)
    {
        const string recycleBin = "::{645FF040-5081-101B-9F08-00AA002F954E}";
        PixelSpot? file = null, bin = null;
        ForEachIcon((folder, id, x, y, size) =>
        {
            string name = FullName(folder, id);
            var spot = new PixelSpot(x + size / 2.0, y + size * 0.6);
            if (name.Equals(recycleBin, StringComparison.OrdinalIgnoreCase)) bin = spot;
            else if (name.Equals(path, StringComparison.OrdinalIgnoreCase)) file = spot;
        });
        return (file, bin);
    }

    static string FullName(IShellFolder folder, IntPtr id)
    {
        const uint forParsing = 0x8000;
        var result = Marshal.AllocCoTaskMem(272); // a STRRET
        try
        {
            folder.GetDisplayNameOf(id, forParsing, result);
            var name = new StringBuilder(1024);
            return StrRetToBuf(result, id, name, name.Capacity) == 0 ? name.ToString() : "";
        }
        finally { Marshal.FreeCoTaskMem(result); }
    }

    static bool ForEachIcon(Action<IShellFolder, IntPtr, int, int, int> visit)
    {
        object? windows = null;
        try
        {
            windows = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))!);
            object desktop = 0, nothing = null!;
            const int desktopWindow = 8, needDispatch = 1;
            ((IShellWindows)windows!).FindWindowSW(ref desktop, ref nothing, desktopWindow, out _, needDispatch, out var found);
            if (found is not IServiceProvider services) return false;

            var topLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
            var browserId = typeof(IShellBrowser).GUID;
            services.QueryService(ref topLevelBrowser, ref browserId, out var browser);
            ((IShellBrowser)browser).QueryActiveShellView(out var view);
            ((IShellView)view).GetWindow(out var window);

            // "Show desktop icons" may be turned off.
            var list = FindWindowEx(window, IntPtr.Zero, "SysListView32", null);
            if (list != IntPtr.Zero && !IsWindowVisible(list)) return true;

            var origin = new PixelPoint();
            ClientToScreen(list != IntPtr.Zero ? list : window, ref origin);

            var folder = (IFolderView2)view;
            folder.GetViewModeAndIconSize(out _, out int size);
            var folderType = typeof(IShellFolder).GUID;
            folder.GetFolder(ref folderType, out var contents);
            const uint allItems = 2;
            folder.ItemCount(allItems, out int count);
            for (int i = 0; i < count; i++)
            {
                folder.Item(i, out var id);
                try
                {
                    folder.GetItemPosition(id, out var at);
                    visit((IShellFolder)contents, id, at.X + origin.X, at.Y + origin.Y, size);
                }
                finally { Marshal.FreeCoTaskMem(id); }
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException or ArgumentException)
        {
            // Explorer is restarting or busy; we try again in a moment.
            return false;
        }
        finally
        {
            if (windows != null) Marshal.ReleaseComObject(windows);
        }
        return true;
    }

    /// <summary>Joins neighbours in a row, so the dog can walk from one to the next.</summary>
    public static List<Ledge> Join(IEnumerable<Ledge> icons)
    {
        var ledges = new List<Ledge>();
        var all = icons.ToHashSet();
        foreach (var row in all.GroupBy(i => Math.Round(i.Top / 4)))
        {
            foreach (var icon in row.OrderBy(i => i.Left))
            {
                double width = icon.Right - icon.Left;
                if (ledges.Count > 0 && ledges[^1] is var last && Math.Abs(last.Top - icon.Top) < 5
                    && icon.Left >= last.Left && icon.Left - last.Right < width)
                    ledges[^1] = last with { Right = Math.Max(last.Right, icon.Right) };
                else ledges.Add(icon);
            }
        }
        // A lone icon is too small to walk on, so only rows of two or more count.
        ledges.RemoveAll(ledge => all.Contains(ledge));
        return ledges;
    }

    static bool DesktopShowsAt(int x, int y)
    {
        var window = GetAncestor(WindowFromPoint(new PixelPoint { X = x, Y = y }), 2);
        GetWindowThreadProcessId(window, out int process);
        if (process == Environment.ProcessId) return true; // just the dog or its ball
        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString() is "Progman" or "WorkerW";
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, EntryPoint = "StrRetToBufW")]
    static extern int StrRetToBuf(IntPtr result, IntPtr id, StringBuilder name, int size);

    [StructLayout(LayoutKind.Sequential)]
    struct PixelPoint { public int X, Y; }

    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window, ref PixelPoint point);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PixelPoint point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint which);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string? title);

    // Windows shell interfaces. Methods named _n are unused, but hold their place in the order Windows expects.

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IShellWindows
    {
        void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8();
        void FindWindowSW([In] ref object location, [In] ref object root, int type, out int window, int options,
            [MarshalAs(UnmanagedType.IDispatch)] out object found);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServiceProvider
    {
        void QueryService(ref Guid service, ref Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellView
    {
        void GetWindow(out IntPtr window);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellBrowser
    {
        void _1(); void _2(); void _3(); void _4(); void _5(); void _6();
        void _7(); void _8(); void _9(); void _10(); void _11(); void _12();
        void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }

    [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellFolder
    {
        void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8();
        void GetDisplayNameOf(IntPtr id, uint flags, IntPtr result);
    }

    [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFolderView2
    {
        void _1(); void _2();
        void GetFolder(ref Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object folder);
        void Item(int index, out IntPtr id);
        void ItemCount(uint flags, out int count);
        void _6(); void _7(); void _8();
        void GetItemPosition(IntPtr id, out PixelPoint at);
        void _10(); void _11(); void _12(); void _13(); void _14();
        void _15(); void _16(); void _17(); void _18(); void _19(); void _20(); void _21(); void _22(); void _23();
        void _24(); void _25(); void _26(); void _27(); void _28(); void _29(); void _30(); void _31(); void _32(); void _33();
        void GetViewModeAndIconSize(out int mode, out int size);
    }
}
