namespace Synco.Windows;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // One Synco per user session. Starting it again just brings up Preferences.
        using var mutex = new Mutex(true, @"Local\Synco.SingleInstance", out var first);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Synco.ShowPreferences");
        if (!first)
        {
            showSignal.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        var app = new App(startMinimized: args.Contains("--minimized"));

        // Wait for "show" signals from later launches on a background thread.
        var listener = new Thread(() =>
        {
            while (showSignal.WaitOne())
                app.Host.Dispatcher.Post(app.ShowPreferences);
        }) { IsBackground = true, Name = "Synco show signal" };
        listener.Start();

        Application.Run(app);
    }
}
