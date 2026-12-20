using System.IO;
using System.Runtime.InteropServices;

namespace DesktopDog;

/// <summary>Puts files and folders in the Recycle Bin, where they can be restored from.</summary>
public static class Recycler
{
    /// <summary>Returns why the dog won't touch something, or null if it may.</summary>
    public static string? Refuse(string path)
    {
        if (!Path.IsPathFullyQualified(path)) return "I can't carry that.";
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (!File.Exists(path) && !Directory.Exists(path)) return "I can't find that. Is it already gone?";
        if (Path.GetPathRoot(path) == path || path.Length <= 3) return "I can't carry a whole drive!";

        // USB sticks and network drives often have no bin, so things there would be gone for good.
        string root = Path.GetPathRoot(path)!;
        if (root.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(root).DriveType != DriveType.Fixed)
            return "That drive has no Recycle Bin, so I'd better not.";

        // Neither these folders nor anything that contains them.
        foreach (string important in Important())
            if (IsSameOrInside(important, path)) return "That one's important. I won't touch it.";

        // Nothing inside Windows itself either.
        if (IsSameOrInside(path, Environment.GetFolderPath(Environment.SpecialFolder.Windows)))
            return "That belongs to Windows. I won't touch it.";
        return null;
    }

    static IEnumerable<string> Important()
    {
        Environment.SpecialFolder[] folders =
        [
            Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.UserProfile,
            Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory,
            Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures,
            Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos,
        ];
        foreach (var folder in folders) yield return Environment.GetFolderPath(folder);
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        yield return AppContext.BaseDirectory; // the dog's own home
    }

    static bool IsSameOrInside(string path, string folder)
    {
        if (path == "" || folder == "") return false;
        path = Path.TrimEndingDirectorySeparator(path);
        folder = Path.TrimEndingDirectorySeparator(folder);
        return path.Equals(folder, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Recycles one item. Windows itself asks first if it would have to delete it for good.</summary>
    public static bool Recycle(string path)
    {
        if (Refuse(path) != null) return false;
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        const uint delete = 3;
        const ushort silent = 0x4, noConfirmation = 0x10, allowUndo = 0x40, warnIfPermanent = 0x4000;
        var operation = new FileOperation
        {
            Action = delete,
            From = path + "\0\0", // a list that ends with an empty entry
            Flags = silent | noConfirmation | allowUndo | warnIfPermanent,
        };
        return SHFileOperation(ref operation) == 0 && !operation.Aborted && !File.Exists(path) && !Directory.Exists(path);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileOperation
    {
        public IntPtr Window;
        public uint Action;
        [MarshalAs(UnmanagedType.LPWStr)] public string From;
        [MarshalAs(UnmanagedType.LPWStr)] public string? To;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool Aborted;
        public IntPtr Names;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Title;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")]
    static extern int SHFileOperation(ref FileOperation operation);
}
