using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Interop;
using WpfApp1.PasswordManager;
using System.Windows.Controls.Primitives;
using System.IO.Pipes;
using System.Text;
using System.IO;

namespace WpfApp1;

public partial class MainWindow
{
    // Lets Tryxtor be a default browser: links from other apps arrive as a command-line argument,
    // and if Tryxtor is already running the link is handed to that running copy as a new tab.

    static readonly string pipeName = "Tryxtor-Launch-" + Environment.UserName;
    static Mutex? singleInstanceMutex;

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);

    // Runs once, for the very first window. Returns the page to open (or null for the normal start page).
    static string? PrepareFirstWindow()
    {
        string? target = ParseLaunchTarget(Environment.GetCommandLineArgs().Skip(1));

        singleInstanceMutex = new Mutex(true, @"Local\Tryxtor.SingleInstance", out bool isFirstInstance);
        if (isFirstInstance)
        {
            StartLaunchPipeServer();
            return target;
        }

        // Another Tryxtor is already running: give it the link and quit.
        if (ForwardToRunningInstance(target))
            Environment.Exit(0);

        return target;   // could not reach it (it may still be starting up), so just open normally
    }

    // Accepts web links and local HTML files. Anything else on the command line is ignored.
    static string? ParseLaunchTarget(IEnumerable<string> args)
    {
        foreach (string raw in args)
        {
            string arg = raw.Trim().Trim('"');
            if (arg.Length == 0 || arg.StartsWith("--")) continue;

            if (Uri.TryCreate(arg, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                return uri.AbsoluteUri;

            try
            {
                string extension = System.IO.Path.GetExtension(arg).ToLowerInvariant();
                if ((extension is ".htm" or ".html" or ".xhtml" or ".shtml") && System.IO.File.Exists(arg))
                    return new Uri(System.IO.Path.GetFullPath(arg)).AbsoluteUri;
            }
            catch (Exception) { }
        }
        return null;
    }

    static bool ForwardToRunningInstance(string? target)
    {
        AllowSetForegroundWindow(-1);   // lets the running copy bring its window to the front

        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
                client.Connect(300);
                using var writer = new StreamWriter(client, new UTF8Encoding(false)) { AutoFlush = true };
                writer.WriteLine(target ?? "");
                return true;
            }
            catch (Exception)
            {
                Thread.Sleep(150);
            }
        }
        return false;
    }

    static void StartLaunchPipeServer()
    {
        _ = Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    using var server = new NamedPipeServerStream(pipeName, PipeDirection.In, 1,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync();
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    string? line = await reader.ReadLineAsync();

                    // Same checks as a command-line argument, so nothing else can be opened this way.
                    string? target = string.IsNullOrWhiteSpace(line) ? null : ParseLaunchTarget(new[] { line });
                    Application.Current?.Dispatcher.BeginInvoke(() => OpenLaunchTarget(target));
                }
                catch (Exception)
                {
                    await Task.Delay(200);
                }
            }
        });
    }

    static void OpenLaunchTarget(string? target)
    {
        var windows = Application.Current.Windows.OfType<MainWindow>().ToList();
        var window = windows.FirstOrDefault(w => w.IsActive && !w.privateMode)
            ?? windows.FirstOrDefault(w => !w.privateMode)
            ?? windows.FirstOrDefault();
        if (window == null) return;

        if (window.WindowState == WindowState.Minimized)
            SystemCommands.RestoreWindow(window);
        window.Activate();

        if (target != null)
            _ = window.AddTab(target);
    }
}
