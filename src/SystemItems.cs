using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace DockApp
{
    /// <summary>
    /// Windows system places that have no file of their own (Recycle Bin, This PC, Control Panel, Network) and the
    /// user's known folders. Shell places are stored as "shell:::{CLSID}", which Explorer opens and the shell can
    /// draw an icon for.
    /// </summary>
    internal static class SystemItems
    {
        internal const string RecycleBin = "shell:::{645FF040-5081-101B-9F08-00AA002F954E}";
        internal const string ThisPC = "shell:::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
        internal const string ControlPanel = "shell:::{26EE0668-A00A-44D7-9371-BEB064C98683}";
        internal const string Network = "shell:::{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}";
        internal const string ShowDesktop = "shell:::{3080F90D-D7AD-11D9-BD98-0000947B0257}";
        internal const string Settings = @"shell:AppsFolder\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";

        /// <summary>"Show desktop" is a command, not a place: the shell cannot parse it, so it is known by name.</summary>
        internal static bool IsShowDesktop(string path)
        {
            return !string.IsNullOrEmpty(path) && path.IndexOf("3080F90D-D7AD-11D9-BD98-0000947B0257", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static readonly Guid DownloadsId = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHParseDisplayName(string name, IntPtr bindContext, out IntPtr pidl, uint inputFlags, out uint outputFlags);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetNameFromIDList(IntPtr pidl, uint sigdn, out IntPtr name);

        [DllImport("shell32.dll")]
        private static extern IntPtr ILCombine(IntPtr parent, IntPtr child);

        [DllImport("shell32.dll")]
        private static extern void ILFree(IntPtr pidl);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin(string rootPath, ref SHQUERYRBINFO info);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHEmptyRecycleBin(IntPtr hwnd, string rootPath, uint flags);

        private const uint SIGDN_NORMALDISPLAY = 0x00000000;
        private const uint SIGDN_DESKTOPABSOLUTEPARSING = 0x80028000;

        /// <summary>A "shell:" or "::{CLSID}" place rather than a file or folder path.</summary>
        internal static bool IsShellPlace(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || path.StartsWith("::", StringComparison.Ordinal))
                && !path.StartsWith(StartApps.Prefix, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsRecycleBin(string path)
        {
            return !string.IsNullOrEmpty(path) && path.IndexOf("645FF040-5081-101B-9F08-00AA002F954E", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>The name the shell parses for a "shell:::{CLSID}" place ("::{CLSID}").</summary>
        internal static string ParsingName(string path)
        {
            if (path.StartsWith("shell:::", StringComparison.OrdinalIgnoreCase)) return path.Substring(6);
            return path;
        }

        /// <summary>The Explorer name of a place or path in the user's language, or null when the shell does not know it.</summary>
        internal static string DisplayName(string path)
        {
            if (IsShowDesktop(path)) return Localization.Text("Masaüstünü Göster");
            IntPtr pidl;
            uint flags;
            if (SHParseDisplayName(ParsingName(path), IntPtr.Zero, out pidl, 0, out flags) < 0 || pidl == IntPtr.Zero) return null;
            try { return NameOf(pidl, SIGDN_NORMALDISPLAY); }
            finally { Marshal.FreeCoTaskMem(pidl); }
        }

        internal static bool Exists(string path)
        {
            if (IsShowDesktop(path)) return true;
            IntPtr pidl;
            uint flags;
            if (SHParseDisplayName(ParsingName(path), IntPtr.Zero, out pidl, 0, out flags) < 0 || pidl == IntPtr.Zero) return false;
            Marshal.FreeCoTaskMem(pidl);
            return true;
        }

        private static string NameOf(IntPtr pidl, uint sigdn)
        {
            IntPtr name;
            if (SHGetNameFromIDList(pidl, sigdn, out name) < 0 || name == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(name); }
            finally { Marshal.FreeCoTaskMem(name); }
        }

        /// <summary>
        /// Reads the shell item list that Explorer puts on a drag (desktop icons such as the Recycle Bin carry no
        /// file path). Returns file paths for real files and "shell:::{CLSID}" for system places.
        /// </summary>
        internal static List<string> FromShellIdList(IDataObject data)
        {
            var result = new List<string>();
            MemoryStream ms = null;
            try { ms = data.GetData("Shell IDList Array") as MemoryStream; }
            catch (COMException) { }
            catch (ExternalException) { }
            if (ms == null) return result;
            byte[] bytes = ms.ToArray();
            if (bytes.Length < 8) return result;
            int count = BitConverter.ToInt32(bytes, 0);
            if (count <= 0 || 4 + 4 * (count + 1) > bytes.Length) return result;
            IntPtr block = Marshal.AllocCoTaskMem(bytes.Length);
            try
            {
                Marshal.Copy(bytes, 0, block, bytes.Length);
                IntPtr parent = new IntPtr(block.ToInt64() + BitConverter.ToInt32(bytes, 4));
                for (int i = 1; i <= count; i++)
                {
                    int off = BitConverter.ToInt32(bytes, 4 + 4 * i);
                    if (off <= 0 || off >= bytes.Length) continue;
                    IntPtr full = ILCombine(parent, new IntPtr(block.ToInt64() + off));
                    if (full == IntPtr.Zero) continue;
                    try
                    {
                        string name = NameOf(full, SIGDN_DESKTOPABSOLUTEPARSING);
                        if (string.IsNullOrEmpty(name)) continue;
                        if (name.StartsWith("::", StringComparison.Ordinal)) name = "shell:" + name;
                        result.Add(name);
                    }
                    finally { ILFree(full); }
                }
            }
            finally { Marshal.FreeCoTaskMem(block); }
            return result;
        }

        /// <summary>System places and the user's main folders, for the add menu: (name, path).</summary>
        internal static List<KeyValuePair<string, string>> Catalog()
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var p in new[] { ShowDesktop, ThisPC, RecycleBin, ControlPanel, Settings, Network })
            {
                string n = DisplayName(p);
                if (n != null) list.Add(new KeyValuePair<string, string>(n, p));
            }
            var folders = new List<string>
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                KnownFolder(DownloadsId),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)
            };
            foreach (var f in folders)
            {
                if (string.IsNullOrEmpty(f) || !Directory.Exists(f)) continue;
                list.Add(new KeyValuePair<string, string>(DisplayName(f) ?? new DirectoryInfo(f).Name, f));
            }
            string taskMgr = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "Taskmgr.exe");
            if (File.Exists(taskMgr))
                list.Add(new KeyValuePair<string, string>(Localization.Text("Görev Yöneticisi"), taskMgr));
            return list;
        }

        private static string KnownFolder(Guid id)
        {
            IntPtr p;
            if (SHGetKnownFolderPath(id, 0, IntPtr.Zero, out p) != 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); }
            finally { Marshal.FreeCoTaskMem(p); }
        }

        /// <summary>True when the Recycle Bin holds nothing (on every drive).</summary>
        internal static bool RecycleBinIsEmpty()
        {
            var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
            if (SHQueryRecycleBin(null, ref info) != 0) return true;
            return info.i64NumItems == 0;
        }

        /// <summary>Empties the Recycle Bin; Windows asks the user to confirm first.</summary>
        internal static void EmptyRecycleBin(IntPtr owner)
        {
            SHEmptyRecycleBin(owner, null, 0);
        }
    }
}
