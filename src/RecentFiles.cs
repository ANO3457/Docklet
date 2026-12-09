using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DockApp
{
    /// <summary>
    /// Recent files for a dock shortcut, taken from the Windows "Recent items" folder. A file belongs to a program when
    /// Windows opens its type with that program; for a folder shortcut, when the file lies inside that folder.
    /// </summary>
    internal static class RecentFiles
    {
        private const int ScanLimit = 80;

        private sealed class CachedLink
        {
            public DateTime WriteTime;
            public string Target;
        }

        private static readonly Dictionary<string, CachedLink> _links = new Dictionary<string, CachedLink>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _handlers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int AssocQueryString(int flags, int str, string assoc, string extra, StringBuilder output, ref uint length);

        private const int AssocInitIgnoreUnknown = 0x400;
        private const int AssocStrExecutable = 2;

        /// <summary>Up to <paramref name="max"/> existing files, newest first. Empty when nothing matches.</summary>
        internal static List<string> For(DockItem item, int max)
        {
            var result = new List<string>();
            if (item == null || string.IsNullOrWhiteSpace(item.Path) || max <= 0) return result;
            string path = item.Path.Trim().Trim('"');

            string folder = null;
            string process = null;
            try { if (Directory.Exists(path)) folder = Path.GetFullPath(path).TrimEnd('\\') + "\\"; }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            catch (PathTooLongException) { }
            if (folder == null) process = RunningApps.ProcessNameFor(item);
            if (folder == null && process == null) return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string target in RecentTargets())
            {
                if (result.Count >= max) break;
                if (!seen.Add(target)) continue;
                bool match = folder != null
                    ? target.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
                    : string.Equals(HandlerFor(Path.GetExtension(target)), process, StringComparison.Ordinal);
                if (match && File.Exists(target)) result.Add(target);
            }
            return result;
        }

        /// <summary>Targets of the newest links in the Recent folder, newest first.</summary>
        private static IEnumerable<string> RecentTargets()
        {
            string recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
            if (string.IsNullOrEmpty(recent)) yield break;
            FileInfo[] links;
            try { links = new DirectoryInfo(recent).GetFiles("*.lnk"); }
            catch (IOException) { yield break; }
            catch (UnauthorizedAccessException) { yield break; }
            catch (System.Security.SecurityException) { yield break; }

            foreach (var link in links.OrderByDescending(l => l.LastWriteTimeUtc).Take(ScanLimit))
            {
                CachedLink cached;
                if (!_links.TryGetValue(link.FullName, out cached) || cached.WriteTime != link.LastWriteTimeUtc)
                {
                    cached = new CachedLink { WriteTime = link.LastWriteTimeUtc, Target = RunningApps.ResolveLink(link.FullName) };
                    _links[link.FullName] = cached;
                }
                if (!string.IsNullOrEmpty(cached.Target) && Path.HasExtension(cached.Target)) yield return cached.Target;
            }
        }

        /// <summary>Lower-case process name of the program Windows opens this file type with, or null.</summary>
        internal static string HandlerFor(string extension)
        {
            if (string.IsNullOrEmpty(extension) || extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) || extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                return null;
            string name;
            if (_handlers.TryGetValue(extension, out name)) return name;
            name = null;
            uint length = 520;
            var sb = new StringBuilder((int)length);
            if (AssocQueryString(AssocInitIgnoreUnknown, AssocStrExecutable, extension, null, sb, ref length) == 0 && sb.Length > 0)
                name = GameWatch.NormalizeName(sb.ToString());
            _handlers[extension] = name;
            return name;
        }
    }
}
