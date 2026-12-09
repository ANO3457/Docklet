using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace DockApp
{
    /// <summary>
    /// Shareable look of a dock (.dock-theme). It carries colors, frames, effects and lighting only:
    /// never shortcuts, file paths, position, size or behavior switches of the person sharing it.
    /// </summary>
    internal static class ThemeFile
    {
        internal const string Extension = ".docklet-theme";
        private const string Format = "dock-studio-theme";
        private const int Version = 1;
        private const int MaxBytes = 256 * 1024;

        private static readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.Ordinal)
        {
            "Id", "Title", "Items", "Left", "Top", "IsVisible", "IsVertical", "Locked", "AlwaysOnTop",
            "SnapToEdges", "VisibleSlots", "TrackLengthPx", "IconSize", "ShowTitle"
        };

        private static IEnumerable<PropertyInfo> ThemeProperties()
        {
            return typeof(DockProfile).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && !Excluded.Contains(p.Name));
        }

        internal static string Export(DockProfile profile, string name)
        {
            var settings = new Dictionary<string, object>();
            foreach (var p in ThemeProperties()) settings[p.Name] = p.GetValue(profile, null);
            var doc = new Dictionary<string, object>
            {
                { "format", Format },
                { "version", Version },
                { "name", string.IsNullOrWhiteSpace(name) ? "Docklet theme" : name.Trim() },
                { "settings", settings }
            };
            return new JavaScriptSerializer().Serialize(doc);
        }

        /// <summary>Applies a theme to the profile. Unknown or invalid values are skipped; returns the theme name.</summary>
        internal static string Apply(string json, DockProfile profile)
        {
            if (json == null || json.Length > MaxBytes) throw new InvalidDataException(Localization.Text("Tema dosyası geçersiz."));
            var serializer = new JavaScriptSerializer();
            Dictionary<string, object> doc;
            try { doc = serializer.Deserialize<Dictionary<string, object>>(json); }
            catch (ArgumentException) { doc = null; }
            catch (InvalidOperationException) { doc = null; }
            object format, settingsObj, nameObj, versionObj;
            if (doc == null || !doc.TryGetValue("format", out format) || !Format.Equals(format as string)
                || !doc.TryGetValue("settings", out settingsObj) || !(settingsObj is Dictionary<string, object>))
                throw new InvalidDataException(Localization.Text("Tema dosyası geçersiz."));
            if (doc.TryGetValue("version", out versionObj) && versionObj is int && (int)versionObj > Version)
                throw new InvalidDataException(Localization.Text("Bu tema Docklet'in daha yeni bir sürümüyle yapılmış."));

            var settings = (Dictionary<string, object>)settingsObj;
            foreach (var p in ThemeProperties())
            {
                object raw;
                if (!settings.TryGetValue(p.Name, out raw) || raw == null) continue;
                if (raw is string && ((string)raw).Length > 200) continue;
                if (raw is ICollection && ((ICollection)raw).Count > 16) continue;
                // ConvertToType reports a wrong type with a plain System.Exception, so any failure skips the value.
                try { p.SetValue(profile, serializer.ConvertToType(raw, p.PropertyType), null); }
                catch (Exception) { }
            }
            ConfigStore.NormalizeAppearance(profile);
            return doc.TryGetValue("name", out nameObj) && nameObj is string ? ((string)nameObj).Trim() : "";
        }
    }
}
