using System.Diagnostics;
using System.Windows;

namespace JellyfinMusic;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--shutdown"))
            return ShutdownRunningInstance();
        if (args.Contains("--self-test"))
            return SelfTest.Run();
        if (args.Contains("--taskbar-test"))
            return TaskbarBridgeTest.RunAsync().GetAwaiter().GetResult();
        return args.Length == 0 ? RunApplication() : VerificationCommands.Run(args);
    }

    // Used by the installer: asks the running instance to exit, waits for it,
    // then stops the bundled taskbar engine. 0 = stopped, 2 = still running,
    // 3 = the engine could not be stopped.
    private static int ShutdownRunningInstance()
    {
        AppInstance.SendAsync(true).GetAwaiter().GetResult();
        var until = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < until)
        {
            if (!IsAnotherInstanceRunning())
                return StopTaskbarRuntime() ? 0 : 3;
            Thread.Sleep(200);
        }
        return 2;
    }

    private static bool IsAnotherInstanceRunning()
    {
        bool running = false;
        foreach (var process in Process.GetProcessesByName("JellyfinMusic"))
        {
            using (process)
                if (
                    process.Id != Environment.ProcessId
                    && process.SessionId == Process.GetCurrentProcess().SessionId
                )
                    running = true;
        }
        return running;
    }

    private static bool StopTaskbarRuntime() =>
        Task.Run(() => new TaskbarRuntime().StopAsync()).GetAwaiter().GetResult();

    // Normal start. A second launch only brings the first instance to the front.
    private static int RunApplication()
    {
        using var instanceMutex = new Mutex(false, "Local\\JellyfinMusic.Main.v1");
        bool ownsInstance;
        try
        {
            ownsInstance = instanceMutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            ownsInstance = true;
        }
        if (!ownsInstance)
        {
            AppInstance.SendAsync(false).GetAwaiter().GetResult();
            return 0;
        }
        var app = new Application();
        var window = new MainWindow(true);
        using var instance = new AppInstance(exit =>
            window
                .Dispatcher.InvokeAsync(() =>
                {
                    if (exit)
                        window.ExitApplication();
                    else
                        window.BringToFront();
                })
                .Task
        );
        app.Run(window);
        StopTaskbarRuntime();
        instanceMutex.ReleaseMutex();
        return 0;
    }
}
