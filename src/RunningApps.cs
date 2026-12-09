using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace DockApp
{
    /// <summary>
    /// Tells which dock shortcuts belong to a running program. Matching is by executable name,
    /// which is cheap and needs no access to other processes; .lnk files are resolved once and cached.
    /// </summary>
    internal static class RunningApps
    {
        private sealed class CachedTarget
        {
            public DateTime WriteTime;
            public string ProcessName;
        }

        private static readonly Dictionary<string, CachedTarget> _linkCache = new Dictionary<string, CachedTarget>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Lower-case process name for a shortcut, or null when it does not start a known .exe.</summary>
        internal static string ProcessNameFor(DockItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Path)) return null;
            string path = item.Path.Trim().Trim('"');
            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return GameWatch.NormalizeName(path);
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return null;

            DateTime stamp;
            try
            {
                if (!File.Exists(path)) return null;
                stamp = File.GetLastWriteTimeUtc(path);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }

            CachedTarget cached;
            if (_linkCache.TryGetValue(path, out cached) && cached.WriteTime == stamp) return cached.ProcessName;
            string target = ResolveLink(path);
            string name = target != null && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? GameWatch.NormalizeName(target) : null;
            _linkCache[path] = new CachedTarget { WriteTime = stamp, ProcessName = name };
            return name;
        }

        internal static string ResolveLink(string path)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell", false);
            if (shellType == null) return null;
            object shell = null;
            object link = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                link = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { path });
                return link.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, link, null) as string;
            }
            catch (COMException) { return null; }
            catch (System.Reflection.TargetInvocationException) { return null; }
            finally
            {
                if (link != null && Marshal.IsComObject(link)) Marshal.ReleaseComObject(link);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
            }
        }

        /// <summary>Lower-case names of all running processes (one enumeration).</summary>
        internal static HashSet<string> Snapshot()
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            Process[] processes = Process.GetProcesses();
            foreach (var p in processes)
            {
                try { names.Add(p.ProcessName.ToLowerInvariant()); }
                catch (InvalidOperationException) { } // Exited while listing.
                finally { p.Dispose(); }
            }
            return names;
        }
    }
}
