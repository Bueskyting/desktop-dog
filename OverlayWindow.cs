using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using WinForms = System.Windows.Forms;

namespace DesktopDog;

/// <summary>A see-through window that floats above others and never takes keyboard focus.</summary>
public abstract class OverlayWindow : Window
{
    protected OverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = null;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        Cursor = Cursors.Hand;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        // Never take keyboard focus, and stay out of Alt+Tab.
        var handle = new WindowInteropHelper(this).Handle;
        const int exStyle = -20, toolWindow = 0x80, noActivate = 0x08000000;
        SetWindowLong(handle, exStyle, GetWindowLong(handle, exStyle) | toolWindow | noActivate);
    }

    protected void MoveWindow(double left, double top)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) { Left = left; Top = top; return; }

        // One move for both directions; setting Left and Top would be two, with a visible corner between them.
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var at = ((int)Math.Round(left * dpi), (int)Math.Round(top * dpi));
        if (at == _at) return;
        _at = at;
        const uint noSize = 0x1, noOrder = 0x4, noActivate = 0x10;
        SetWindowPos(handle, IntPtr.Zero, at.Item1, at.Item2, 0, 0, noSize | noOrder | noActivate);
    }
    (int, int)? _at;

    protected Point CursorPosition()
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var cursor = WinForms.Cursor.Position;
        return new Point(cursor.X / dpi, cursor.Y / dpi);
    }

    /// <summary>Follows the mouse speed, averaged over a few frames so a throw feels like a flick of the wrist.</summary>
    protected static Vector BlendSpeed(Vector speed, Vector moved, double dt) =>
        speed + (moved / dt - speed) * (1 - Math.Exp(-18 * dt));

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    static extern int SetWindowLong(IntPtr window, int index, int value);
}
