using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using WpfApp1.PasswordManager;

namespace WpfApp1;

public partial class MainWindow
{
    static async Task ImportOperaUBlockAsync(CoreWebView2Profile profile)
    {
        await uBlockImportGate.WaitAsync();
        try
        {
            if (uBlockImportAttempted) return;
            uBlockImportAttempted = true;
            if ((await profile.GetBrowserExtensionsAsync()).Any(extension => extension.Id == UBlockExtensionId)) return;

            string operaExtensions = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Opera Software", "Opera GX Stable", "Default", "Extensions", UBlockExtensionId);
            if (!System.IO.Directory.Exists(operaExtensions)) return;

            string? source = System.IO.Directory.GetDirectories(operaExtensions)
                .OrderByDescending(System.IO.Directory.GetLastWriteTimeUtc)
                .FirstOrDefault(path => System.IO.File.Exists(System.IO.Path.Combine(path, "manifest.json")));
            if (source == null) return;

            using (var manifest = JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source, "manifest.json"))))
            {
                if (!manifest.RootElement.TryGetProperty("name", out var name) || name.GetString() != "uBlock Origin") return;
            }

            string version = System.IO.Path.GetFileName(source);
            string managedFolder = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Tryxtor", "Extensions", "uBlockOrigin-" + version);
            if (!System.IO.Directory.Exists(managedFolder)) CopyExtensionDirectory(source, managedFolder);
            await profile.AddBrowserExtensionAsync(managedFolder);
        }
        finally { uBlockImportGate.Release(); }
    }

    // ---------------------------------------------------------------------
    // uBlock Origin: installed automatically and kept up to date.
    //
    // WebView2 keeps added extensions in the profile, so they persist between launches, but it has
    // no store and never updates them. So Tryxtor downloads uBlock Origin's official Chromium build
    // from its GitHub releases, adds it to the profile, and checks for a newer release once a day.
    // (uBlock's filter lists update themselves inside the extension; this only updates its code.)
    // ---------------------------------------------------------------------

    sealed record UBlockRelease(string Version, string DownloadUrl);

    sealed class UBlockState
    {
        public string Version { get; set; } = "";
        public string Folder { get; set; } = "";
        public string Key { get; set; } = "";
        public DateTime LastCheckUtc { get; set; } = DateTime.MinValue;
    }

    static readonly SemaphoreSlim uBlockEnsureGate = new(1, 1);
    static DateTime uBlockLastRunUtc = DateTime.MinValue;
    static readonly TimeSpan UBlockCheckInterval = TimeSpan.FromHours(24);
    static readonly HttpClient uBlockHttp = CreateUBlockHttpClient();

    static string UBlockRoot => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tryxtor", "Extensions");

    static string UBlockStatePath => System.IO.Path.Combine(UBlockRoot, "ublock-state.json");

    static HttpClient CreateUBlockHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Tryxtor-Browser");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    // Call without awaiting. It never throws and never shows a dialog: if you are offline the
    // browser just keeps whatever version it already has.
    static async Task EnsureUBlockAsync(CoreWebView2Profile profile)
    {
        await uBlockEnsureGate.WaitAsync();
        try
        {
            if (DateTime.UtcNow - uBlockLastRunUtc < TimeSpan.FromHours(1)) return;
            uBlockLastRunUtc = DateTime.UtcNow;

            var state = LoadUBlockState();
            var installed = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(x =>
                x.Id == UBlockExtensionId || x.Name.StartsWith("uBlock Origin", StringComparison.OrdinalIgnoreCase));

            // We installed it before and it is gone now: the user removed it on purpose, so respect that.
            // (Delete ublock-state.json in %LocalAppData%\Tryxtor\Extensions to get it back.)
            if (installed == null && state.Version.Length > 0) return;

            bool folderOk = installed != null && state.Folder.Length > 0 && System.IO.Directory.Exists(state.Folder);
            if (folderOk && DateTime.UtcNow - state.LastCheckUtc < UBlockCheckInterval) return;

            UBlockRelease? latest = null;
            try { latest = await GetLatestUBlockReleaseAsync(); }
            catch (Exception) { }

            if (latest == null)
            {
                // Offline or GitHub unreachable. Keep what is installed; on a first run, try Opera GX's copy.
                if (installed == null) await ImportOperaUBlockAsync(profile);
                return;
            }

            if (folderOk && !IsNewerVersion(latest.Version, state.Version))
            {
                state.LastCheckUtc = DateTime.UtcNow;
                SaveUBlockState(state);
                return;
            }

            await InstallUBlockAsync(profile, installed, state, latest);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("uBlock Origin install/update failed: " + ex);
        }
        finally { uBlockEnsureGate.Release(); }
    }

    static async Task<UBlockRelease?> GetLatestUBlockReleaseAsync()
    {
        using var response = await uBlockHttp.GetAsync("https://api.github.com/repos/gorhill/uBlock/releases/latest");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        string version = (root.GetProperty("tag_name").GetString() ?? "").TrimStart('v');
        // The version becomes part of a folder name, so only accept plain version strings.
        if (!System.Text.RegularExpressions.Regex.IsMatch(version, @"^[0-9A-Za-z._-]+$")) return null;

        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            string name = asset.GetProperty("name").GetString() ?? "";
            if (!name.StartsWith("uBlock0_", StringComparison.OrdinalIgnoreCase) ||
                !name.EndsWith(".chromium.zip", StringComparison.OrdinalIgnoreCase)) continue;

            string url = asset.GetProperty("browser_download_url").GetString() ?? "";
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
                (uri.Host == "github.com" || uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)))
                return new UBlockRelease(version, url);
        }
        return null;
    }

    static bool IsNewerVersion(string candidate, string current)
    {
        static Version? Parse(string value)
        {
            var match = System.Text.RegularExpressions.Regex.Match(value, @"^\d+(\.\d+){0,3}");
            if (!match.Success) return null;
            string digits = match.Value.Contains('.') ? match.Value : match.Value + ".0";
            return Version.TryParse(digits, out var result) ? result : null;
        }
        var c = Parse(candidate);
        var cur = Parse(current);
        return c != null && (cur == null || c > cur);
    }

    static async Task InstallUBlockAsync(CoreWebView2Profile profile, CoreWebView2BrowserExtension? installed,
        UBlockState state, UBlockRelease release)
    {
        System.IO.Directory.CreateDirectory(UBlockRoot);
        string folder = System.IO.Path.Combine(UBlockRoot, "uBlockOrigin-" + release.Version);
        string temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Tryxtor-uBlock-" + Guid.NewGuid().ToString("N"));
        string zipPath = temp + ".zip";

        try
        {
            using (var response = await uBlockHttp.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var file = System.IO.File.Create(zipPath);
                await response.Content.CopyToAsync(file);
            }

            System.IO.Compression.ZipFile.ExtractToDirectory(zipPath, temp);
            string source = FindManifestFolder(temp)
                ?? throw new InvalidOperationException("The uBlock Origin download did not contain a manifest.json.");

            // A fixed "key" in the manifest gives the extension the same ID in every version. Without it
            // each new folder would be a new extension and uBlock would lose your settings and filters.
            if (state.Key.Length == 0) state.Key = ReadExistingUBlockKey() ?? GenerateExtensionKey();
            WriteManifestKey(source, state.Key);

            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            CopyExtensionDirectory(source, folder);
        }
        finally
        {
            try { if (System.IO.File.Exists(zipPath)) System.IO.File.Delete(zipPath); } catch (Exception) { }
            try { if (System.IO.Directory.Exists(temp)) System.IO.Directory.Delete(temp, true); } catch (Exception) { }
        }

        // Swap old for new. If adding the new one fails, put the old one back.
        bool wasEnabled = installed?.IsEnabled ?? true;
        string previousFolder = state.Folder;
        if (installed != null) await installed.RemoveAsync();
        try
        {
            var added = await profile.AddBrowserExtensionAsync(folder);
            if (!wasEnabled) await added.EnableAsync(false);
        }
        catch (Exception)
        {
            if (installed != null && previousFolder.Length > 0 && System.IO.Directory.Exists(previousFolder))
            {
                try { await profile.AddBrowserExtensionAsync(previousFolder); } catch (Exception) { }
            }
            throw;
        }

        state.Version = release.Version;
        state.Folder = folder;
        state.LastCheckUtc = DateTime.UtcNow;
        SaveUBlockState(state);

        // Tidy up older versions.
        foreach (string old in System.IO.Directory.GetDirectories(UBlockRoot, "uBlockOrigin-*"))
        {
            if (string.Equals(old, folder, StringComparison.OrdinalIgnoreCase)) continue;
            try { System.IO.Directory.Delete(old, true); } catch (Exception) { }
        }
    }

    // The release zip contains one folder (uBlock0.chromium) with manifest.json inside.
    static string? FindManifestFolder(string root)
    {
        if (System.IO.File.Exists(System.IO.Path.Combine(root, "manifest.json"))) return root;
        foreach (string directory in System.IO.Directory.GetDirectories(root, "*", System.IO.SearchOption.AllDirectories))
            if (System.IO.File.Exists(System.IO.Path.Combine(directory, "manifest.json"))) return directory;
        return null;
    }

    static string GenerateExtensionKey()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        return Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
    }

    static void WriteManifestKey(string folder, string key)
    {
        string path = System.IO.Path.Combine(folder, "manifest.json");
        var manifest = System.Text.Json.Nodes.JsonNode.Parse(
            System.IO.File.ReadAllText(path),
            documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!.AsObject();
        manifest["key"] = key;
        System.IO.File.WriteAllText(path, manifest.ToJsonString());
    }

    // An earlier Opera GX import already has a key (and so a stable ID); reuse it so its settings carry over.
    static string? ReadExistingUBlockKey()
    {
        if (!System.IO.Directory.Exists(UBlockRoot)) return null;
        foreach (string directory in System.IO.Directory.GetDirectories(UBlockRoot, "uBlockOrigin-*")
                     .OrderByDescending(System.IO.Directory.GetLastWriteTimeUtc))
        {
            try
            {
                using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(directory, "manifest.json")),
                    new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                if (doc.RootElement.TryGetProperty("key", out var key) && key.GetString() is { Length: > 0 } value)
                    return value;
            }
            catch (Exception) { }
        }
        return null;
    }

    static UBlockState LoadUBlockState()
    {
        try
        {
            if (System.IO.File.Exists(UBlockStatePath))
                return JsonSerializer.Deserialize<UBlockState>(System.IO.File.ReadAllText(UBlockStatePath)) ?? new();
        }
        catch (Exception) { }
        return new();
    }

    static void SaveUBlockState(UBlockState state)
    {
        try
        {
            System.IO.Directory.CreateDirectory(UBlockRoot);
            System.IO.File.WriteAllText(UBlockStatePath, JsonSerializer.Serialize(state));
        }
        catch (Exception) { }
    }

    static void CopyExtensionDirectory(string source, string destination)
    {
        System.IO.Directory.CreateDirectory(destination);
        foreach (string file in System.IO.Directory.GetFiles(source))
            System.IO.File.Copy(file, System.IO.Path.Combine(destination, System.IO.Path.GetFileName(file)), true);
        foreach (string directory in System.IO.Directory.GetDirectories(source))
        {
            if ((System.IO.File.GetAttributes(directory) & System.IO.FileAttributes.ReparsePoint) != 0) continue;
            CopyExtensionDirectory(directory, System.IO.Path.Combine(destination, System.IO.Path.GetFileName(directory)));
        }
    }

    async void Extensions_Click(object sender, RoutedEventArgs e)
    {
        var profile = activeTab?.View.CoreWebView2?.Profile;
        if (profile == null)
        {
            MessageBox.Show("Wait for a page or new tab to finish opening, then open Extensions again.", "Tryxtor Extensions");
            return;
        }

        bool light = preferences.Theme == "Light";
        var ink = ParseBrush(light ? "#263142" : "#E9EDF3", Brushes.White);
        var muted = ParseBrush(light ? "#687487" : "#9CA7B7", Brushes.Gray);
        var surface = ParseBrush(light ? "#F5F7FA" : "#171B23", Brushes.Black);
        var dialog = new Window { Title = "Extensions", Owner = this, Width = 480, Height = 430, MinHeight = 320, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = surface, Foreground = ink, ResizeMode = ResizeMode.CanResizeWithGrip };
        var layout = new DockPanel { Margin = new Thickness(18) };
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var install = new Button { Content = "Load unpacked…", Padding = new Thickness(13, 8, 13, 8), Margin = new Thickness(0, 0, 8, 0), Background = ParseBrush(preferences.Accent, Brushes.LightGreen), Foreground = light ? Brushes.White : Brushes.Black, BorderThickness = new Thickness(0), FontWeight = FontWeights.SemiBold };
        var close = new Button { Content = "Done", Padding = new Thickness(13, 8, 13, 8), Background = ParseBrush(light ? "#E5E9EF" : "#2A303B", Brushes.Gray), Foreground = ink, BorderThickness = new Thickness(0) };
        footer.Children.Add(install); footer.Children.Add(close);
        DockPanel.SetDock(footer, Dock.Bottom); layout.Children.Add(footer);
        var list = new StackPanel();
        layout.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        close.Click += (_, _) => dialog.Close();

        async Task RefreshExtensions()
        {
            list.Children.Clear();
            IReadOnlyList<CoreWebView2BrowserExtension> extensions;
            try { extensions = await profile.GetBrowserExtensionsAsync(); }
            catch (Exception ex) { list.Children.Add(new TextBlock { Text = "Could not read installed extensions: " + ex.Message, Foreground = muted, TextWrapping = TextWrapping.Wrap }); return; }
            if (extensions.Count == 0)
            {
                list.Children.Add(new TextBlock { Text = "No extensions installed yet. Load an unpacked extension folder to get started.", Foreground = muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 4, 2, 12) });
                return;
            }
            foreach (var extension in extensions)
            {
                var row = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 8), Background = ParseBrush(light ? "#FFFFFF" : "#222833", Brushes.Gray) };
                var remove = new Button { Content = "Remove", Tag = extension, Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(4), Background = Brushes.Transparent, Foreground = ink, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
                remove.Click += async (_, _) =>
                {
                    if (remove.Tag is not CoreWebView2BrowserExtension current) return;
                    try { await current.RemoveAsync(); await RefreshExtensions(); }
                    catch (Exception ex) { MessageBox.Show("Could not remove the extension: " + ex.Message, "Tryxtor Extensions"); }
                };
                DockPanel.SetDock(remove, Dock.Right); row.Children.Add(remove);
                var enabled = new CheckBox { Content = extension.Name, IsChecked = extension.IsEnabled, Foreground = ink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 8, 5, 8), FontWeight = FontWeights.SemiBold };
                enabled.Checked += async (_, _) => await SetExtensionEnabled(extension, true);
                enabled.Unchecked += async (_, _) => await SetExtensionEnabled(extension, false);
                row.Children.Add(enabled);
                row.ToolTip = "Extension ID: " + extension.Id;
                list.Children.Add(row);
            }
        }

        async Task SetExtensionEnabled(CoreWebView2BrowserExtension extension, bool enabled)
        {
            try { await extension.EnableAsync(enabled); }
            catch (Exception ex) { MessageBox.Show("Could not update the extension: " + ex.Message, "Tryxtor Extensions"); }
        }

        install.Click += async (_, _) =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Title = "Choose the extension's manifest.json", Filter = "Extension manifest|manifest.json|JSON files|*.json", FileName = "manifest.json", CheckFileExists = true };
            if (picker.ShowDialog(dialog) != true) return;
            string? folder = System.IO.Path.GetDirectoryName(picker.FileName);
            if (string.IsNullOrWhiteSpace(folder)) return;
            try
            {
                var added = await profile.AddBrowserExtensionAsync(folder);
                await RefreshExtensions();
                MessageBox.Show($"{added.Name} was added to this Tryxtor profile.", "Tryxtor Extensions", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show("Could not install this extension. Choose its unpacked folder containing manifest.json.\n\n" + ex.Message, "Tryxtor Extensions", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };

        dialog.Content = layout;
        await RefreshExtensions();
        dialog.ShowDialog();
    }
}