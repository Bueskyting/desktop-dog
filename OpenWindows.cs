using System.Runtime.InteropServices;
using System.Text;

namespace DesktopDog;

/// <summary>Finds the visible top edges of open windows. Only positions are read, never titles or contents.</summary>
public static class OpenWindows
{
    const double NarrowestLedge = 150; // enough to walk on, not just stand

    /// <summary>Returns the top edges as ledges, in screen pixels. Takes well under a frame.</summary>
    public static List<Ledge> FindLedges()
    {
        var ledges = new List<Ledge>();
        var above = new List<Box>(); // windows in front of the one being looked at

        // Windows are listed from front to back.
        EnumWindows((window, _) =>
        {
            if (!IsSolid(window, out var box)) return true;

            if (box.Right - box.Left >= 120 && box.Bottom - box.Top >= 60)
                foreach (var (left, right) in VisibleEdge(box, above))
                    ledges.Add(new Ledge(left, right, box.Top, window, box.Left));
            above.Add(box);
            return true;
        }, IntPtr.Zero);
        return ledges;
    }

    static bool IsSolid(IntPtr window, out Box box)
    {
        box = default;
        if (!IsWindowVisible(window) || IsIconic(window)) return false;

        // Leaves out tooltips, click-through overlays and the dog itself.
        const int exStyle = -20, transparent = 0x20, toolWindow = 0x80, noActivate = 0x08000000;
        if ((GetWindowLong(window, exStyle) & (transparent | toolWindow | noActivate)) != 0) return false;
        if (GetWindowTextLength(window) == 0) return false;

        const int frameBounds = 9, cloaked = 14;
        // Store apps and other virtual desktops leave invisible windows around.
        if (DwmGetWindowAttribute(window, cloaked, out int hidden, sizeof(int)) == 0 && hidden != 0) return false;

        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;

        // The visible frame, without the invisible resize border around it.
        return DwmGetWindowAttribute(window, frameBounds, out box, Marshal.SizeOf<Box>()) == 0;
    }

    /// <summary>The parts of a window's top edge that nothing in front of it covers.</summary>
    static List<(double Left, double Right)> VisibleEdge(Box box, List<Box> above)
    {
        var parts = new List<(double Left, double Right)> { (box.Left, box.Right) };
        foreach (var cover in above)
        {
            if (cover.Top > box.Top + 2 || cover.Bottom <= box.Top + 2) continue;
            var left = new List<(double, double)>();
            foreach (var part in parts)
            {
                if (cover.Right <= part.Left || cover.Left >= part.Right) { left.Add(part); continue; }
                if (cover.Left > part.Left) left.Add((part.Left, cover.Left));
                if (cover.Right < part.Right) left.Add((cover.Right, part.Right));
            }
            parts = left;
        }
        parts.RemoveAll(p => p.Right - p.Left < NarrowestLedge);
        return parts;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Box { public int Left, Top, Right, Bottom; }

    delegate bool WindowCallback(IntPtr window, IntPtr data);

    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "GetWindowTextLengthW")] static extern int GetWindowTextLength(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Box value, int size);
}
