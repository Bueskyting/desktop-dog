using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace DesktopDog;

/// <summary>Connects the dog to the PC: reactions, break reminders and the tray menu.</summary>
public sealed class DogApp : IDisposable
{
    static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(3);
    static readonly TimeSpan RestedAfter = TimeSpan.FromMinutes(5);
    static readonly TimeSpan RepeatAfter = TimeSpan.FromMinutes(15);

    readonly Settings _settings = Settings.Load();
    readonly Memory _memory = Memory.Load();
    readonly PcMonitor _pc = new();
    readonly DogWindow _window;
    readonly TrashErrands _errands;
    readonly CancellationTokenSource _stop = new();
    readonly WinForms.NotifyIcon _tray;
    readonly WinForms.ContextMenuStrip _menu = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Dictionary<string, DateTime> _lastSaid = [];

    volatile bool _closing;
    bool _hiddenByUser, _wasPluggedIn = true, _memoryFull;
    string? _busiestApp;
    double _workedSeconds;

    public DogApp(string? remove = null)
    {
        _window = new DogWindow(_settings.Scale) { ClimbWindows = _settings.ClimbWindows };
        _window.Petted += OnPetted;
        _window.Become(_memory.Breed);
        _window.Brain.BroughtBack += () => Celebrate(_memory.Fetched());
        _window.Wear(_memory.Outfit);
        _window.MenuRequested += ShowMenuAtCursor;
        _window.Brain.WelcomedBack += () => Volunteer("welcome", "You're back! I missed you!");

        BuildMenu();
        _tray = new WinForms.NotifyIcon
        {
            Icon = DogIcon.Create(32, _memory.Breed),
            Text = _memory.Name == "" ? "Desktop Dog" : _memory.Name,
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _tray.MouseDoubleClick += (_, _) => CallHere();

        _timer.Tick += (_, _) => Sense();
        _pc.Sample();
        _wasPluggedIn = _pc.PluggedIn;
        _timer.Start();
        _window.Show();
        WatchIcons();
        Greet();

        _errands = new TrashErrands(_window);
        UpdateFileMenu();
        _ = FileMenu.ListenAsync(path => _window.Dispatcher.BeginInvoke(() => Remove(path)), _stop.Token);
        if (remove != null) Remove(remove);
    }

    void Remove(string path)
    {
        _hiddenByUser = false;
        UpdateVisibility();
        _errands.Add(path);
    }

    void UpdateFileMenu()
    {
        try
        {
            if (_settings.FileMenu) FileMenu.Show(_memory.Name);
            else FileMenu.Hide();
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            _window.Say("Windows won't let me change the right-click menu.");
        }
    }

    void Greet()
    {
        bool longAway = DateTime.Now - _memory.LastSeen > TimeSpan.FromHours(12);
        var reward = _memory.Meet(DateTime.Now);
        if (_memory.Name == "") _window.Say("Woof! What's my name? Right-click me to choose one.");
        else if (!_settings.Quiet) _window.Say(longAway ? $"{_memory.Name} missed you!" : "Woof! You're back!");
        if (_memory.Name != "") Celebrate(reward);
        else _window.Wear(_memory.Outfit);
    }

    void Celebrate(BondLevel? level)
    {
        if (level == null) return;
        _window.Wear(_memory.Outfit);
        _window.Brain.Cheer(3);
        Volunteer("bond", $"{level.Title}! I got {level.Reward}!", repeatable: true);
    }

    /// <summary>A new look; the name, bond and outfits stay.</summary>
    void ChangeBreed(Breed breed)
    {
        _memory.Breed = breed;
        _memory.MarkChanged();
        _memory.SaveIfChanged();
        _window.Become(breed);
        _window.Brain.Cheer();
        var old = _tray.Icon;
        _tray.Icon = DogIcon.Create(32, breed);
        old?.Dispose();
    }

    void Rename()
    {
        if (NameDialog.Ask(_memory.Name) is not { Length: > 0 } name) return;
        _memory.Name = name;
        _memory.MarkChanged();
        _memory.SaveIfChanged();
        _tray.Text = name;
        UpdateFileMenu();
        _window.Brain.Cheer(3);
        _window.ShowHearts();
        _window.Say($"{name}! I love it!");
    }

    int _untilSave;

    /// <summary>Runs once a second.</summary>
    void Sense()
    {
        if (++_untilSave >= 10)
        {
            _untilSave = 0;
            if (_pc.Idle < AwayAfter) Celebrate(_memory.Meet(DateTime.Now));
            _memory.SaveIfChanged();
        }

        _pc.Sample();
        UpdateVisibility();

        var brain = _window.Brain;
        brain.UserAway = _pc.Idle >= AwayAfter;
        brain.BatteryLow = _pc.HasBattery && !_pc.PluggedIn && _pc.Battery <= 20;

        // Separate on and off levels stop the dog flickering between moods.
        if (!brain.PcHot && _pc.Cpu > 80) { brain.PcHot = true; ReportBusyPc(); }
        else if (brain.PcHot && _pc.Cpu < 60) { brain.PcHot = false; _busiestApp = null; }

        if (!_memoryFull && _pc.Memory > 92)
        {
            _memoryFull = true;
            Volunteer("memory", $"Memory is {_pc.Memory:0}% full. Maybe close something?");
        }
        else if (_pc.Memory < 85) _memoryFull = false;

        if (brain.BatteryLow) Volunteer("battery", $"Battery at {_pc.Battery:0}%. I'm getting sleepy...");
        if (_pc.HasBattery && _pc.PluggedIn && !_wasPluggedIn) { brain.Cheer(); Volunteer("plugged", "Yum, power!"); }
        _wasPluggedIn = _pc.PluggedIn;

        CountTowardsBreak();
    }

    async void ReportBusyPc()
    {
        try
        {
            _busiestApp = await PcMonitor.FindBusiestAppAsync();
            if (!_window.Brain.PcHot) return;
            Volunteer("cpu", _busiestApp is null
                ? $"Phew! The CPU is at {_pc.Cpu:0}%."
                : $"Phew! {_busiestApp} is working the CPU hard ({_pc.Cpu:0}%).");
        }
        catch (Exception e)
        {
            // Only a nicety; the dog still pants to show the PC is busy.
            System.Diagnostics.Debug.WriteLine(e);
        }
    }

    void CountTowardsBreak()
    {
        if (_settings.BreakMinutes == 0 || _pc.Idle >= RestedAfter) { _workedSeconds = 0; return; }
        if (_pc.Idle < TimeSpan.FromMinutes(1)) _workedSeconds += 1;
        if (_workedSeconds < _settings.BreakMinutes * 60 || !_window.IsVisible) return;

        _workedSeconds = 0;
        _window.Brain.Cheer(4);
        Volunteer("break", $"{_settings.BreakMinutes} minutes already! Stretch your legs with me?", repeatable: true);
    }

    void UpdateVisibility()
    {
        bool show = !_hiddenByUser && !_pc.FullScreenApp;
        if (show && !_window.IsVisible) _window.Show();
        else if (!show && _window.IsVisible) _window.Hide();
    }

    /// <summary>Says something nobody asked for, so it respects quiet mode and doesn't nag.</summary>
    void Volunteer(string topic, string text, bool repeatable = false)
    {
        if (_settings.Quiet || !_window.IsVisible) return;
        if (!repeatable && _lastSaid.TryGetValue(topic, out var last) && DateTime.UtcNow - last < RepeatAfter) return;
        _lastSaid[topic] = DateTime.UtcNow;
        _window.Say(text);
    }

    void OnPetted()
    {
        Celebrate(_memory.Patted());
        if (_window.Brain.PcHot) _window.Say(Status());
    }

    string Status()
    {
        var parts = new List<string> { $"CPU {_pc.Cpu:0}%", $"Memory {_pc.Memory:0}%" };
        if (_pc.HasBattery) parts.Add($"Battery {_pc.Battery:0}%{(_pc.PluggedIn ? ", charging" : "")}");
        if (_busiestApp != null) parts.Add($"Busiest: {_busiestApp}");
        return string.Join("\n", parts);
    }

    void CallHere()
    {
        _hiddenByUser = false;
        UpdateVisibility();
        _window.DropIn();
    }

    /// <summary>Keeps track of the desktop icons without ever making the dog wait for Explorer.</summary>
    void WatchIcons()
    {
        var thread = new Thread(() =>
        {
            while (!_closing)
            {
                var ledges = _settings.ClimbIcons ? DesktopIcons.FindLedges() : [];
                _window.Dispatcher.BeginInvoke(() => _window.SetIcons(ledges));
                // Like Sleep, but lets Windows release what Explorer handed us. A plain Sleep holds that up.
                Thread.CurrentThread.Join(1000);
            }
        }) { IsBackground = true, Name = "Desktop icons" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    void ToggleFetch()
    {
        if (_window.BallIsOut) { _window.PutBallAway(); return; }
        _hiddenByUser = false;
        UpdateVisibility();
        _window.BringBall();
        _window.Say("Ball! Throw it, throw it!");
    }

    void BuildMenu()
    {
        var about = Add(_menu.Items, "About me", () => { _hiddenByUser = false; UpdateVisibility(); _window.Say(_memory.Describe()); });
        var rename = Add(_menu.Items, "Choose a name...", Rename);
        var breeds = new WinForms.ToolStripMenuItem("Breed");
        foreach (var breed in Enum.GetValues<Breed>())
        {
            var item = Add(breeds.DropDownItems, breed.ToString(), () => ChangeBreed(breed));
            breeds.DropDownOpening += (_, _) => item.Checked = _memory.Breed == breed;
        }
        _menu.Items.Add(breeds);
        var wear = new WinForms.ToolStripMenuItem("Wear");
        foreach (var level in Memory.Levels)
        {
            if (level.Outfit is not { } outfit) continue;
            string name = outfit switch
            {
                Outfit.BlueCollar => "Blue collar", Outfit.RedCollar => "Red collar", Outfit.PartyHat => "Party hat", _ => outfit.ToString(),
            };
            var item = Add(wear.DropDownItems, name, () =>
            {
                _memory.Outfit = outfit;
                _memory.MarkChanged();
                _window.Wear(outfit);
            });
            wear.DropDownOpening += (_, _) =>
            {
                item.Enabled = _memory.HasUnlocked(outfit);
                item.Text = item.Enabled ? name : $"{name} (unlocks at {level.Title})";
                item.Checked = _memory.Outfit == outfit;
            };
        }
        _menu.Items.Add(wear);
        var flip = Add(_menu.Items, "Do a backflip!", () => _window.Brain.Flip());
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        Add(_menu.Items, "Come here!", CallHere);
        var fetch = Add(_menu.Items, "Play fetch", ToggleFetch);
        Add(_menu.Items, "How's my PC?", () => { _hiddenByUser = false; UpdateVisibility(); _window.Say(Status()); });
        _menu.Items.Add(new WinForms.ToolStripSeparator());

        var breaks = new WinForms.ToolStripMenuItem("Break reminders");
        foreach (int minutes in new[] { 0, 25, 50, 90 })
        {
            Choice(breaks, minutes == 0 ? "Off" : $"Every {minutes} minutes", () => _settings.BreakMinutes == minutes, () =>
            {
                _settings.BreakMinutes = minutes;
                _workedSeconds = 0;
            });
        }
        _menu.Items.Add(breaks);

        var sizes = new WinForms.ToolStripMenuItem("Size");
        foreach (var (name, scale) in new[] { ("Small", 0.6), ("Medium", 0.8), ("Large", 1.1) })
        {
            Choice(sizes, name, () => _settings.Scale == scale, () =>
            {
                _settings.Scale = scale;
                _window.SetScale(scale);
            });
        }
        _menu.Items.Add(sizes);

        var climb = Add(_menu.Items, "Climb on desktop icons", () => { _settings.ClimbIcons = !_settings.ClimbIcons; _settings.Save(); });
        var windows = Add(_menu.Items, "Climb on windows", () =>
        {
            _window.ClimbWindows = _settings.ClimbWindows = !_settings.ClimbWindows;
            _settings.Save();
        });
        var files = Add(_menu.Items, "Offer to remove files", () =>
        {
            _settings.FileMenu = !_settings.FileMenu;
            _settings.Save();
            UpdateFileMenu();
        });
        var quiet = Add(_menu.Items, "Quiet (speak only when asked)", () => { _settings.Quiet = !_settings.Quiet; _settings.Save(); });
        var startup = Add(_menu.Items, "Start with Windows", () =>
        {
            try { Settings.StartsWithWindows = !Settings.StartsWithWindows; }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
            {
                _window.Say("Windows won't let me change that.");
            }
        });
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        var hide = Add(_menu.Items, "Hide", () => { _hiddenByUser = !_hiddenByUser; UpdateVisibility(); });
        Add(_menu.Items, "Quit", () => Application.Current.Shutdown());

        _menu.Opening += (_, _) =>
        {
            fetch.Text = _window.BallIsOut ? "Put the ball away" : "Play fetch";
            about.Text = _memory.Name == "" ? "About me" : $"About {_memory.Name}";
            rename.Text = _memory.Name == "" ? "Choose a name..." : "Rename...";
            flip.Enabled = _memory.KnowsFlip;
            flip.Text = flip.Enabled ? "Do a backflip!" : "Backflip (unlocks at Good pal)";
            files.Checked = _settings.FileMenu;
            windows.Checked = _settings.ClimbWindows;
            climb.Checked = _settings.ClimbIcons;
            quiet.Checked = _settings.Quiet;
            startup.Checked = Settings.StartsWithWindows;
            hide.Text = _hiddenByUser ? "Show" : "Hide";
        };
    }

    static WinForms.ToolStripMenuItem Add(WinForms.ToolStripItemCollection items, string text, Action action)
    {
        var item = new WinForms.ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        items.Add(item);
        return item;
    }

    void Choice(WinForms.ToolStripMenuItem parent, string text, Func<bool> selected, Action choose)
    {
        var item = Add(parent.DropDownItems, text, () => { choose(); _settings.Save(); });
        parent.DropDownOpening += (_, _) => item.Checked = selected();
    }

    void ShowMenuAtCursor()
    {
        _menu.Show(WinForms.Cursor.Position);
        // Without this, clicking elsewhere would not close the menu.
        SetForegroundWindow(_menu.Handle);
    }

    public void Dispose()
    {
        _closing = true;
        _stop.Cancel();
        _memory.SaveIfChanged();
        _timer.Stop();
        _tray.Visible = false; // otherwise a ghost icon stays in the tray
        _tray.Dispose();
        _menu.Dispose();
    }

    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr window);
}
