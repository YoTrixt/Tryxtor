using System.Windows;

namespace WpfApp1;

public partial class MainWindow
{
    // Writes a plain text log to %LocalAppData%\Tryxtor\tryxtor-log.txt so a crash that shows no
    // message (a silent exit) can still be traced. If the log stops with no "ProcessExit" line,
    // the process was killed hard (a native crash), which is a useful clue in itself.

    static readonly object diagLock = new();
    static bool diagnosticsInstalled;

    static string DiagPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tryxtor", "tryxtor-log.txt");

    static void DiagLog(string message)
    {
        try
        {
            lock (diagLock)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(DiagPath)!);
                System.IO.File.AppendAllText(DiagPath, $"{DateTime.Now:HH:mm:ss.fff}  {message}{Environment.NewLine}");
            }
        }
        catch (Exception) { }
    }

    static void InstallDiagnostics()
    {
        if (diagnosticsInstalled) return;
        diagnosticsInstalled = true;

        try
        {
            if (System.IO.File.Exists(DiagPath) && new System.IO.FileInfo(DiagPath).Length > 512 * 1024)
                System.IO.File.Delete(DiagPath);
        }
        catch (Exception) { }

        DiagLog("---- Tryxtor started ----");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            DiagLog("UnhandledException (terminating=" + e.IsTerminating + "): " + e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) =>
            DiagLog("UnobservedTaskException: " + e.Exception);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            DiagLog("ProcessExit, exit code " + Environment.ExitCode);
        if (Application.Current != null)
        {
            Application.Current.DispatcherUnhandledException += (_, e) =>
                DiagLog("DispatcherUnhandledException: " + e.Exception);
            Application.Current.Exit += (_, e) =>
                DiagLog("Application.Exit, code " + e.ApplicationExitCode);
            Application.Current.SessionEnding += (_, e) =>
                DiagLog("SessionEnding: " + e.ReasonSessionEnding);
        }
    }
}