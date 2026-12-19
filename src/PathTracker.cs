using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace DockApp
{
    /// <summary>
    /// Finds folders and files that were moved or renamed after they were added to a dock. For each one Docklet keeps a
    /// small Windows shortcut of its own; Windows follows moves of a shortcut's target (link tracking), so asking that
    /// shortcut later gives the new place.
    /// </summary>
    internal static class PathTracker
    {
        private static readonly HashSet<string> _notFound = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static string Folder
        {
            get { return Path.Combine(Path.GetDirectoryName(ConfigStore.ConfigPath), "tracking"); }
        }

        private static string LinkFor(string path)
        {
            using (var sha = SHA1.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(path.Trim().TrimEnd('\\').ToLowerInvariant()));
                return Path.Combine(Folder, BitConverter.ToString(hash, 0, 10).Replace("-", "") + ".lnk");
            }
        }

        private static bool Trackable(string path)
        {
            return !string.IsNullOrWhiteSpace(path) && path.Length > 3 && Path.IsPathRooted(path)
                && !path.StartsWith(@"\\", StringComparison.Ordinal) && path.IndexOf("::", StringComparison.Ordinal) < 0
                && (Directory.Exists(path) || File.Exists(path));
        }

        // Windows resolves a shortcut to its executable here, discarding the
        // original shortcut's arguments and working directory.
        private static bool IsShortcut(string path)
        {
            return path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Starts following a folder or file that exists now. Does nothing if it is already followed.</summary>
        internal static void Remember(string path)
        {
            try
            {
                if (!Trackable(path) || IsShortcut(path)) return;
                string link = LinkFor(path);
                if (File.Exists(link)) return;
                Directory.CreateDirectory(Folder);
                var sl = (IShellLinkW)new CShellLink();
                try
                {
                    sl.SetPath(path);
                    ((IPersistFile)sl).Save(link, true);
                }
                finally { Marshal.ReleaseComObject(sl); }
            }
            catch (Exception) { } // Following is a help, never a reason to fail adding an item.
        }

        /// <summary>
        /// Deletes the followers of folders and files that are no longer on any dock (an item removed, a dock deleted),
        /// so nothing piles up. Returns how many were deleted.
        /// </summary>
        internal static int Prune(IEnumerable<string> pathsInUse)
        {
            int removed = 0;
            try
            {
                if (!Directory.Exists(Folder)) return 0;
                var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in pathsInUse)
                    if (!string.IsNullOrWhiteSpace(p)) keep.Add(Path.GetFileName(LinkFor(p)));
                foreach (var link in Directory.GetFiles(Folder, "*.lnk"))
                {
                    if (keep.Contains(Path.GetFileName(link))) continue;
                    try { File.Delete(link); removed++; } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
            catch (Exception) { }
            return removed;
        }

        /// <summary>The new place of a followed folder or file that is gone from <paramref name="oldPath"/>, or null.</summary>
        internal static string Find(string oldPath)
        {
            if (string.IsNullOrWhiteSpace(oldPath) || IsShortcut(oldPath) || _notFound.Contains(oldPath)) return null;
            string link;
            try { link = LinkFor(oldPath); }
            catch (Exception) { return null; }
            if (!File.Exists(link)) return null;
            string found = null;
            try
            {
                var sl = (IShellLinkW)new CShellLink();
                try
                {
                    ((IPersistFile)sl).Load(link, 0);
                    // No window, give up after 1.5 s; Windows uses its link tracking and a short search.
                    const uint SLR_NO_UI = 0x1;
                    if (sl.Resolve(IntPtr.Zero, SLR_NO_UI | (1500u << 16)) == 0)
                    {
                        var sb = new StringBuilder(1024);
                        sl.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                        string p = sb.ToString();
                        if (!string.IsNullOrEmpty(p) && !string.Equals(p.TrimEnd('\\'), oldPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                            && (Directory.Exists(p) || File.Exists(p)))
                            found = p;
                    }
                }
                finally { Marshal.ReleaseComObject(sl); }
            }
            catch (Exception) { }
            if (found == null) { _notFound.Add(oldPath); return null; }
            try { File.Delete(link); } catch (Exception) { }
            Remember(found);
            return found;
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class CShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            [PreserveSig] int Resolve(IntPtr hwnd, uint fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
        private interface IPersistFile
        {
            void GetClassID(out Guid pClassID);
            [PreserveSig] int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
            void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
            void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
        }
    }
}
