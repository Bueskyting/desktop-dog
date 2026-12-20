using System.IO;
using System.Text.Json;

namespace DesktopDog;

public enum Breed { Corgi, Labrador, Rottweiler, Hachiko }

public enum Outfit { BlueCollar, RedCollar, Bandana, PartyHat, Crown }

public sealed record BondLevel(int Points, string Title, string Reward, Outfit? Outfit = null);

/// <summary>What the dog remembers between runs. Stored only on this PC.</summary>
public sealed class Memory
{
    const int FlipLevel = 2;
    const int PatsThatCountPerDay = 20;

    public static readonly BondLevel[] Levels =
    [
        new(0, "New friend", "", DesktopDog.Outfit.BlueCollar),
        new(30, "Playmate", "a red collar", DesktopDog.Outfit.RedCollar),
        new(80, "Good pal", "a backflip"),
        new(160, "Best friend", "a bandana", DesktopDog.Outfit.Bandana),
        new(300, "Family", "a party hat", DesktopDog.Outfit.PartyHat),
        new(500, "Soulmate", "a crown", DesktopDog.Outfit.Crown),
    ];

    static readonly string DefaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopDog", "memory.json");

    string _path = DefaultPath;
    bool _changed;

    public string Name { get; set; } = "";
    public int Bond { get; set; }
    public int Pats { get; set; }
    public int Fetches { get; set; }
    public int Days { get; set; }
    public int PatsToday { get; set; }
    public DateOnly LastDay { get; set; }
    public DateTime LastSeen { get; set; }
    public Outfit Outfit { get; set; }
    public Breed Breed { get; set; }

    public int Level => Array.FindLastIndex(Levels, l => Bond >= l.Points);
    public bool KnowsFlip => Level >= FlipLevel;

    public static Memory Load(string? path = null)
    {
        path ??= DefaultPath;
        var memory = new Memory();
        try
        {
            memory = JsonSerializer.Deserialize<Memory>(File.ReadAllText(path)) ?? memory;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            // We've never met.
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            // Keep the unreadable file instead of overwriting the dog's memories.
            try { File.Copy(path, path + ".bak", overwrite: true); }
            catch (Exception copy) when (copy is IOException or UnauthorizedAccessException) { }
        }
        memory._path = path;
        memory.Bond = Math.Max(0, memory.Bond);
        memory.Name = Tidy(memory.Name);
        if (!Enum.IsDefined(memory.Breed)) memory.Breed = Breed.Corgi;
        if (!memory.HasUnlocked(memory.Outfit)) memory.Outfit = Outfit.BlueCollar;
        return memory;
    }

    public static string Tidy(string? name)
    {
        name = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length <= 16) return name;
        int end = char.IsHighSurrogate(name[15]) ? 15 : 16; // don't cut an emoji in half
        return name[..end].TrimEnd();
    }

    public bool HasUnlocked(Outfit outfit) => Array.FindIndex(Levels, l => l.Outfit == outfit) is >= 0 and var at && at <= Level;

    /// <summary>Counts a new day together. Returns the new level if that raised it.</summary>
    public BondLevel? Meet(DateTime now)
    {
        // To the minute is plenty, and saves writing the file every few seconds.
        if ((now - LastSeen).Duration() >= TimeSpan.FromMinutes(1))
        {
            LastSeen = now;
            _changed = true;
        }
        var today = DateOnly.FromDateTime(now);
        if (today == LastDay) return null;

        // A clock put back over midnight (travel, daylight saving) doesn't make it a new day twice.
        int back = LastDay.DayNumber - today.DayNumber;
        if (back == 1) return null;
        LastDay = today;
        PatsToday = 0;
        _changed = true;
        if (back > 1) return null; // the clock had been wrong; count on from the real date
        Days++;
        return Earn(10);
    }

    public BondLevel? Patted()
    {
        Pats++;
        // Clicking like mad is fun, but friendship takes longer.
        return Earn(++PatsToday <= PatsThatCountPerDay ? 1 : 0);
    }

    public BondLevel? Fetched()
    {
        Fetches++;
        return Earn(3);
    }

    BondLevel? Earn(int points)
    {
        int before = Level;
        Bond += points;
        _changed = true;
        if (Level == before) return null;
        var level = Levels[Level];
        if (level.Outfit is { } outfit) Outfit = outfit;
        return level;
    }

    public string Describe()
    {
        string days = Days == 1 ? "1 day" : $"{Days} days";
        string next = Level + 1 < Levels.Length
            ? $"{Levels[Level + 1].Points - Bond} points to {Levels[Level + 1].Reward}"
            : "We have it all!";
        return $"{(Name == "" ? "No name yet" : Name)}: {Levels[Level].Title}\n{days} together\n{Pats} pats, {Fetches} fetches\n{next}";
    }

    public void MarkChanged() => _changed = true;

    public void SaveIfChanged()
    {
        if (!_changed) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            // Write beside it, then swap, so a crash can't leave half a file.
            File.WriteAllText(_path + ".new", JsonSerializer.Serialize(this));
            File.Move(_path + ".new", _path, overwrite: true);
            _changed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Still marked as changed, so we try again shortly.
        }
    }
}
