namespace DesktopDog;

/// <summary>Small jobs the installer asks the app to do.</summary>
public static class Setup
{
    public const string MutexName = @"Local\DesktopDog";
    const string QuitName = @"Local\DesktopDog.Quit";

    /// <summary>Lets an installer ask this dog to leave. Dispose the result to stop listening.</summary>
    public static IDisposable OnQuitRequest(Action quit)
    {
        var request = new EventWaitHandle(false, EventResetMode.AutoReset, QuitName);
        var wait = ThreadPool.RegisterWaitForSingleObject(request, (_, _) => quit(), null, Timeout.Infinite, executeOnlyOnce: true);
        return new Listener(request, wait);
    }

    sealed record Listener(EventWaitHandle Request, RegisteredWaitHandle Wait) : IDisposable
    {
        public void Dispose()
        {
            Wait.Unregister(null);
            Request.Dispose();
        }
    }

    /// <summary>Asks a running dog to save and quit, and waits until it has.</summary>
    public static void QuitRunningDog()
    {
        if (!EventWaitHandle.TryOpenExisting(QuitName, out var request)) return;
        using (request) request.Set();
        for (int i = 0; i < 50 && Mutex.TryOpenExisting(MutexName, out var running); i++)
        {
            running.Dispose();
            Thread.Sleep(100);
        }
        Thread.Sleep(500); // Windows needs a moment to let go of the files
    }

    /// <summary>Takes back every change this copy made to Windows.</summary>
    public static void CleanUp()
    {
        QuitRunningDog();
        FileMenu.HideOwn();
        if (Settings.StartupPath == Environment.ProcessPath) Settings.StartsWithWindows = false;
    }
}
