using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DockApp
{
    /// <summary>
    /// Updates Docklet from its GitHub releases. On start it looks for a newer release; if there is one, a window asks
    /// "Update" or "Later". Update downloads the release ZIP, closes Docklet, removes the old program files, puts the
    /// new ones in place and starts the new version. Settings live in %APPDATA% and are never touched.
    /// </summary>
    internal static class Updater
    {
        private const string LatestUrl = "https://api.github.com/repos/ANO3457/Docklet/releases/latest";
        /// <summary>The files a Docklet release ships; only these (and old backup folders) are removed on update.</summary>
        internal static readonly string[] ProgramFiles = { "Docklet.exe", "DockletHotkey.exe", "Docklet.ico", "README.md", "LICENSE" };

        internal sealed class Release
        {
            public Version Version;
            public string Tag, Notes, ZipUrl;
        }

        internal static Version Current
        {
            get { return typeof(Updater).Assembly.GetName().Version; }
        }

        /// <summary>"v0.2.3" or "0.2.3" to a version; null when the tag is not a version.</summary>
        internal static Version ParseTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            string t = tag.Trim().TrimStart('v', 'V');
            Version v;
            if (!Version.TryParse(t, out v)) return null;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
        }

        internal static bool IsNewer(Version remote, Version current)
        {
            return remote != null && current != null && remote > current;
        }

        /// <summary>Reads the GitHub API answer for the latest release.</summary>
        internal static Release ParseRelease(string json)
        {
            var data = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (data == null) return null;
            object o;
            string tag = data.TryGetValue("tag_name", out o) ? o as string : null;
            var version = ParseTag(tag);
            if (version == null) return null;
            if (data.TryGetValue("draft", out o) && o is bool && (bool)o) return null;
            if (data.TryGetValue("prerelease", out o) && o is bool && (bool)o) return null;
            string zip = null;
            object[] assets = data.TryGetValue("assets", out o) ? o as object[] : null;
            if (assets != null)
                foreach (var a in assets.OfType<Dictionary<string, object>>())
                {
                    object name, url;
                    if (a.TryGetValue("name", out name) && a.TryGetValue("browser_download_url", out url) &&
                        (name as string ?? "").EndsWith("-windows.zip", StringComparison.OrdinalIgnoreCase) && IsGitHubUrl(url as string))
                        zip = (string)url;
                }
            if (zip == null) return null;
            string notes = data.TryGetValue("body", out o) ? (o as string ?? "") : "";
            return new Release { Version = version, Tag = tag, Notes = notes, ZipUrl = zip };
        }

        private static bool IsGitHubUrl(string url)
        {
            Uri u;
            return url != null && Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == Uri.UriSchemeHttps &&
                string.Equals(u.Host, "github.com", StringComparison.OrdinalIgnoreCase);
        }

        private static WebClient MakeClient()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "Docklet-Updater";
            return wc;
        }

        internal static Release DownloadRelease(Uri uri)
        {
            using (var wc = MakeClient())
            {
                wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                wc.Encoding = Encoding.UTF8;
                return ParseRelease(wc.DownloadString(uri));
            }
        }

        /// <summary>The newer release found by the last check, or null. The Studio shows an update icon while it is set.</summary>
        internal static Release Available { get; private set; }
        /// <summary>Raised on the UI thread when <see cref="Available"/> changes.</summary>
        internal static event Action AvailableChanged;
        private static DockManager _manager;
        private static Window _prompt;

        /// <summary>Opens the update window for the release found, if any (from the Studio's update icon).</summary>
        internal static void ShowAvailable()
        {
            if (Available != null && _manager != null) ShowPrompt(_manager, Available);
        }

        internal static void SetAvailableForTest(Release r)
        {
            Available = r;
            if (AvailableChanged != null) AvailableChanged();
        }

        /// <summary>The last answer from GitHub and its tag (ETag). Each check asks GitHub "changed since this?"; an
        /// unchanged answer is tiny and does not count against GitHub's limit, so checking on every start is fine and a
        /// new release is seen at once.</summary>
        private static string CheckCache { get { return Path.Combine(CacheDirForTest ?? Path.GetTempPath(), "Docklet-latest-release.json"); } }
        internal static string CacheDirForTest;
        /// <summary>How the last check got its answer: "github", "unchanged" (GitHub said nothing changed) or "recent".</summary>
        internal static string LastAnswerSource;
        private static string CheckCacheTag { get { return CheckCache + ".etag"; } }

        /// <summary>The latest release from GitHub, reusing the saved answer when GitHub says it has not changed.</summary>
        internal static Release LatestRelease()
        {
            string cached = null, tag = null;
            try
            {
                if (File.Exists(CheckCache) && File.Exists(CheckCacheTag))
                {
                    cached = File.ReadAllText(CheckCache, Encoding.UTF8);
                    tag = File.ReadAllText(CheckCacheTag).Trim();
                }
            }
            catch { cached = null; tag = null; }
            // Turned off and on many times within a minute: the answer from a moment ago is still good.
            try { if (cached != null && DateTime.UtcNow - File.GetLastWriteTimeUtc(CheckCacheTag) < TimeSpan.FromMinutes(1)) { LastAnswerSource = "recent"; return ParseRelease(cached); } } catch { }
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var request = (HttpWebRequest)WebRequest.Create(LatestUrl);
            request.UserAgent = "Docklet-Updater";
            request.Accept = "application/vnd.github+json";
            request.Timeout = 15000;
            if (!string.IsNullOrEmpty(tag) && cached != null) request.Headers[HttpRequestHeader.IfNoneMatch] = tag;
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    string json = reader.ReadToEnd();
                    try
                    {
                        File.WriteAllText(CheckCache, json, Encoding.UTF8);
                        File.WriteAllText(CheckCacheTag, response.Headers[HttpResponseHeader.ETag] ?? "");
                    }
                    catch { }
                    LastAnswerSource = "github";
                    return ParseRelease(json);
                }
            }
            catch (WebException ex)
            {
                var r = ex.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.NotModified && cached != null)
                {
                    try { File.SetLastWriteTimeUtc(CheckCacheTag, DateTime.UtcNow); } catch { }
                    LastAnswerSource = "unchanged";
                    return ParseRelease(cached);
                }
                throw;
            }
        }

        /// <summary>Asks GitHub in the background; shows the update window when a newer release is found and this run
        /// has not shown it yet, or always when <paramref name="showAgain"/> (opening the Studio).</summary>
        internal static void CheckNow(bool showAgain)
        {
            if (_manager == null || Application.Current == null) return;
            var manager = _manager;
            var dispatcher = Application.Current.Dispatcher;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Release r = null;
                try
                {
                    CleanStaging();
                    r = LatestRelease();
                }
                catch { return; } // Offline or GitHub unreachable: try again later.
                if (r == null || !IsNewer(r.Version, Current)) return;
                dispatcher.BeginInvoke(new Action(() =>
                {
                    bool fresh = Available == null || Available.Version != r.Version;
                    Available = r;
                    if (AvailableChanged != null) AvailableChanged();
                    if (fresh || showAgain) ShowPrompt(manager, r);
                }));
            });
        }

        /// <summary>Checks right after start (also when the shortcut turns Docklet back on) and then once a day.</summary>
        internal static void CheckSoon(DockManager manager)
        {
            _manager = manager;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (s, e) =>
            {
                timer.Interval = TimeSpan.FromHours(24);
                CheckNow(false);
            };
            timer.Start();
        }
        private static string StagingRoot { get { return Path.Combine(Path.GetTempPath(), "DockletUpdate"); } }

        /// <summary>Removes what an earlier update left in the temp folder.</summary>
        private static void CleanStaging()
        {
            try
            {
                string self = Path.GetFullPath(typeof(Updater).Assembly.Location);
                if (Directory.Exists(StagingRoot) && !self.StartsWith(StagingRoot, StringComparison.OrdinalIgnoreCase))
                    Directory.Delete(StagingRoot, true);
            }
            catch { }
        }

        private static void ShowPrompt(DockManager manager, Release r)
        {
            if (_prompt != null) { _prompt.Activate(); return; }
            Brush bg = new SolidColorBrush(Color.FromRgb(24, 22, 30)), fg = new SolidColorBrush(Color.FromRgb(244, 244, 246)),
                dim = new SolidColorBrush(Color.FromRgb(170, 166, 184)), accent = new SolidColorBrush(Color.FromRgb(210, 179, 255));
            var win = new Window
            {
                Title = Localization.Text("Güncelleme mevcut"), Width = 440, SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize,
                Topmost = true, ShowInTaskbar = true, Background = bg, Foreground = fg
            };
            var icon = NativeIcons.LoadAppWindowIcon();
            if (icon != null) win.Icon = icon;
            var st = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };
            st.Children.Add(new TextBlock { Text = Localization.Text("Güncelleme mevcut"), FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = fg });
            st.Children.Add(new TextBlock
            {
                Text = string.Format(Localization.Text("Docklet {0} çıktı. Şu an {1} kullanıyorsun."), r.Version.ToString(3), Current.ToString(3)),
                Foreground = dim, FontSize = 12.5, Margin = new Thickness(0, 6, 0, 10), TextWrapping = TextWrapping.Wrap
            });
            string notes = string.Join("\n", r.Notes.Replace("\r", "").Split('\n')
                .Where(l => l.TrimStart().StartsWith("-")).Take(8).Select(l => "• " + l.Trim().TrimStart('-').Trim().Replace("**", "")));
            if (notes.Length > 0)
                st.Children.Add(new TextBlock { Text = notes, Foreground = fg, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
            var status = new TextBlock { Foreground = dim, FontSize = 12, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 10) };
            st.Children.Add(status);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var later = new Button { Content = Localization.Text("Daha sonra"), Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            var update = new Button { Content = Localization.Text("Güncelle"), Padding = new Thickness(18, 6, 18, 6), IsDefault = true, Background = accent, FontWeight = FontWeights.SemiBold };
            row.Children.Add(later);
            row.Children.Add(update);
            st.Children.Add(row);
            win.Content = st;
            _prompt = win;
            win.Closed += (s, e) => _prompt = null;
            later.Click += (s, e) => win.Close();
            update.Click += (s, e) =>
            {
                update.IsEnabled = later.IsEnabled = false;
                status.Visibility = Visibility.Visible;
                status.Text = Localization.Text("Yeni sürüm indiriliyor…");
                var dispatcher = win.Dispatcher;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string error = null, newExe = null;
                    try { newExe = Download(r); }
                    catch (Exception ex) { error = ex.Message; }
                    dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (error != null)
                        {
                            status.Text = Localization.Text("Güncelleme indirilemedi. Daha sonra yeniden denenecek.") + " (" + error + ")";
                            later.IsEnabled = true;
                            later.Content = Localization.Text("Kapat");
                            return;
                        }
                        status.Text = Localization.Text("Kuruluyor, Docklet yeniden açılacak…");
                        StartApply(newExe);
                        win.Close();
                        manager.ExitApp();
                    }));
                });
            };
            win.Show();
            win.Activate();
        }

        /// <summary>Downloads and unpacks the release; returns the new Docklet.exe in the staging folder.</summary>
        private static string Download(Release r)
        {
            string dir = Path.Combine(StagingRoot, r.Version.ToString(3));
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            string zip = Path.Combine(dir, "release.zip");
            using (var wc = MakeClient()) wc.DownloadFile(r.ZipUrl, zip);
            string files = Path.Combine(dir, "files");
            ZipFile.ExtractToDirectory(zip, files);
            string exe = Path.Combine(files, "Docklet.exe");
            if (!File.Exists(exe)) throw new InvalidDataException("Docklet.exe is missing from the release.");
            var v = ParseTag(FileVersionInfo.GetVersionInfo(exe).ProductVersion);
            if (v == null || v != r.Version) throw new InvalidDataException("The downloaded Docklet.exe is not version " + r.Version.ToString(3) + ".");
            return exe;
        }

        /// <summary>Starts the new Docklet.exe from the staging folder to put itself in place once this one exits.</summary>
        private static void StartApply(string newExe)
        {
            string installDir = Path.GetDirectoryName(Path.GetFullPath(typeof(Updater).Assembly.Location));
            Process.Start(new ProcessStartInfo(newExe,
                "--apply-update \"" + installDir.TrimEnd('\\') + "\" " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
        }

        /// <summary>
        /// Runs in the new Docklet.exe from the staging folder: waits for the old Docklet to exit, closes its hotkey
        /// helper, removes the old program files, copies the new ones and starts the installed Docklet.
        /// </summary>
        internal static void Apply(string installDir, int oldPid)
        {
            try { if (oldPid > 0) Process.GetProcessById(oldPid).WaitForExit(30000); }
            catch (ArgumentException) { } // already gone
            string sourceDir = Path.GetDirectoryName(Path.GetFullPath(typeof(Updater).Assembly.Location));
            foreach (var p in Process.GetProcessesByName("DockletHotkey"))
            {
                try
                {
                    string path = p.MainModule.FileName;
                    if (string.Equals(Path.GetDirectoryName(path), installDir, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); }
                }
                catch { }
            }
            string start = Path.Combine(installDir, "Docklet.exe");
            try { ReplaceFiles(sourceDir, installDir); }
            catch
            {
                // The folder could not be written (for example it needs admin rights): run the new version from
                // where it was unpacked so the user is never left without Docklet.
                start = Path.Combine(sourceDir, "Docklet.exe");
            }
            Process.Start(new ProcessStartInfo(start) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(start) });
        }

        /// <summary>Removes the old program files (and old backup folders) and copies the new release in.</summary>
        internal static void ReplaceFiles(string sourceDir, string installDir)
        {
            Directory.CreateDirectory(installDir);
            foreach (var name in ProgramFiles)
            {
                string old = Path.Combine(installDir, name);
                for (int attempt = 0; attempt < 20 && File.Exists(old); attempt++)
                {
                    try { File.Delete(old); }
                    catch (IOException) { Thread.Sleep(250); }
                    catch (UnauthorizedAccessException) { Thread.Sleep(250); }
                }
            }
            // Leftover backup folders from earlier manual installs, only in Docklet's own install folder.
            string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Docklet");
            if (string.Equals(Path.GetFullPath(installDir).TrimEnd('\\'), own, StringComparison.OrdinalIgnoreCase))
                foreach (var d in Directory.GetDirectories(installDir, "yedek-*"))
                    try { Directory.Delete(d, true); } catch { }
            foreach (var name in ProgramFiles)
            {
                string src = Path.Combine(sourceDir, name);
                if (File.Exists(src)) File.Copy(src, Path.Combine(installDir, name), true);
            }
        }
    }
}
