using System.IO;
using System.Windows;

namespace DesktopDog;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Developer helpers: --preview poses.png, --icon dog.ico
        if (args is ["--preview", var preview]) { DogIcon.SavePreview(preview); return; }
        if (args is ["--icon", var icon]) { File.WriteAllBytes(icon, DogIcon.IcoFile(Breed.Corgi, 16, 24, 32, 48, 64, 256)); return; }

        // Used by the installer.
        if (args is ["--quit"]) { Setup.QuitRunningDog(); return; }
        if (args is ["--cleanup"]) { Setup.CleanUp(); return; }
        if (args is ["--replace"]) Setup.QuitRunningDog();

        string? remove = args is [FileMenu.Argument, var path] ? path : null;

        using var single = new Mutex(true, Setup.MutexName, out bool first);
        if (!first) // one dog is enough
        {
            if (remove != null) FileMenu.Send(remove);
            return;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var dog = new DogApp(remove);
        using var quit = Setup.OnQuitRequest(() => app.Dispatcher.BeginInvoke(() => app.Shutdown()));
        app.Run();
    }
}
