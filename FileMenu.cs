using System.IO;
using System.IO.Pipes;
using Microsoft.Win32;

namespace DesktopDog;

/// <summary>The "Remove with ..." entry in the right-click menu of files and folders.</summary>
public static class FileMenu
{
    public const string Argument = "--trash";
    const string Verb = "DesktopDogRemove";
    const string PipeName = "DesktopDog.Trash";

    // Shortcuts need entries of their own: the entry for ordinary files is given the file a shortcut
    // points to, not the shortcut. With the same verb name Windows picks the shortcut's own entry.
    // They come first so there is never a moment when only the unsafe ones exist.
    static readonly string[] Types = ["lnkfile", "InternetShortcut", "Directory", "*"];

    static string KeyOf(string type) => $@"Software\Classes\{type}\shell\{Verb}";

    public static void Show(string dogName)
    {
        string label = "Remove with " + (dogName == "" ? "the dog" : dogName.Replace("&", "&&"));
        foreach (string type in Types)
        {
            using var key = Registry.CurrentUser.CreateSubKey(KeyOf(type));
            key.SetValue("MUIVerb", label);
            key.SetValue("Icon", $"\"{Environment.ProcessPath}\"");
            using var command = key.CreateSubKey("command");
            command.SetValue("", $"\"{Environment.ProcessPath}\" {Argument} \"%1\"");
        }
    }

    public static void Hide()
    {
        foreach (string type in Types.Reverse())
            Registry.CurrentUser.DeleteSubKeyTree(KeyOf(type), throwOnMissingSubKey: false);
    }

    /// <summary>Removes the entries, unless they belong to another copy of the app.</summary>
    public static void HideOwn()
    {
        using var command = Registry.CurrentUser.OpenSubKey(KeyOf("*") + @"\command");
        if (command?.GetValue("") is string line && !line.StartsWith($"\"{Environment.ProcessPath}\"", StringComparison.OrdinalIgnoreCase)) return;
        Hide();
    }

    /// <summary>Passes a path to the dog that is already running.</summary>
    public static bool Send(string path)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(8000);
            using var writer = new StreamWriter(pipe);
            writer.Write(path);
            return true;
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Listens for paths sent by the menu. Only this Windows user can send them.</summary>
    public static async Task ListenAsync(Action<string> received, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(stop);
                using var reader = new StreamReader(pipe);
                string path = await reader.ReadToEndAsync(stop);
                if (path != "") received(path);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(500, CancellationToken.None);
            }
        }
    }
}
