using System.Runtime.InteropServices;
using System.Windows;

namespace CoreTune;

public partial class App : Application
{
    Mutex? _single;

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)]
    static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int info, out IntPtr buffer, out int bytes);
    [DllImport("wtsapi32.dll")]
    static extern void WTSFreeMemory(IntPtr buffer);

    /// <summary>Who is signed in, which differs from the current user after elevating with another account's password.</summary>
    static string? SessionUser()
    {
        const int currentSession = -1, userName = 5;
        if (!WTSQuerySessionInformationW(IntPtr.Zero, currentSession, userName, out var buffer, out _)) return null;
        try { return Marshal.PtrToStringUni(buffer); }
        finally { WTSFreeMemory(buffer); }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        // Two copies would overwrite each other's undo file.
        _single = new Mutex(true, @"Local\CoreTune.SingleInstance", out var first);
        if (!first)
        {
            MessageBox.Show("CoreTune is already open.", "CoreTune");
            Shutdown();
            return;
        }
        DispatcherUnhandledException += (_, x) =>
        {
            MessageBox.Show(x.Exception.Message, "CoreTune ran into a problem", MessageBoxButton.OK, MessageBoxImage.Error);
            x.Handled = true;
        };
        base.OnStartup(e);
        if (SessionUser() is { Length: > 0 } user && !user.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase))
            MessageBox.Show($"CoreTune is running as {Environment.UserName}, but {user} is signed in. Personal settings such as " +
                $"mouse, taskbar and startup apps will change for {Environment.UserName}, not for {user}.", "CoreTune",
                MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
