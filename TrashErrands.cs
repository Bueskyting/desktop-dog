using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace DesktopDog;

/// <summary>
/// Looks after files the user asked the dog to remove. A file stays exactly where it is
/// until the dog reaches the bin, so stopping the dog (or quitting) loses nothing.
/// </summary>
public sealed class TrashErrands
{
    readonly DogWindow _window;
    readonly DispatcherTimer _gather = new() { Interval = TimeSpan.FromMilliseconds(700) };
    readonly List<string> _waiting = [];
    List<string> _carrying = [];
    Point _askedAt;

    public bool Busy { get; private set; }

    public TrashErrands(DogWindow window)
    {
        _window = window;
        // Windows sends several selected files one by one, so wait a moment and take them together.
        _gather.Tick += (_, _) => { _gather.Stop(); SetOff(); };
        window.PutInBin += Recycle;
        window.Brain.ErrandCancelled += () =>
        {
            _waiting.Clear();
            _carrying = [];
            Busy = false;
            _window.Say("Okay, I'll leave it where it is.");
        };
    }

    public void Add(string path)
    {
        if (Recycler.Refuse(path) is { } reason) { _window.Say(reason); return; }
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (_waiting.Concat(_carrying).Contains(path, StringComparer.OrdinalIgnoreCase)) return;
        if (_waiting.Count == 0) _askedAt = _window.MousePosition;
        _waiting.Add(path);
        _gather.Stop();
        _gather.Start();
    }

    async void SetOff()
    {
        if (Busy || _waiting.Count == 0) return;
        Busy = true;
        _carrying = [.. _waiting];
        _waiting.Clear();
        var batch = _carrying;

        (PixelSpot? File, PixelSpot? Bin, ImageSource? Picture) found;
        try { found = await OnShellThread(() => { var (file, bin) = DesktopIcons.FindSpots(batch[0]); return (file, bin, ItemWindow.PictureOf(batch[0])); }); }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); found = default; }
        if (_carrying != batch) return; // called off meanwhile

        _window.Say(batch.Count == 1 ? "On it!" : $"On it! {batch.Count} things to carry.");
        _window.StartErrand(found.File is { } f ? _window.FromPixels(f) : _askedAt,
            found.Bin is { } b ? _window.FromPixels(b) : null, found.Picture, batch.Count);
    }

    async void Recycle()
    {
        var batch = _carrying;
        int done = 0;
        string? failed = null;
        foreach (string path in batch)
        {
            bool ok;
            try { ok = await OnShellThread(() => Recycler.Recycle(path)); }
            catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); ok = false; }
            if (ok) done++;
            else failed ??= Path.GetFileName(path);
        }
        _carrying = [];
        Busy = false;
        if (failed != null) _window.Say($"I couldn't bin {failed}. Is it open somewhere?");
        else _window.Say(done == 1 ? $"{Path.GetFileName(batch[0])} is in the bin!" : $"All {done} are in the bin!");
        if (_waiting.Count > 0) _gather.Start();
    }

    /// <summary>Explorer can be slow or show a question, so its work gets a thread of its own.</summary>
    static Task<T> OnShellThread<T>(Func<T> work)
    {
        var result = new TaskCompletionSource<T>();
        var thread = new Thread(() =>
        {
            try { result.SetResult(work()); }
            catch (Exception e) { result.SetException(e); }
        }) { IsBackground = true, Name = "Shell" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return result.Task;
    }
}
