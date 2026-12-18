using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Media;
using Microsoft.Win32;

namespace DockApp
{
    public class DockItem
    {
        public string Name { get; set; }
        public string Path { get; set; }
        /// <summary>Optional custom icon (.png, .jpg, .ico or a program); null uses the target's own icon.</summary>
        public string IconPath { get; set; }
        public List<DockItem> Children { get; set; }

        internal bool Valid()
        {
            return !string.IsNullOrWhiteSpace(Path) && (Children == null ||
                (Children.Count > 0 && Children.All(c => c != null && c.Children == null && !string.IsNullOrWhiteSpace(c.Path))));
        }
    }

    public enum ThemeVisualKind
    {
        Win11Mica,
        MacGlass,
        LiquidGlass,
        NothingMatrix,
        CyberHud,
        CarbonRog,
        HyprPill,
        Synthwave,
        ObsidianGold,
        HoloPrism,
        GhostFloat
    }

    public class DockProfile
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public bool IsVertical { get; set; }
        public string Theme { get; set; }
        public string FrameStyle { get; set; }
        public string ShellFillMode { get; set; }
        public string GradientStart { get; set; }
        public string GradientEnd { get; set; }
        public string ShellFillColor { get; set; }
        public string ShellAnimation { get; set; }      // "Off" or a ShellAnimator.Modes key; colors come from AuraColors.
        public int ShellAnimSpeedPercent { get; set; }  // 20 .. 300; 100 is normal.
        public List<string> ShellAnimColors { get; set; } // 1 to 7 colors of the case animation; empty means "use the case light colors".
        public int ShellAnimIntensity { get; set; }     // 25 very soft .. 100 vivid; how strongly the case animation shows behind the icons.
        public int ShellAnimAmount { get; set; }        // 30 .. 200; how many pieces (drops, stars, bars…) the case animation draws.
        public bool ShellAnimReverse { get; set; }      // Runs the case animation the other way along the dock.
        public string FrameCustomColor { get; set; } // "Auto" or any NeonPreset key or "#RRGGBB"
        public string IconShape { get; set; }        // "Auto", "Sharp", "Squircle", "Circle"
        public string CardBackdropMode { get; set; } // "Auto", "TintedGlass", "DarkSolid", "Transparent"
        public string EffectMode { get; set; }
        public string ReactiveMode { get; set; }
        public string ReactiveColorA { get; set; }
        public string ReactiveColorB { get; set; }
        public List<string> AuraColors { get; set; } // 2 to 7 customizable color stops!
        public int AuraSpeedPercent { get; set; }
        public int AuraGlowPercent { get; set; }
        public bool AuraAffectFrame { get; set; }
        public bool AuraAffectIcons { get; set; }
        public double OpacityPercent { get; set; }
        // Store the resting wheel position in slots so it is independent of icon size and DPI.
        public int WheelPosition { get; set; }
        public int VisibleSlots { get; set; }
        public double TrackLengthPx { get; set; }
        public int IconSize { get; set; }
        public bool NeonEnabled { get; set; }
        public string NeonColor { get; set; }
        public string IconThemeTint { get; set; }     // "Off" (neutral dark, disables theme red border!) or "On" (theme tint)
        public string IconRimMode { get; set; }       // None, ThemeStatic, CometTail, DualComet, RainbowSpin, RainbowComet, MultiSnake, HoverComet, AuraSync
        public List<string> IconRimColors { get; set; } // 1 to 7 customizable color stops for icon perimeter animations!
        public bool AlwaysOnTop { get; set; }
        public bool Locked { get; set; }
        /// <summary>Shortcut names: "Off" never, "Hover" (default, also null) in a bubble beside the pointed icon, "Always" under every icon.</summary>
        public string NameLabels { get; set; }
        public bool SnapToEdges { get; set; }
        public bool ShowTitle { get; set; }
        public bool ShowIndicator { get; set; }
        public bool ShowRunningDots { get; set; } // Small dot under shortcuts whose program is running.
        public bool ShowWindowPreview { get; set; } // Live thumbnails after resting on a running program's icon.
        public bool AutoHide { get; set; }
        public bool LaunchSound { get; set; }     // Soft pop when a shortcut starts.        // Slide into the screen edge while the pointer is elsewhere.
        public bool NightDim { get; set; }        // Fade the dock between 22:00 and 07:00 until the pointer reaches it.
        public string IndicatorColor { get; set; } // "Auto" or any NeonPreset key
        public bool IsVisible { get; set; }
        public Dictionary<string, DockPosition> Layouts { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }
        public List<DockItem> Items { get; set; }

        internal IEnumerable<DockItem> Shortcuts()
        {
            foreach (var item in Items)
            {
                if (item.Children == null) yield return item;
                else foreach (var child in item.Children) yield return child;
            }
        }

        public DockProfile()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            Title = "Dock 1";
            IsVertical = true;
            Theme = "LiquidGlass";
            FrameStyle = "ThemeDefault";
            ShellFillMode = "Theme";
            ShellFillColor = "#544568";
            ShellAnimation = "Off";
            ShellAnimSpeedPercent = 100;
            ShellAnimIntensity = 40;
            ShellAnimAmount = 100;
            GradientStart = "#544568";
            GradientEnd = "#204B66";
            FrameCustomColor = "Auto";
            IconShape = "Auto";
            CardBackdropMode = "None";
            EffectMode = "Magnify";
            ReactiveMode = "Off";
            ReactiveColorA = "Cyan";
            ReactiveColorB = "Magenta";
            AuraColors = new List<string> { "Cyan", "Magenta" };
            AuraSpeedPercent = 100;
            AuraGlowPercent = 80;
            AuraAffectFrame = true;
            AuraAffectIcons = true;
            OpacityPercent = 94;
            VisibleSlots = 7;
            TrackLengthPx = 0;
            IconSize = 46;
            NeonEnabled = false;
            NeonColor = "Cyan";
            IconThemeTint = "Off";
            IconRimMode = "None";
            IconRimColors = new List<string> { "Cyan" };
            AlwaysOnTop = false;
            Locked = false;
            SnapToEdges = false;
            ShowTitle = false;
            ShowIndicator = true;
            ShowRunningDots = true;
            ShowWindowPreview = true;
            IndicatorColor = "Auto";
            IsVisible = true;
            Left = -99999;
            Top = -99999;
            Items = new List<DockItem>();
        }

        private static readonly string[] DefaultExtraStops = new string[]
        {
            "Cyan", "Magenta", "CyberYellow", "MatrixGreen", "Violet", "Flame", "LaserCyan"
        };

        /// <summary>Fewest case-light colors the current mode works with: wake-on-approach also works with a single color.</summary>
        internal int MinAuraColors { get { return ReactiveMode == "DockBreathe" || ReactiveMode == "StaticLight" ? 1 : 2; } }

        /// <summary>
        /// The old separate "case / rail custom color" card became the "Sabit Işık" light mode. A dock that had a
        /// custom color with the light off now gets that mode with the color first in its list; with a moving
        /// light on, the light keeps running. Either way the old override is cleared.
        /// </summary>
        internal void MigrateFrameCustomColor()
        {
            if (string.IsNullOrWhiteSpace(FrameCustomColor) || string.Equals(FrameCustomColor, "Auto", StringComparison.OrdinalIgnoreCase))
            {
                FrameCustomColor = "Auto";
                return;
            }
            if (string.IsNullOrWhiteSpace(ReactiveMode) || string.Equals(ReactiveMode, "Off", StringComparison.OrdinalIgnoreCase))
            {
                ReactiveMode = "StaticLight";
                AuraAffectFrame = true;
                if (AuraColors == null) AuraColors = new List<string>();
                AuraColors.RemoveAll(c => string.Equals(c, FrameCustomColor, StringComparison.OrdinalIgnoreCase));
                AuraColors.Insert(0, FrameCustomColor);
            }
            FrameCustomColor = "Auto";
        }

        /// <summary>
        /// The case animation's own colors, cleaned up. Profiles saved before it had its own list start
        /// from a copy of the case light colors, so their look does not change.
        /// </summary>
        public List<string> EnsureShellAnimColors()
        {
            if (ShellAnimColors != null) ShellAnimColors.RemoveAll(c => string.IsNullOrWhiteSpace(c) || string.Equals(c, "Rainbow", StringComparison.OrdinalIgnoreCase));
            if (ShellAnimColors == null || ShellAnimColors.Count == 0)
            {
                EnsureValidAuraColors();
                ShellAnimColors = new List<string>(AuraColors);
            }
            while (ShellAnimColors.Count > 7) ShellAnimColors.RemoveAt(ShellAnimColors.Count - 1);
            return ShellAnimColors;
        }

        public void EnsureValidAuraColors()
        {
            if (AuraColors == null) AuraColors = new List<string>();
            for (int i = AuraColors.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrWhiteSpace(AuraColors[i]))
                    AuraColors.RemoveAt(i);
            }
            if (AuraColors.Count == 0)
            {
                AuraColors.Add(string.IsNullOrWhiteSpace(ReactiveColorA) ? "Cyan" : ReactiveColorA);
                AuraColors.Add(string.IsNullOrWhiteSpace(ReactiveColorB) ? "Magenta" : ReactiveColorB);
            }
            else if (AuraColors.Count == 1 && MinAuraColors > 1)
            {
                string second = string.IsNullOrWhiteSpace(ReactiveColorB) ? "Magenta" : ReactiveColorB;
                if (string.Equals(AuraColors[0], second, StringComparison.OrdinalIgnoreCase))
                    second = string.Equals(AuraColors[0], "Cyan", StringComparison.OrdinalIgnoreCase) ? "Magenta" : "Cyan";
                AuraColors.Add(second);
            }
            while (AuraColors.Count > 7)
            {
                AuraColors.RemoveAt(AuraColors.Count - 1);
            }
            ReactiveColorA = AuraColors[0];
            if (AuraColors.Count > 1) ReactiveColorB = AuraColors[1];
        }

        /// <summary>Moves one case-light color to a new place in the order; out-of-range moves are ignored.</summary>
        internal void MoveAuraColor(int from, int to)
        {
            EnsureValidAuraColors();
            if (from < 0 || from >= AuraColors.Count || to < 0 || to >= AuraColors.Count || from == to) return;
            string color = AuraColors[from];
            AuraColors.RemoveAt(from);
            AuraColors.Insert(to, color);
            EnsureValidAuraColors();
        }

        /// <summary>Moves one icon-rim color to a new place in the order; out-of-range moves are ignored.</summary>
        internal void MoveIconRimColor(int from, int to)
        {
            if (IconRimColors == null || from < 0 || from >= IconRimColors.Count || to < 0 || to >= IconRimColors.Count || from == to) return;
            string color = IconRimColors[from];
            IconRimColors.RemoveAt(from);
            IconRimColors.Insert(to, color);
        }

        public string SuggestNextAuraColor()
        {
            EnsureValidAuraColors();
            string last = AuraColors[AuraColors.Count - 1];
            for (int i = 0; i < DefaultExtraStops.Length; i++)
            {
                string cand = DefaultExtraStops[(AuraColors.Count + i) % DefaultExtraStops.Length];
                if (!AuraColors.Contains(cand) && !string.Equals(cand, last, StringComparison.OrdinalIgnoreCase))
                    return cand;
            }
            return string.Equals(last, "Gold", StringComparison.OrdinalIgnoreCase) ? "LaserCyan" : "Gold";
        }

        public void EnsureValidIconRimColors()
        {
            if (IconRimColors == null) IconRimColors = new List<string>();
            for (int i = IconRimColors.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrWhiteSpace(IconRimColors[i]) || string.Equals(IconRimColors[i], "Rainbow", StringComparison.OrdinalIgnoreCase))
                    IconRimColors.RemoveAt(i);
            }
            if (IconRimColors.Count == 0)
            {
                string seed = (!string.IsNullOrWhiteSpace(NeonColor) && !string.Equals(NeonColor, "Rainbow", StringComparison.OrdinalIgnoreCase))
                    ? NeonColor
                    : "Cyan";
                IconRimColors.Add(seed);
            }
            while (IconRimColors.Count > 7)
            {
                IconRimColors.RemoveAt(IconRimColors.Count - 1);
            }
            NeonColor = IconRimColors[0];
        }

        public string SuggestNextIconRimColor()
        {
            EnsureValidIconRimColors();
            string last = IconRimColors[IconRimColors.Count - 1];
            for (int i = 0; i < DefaultExtraStops.Length; i++)
            {
                string cand = DefaultExtraStops[(IconRimColors.Count + i) % DefaultExtraStops.Length];
                if (!IconRimColors.Contains(cand) && !string.Equals(cand, last, StringComparison.OrdinalIgnoreCase))
                    return cand;
            }
            return string.Equals(last, "HotPink", StringComparison.OrdinalIgnoreCase) ? "LaserCyan" : "HotPink";
        }
    }

    public class AppConfig
    {
        public List<DockProfile> Docks { get; set; }

        public bool AutoGameMode { get; set; }
        public string Language { get; set; }
        /// <summary>Process names (without .exe) that hide or close Dock when they start.</summary>
        public List<string> GameApps { get; set; }
        /// <summary>"Hide" hides every dock until the game exits; "Close" exits Dock and reopens it afterwards.</summary>
        public string GameAction { get; set; }
        /// <summary>Studio sections the user folded away (for example "ThemeGallery").</summary>
        public List<string> CollapsedSections { get; set; }
        /// <summary>Looks the user saved from their own docks; they show up among the ready-made looks.</summary>
        public List<DesignPreset> SavedDesigns { get; set; }

        public AppConfig()
        {
            AutoGameMode = true;
            Docks = new List<DockProfile>();
            GameApps = new List<string>();
            GameAction = "Hide";
        }

        internal void NormalizeGameList()
        {
            GameApps = (GameApps ?? new List<string>()).Select(GameWatch.NormalizeName).Where(n => n != null)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (!string.Equals(GameAction, "Close", StringComparison.OrdinalIgnoreCase)) GameAction = "Hide";
            else GameAction = "Close";
        }
    }

    public class FrameStylePreset
    {
        public string Key { get; set; }
        private string _title;
        public string Title { get { return _title == null ? null : Localization.Text(_title); } set { _title = value; } }
        private string _subtitle;
        public string Subtitle { get { return _subtitle == null ? null : Localization.Text(_subtitle); } set { _subtitle = value; } }
        private string _badge;
        public string Badge { get { return _badge == null ? null : Localization.Text(_badge); } set { _badge = value; } }

        public static readonly FrameStylePreset[] All = new FrameStylePreset[]
        {
            new FrameStylePreset { Key = "ThemeDefault",    Badge = "AUTO", Title = "Temanın Kendi Kasası",         Subtitle = "Seçili temanın orijinal çerçeve mimarisi" },
            new FrameStylePreset { Key = "CapsulePill",     Badge = "PILL", Title = "Tam Oval Stadyum Kapsül",      Subtitle = "Uçları tam yarım daire pürüzsüz kapsül" },
            new FrameStylePreset { Key = "DoubleNeonFrame", Badge = "DBL",  Title = "Çift Katmanlı Neon Çerçeve",   Subtitle = "İç ince hat + dış parlayan çift katmanlı kasa" },
            new FrameStylePreset { Key = "CornerBrackets",  Badge = "[ ]",  Title = "Köşe Parantez (Yanları Açık)", Subtitle = "Uzun kenarlar tamamen açık, yalnız uçlarda parlayan başlık" },
            new FrameStylePreset { Key = "SplitSideRails",  Badge = "||",   Title = "Çift Yan Ray (Uçları Açık)",   Subtitle = "Üst/alt uçlar açık; yanlarda iki parlayan enerji rayı" },
            new FrameStylePreset { Key = "SpineRail",       Badge = "┃",    Title = "Tekli Neon Omurga Rayı",       Subtitle = "Kutu yok; kenarda tek parlayan enerji rayı üzerinde simgeler" },
            new FrameStylePreset { Key = "HexTech",         Badge = "⬡",    Title = "Kesik Köşe Sci-Fi Zırh",       Subtitle = "45° pahlı sekizgen taktiksel HUD gövdesi" },
            new FrameStylePreset { Key = "GlassBar",        Badge = "GLS",  Title = "Çerçevesiz Buzlu Cam",         Subtitle = "Dış çizgisiz, tamamen pürüzsüz minimalist cam şerit" },
            new FrameStylePreset { Key = "OutlineOnly",     Badge = "LINE", Title = "İnce Çizgi Hatlı",             Subtitle = "Tek ince parlak hat; içi boş, masaüstü görünür" },
            new FrameStylePreset { Key = "DashedNeon",      Badge = "- -",  Title = "Kesik Çizgili Neon",           Subtitle = "Kasanın kenarı parlayan kesik çizgilerle çizilir" },
            new FrameStylePreset { Key = "BevelSlab",       Badge = "3D",   Title = "Kabartmalı Tepsi",             Subtitle = "Üstü ışık alan, altı gölgeli gerçek bir tepsi gibi" },
            new FrameStylePreset { Key = "FloatingIslands", Badge = "❖",    Title = "Bağımsız Yüzen Adalar",        Subtitle = "Dış çerçeve yok; her simgenin kendi cam adası var" }
        };

        public static FrameStylePreset Get(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                for (int i = 0; i < All.Length; i++)
                    if (string.Equals(All[i].Key, key, StringComparison.OrdinalIgnoreCase))
                        return All[i];
            }
            return All[0];
        }
    }

    public class EffectPreset
    {
        public string Key { get; set; }
        private string _displayName;
        public string DisplayName { get { return _displayName == null ? null : Localization.Text(_displayName); } set { _displayName = value; } }
        private string _description;
        public string Description { get { return _description == null ? null : Localization.Text(_description); } set { _description = value; } }

        public static readonly EffectPreset[] All = new EffectPreset[]
        {
            new EffectPreset
            {
                Key = "Magnify",
                DisplayName = "Büyüteç",
                Description = "Fare gezdikçe altındaki simge 1,5 kata kadar büyür, komşuları yumuşakça kenara çekilir."
            },
            new EffectPreset
            {
                Key = "MacClassicLift",
                DisplayName = "Klasik Kalkan Dalga",
                Description = "Fare gezince simgeler dalga halinde büyür (1.28x) ve dışa doğru kalkar."
            },
            new EffectPreset
            {
                Key = "Hybrid3DFloat",
                DisplayName = "3D Çark + Klasik Kalkan Dalga",
                Description = "Ortası büyük, uçları küçük 3D çark; fare gezince simgeler dışa doğru kalkar."
            },
            new EffectPreset
            {
                Key = "Hybrid3DWave",
                DisplayName = "3D Çark + İçeride Akordeon Dalga (Hibrit)",
                Description = "Dinlenirken ortası büyük uçları küçük 3D çark; fare gezince çerçeve içinde ortalı dalga büyütme."
            },
            new EffectPreset
            {
                Key = "Barrel3D",
                DisplayName = "Güçlü 3D Çark Odak",
                Description = "Ortadaki simgeler belirgin büyük (1.18x), en uçta/kenarda kalanlar belirgin küçük (0.60x) ve derinlikli."
            },
            new EffectPreset
            {
                Key = "MacWave",
                DisplayName = "Kapsül İçi Ortalı Akordeon Dalga",
                Description = "Dinlenirken tüm simgeler eşit; fare gezdikçe dışa taşmadan tam ortalı büyür ve komşuları iter."
            },
            new EffectPreset
            {
                Key = "CrispPop",
                DisplayName = "Tekil Net Vurgu",
                Description = "Tüm simgeler eşit boyutta sabit durur; yalnız üzerine gelinen simge ortalı büyür."
            },
            new EffectPreset
            {
                Key = "GlowFocus",
                DisplayName = "Sabit Boyut + Spotlight Işık",
                Description = "Simgeler hiç büyümez; seçili simge tam parlaklıkta yanarken diğerleri hafif loşlaşır."
            },
            new EffectPreset
            {
                Key = "SpotlightZoom",
                DisplayName = "Sahne Işığı Yakınlaştırma",
                Description = "Üzerine gelinen simge büyür ve öne çıkar; diğerleri biraz küçülüp kararır."
            },
            new EffectPreset
            {
                Key = "FishEye",
                DisplayName = "Balık Gözü Mercek",
                Description = "Farenin tam altındaki simge güçlü büyür (1.6x), mercek dar olduğu için komşular az etkilenir."
            },
            new EffectPreset
            {
                Key = "HopHover",
                DisplayName = "Üzerinde Zıplayan",
                Description = "Fare üstünde durdukça simge hafifçe zıplar; diğerleri sabit kalır."
            },
            new EffectPreset
            {
                Key = "Breeze",
                DisplayName = "Rüzgârda Salınım",
                Description = "Boştayken simgeler rüzgârdaki yapraklar gibi hafifçe sallanır; fare gelince durup büyür."
            },
            new EffectPreset
            {
                Key = "Auto",
                DisplayName = "Temaya Göre Otomatik",
                Description = "Seçtiğin temanın önerdiği varsayılan simge davranışını kullanır."
            }
        };
    }

    public class NeonPreset
    {
        public string Key { get; set; }
        private string _displayName;
        public string DisplayName { get { return _displayName == null ? null : Localization.Text(_displayName); } set { _displayName = value; } }
        public Color Primary { get; set; }
        public Color Secondary { get; set; }
        public bool IsRainbow { get; set; }

        public static readonly NeonPreset[] All = new NeonPreset[]
        {
            // Turkuaz & Maviler
            new NeonPreset { Key = "Cyan",         DisplayName = "Turkuaz Neon",         Primary = Color.FromRgb(0, 222, 200),  Secondary = Color.FromRgb(13, 148, 136) },
            new NeonPreset { Key = "LaserCyan",    DisplayName = "Lazer Cyan",   Primary = Color.FromRgb(0, 240, 255),   Secondary = Color.FromRgb(0, 168, 255) },
            new NeonPreset { Key = "AquaMint",     DisplayName = "Su Yeşili / Aqua",     Primary = Color.FromRgb(110, 240, 210),  Secondary = Color.FromRgb(45, 200, 170) },
            new NeonPreset { Key = "IceCyan",      DisplayName = "Kutup Buz Mavisi",     Primary = Color.FromRgb(190, 232, 255),  Secondary = Color.FromRgb(125, 200, 245) },
            new NeonPreset { Key = "ElectricBlue", DisplayName = "Elektrik Mavi",        Primary = Color.FromRgb(0, 140, 255),  Secondary = Color.FromRgb(30, 90, 255) },
            new NeonPreset { Key = "Cobalt",       DisplayName = "Safir Kobalt",         Primary = Color.FromRgb(0, 82, 214),  Secondary = Color.FromRgb(0, 56, 160) },
            new NeonPreset { Key = "RoyalBlue",    DisplayName = "Gece Okyanus Mavisi",  Primary = Color.FromRgb(30, 58, 160),  Secondary = Color.FromRgb(22, 36, 110) },

            // Morlar & İndigolar
            new NeonPreset { Key = "Periwinkle",   DisplayName = "Lavanta İndigo",       Primary = Color.FromRgb(129, 140, 248), Secondary = Color.FromRgb(99, 102, 241) },
            new NeonPreset { Key = "Violet",       DisplayName = "Siber Menekşe",        Primary = Color.FromRgb(139, 92, 246),  Secondary = Color.FromRgb(109, 40, 217) },
            new NeonPreset { Key = "Purple",       DisplayName = "Kraliyet Moru",        Primary = Color.FromRgb(128, 48, 210),  Secondary = Color.FromRgb(88, 28, 160) },
            new NeonPreset { Key = "Ultraviolet",  DisplayName = "Ultraviyole Neon",     Primary = Color.FromRgb(140, 0, 255),  Secondary = Color.FromRgb(96, 0, 210) },
            new NeonPreset { Key = "PastelLilac",  DisplayName = "Pastel Leylak",        Primary = Color.FromRgb(216, 180, 254), Secondary = Color.FromRgb(168, 85, 247) },

            // Pembeler & Kırmızılar
            new NeonPreset { Key = "Magenta",      DisplayName = "Neon Magenta",         Primary = Color.FromRgb(255, 0, 220),  Secondary = Color.FromRgb(200, 0, 180) },
            new NeonPreset { Key = "HotPink",      DisplayName = "Lazer Pembe",          Primary = Color.FromRgb(255, 0, 128),   Secondary = Color.FromRgb(236, 72, 153) },
            new NeonPreset { Key = "Sakura",       DisplayName = "Sakura Kiraz Çiçeği",  Primary = Color.FromRgb(255, 183, 205),  Secondary = Color.FromRgb(244, 140, 175) },
            new NeonPreset { Key = "RoseGold",     DisplayName = "Gül Altını (Rose)",    Primary = Color.FromRgb(230, 160, 140),  Secondary = Color.FromRgb(183, 110, 121) },
            new NeonPreset { Key = "Crimson",      DisplayName = "Kızıl Karbon",            Primary = Color.FromRgb(220, 20, 60),  Secondary = Color.FromRgb(150, 10, 40) },
            new NeonPreset { Key = "CyberRed",     DisplayName = "Neon Şehir Kırmızısı", Primary = Color.FromRgb(255, 0, 60),    Secondary = Color.FromRgb(185, 28, 28) },
            new NeonPreset { Key = "Scarlet",      DisplayName = "Yakut Kırmızı",        Primary = Color.FromRgb(224, 17, 95),  Secondary = Color.FromRgb(155, 10, 65) },

            // Turuncular & Sarılar
            new NeonPreset { Key = "Coral",        DisplayName = "Mercan Gün Batımı",    Primary = Color.FromRgb(255, 127, 80),  Secondary = Color.FromRgb(240, 90, 70) },
            new NeonPreset { Key = "Flame",        DisplayName = "Volkanik Ateş",        Primary = Color.FromRgb(255, 72, 20),  Secondary = Color.FromRgb(200, 30, 10) },
            new NeonPreset { Key = "MagmaOrange",  DisplayName = "Magma Turuncu",        Primary = Color.FromRgb(255, 115, 0),  Secondary = Color.FromRgb(225, 70, 0) },
            new NeonPreset { Key = "Amber",        DisplayName = "Kehribar Turuncu",     Primary = Color.FromRgb(255, 176, 0),  Secondary = Color.FromRgb(220, 130, 0) },
            new NeonPreset { Key = "Gold",         DisplayName = "Kraliyet Altını",      Primary = Color.FromRgb(255, 205, 40),  Secondary = Color.FromRgb(200, 150, 20) },
            new NeonPreset { Key = "CyberYellow",  DisplayName = "Siber Sarı",     Primary = Color.FromRgb(252, 238, 10),  Secondary = Color.FromRgb(234, 179, 8) },
            new NeonPreset { Key = "Champagne",    DisplayName = "Şampanya Krem Altın",  Primary = Color.FromRgb(247, 231, 200),  Secondary = Color.FromRgb(215, 190, 150) },

            // Yeşiller
            new NeonPreset { Key = "ToxicGreen",   DisplayName = "Nükleer Yeşil",Primary = Color.FromRgb(57, 255, 20),   Secondary = Color.FromRgb(22, 163, 74) },
            new NeonPreset { Key = "Lime",         DisplayName = "Asit Limon Yeşili",    Primary = Color.FromRgb(163, 230, 53),  Secondary = Color.FromRgb(34, 197, 94) },
            new NeonPreset { Key = "Emerald",      DisplayName = "Zümrüt Yeşili",        Primary = Color.FromRgb(16, 200, 110),  Secondary = Color.FromRgb(5, 140, 80) },
            new NeonPreset { Key = "MatrixGreen",  DisplayName = "Fosfor Yeşili", Primary = Color.FromRgb(0, 255, 136),   Secondary = Color.FromRgb(5, 150, 105) },

            // Beyaz & Metalikler
            new NeonPreset { Key = "IceWhite",     DisplayName = "Saf Buz Beyazı",       Primary = Color.FromRgb(248, 250, 252), Secondary = Color.FromRgb(148, 163, 184) },
            new NeonPreset { Key = "SilverChrome", DisplayName = "Titanyum Gümüş",       Primary = Color.FromRgb(203, 213, 225), Secondary = Color.FromRgb(100, 116, 139) },

            // Mat Tonlar (Düşük doygunluklu, göz yormayan modern mat renkler)
            new NeonPreset { Key = "MatteCharcoal",  DisplayName = "Mat Kömür",          Primary = Color.FromRgb(64, 68, 76),    Secondary = Color.FromRgb(42, 45, 51) },
            new NeonPreset { Key = "MatteStone",     DisplayName = "Mat Taş Grisi",      Primary = Color.FromRgb(126, 130, 138), Secondary = Color.FromRgb(92, 96, 104) },
            new NeonPreset { Key = "MatteSand",      DisplayName = "Mat Kum Beji",       Primary = Color.FromRgb(186, 170, 148), Secondary = Color.FromRgb(148, 132, 112) },
            new NeonPreset { Key = "MatteIvory",     DisplayName = "Mat Fildişi",        Primary = Color.FromRgb(218, 214, 204), Secondary = Color.FromRgb(182, 178, 168) },
            new NeonPreset { Key = "MatteOlive",     DisplayName = "Mat Zeytin",         Primary = Color.FromRgb(118, 132, 92),  Secondary = Color.FromRgb(86, 98, 66) },
            new NeonPreset { Key = "MatteSage",      DisplayName = "Mat Adaçayı",        Primary = Color.FromRgb(124, 158, 142), Secondary = Color.FromRgb(90, 122, 108) },
            new NeonPreset { Key = "MatteSteelBlue", DisplayName = "Mat Çelik Mavi",     Primary = Color.FromRgb(102, 134, 164), Secondary = Color.FromRgb(74, 102, 130) },
            new NeonPreset { Key = "MatteNavy",      DisplayName = "Mat Gece Mavisi",    Primary = Color.FromRgb(68, 86, 116),   Secondary = Color.FromRgb(48, 62, 88) },
            new NeonPreset { Key = "MatteLavender",  DisplayName = "Mat Lavanta",        Primary = Color.FromRgb(146, 132, 172), Secondary = Color.FromRgb(112, 98, 138) },
            new NeonPreset { Key = "MatteDustyRose", DisplayName = "Mat Gül Kurusu",     Primary = Color.FromRgb(176, 118, 128), Secondary = Color.FromRgb(138, 86, 96) },
            new NeonPreset { Key = "MatteTerracotta",DisplayName = "Mat Kiremit",        Primary = Color.FromRgb(182, 110, 86),  Secondary = Color.FromRgb(142, 82, 62) },
            new NeonPreset { Key = "MatteBurgundy",  DisplayName = "Mat Bordo",          Primary = Color.FromRgb(132, 64, 76),   Secondary = Color.FromRgb(96, 44, 54) },

            // Çoklu RGB Gradyan Kombinasyonları
            new NeonPreset { Key = "SunsetRGB",    DisplayName = "RGB: Gün Batımı",      Primary = Color.FromRgb(244, 63, 94),   Secondary = Color.FromRgb(250, 204, 21) },
            new NeonPreset { Key = "CyberRGB",     DisplayName = "RGB: Turkuaz & Pembe", Primary = Color.FromRgb(0, 240, 255),   Secondary = Color.FromRgb(255, 0, 128) },
            new NeonPreset { Key = "AuroraRGB",    DisplayName = "RGB: Kuzey Işıkları",  Primary = Color.FromRgb(0, 255, 160),  Secondary = Color.FromRgb(168, 85, 247) },
            new NeonPreset { Key = "FireIceRGB",   DisplayName = "RGB: Ateş & Buz",      Primary = Color.FromRgb(255, 56, 56),   Secondary = Color.FromRgb(0, 225, 255) },
            new NeonPreset { Key = "Rainbow",      DisplayName = "RGB: Tam Gökkuşağı",   Primary = Color.FromRgb(34, 211, 238),  Secondary = Color.FromRgb(232, 121, 249), IsRainbow = true }
        };

        public static bool TryParseHexColor(string hex, out Color color)
        {
            color = Color.FromRgb(34, 211, 238);
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string s = hex.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            byte r, g, b;
            if (s.Length == 6 &&
                byte.TryParse(s.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out r) &&
                byte.TryParse(s.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out g) &&
                byte.TryParse(s.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out b))
            {
                color = Color.FromRgb(r, g, b);
                return true;
            }
            if (s.Length == 3 &&
                byte.TryParse(new string(s[0], 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out r) &&
                byte.TryParse(new string(s[1], 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out g) &&
                byte.TryParse(new string(s[2], 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out b))
            {
                color = Color.FromRgb(r, g, b);
                return true;
            }
            return false;
        }

        public static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        public static NeonPreset Get(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                for (int i = 0; i < All.Length; i++)
                    if (string.Equals(All[i].Key, key, StringComparison.OrdinalIgnoreCase))
                        return All[i];

                Color custom;
                if (key.StartsWith("#") && TryParseHexColor(key, out custom))
                {
                    Color sec = Color.FromRgb(
                        (byte)Math.Max(0, (int)(custom.R * 0.68)),
                        (byte)Math.Min(255, (int)(custom.G * 0.82 + 25)),
                        (byte)Math.Min(255, (int)(custom.B * 0.88 + 30)));
                    return new NeonPreset
                    {
                        Key = ToHex(custom),
                        DisplayName = "Özel RGB (" + ToHex(custom) + ")",
                        Primary = custom,
                        Secondary = sec,
                        IsRainbow = false
                    };
                }
            }
            return All[0];
        }
    }

    public class ThemePalette
    {
        public string Key { get; set; }
        private string _displayName;
        public string DisplayName { get { return _displayName == null ? null : Localization.Text(_displayName); } set { _displayName = value; } }
        private string _tagline;
        public string Tagline { get { return _tagline == null ? null : Localization.Text(_tagline); } set { _tagline = value; } }
        public ThemeVisualKind Kind { get; set; }
        public string DefaultEffect { get; set; }
        public Color BgTop { get; set; }
        public Color BgBottom { get; set; }
        public Color InnerGloss { get; set; }
        public Color BorderColor { get; set; }
        public Color BorderSecondary { get; set; }
        public Color AccentColor { get; set; }
        public Color TextColor { get; set; }
        public Color MutedTextColor { get; set; }
        public Color CardIdleBg { get; set; }
        public Color CardIdleBorder { get; set; }
        public Color HoverGlow { get; set; }
        public Color GripColor { get; set; }
        public Color ShadowColor { get; set; }
        public double ShadowOpacity { get; set; }
        public double CornerRadius { get; set; }
        public double BorderWidth { get; set; }
        public double IconRadiusRatio { get; set; }

        public void ApplySignatureHarmony(DockProfile p)
        {
            if (p == null) return;
            p.Theme = Key;
            p.FrameCustomColor = "Auto";
            p.IndicatorColor = "Auto";

            string n1 = "Cyan", n2 = "Magenta", n3 = "ElectricBlue";
            if (string.Equals(Key, "LiquidGlass", StringComparison.OrdinalIgnoreCase))      { n1 = "IceCyan"; n2 = "Periwinkle"; n3 = "PastelLilac"; }
            else if (string.Equals(Key, "NothingOS", StringComparison.OrdinalIgnoreCase))   { n1 = "IceWhite"; n2 = "CyberRed"; n3 = "SilverChrome"; }
            else if (string.Equals(Key, "HoloPrism", StringComparison.OrdinalIgnoreCase))   { n1 = "LaserCyan"; n2 = "Violet"; n3 = "HotPink"; }
            else if (string.Equals(Key, "TokyoNight", StringComparison.OrdinalIgnoreCase))  { n1 = "ElectricBlue"; n2 = "Violet"; n3 = "Sakura"; }
            else if (string.Equals(Key, "MacDark", StringComparison.OrdinalIgnoreCase))     { n1 = "ElectricBlue"; n2 = "Cobalt"; n3 = "IceCyan"; }
            else if (string.Equals(Key, "MacLight", StringComparison.OrdinalIgnoreCase))    { n1 = "IceWhite"; n2 = "IceCyan"; n3 = "ElectricBlue"; }
            else if (string.Equals(Key, "Win11Dark", StringComparison.OrdinalIgnoreCase))   { n1 = "IceCyan"; n2 = "Cobalt"; n3 = "Periwinkle"; }
            else if (string.Equals(Key, "Win11Light", StringComparison.OrdinalIgnoreCase))  { n1 = "Cobalt"; n2 = "IceCyan"; n3 = "IceWhite"; }
            else if (string.Equals(Key, "CyberHUD", StringComparison.OrdinalIgnoreCase))    { n1 = "CyberYellow"; n2 = "LaserCyan"; n3 = "CyberRed"; }
            else if (string.Equals(Key, "CarbonROG", StringComparison.OrdinalIgnoreCase))   { n1 = "Crimson"; n2 = "MagmaOrange"; n3 = "CyberRed"; }
            else if (string.Equals(Key, "LinuxHypr", StringComparison.OrdinalIgnoreCase))   { n1 = "PastelLilac"; n2 = "AquaMint"; n3 = "Periwinkle"; }
            else if (string.Equals(Key, "Synthwave", StringComparison.OrdinalIgnoreCase))   { n1 = "HotPink"; n2 = "LaserCyan"; n3 = "Ultraviolet"; }
            else if (string.Equals(Key, "ObsidianGold", StringComparison.OrdinalIgnoreCase)){ n1 = "Gold"; n2 = "Amber"; n3 = "Champagne"; }
            else if (string.Equals(Key, "EmeraldMatrix", StringComparison.OrdinalIgnoreCase)){ n1 = "MatrixGreen"; n2 = "ToxicGreen"; n3 = "Emerald"; }
            else if (string.Equals(Key, "ArcticAurora", StringComparison.OrdinalIgnoreCase)){ n1 = "AquaMint"; n2 = "Emerald"; n3 = "Purple"; }
            else if (string.Equals(Key, "SakuraBlossom", StringComparison.OrdinalIgnoreCase)){ n1 = "Sakura"; n2 = "RoseGold"; n3 = "PastelLilac"; }
            else if (string.Equals(Key, "CrimsonSamurai", StringComparison.OrdinalIgnoreCase)){ n1 = "Scarlet"; n2 = "Crimson"; n3 = "SilverChrome"; }
            else if (string.Equals(Key, "SolarEmber", StringComparison.OrdinalIgnoreCase))  { n1 = "MagmaOrange"; n2 = "Gold"; n3 = "Flame"; }
            else if (string.Equals(Key, "DeepOcean", StringComparison.OrdinalIgnoreCase))   { n1 = "ElectricBlue"; n2 = "RoyalBlue"; n3 = "LaserCyan"; }
            else if (string.Equals(Key, "GhostFloat", StringComparison.OrdinalIgnoreCase))  { n1 = "IceWhite"; n2 = "PastelLilac"; n3 = "IceCyan"; }
            else if (string.Equals(Key, "RetroGlass", StringComparison.OrdinalIgnoreCase))  { n1 = "IceCyan"; n2 = "ElectricBlue"; n3 = "IceWhite"; }
            else if (string.Equals(Key, "RetroBlue", StringComparison.OrdinalIgnoreCase))   { n1 = "Lime"; n2 = "ElectricBlue"; n3 = "IceWhite"; }
            else if (string.Equals(Key, "BrushedMetal", StringComparison.OrdinalIgnoreCase)){ n1 = "SilverChrome"; n2 = "IceWhite"; n3 = "Cobalt"; }
            else if (string.Equals(Key, WindowsAutoKey, StringComparison.OrdinalIgnoreCase)) { n1 = NeonPreset.ToHex(AccentColor); n2 = "IceCyan"; n3 = "Cobalt"; }

            p.NeonColor = n1;
            p.AuraColors = new List<string> { n1, n2, n3 };
            p.IconRimColors = new List<string> { n1, n2 };
            p.EnsureValidAuraColors();
            p.EnsureValidIconRimColors();
        }

        public static readonly ThemePalette[] All = new ThemePalette[]
        {
            new ThemePalette
            {
                Key = "LiquidGlass",
                DisplayName = "Kristal Cam",
                Tagline = "Kırılmalı kristal cam, prizmatik kenar & sıvı yansıma",
                Kind = ThemeVisualKind.LiquidGlass,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(148, 28, 36, 54),
                BgBottom = Color.FromArgb(172, 16, 22, 36),
                InnerGloss = Color.FromArgb(115, 255, 255, 255),
                BorderColor = Color.FromArgb(200, 186, 230, 253),
                BorderSecondary = Color.FromArgb(175, 233, 213, 255),
                AccentColor = Color.FromRgb(125, 211, 252),
                TextColor = Color.FromRgb(248, 252, 255),
                MutedTextColor = Color.FromArgb(195, 212, 228, 248),
                CardIdleBg = Color.FromArgb(30, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(72, 255, 255, 255),
                HoverGlow = Color.FromArgb(88, 186, 230, 253),
                GripColor = Color.FromArgb(165, 224, 242, 254),
                ShadowColor = Color.FromRgb(15, 23, 42),
                ShadowOpacity = 0.56,
                CornerRadius = 26,
                BorderWidth = 1.4,
                IconRadiusRatio = 0.26
            },
            new ThemePalette
            {
                Key = "NothingOS",
                DisplayName = "Nokta Matris",
                Tagline = "Mat siyah nokta matrisi, saf beyaz hat & kırmızı LED",
                Kind = ThemeVisualKind.NothingMatrix,
                DefaultEffect = "CrispPop",
                BgTop = Color.FromArgb(245, 16, 16, 18),
                BgBottom = Color.FromArgb(250, 9, 9, 11),
                InnerGloss = Color.FromArgb(22, 255, 255, 255),
                BorderColor = Color.FromArgb(185, 240, 240, 245),
                BorderSecondary = Color.FromArgb(110, 160, 160, 170),
                AccentColor = Color.FromRgb(215, 25, 33),
                TextColor = Color.FromRgb(248, 248, 250),
                MutedTextColor = Color.FromArgb(175, 180, 180, 190),
                CardIdleBg = Color.FromArgb(24, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(58, 255, 255, 255),
                HoverGlow = Color.FromArgb(62, 215, 25, 33),
                GripColor = Color.FromRgb(215, 25, 33),
                ShadowColor = Colors.Black,
                ShadowOpacity = 0.72,
                CornerRadius = 18,
                BorderWidth = 1.3,
                IconRadiusRatio = 0.22
            },
            new ThemePalette
            {
                Key = "HoloPrism",
                DisplayName = "Holografik Krom Prizma",
                Tagline = "Koyu titanyum gövde & gökkuşağı prizma çerçeve",
                Kind = ThemeVisualKind.HoloPrism,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(236, 20, 20, 32),
                BgBottom = Color.FromArgb(244, 12, 12, 20),
                InnerGloss = Color.FromArgb(46, 255, 255, 255),
                BorderColor = Color.FromRgb(56, 189, 248),
                BorderSecondary = Color.FromRgb(244, 114, 182),
                AccentColor = Color.FromRgb(192, 132, 252),
                TextColor = Color.FromRgb(250, 248, 255),
                MutedTextColor = Color.FromArgb(195, 216, 180, 254),
                CardIdleBg = Color.FromArgb(28, 192, 132, 252),
                CardIdleBorder = Color.FromArgb(88, 125, 211, 252),
                HoverGlow = Color.FromArgb(78, 192, 132, 252),
                GripColor = Color.FromRgb(192, 132, 252),
                ShadowColor = Color.FromRgb(88, 28, 135),
                ShadowOpacity = 0.62,
                CornerRadius = 22,
                BorderWidth = 2.0,
                IconRadiusRatio = 0.25
            },
            new ThemePalette
            {
                Key = "TokyoNight",
                DisplayName = "Tokyo Night Storm",
                Tagline = "Gece laciverti, Shibuya moru & elektrik mavisi",
                Kind = ThemeVisualKind.HyprPill,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(242, 26, 27, 38),
                BgBottom = Color.FromArgb(246, 22, 22, 30),
                InnerGloss = Color.FromArgb(28, 122, 162, 247),
                BorderColor = Color.FromRgb(122, 162, 247),
                BorderSecondary = Color.FromRgb(187, 154, 247),
                AccentColor = Color.FromRgb(247, 118, 142),
                TextColor = Color.FromRgb(192, 202, 245),
                MutedTextColor = Color.FromArgb(190, 169, 177, 214),
                CardIdleBg = Color.FromArgb(110, 36, 40, 59),
                CardIdleBorder = Color.FromArgb(100, 122, 162, 247),
                HoverGlow = Color.FromArgb(78, 247, 118, 142),
                GripColor = Color.FromRgb(122, 162, 247),
                ShadowColor = Color.FromRgb(15, 15, 22),
                ShadowOpacity = 0.70,
                CornerRadius = 20,
                BorderWidth = 1.9,
                IconRadiusRatio = 0.24
            },
            new ThemePalette
            {
                Key = "MacDark",
                DisplayName = "Grafit Koyu",
                Tagline = "Kristal koyu cam & parlak üst yansıma",
                Kind = ThemeVisualKind.MacGlass,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(198, 32, 35, 46),
                BgBottom = Color.FromArgb(214, 16, 18, 26),
                InnerGloss = Color.FromArgb(68, 255, 255, 255),
                BorderColor = Color.FromArgb(120, 255, 255, 255),
                BorderSecondary = Color.FromArgb(60, 180, 200, 255),
                AccentColor = Color.FromRgb(10, 132, 255),
                TextColor = Color.FromRgb(248, 250, 255),
                MutedTextColor = Color.FromArgb(185, 210, 220, 238),
                CardIdleBg = Color.FromArgb(22, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(44, 255, 255, 255),
                HoverGlow = Color.FromArgb(66, 255, 255, 255),
                GripColor = Color.FromArgb(145, 235, 240, 252),
                ShadowColor = Colors.Black,
                ShadowOpacity = 0.62,
                CornerRadius = 24,
                BorderWidth = 1.2,
                IconRadiusRatio = 0.24
            },
            new ThemePalette
            {
                Key = "MacLight",
                DisplayName = "Alüminyum Açık",
                Tagline = "Buzlu süt beyazı kristal cam",
                Kind = ThemeVisualKind.MacGlass,
                DefaultEffect = "MacWave",
                BgTop = Color.FromArgb(196, 250, 252, 255),
                BgBottom = Color.FromArgb(210, 226, 234, 246),
                InnerGloss = Color.FromArgb(150, 255, 255, 255),
                BorderColor = Color.FromArgb(220, 255, 255, 255),
                BorderSecondary = Color.FromArgb(125, 180, 198, 224),
                AccentColor = Color.FromRgb(0, 122, 255),
                TextColor = Color.FromRgb(20, 24, 34),
                MutedTextColor = Color.FromArgb(185, 65, 76, 96),
                CardIdleBg = Color.FromArgb(85, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(135, 255, 255, 255),
                HoverGlow = Color.FromArgb(130, 255, 255, 255),
                GripColor = Color.FromArgb(135, 70, 82, 102),
                ShadowColor = Color.FromRgb(15, 23, 42),
                ShadowOpacity = 0.26,
                CornerRadius = 24,
                BorderWidth = 1.3,
                IconRadiusRatio = 0.24
            },
            new ThemePalette
            {
                Key = "Win11Dark",
                DisplayName = "Mika Koyu",
                Tagline = "Koyu arduvaz & mavi görev çubuğu kapsülü",
                Kind = ThemeVisualKind.Win11Mica,
                DefaultEffect = "CrispPop",
                BgTop = Color.FromArgb(236, 32, 36, 46),
                BgBottom = Color.FromArgb(242, 22, 25, 33),
                InnerGloss = Color.FromArgb(26, 255, 255, 255),
                BorderColor = Color.FromArgb(88, 148, 163, 184),
                BorderSecondary = Color.FromArgb(50, 96, 205, 255),
                AccentColor = Color.FromRgb(96, 205, 255),
                TextColor = Color.FromRgb(244, 247, 255),
                MutedTextColor = Color.FromArgb(170, 188, 200, 222),
                CardIdleBg = Color.FromArgb(14, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(22, 255, 255, 255),
                HoverGlow = Color.FromArgb(50, 255, 255, 255),
                GripColor = Color.FromArgb(130, 190, 206, 230),
                ShadowColor = Colors.Black,
                ShadowOpacity = 0.56,
                CornerRadius = 12,
                BorderWidth = 1.1,
                IconRadiusRatio = 0.20
            },
            new ThemePalette
            {
                Key = "Win11Light",
                DisplayName = "Mika Açık",
                Tagline = "Açık buzlu Mica & kobalt vurgu",
                Kind = ThemeVisualKind.Win11Mica,
                DefaultEffect = "CrispPop",
                BgTop = Color.FromArgb(236, 246, 249, 254),
                BgBottom = Color.FromArgb(234, 232, 238, 248),
                InnerGloss = Color.FromArgb(110, 255, 255, 255),
                BorderColor = Color.FromArgb(180, 203, 213, 225),
                BorderSecondary = Color.FromArgb(120, 255, 255, 255),
                AccentColor = Color.FromRgb(0, 103, 192),
                TextColor = Color.FromRgb(24, 30, 42),
                MutedTextColor = Color.FromArgb(185, 75, 88, 110),
                CardIdleBg = Color.FromArgb(65, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(95, 203, 213, 225),
                HoverGlow = Color.FromArgb(42, 0, 103, 192),
                GripColor = Color.FromArgb(130, 75, 88, 110),
                ShadowColor = Colors.Black,
                ShadowOpacity = 0.22,
                CornerRadius = 12,
                BorderWidth = 1.1,
                IconRadiusRatio = 0.20
            },
            CreateWindowsAuto(),
            new ThemePalette
            {
                Key = "CyberHUD",
                DisplayName = "Siber HUD",
                Tagline = "Sarı-kızıl-turkuaz zırh & CRT tarama çizgileri",
                Kind = ThemeVisualKind.CyberHud,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(244, 11, 12, 20),
                BgBottom = Color.FromArgb(248, 6, 7, 13),
                InnerGloss = Color.FromArgb(44, 252, 238, 10),
                BorderColor = Color.FromRgb(252, 238, 10),
                BorderSecondary = Color.FromRgb(255, 0, 60),
                AccentColor = Color.FromRgb(0, 240, 255),
                TextColor = Color.FromRgb(252, 238, 10),
                MutedTextColor = Color.FromArgb(210, 0, 240, 255),
                CardIdleBg = Color.FromArgb(34, 0, 240, 255),
                CardIdleBorder = Color.FromArgb(115, 255, 0, 60),
                HoverGlow = Color.FromArgb(88, 252, 238, 10),
                GripColor = Color.FromRgb(252, 238, 10),
                ShadowColor = Color.FromRgb(255, 0, 60),
                ShadowOpacity = 0.65,
                CornerRadius = 4,
                BorderWidth = 2.0,
                IconRadiusRatio = 0.14
            },
            new ThemePalette
            {
                Key = "CarbonROG",
                DisplayName = "Karbon Kırmızı",
                Tagline = "Mat karbon gövde & kırmızı kesikler",
                Kind = ThemeVisualKind.CarbonRog,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(246, 24, 24, 29),
                BgBottom = Color.FromArgb(250, 12, 12, 15),
                InnerGloss = Color.FromArgb(24, 244, 63, 94),
                BorderColor = Color.FromArgb(205, 225, 29, 72),
                BorderSecondary = Color.FromArgb(185, 249, 115, 22),
                AccentColor = Color.FromRgb(244, 63, 94),
                TextColor = Color.FromRgb(252, 246, 246),
                MutedTextColor = Color.FromArgb(190, 251, 113, 133),
                CardIdleBg = Color.FromArgb(42, 38, 38, 46),
                CardIdleBorder = Color.FromArgb(95, 244, 63, 94),
                HoverGlow = Color.FromArgb(75, 244, 63, 94),
                GripColor = Color.FromArgb(215, 244, 63, 94),
                ShadowColor = Color.FromRgb(159, 18, 57),
                ShadowOpacity = 0.62,
                CornerRadius = 10,
                BorderWidth = 1.5,
                IconRadiusRatio = 0.18
            },
            new ThemePalette
            {
                Key = "LinuxHypr",
                DisplayName = "Mocha Döşeme",
                Tagline = "Catppuccin kalın gradyan çerçeve & adalar",
                Kind = ThemeVisualKind.HyprPill,
                DefaultEffect = "MacWave",
                BgTop = Color.FromArgb(240, 30, 30, 46),
                BgBottom = Color.FromArgb(244, 17, 17, 27),
                InnerGloss = Color.FromArgb(24, 203, 166, 247),
                BorderColor = Color.FromRgb(203, 166, 247),
                BorderSecondary = Color.FromRgb(137, 220, 235),
                AccentColor = Color.FromRgb(203, 166, 247),
                TextColor = Color.FromRgb(205, 214, 244),
                MutedTextColor = Color.FromArgb(190, 166, 173, 200),
                CardIdleBg = Color.FromArgb(145, 49, 50, 68),
                CardIdleBorder = Color.FromArgb(95, 180, 190, 254),
                HoverGlow = Color.FromArgb(80, 203, 166, 247),
                GripColor = Color.FromRgb(180, 190, 254),
                ShadowColor = Color.FromRgb(17, 17, 27),
                ShadowOpacity = 0.68,
                CornerRadius = 22,
                BorderWidth = 2.2,
                IconRadiusRatio = 0.26
            },
            new ThemePalette
            {
                Key = "Synthwave",
                DisplayName = "Retro Synthwave 80s",
                Tagline = "Outrun pembe-turkuaz çerçeve & ufuk lazeri",
                Kind = ThemeVisualKind.Synthwave,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(238, 28, 12, 54),
                BgBottom = Color.FromArgb(246, 12, 6, 28),
                InnerGloss = Color.FromArgb(35, 244, 114, 182),
                BorderColor = Color.FromRgb(236, 72, 153),
                BorderSecondary = Color.FromRgb(34, 211, 238),
                AccentColor = Color.FromRgb(244, 114, 182),
                TextColor = Color.FromRgb(253, 242, 248),
                MutedTextColor = Color.FromArgb(195, 249, 168, 212),
                CardIdleBg = Color.FromArgb(42, 236, 72, 153),
                CardIdleBorder = Color.FromArgb(90, 34, 211, 238),
                HoverGlow = Color.FromArgb(82, 236, 72, 153),
                GripColor = Color.FromRgb(34, 211, 238),
                ShadowColor = Color.FromRgb(190, 24, 93),
                ShadowOpacity = 0.66,
                CornerRadius = 20,
                BorderWidth = 1.8,
                IconRadiusRatio = 0.25
            },
            new ThemePalette
            {
                Key = "ObsidianGold",
                DisplayName = "Obsidian & Royal Gold",
                Tagline = "Piyano siyahı cam & fırçalanmış altın",
                Kind = ThemeVisualKind.ObsidianGold,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(246, 18, 17, 16),
                BgBottom = Color.FromArgb(250, 9, 9, 10),
                InnerGloss = Color.FromArgb(36, 253, 224, 71),
                BorderColor = Color.FromRgb(234, 179, 8),
                BorderSecondary = Color.FromRgb(161, 98, 7),
                AccentColor = Color.FromRgb(250, 204, 21),
                TextColor = Color.FromRgb(254, 249, 195),
                MutedTextColor = Color.FromArgb(190, 234, 179, 8),
                CardIdleBg = Color.FromArgb(26, 250, 204, 21),
                CardIdleBorder = Color.FromArgb(72, 234, 179, 8),
                HoverGlow = Color.FromArgb(68, 250, 204, 21),
                GripColor = Color.FromRgb(250, 204, 21),
                ShadowColor = Colors.Black,
                ShadowOpacity = 0.75,
                CornerRadius = 16,
                BorderWidth = 1.6,
                IconRadiusRatio = 0.22
            },
            new ThemePalette
            {
                Key = "EmeraldMatrix",
                DisplayName = "Zümrüt Matris",
                Tagline = "Zifiri siyah cam & fosforlu zümrüt yeşili",
                Kind = ThemeVisualKind.HyprPill,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(242, 8, 20, 14),
                BgBottom = Color.FromArgb(248, 4, 11, 8),
                InnerGloss = Color.FromArgb(30, 52, 211, 153),
                BorderColor = Color.FromRgb(34, 197, 94),
                BorderSecondary = Color.FromRgb(16, 185, 129),
                AccentColor = Color.FromRgb(74, 222, 128),
                TextColor = Color.FromRgb(220, 252, 231),
                MutedTextColor = Color.FromArgb(190, 134, 239, 172),
                CardIdleBg = Color.FromArgb(32, 34, 197, 94),
                CardIdleBorder = Color.FromArgb(85, 16, 185, 129),
                HoverGlow = Color.FromArgb(75, 34, 197, 94),
                GripColor = Color.FromRgb(74, 222, 128),
                ShadowColor = Color.FromRgb(5, 150, 105),
                ShadowOpacity = 0.64,
                CornerRadius = 18,
                BorderWidth = 1.7,
                IconRadiusRatio = 0.22
            },
            new ThemePalette
            {
                Key = "ArcticAurora",
                DisplayName = "Kuzey Işıkları (Aurora)",
                Tagline = "Kutup gecesi mavisi & turkuaz-mor ışıma",
                Kind = ThemeVisualKind.Synthwave,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(230, 12, 26, 44),
                BgBottom = Color.FromArgb(240, 8, 16, 30),
                InnerGloss = Color.FromArgb(42, 45, 212, 191),
                BorderColor = Color.FromRgb(45, 212, 191),
                BorderSecondary = Color.FromRgb(168, 85, 247),
                AccentColor = Color.FromRgb(94, 234, 212),
                TextColor = Color.FromRgb(240, 253, 250),
                MutedTextColor = Color.FromArgb(190, 153, 246, 228),
                CardIdleBg = Color.FromArgb(32, 45, 212, 191),
                CardIdleBorder = Color.FromArgb(82, 99, 102, 241),
                HoverGlow = Color.FromArgb(74, 45, 212, 191),
                GripColor = Color.FromRgb(94, 234, 212),
                ShadowColor = Color.FromRgb(13, 148, 136),
                ShadowOpacity = 0.60,
                CornerRadius = 22,
                BorderWidth = 1.8,
                IconRadiusRatio = 0.25
            },
            new ThemePalette
            {
                Key = "SakuraBlossom",
                DisplayName = "Gece Sakurası & Gül",
                Tagline = "Koyu mürdüm cam & kiraz çiçeği pembe ışıltı",
                Kind = ThemeVisualKind.MacGlass,
                DefaultEffect = "MacWave",
                BgTop = Color.FromArgb(228, 36, 20, 34),
                BgBottom = Color.FromArgb(238, 20, 11, 20),
                InnerGloss = Color.FromArgb(48, 251, 207, 232),
                BorderColor = Color.FromRgb(244, 114, 182),
                BorderSecondary = Color.FromRgb(251, 191, 36),
                AccentColor = Color.FromRgb(249, 168, 212),
                TextColor = Color.FromRgb(253, 242, 248),
                MutedTextColor = Color.FromArgb(190, 244, 114, 182),
                CardIdleBg = Color.FromArgb(35, 244, 114, 182),
                CardIdleBorder = Color.FromArgb(80, 249, 168, 212),
                HoverGlow = Color.FromArgb(76, 244, 114, 182),
                GripColor = Color.FromRgb(249, 168, 212),
                ShadowColor = Color.FromRgb(157, 23, 77),
                ShadowOpacity = 0.58,
                CornerRadius = 24,
                BorderWidth = 1.5,
                IconRadiusRatio = 0.26
            },
            new ThemePalette
            {
                Key = "CrimsonSamurai",
                DisplayName = "Kızıl Samuray Çeliği",
                Tagline = "Lake siyahı zırh, kan kırmızısı & soğuk çelik",
                Kind = ThemeVisualKind.CarbonRog,
                DefaultEffect = "Barrel3D",
                BgTop = Color.FromArgb(246, 20, 10, 14),
                BgBottom = Color.FromArgb(250, 10, 5, 8),
                InnerGloss = Color.FromArgb(30, 226, 232, 240),
                BorderColor = Color.FromRgb(220, 38, 38),
                BorderSecondary = Color.FromRgb(148, 163, 184),
                AccentColor = Color.FromRgb(239, 68, 68),
                TextColor = Color.FromRgb(254, 242, 242),
                MutedTextColor = Color.FromArgb(190, 252, 165, 165),
                CardIdleBg = Color.FromArgb(38, 185, 28, 28),
                CardIdleBorder = Color.FromArgb(90, 220, 38, 38),
                HoverGlow = Color.FromArgb(80, 220, 38, 38),
                GripColor = Color.FromRgb(239, 68, 68),
                ShadowColor = Color.FromRgb(127, 29, 29),
                ShadowOpacity = 0.68,
                CornerRadius = 11,
                BorderWidth = 1.6,
                IconRadiusRatio = 0.19
            },
            new ThemePalette
            {
                Key = "SolarEmber",
                DisplayName = "Volkanik Magma & Kehribar",
                Tagline = "Bazalt kömürü & kor turuncu-altın çerçeve",
                Kind = ThemeVisualKind.ObsidianGold,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(244, 28, 16, 10),
                BgBottom = Color.FromArgb(250, 14, 8, 5),
                InnerGloss = Color.FromArgb(34, 251, 146, 60),
                BorderColor = Color.FromRgb(249, 115, 22),
                BorderSecondary = Color.FromRgb(234, 179, 8),
                AccentColor = Color.FromRgb(251, 146, 60),
                TextColor = Color.FromRgb(255, 247, 237),
                MutedTextColor = Color.FromArgb(190, 253, 186, 116),
                CardIdleBg = Color.FromArgb(34, 249, 115, 22),
                CardIdleBorder = Color.FromArgb(84, 251, 146, 60),
                HoverGlow = Color.FromArgb(76, 249, 115, 22),
                GripColor = Color.FromRgb(251, 146, 60),
                ShadowColor = Color.FromRgb(154, 52, 18),
                ShadowOpacity = 0.66,
                CornerRadius = 16,
                BorderWidth = 1.6,
                IconRadiusRatio = 0.22
            },
            new ThemePalette
            {
                Key = "DeepOcean",
                DisplayName = "Derin Okyanus Safiri",
                Tagline = "Gece laciverti cam & biyolüminesan mavi",
                Kind = ThemeVisualKind.MacGlass,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(232, 10, 22, 48),
                BgBottom = Color.FromArgb(242, 6, 12, 28),
                InnerGloss = Color.FromArgb(46, 56, 189, 248),
                BorderColor = Color.FromRgb(56, 189, 248),
                BorderSecondary = Color.FromRgb(37, 99, 235),
                AccentColor = Color.FromRgb(56, 189, 248),
                TextColor = Color.FromRgb(240, 249, 255),
                MutedTextColor = Color.FromArgb(190, 125, 211, 252),
                CardIdleBg = Color.FromArgb(32, 56, 189, 248),
                CardIdleBorder = Color.FromArgb(80, 59, 130, 246),
                HoverGlow = Color.FromArgb(74, 56, 189, 248),
                GripColor = Color.FromRgb(56, 189, 248),
                ShadowColor = Color.FromRgb(3, 105, 161),
                ShadowOpacity = 0.64,
                CornerRadius = 22,
                BorderWidth = 1.5,
                IconRadiusRatio = 0.24
            },
            new ThemePalette
            {
                Key = "GhostFloat",
                DisplayName = "Hayalet Şeffaf (Süzülen)",
                Tagline = "Fare uzaktayken çerçevesiz; yaklaşınca sisli cam",
                Kind = ThemeVisualKind.GhostFloat,
                DefaultEffect = "Hybrid3DWave",
                BgTop = Color.FromArgb(24, 18, 20, 28),
                BgBottom = Color.FromArgb(30, 12, 14, 20),
                InnerGloss = Color.FromArgb(12, 255, 255, 255),
                BorderColor = Color.FromArgb(28, 255, 255, 255),
                BorderSecondary = Color.FromArgb(16, 255, 255, 255),
                AccentColor = Color.FromRgb(167, 139, 250),
                TextColor = Color.FromRgb(248, 250, 255),
                MutedTextColor = Color.FromArgb(180, 220, 226, 242),
                CardIdleBg = Color.FromArgb(18, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(32, 255, 255, 255),
                HoverGlow = Color.FromArgb(68, 255, 255, 255),
                GripColor = Color.FromArgb(95, 255, 255, 255),
                ShadowColor = Colors.Black,
                ShadowOpacity = 0.18,
                CornerRadius = 24,
                BorderWidth = 1.0,
                IconRadiusRatio = 0.26
            },
            // Retro pack: looks inspired by desktops of the 2000s, under generic names.
            new ThemePalette
            {
                Key = "RetroGlass",
                DisplayName = "Retro Cam",
                Tagline = "Parlak yansımalı, mavimsi saydam cam; 2000'lerin masaüstü havası",
                Kind = ThemeVisualKind.MacGlass,
                DefaultEffect = "Magnify",
                BgTop = Color.FromArgb(150, 128, 178, 226),
                BgBottom = Color.FromArgb(178, 36, 66, 108),
                InnerGloss = Color.FromArgb(160, 255, 255, 255),
                BorderColor = Color.FromArgb(215, 232, 244, 255),
                BorderSecondary = Color.FromArgb(150, 150, 200, 240),
                AccentColor = Color.FromRgb(110, 196, 255),
                TextColor = Color.FromRgb(250, 252, 255),
                MutedTextColor = Color.FromArgb(200, 220, 234, 250),
                CardIdleBg = Color.FromArgb(36, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(90, 255, 255, 255),
                HoverGlow = Color.FromArgb(110, 150, 215, 255),
                GripColor = Color.FromArgb(170, 230, 242, 255),
                ShadowColor = Color.FromRgb(10, 22, 44),
                ShadowOpacity = 0.5,
                CornerRadius = 10,
                BorderWidth = 1.4,
                IconRadiusRatio = 0.2
            },
            new ThemePalette
            {
                Key = "RetroBlue",
                DisplayName = "Retro Mavi Şerit",
                Tagline = "Dolgun mavi şerit, yeşil vurgu ve yuvarlak hatlar",
                Kind = ThemeVisualKind.MacGlass,
                DefaultEffect = "Magnify",
                BgTop = Color.FromArgb(255, 72, 136, 232),
                BgBottom = Color.FromArgb(255, 28, 78, 192),
                InnerGloss = Color.FromArgb(96, 255, 255, 255),
                BorderColor = Color.FromArgb(255, 18, 48, 138),
                BorderSecondary = Color.FromArgb(200, 120, 170, 245),
                AccentColor = Color.FromRgb(110, 214, 84),
                TextColor = Color.FromRgb(255, 255, 255),
                MutedTextColor = Color.FromArgb(210, 225, 236, 255),
                CardIdleBg = Color.FromArgb(40, 255, 255, 255),
                CardIdleBorder = Color.FromArgb(80, 255, 255, 255),
                HoverGlow = Color.FromArgb(110, 140, 230, 110),
                GripColor = Color.FromArgb(190, 230, 240, 255),
                ShadowColor = Color.FromRgb(8, 20, 60),
                ShadowOpacity = 0.45,
                CornerRadius = 8,
                BorderWidth = 1.6,
                IconRadiusRatio = 0.18
            },
            new ThemePalette
            {
                Key = "BrushedMetal",
                DisplayName = "Fırçalanmış Metal",
                Tagline = "Gümüş alüminyum gövde, keskin pahlı kenar",
                Kind = ThemeVisualKind.MacGlass,
                DefaultEffect = "Magnify",
                BgTop = Color.FromArgb(255, 214, 218, 224),
                BgBottom = Color.FromArgb(255, 146, 152, 162),
                InnerGloss = Color.FromArgb(150, 255, 255, 255),
                BorderColor = Color.FromArgb(255, 92, 96, 106),
                BorderSecondary = Color.FromArgb(220, 240, 242, 246),
                AccentColor = Color.FromRgb(58, 128, 220),
                TextColor = Color.FromRgb(28, 30, 36),
                MutedTextColor = Color.FromArgb(210, 60, 64, 72),
                CardIdleBg = Color.FromArgb(30, 0, 0, 0),
                CardIdleBorder = Color.FromArgb(70, 0, 0, 0),
                HoverGlow = Color.FromArgb(90, 255, 255, 255),
                GripColor = Color.FromArgb(180, 70, 74, 82),
                ShadowColor = Color.FromRgb(20, 22, 26),
                ShadowOpacity = 0.4,
                CornerRadius = 12,
                BorderWidth = 1.2,
                IconRadiusRatio = 0.22
            }
        };

        internal const string WindowsAutoKey = "WindowsAuto";

        /// <summary>Follows the Windows light/dark app mode and accent color; refreshed by RefreshWindowsAuto.</summary>
        private static ThemePalette CreateWindowsAuto()
        {
            var palette = new ThemePalette
            {
                Key = WindowsAutoKey,
                DisplayName = "Windows ile uyumlu",
                Tagline = "Windows'un açık/koyu modunu ve vurgu rengini kendiliğinden izler",
                Kind = ThemeVisualKind.Win11Mica,
                DefaultEffect = "CrispPop"
            };
            return palette; // Colors are filled in by the static constructor once All exists.
        }

        static ThemePalette()
        {
            All.First(t => t.Key == WindowsAutoKey).ApplyWindowsColors(SystemTheme.AppsUseLightTheme(), SystemTheme.AccentColor());
        }

        private static ThemePalette Win11DarkBase { get { return All.First(t => t.Key == "Win11Dark"); } }
        private static ThemePalette Win11LightBase { get { return All.First(t => t.Key == "Win11Light"); } }

        private bool _autoLight;
        private Color _autoAccent;

        private void ApplyWindowsColors(bool light, Color accent)
        {
            _autoLight = light;
            _autoAccent = accent;
            // The base comes from the matching Windows 11 palette; the accent tints border, glow and indicator.
            var baseTheme = light ? Win11LightBase : Win11DarkBase;
            BgTop = baseTheme.BgTop; BgBottom = baseTheme.BgBottom; InnerGloss = baseTheme.InnerGloss;
            BorderColor = baseTheme.BorderColor; TextColor = baseTheme.TextColor; MutedTextColor = baseTheme.MutedTextColor;
            CardIdleBg = baseTheme.CardIdleBg; CardIdleBorder = baseTheme.CardIdleBorder; GripColor = baseTheme.GripColor;
            ShadowColor = baseTheme.ShadowColor; ShadowOpacity = baseTheme.ShadowOpacity; CornerRadius = baseTheme.CornerRadius;
            BorderWidth = baseTheme.BorderWidth; IconRadiusRatio = baseTheme.IconRadiusRatio;
            AccentColor = accent;
            BorderSecondary = Color.FromArgb(light ? (byte)140 : (byte)90, accent.R, accent.G, accent.B);
            HoverGlow = Color.FromArgb(light ? (byte)48 : (byte)60, accent.R, accent.G, accent.B);
        }

        /// <summary>Re-reads the Windows colors. Returns true when the automatic theme changed.</summary>
        internal static bool RefreshWindowsAuto()
        {
            var auto = All.First(t => t.Key == WindowsAutoKey);
            bool light = SystemTheme.AppsUseLightTheme();
            Color accent = SystemTheme.AccentColor();
            if (light == auto._autoLight && accent == auto._autoAccent) return false;
            auto.ApplyWindowsColors(light, accent);
            return true;
        }

        public static ThemePalette Get(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                if (string.Equals(key, "NeonCyber", StringComparison.OrdinalIgnoreCase)) key = "CyberHUD";
                if (string.Equals(key, "MinimalGlass", StringComparison.OrdinalIgnoreCase)) key = "GhostFloat";

                for (int i = 0; i < All.Length; i++)
                    if (string.Equals(All[i].Key, key, StringComparison.OrdinalIgnoreCase))
                        return All[i];
            }
            return All[0];
        }
    }

    public static class ConfigStore
    {
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegName = "Docklet";
        // Run values written by the builds called "Dock Studio" (and before that, plain "Dock").
        private static readonly string[] LegacyRegNames = { "DockStudio", "Dock" };
        public static string OverridePath = null;

        public static string ConfigDir
        {
            get
            {
                return AppIdentity.DataDir;
            }
        }

        public static string ConfigPath
        {
            get
            {
                if (!string.IsNullOrEmpty(OverridePath)) return OverridePath;
                return Path.Combine(ConfigDir, "docks.json");
            }
        }

        internal static AppConfig ParseBackup(string json)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var cfg = serializer.Deserialize<AppConfig>(json);
            if (cfg == null || cfg.Docks == null || cfg.Docks.Count == 0 ||
                cfg.Docks.Any(d => d == null || (d.Items != null &&
                    d.Items.Any(item => item == null || !item.Valid()))))
                throw new InvalidDataException(Localization.Text("Geçerli Dock profili bulunamadı."));
            return cfg;
        }

        private static AppConfig TryReadConfig(string path)
        {
            try { return File.Exists(path) ? ParseBackup(File.ReadAllText(path, Encoding.UTF8)) : null; }
            catch (InvalidDataException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        public static AppConfig Load()
        {
            var cfg = TryReadConfig(ConfigPath) ?? TryReadConfig(ConfigPath + ".last-good") ?? new AppConfig();
            cfg.NormalizeGameList();
            if (cfg.Docks.Count == 0)
            {
                cfg.Docks.Add(new DockProfile { Title = "Dock 1" });
            }

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < cfg.Docks.Count; i++)
            {
                var d = cfg.Docks[i];
                if (string.IsNullOrWhiteSpace(d.Id) || !ids.Add(d.Id))
                {
                    do { d.Id = Guid.NewGuid().ToString("N").Substring(0, 8); }
                    while (!ids.Add(d.Id));
                }
                if (string.IsNullOrWhiteSpace(d.Title)) d.Title = "Dock " + (i + 1);
                if (d.Items == null) d.Items = new List<DockItem>();
                NormalizeAppearance(d);
            }
            return cfg;
        }

        /// <summary>Repairs and migrates appearance values; shared by config loading and theme import.</summary>
        internal static void NormalizeAppearance(DockProfile d)
        {
            {
                if (d.VisibleSlots < 2) d.VisibleSlots = 6;
                if (d.VisibleSlots > 28) d.VisibleSlots = 28;
                if (d.IconSize < 16) d.IconSize = 16;
                if (d.IconSize > 72) d.IconSize = 72;
                if (d.OpacityPercent < 35) d.OpacityPercent = 92;
                if (d.OpacityPercent > 100) d.OpacityPercent = 100;
                if (string.IsNullOrWhiteSpace(d.Theme)) d.Theme = "MacDark";
                if (string.Equals(d.Theme, "NeonCyber", StringComparison.OrdinalIgnoreCase)) d.Theme = "CyberHUD";
                if (string.Equals(d.Theme, "MinimalGlass", StringComparison.OrdinalIgnoreCase)) d.Theme = "GhostFloat";
                if (string.IsNullOrWhiteSpace(d.FrameStyle)
                    || string.Equals(d.FrameStyle, "OpenInner", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.FrameStyle, "CurvedArch", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.FrameStyle, "MacTray", StringComparison.OrdinalIgnoreCase))
                    d.FrameStyle = "ThemeDefault";
                if (string.IsNullOrWhiteSpace(d.EffectMode)) d.EffectMode = "Hybrid3DWave";
                if (string.IsNullOrWhiteSpace(d.ReactiveMode)) d.ReactiveMode = "Off";
                if (string.Equals(d.ReactiveMode, "PrismaticFlow", StringComparison.OrdinalIgnoreCase)) d.ReactiveMode = "SpectrumWave";
                if (string.Equals(d.ReactiveMode, "ColorPingPong", StringComparison.OrdinalIgnoreCase)) d.ReactiveMode = "DualColorWave";
                if (string.Equals(d.ReactiveMode, "ProximityWake", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.ReactiveMode, "CursorSpotlight", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.ReactiveMode, "ProximityColorShift", StringComparison.OrdinalIgnoreCase)) d.ReactiveMode = "CursorRadar";
                if (string.IsNullOrWhiteSpace(d.ReactiveColorA)) d.ReactiveColorA = "Cyan";
                if (string.IsNullOrWhiteSpace(d.ReactiveColorB)) d.ReactiveColorB = "Magenta";
                d.MigrateFrameCustomColor();
                d.EnsureValidAuraColors();
                if (d.AuraSpeedPercent < 20) d.AuraSpeedPercent = 100;
                if (d.AuraSpeedPercent > 300) d.AuraSpeedPercent = 300;
                if (d.AuraGlowPercent < 0) d.AuraGlowPercent = 0;
                if (d.AuraGlowPercent > 100) d.AuraGlowPercent = 100;
                if (string.IsNullOrWhiteSpace(d.NeonColor)) d.NeonColor = "Cyan";
                if (string.IsNullOrWhiteSpace(d.IndicatorColor)) d.IndicatorColor = "Auto";
                if (string.IsNullOrWhiteSpace(d.FrameCustomColor)) d.FrameCustomColor = "Auto";
                if (string.IsNullOrWhiteSpace(d.IconShape)) d.IconShape = "Auto";
                if (string.IsNullOrWhiteSpace(d.CardBackdropMode)) d.CardBackdropMode = "Auto";
                if (string.IsNullOrWhiteSpace(d.IconThemeTint)) d.IconThemeTint = "Off";
                if (string.IsNullOrWhiteSpace(d.IconRimMode))
                {
                    if (!string.Equals(d.ReactiveMode, "Off", StringComparison.OrdinalIgnoreCase) && d.AuraAffectIcons)
                        d.IconRimMode = "AuraSync";
                    else if (d.NeonEnabled)
                        d.IconRimMode = string.Equals(d.NeonColor, "Rainbow", StringComparison.OrdinalIgnoreCase) ? "RainbowSpin" : "CometTail";
                    else
                        d.IconRimMode = "None";
                }
                d.EnsureValidIconRimColors();
                double step = d.IconSize + 15.0;
                if (d.TrackLengthPx < step * 2.0)
                    d.TrackLengthPx = Math.Max(2, d.VisibleSlots) * step;
            }
        }

        public static bool Save(AppConfig cfg)
        {
            try
            {
                string dir = Path.GetDirectoryName(ConfigPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = ConfigPath + ".tmp";
                WriteBackup(cfg, tmp);
                if (File.Exists(ConfigPath))
                {
                    string backupPath = TryReadConfig(ConfigPath) == null
                        ? ConfigPath + ".corrupt-" + Guid.NewGuid().ToString("N")
                        : ConfigPath + ".last-good";
                    File.Replace(tmp, ConfigPath, backupPath);
                }
                else File.Move(tmp, ConfigPath);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static void WriteBackup(AppConfig cfg, string path)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            File.WriteAllText(path, serializer.Serialize(cfg), Encoding.UTF8);
        }

        // Earlier builds used other value names; only treat one as ours when it starts Docklet.exe or the old Dock.exe.
        internal static bool IsOwnRunValue(object value)
        {
            var command = value as string;
            if (command == null) return false;
            string exe = command.Trim().Trim('"');
            return exe.EndsWith("\\" + AppIdentity.MainExe, StringComparison.OrdinalIgnoreCase)
                || exe.EndsWith("\\" + AppIdentity.LegacyMainExe, StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasLegacyRunValue(RegistryKey key)
        {
            foreach (string name in LegacyRegNames)
                if (IsOwnRunValue(key.GetValue(name))) return true;
            return false;
        }

        private const string StartupApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        internal static string StartupTaskName = "Docklet";

        /// <summary>Makes, reads back and removes a sign-in task under a test name; the real entries are not touched.</summary>
        internal static List<string> StartupTaskSelfCheck()
        {
            var lines = new List<string>();
            string real = StartupTaskName;
            StartupTaskName = "Docklet startup check";
            try
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                lines.Add("made: " + TrySetStartupTask(exe));
                lines.Add("seen as on: " + StartupTaskEnabled());
                dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
                service.Connect();
                dynamic task = service.GetFolder("\\").GetTask(StartupTaskName);
                lines.Add("priority: " + task.Definition.Settings.Priority + ", trigger type: " + task.Definition.Triggers.Item(1).Type
                    + ", user: " + task.Definition.Triggers.Item(1).UserId + ", args: " + task.Definition.Actions.Item(1).Arguments);
                TryDeleteStartupTask();
                lines.Add("removed: " + !StartupTaskEnabled());
            }
            catch (Exception ex) { lines.Add("error: " + ex.Message); TryDeleteStartupTask(); }
            finally { StartupTaskName = real; }
            return lines;
        }

        /// <summary>
        /// True when Docklet really starts at sign-in: its sign-in task is on, or its Run entry is there and not
        /// turned off in Task Manager's Startup apps (which keeps the entry but marks it disabled).
        /// </summary>
        public static bool IsStartupEnabled()
        {
            if (StartupTaskEnabled()) return true;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                    if (key == null || (key.GetValue(AppRegName) == null && !HasLegacyRunValue(key))) return false;
                return !RunEntryTurnedOff(AppRegName);
            }
            catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }

        /// <summary>Task Manager stores an odd first byte (3, 7…) for a startup entry the user turned off.</summary>
        private static bool RunEntryTurnedOff(string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(StartupApprovedKey, false))
            {
                var data = key == null ? null : key.GetValue(name) as byte[];
                return data != null && data.Length > 0 && (data[0] & 1) == 1;
            }
        }

        /// <summary>
        /// Starts Docklet at sign-in with a Windows sign-in task, which runs as soon as the desktop is there; Run entries
        /// are held back by Windows for a while after sign-in, so docks came late. Falls back to the Run entry when the
        /// task cannot be made.
        /// </summary>
        public static void SetStartup(bool enable)
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            bool taskMade = false;
            if (enable) taskMade = TrySetStartupTask(exe);
            else TryDeleteStartupTask();
            using (var key = Registry.CurrentUser.CreateSubKey(StartupRegKey))
            {
                if (enable && !taskMade) key.SetValue(AppRegName, "\"" + exe + "\"");
                else key.DeleteValue(AppRegName, false);
                foreach (string name in LegacyRegNames)
                    if (IsOwnRunValue(key.GetValue(name))) key.DeleteValue(name, false);
            }
            if (enable && !taskMade)
            {
                // Switched on here: clear an old "turned off" mark from Task Manager so the entry really runs.
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(StartupApprovedKey, true))
                        if (key != null && key.GetValue(AppRegName) != null) key.SetValue(AppRegName, new byte[12] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                }
                catch (Exception) { }
            }
        }

        private static string CurrentUserId
        {
            get
            {
                try
                {
                    using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                    {
                        if (id != null && id.User != null) return id.User.Value;
                    }
                }
                catch (Exception) { }
                return Environment.UserDomainName + "\\" + Environment.UserName;
            }
        }

        private static bool TrySetStartupTask(string exe)
        {
            dynamic service = null;
            try
            {
                service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
                service.Connect();
                dynamic folder = service.GetFolder("\\");
                dynamic task = service.NewTask(0);
                task.RegistrationInfo.Description = "Starts Docklet when you sign in.";
                task.Principal.UserId = CurrentUserId;
                task.Principal.LogonType = 3;          // the signed-in user, no password stored
                task.Principal.RunLevel = 0;           // not elevated
                dynamic trigger = task.Triggers.Create(9); // at sign-in
                trigger.UserId = CurrentUserId;
                dynamic action = task.Actions.Create(0);
                action.Path = exe;
                action.Arguments = "--auto";           // if Docklet is already open, stay quiet
                action.WorkingDirectory = Path.GetDirectoryName(exe);
                task.Settings.DisallowStartIfOnBatteries = false;
                task.Settings.StopIfGoingOnBatteries = false;
                task.Settings.StartWhenAvailable = true;
                task.Settings.ExecutionTimeLimit = "PT0S"; // never stopped for running long
                task.Settings.Priority = 4;            // normal priority; tasks default to below normal
                task.Settings.MultipleInstances = 2;   // ignore a second start
                task.Settings.Enabled = true;
                folder.RegisterTaskDefinition(StartupTaskName, task, 6, null, null, 3, null);
                return StartupTaskEnabled();
            }
            catch (Exception) { return false; }
            finally { if (service != null && System.Runtime.InteropServices.Marshal.IsComObject(service)) System.Runtime.InteropServices.Marshal.ReleaseComObject(service); }
        }

        private static void TryDeleteStartupTask()
        {
            dynamic service = null;
            try
            {
                service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
                service.Connect();
                service.GetFolder("\\").DeleteTask(StartupTaskName, 0);
            }
            catch (Exception) { }
            finally { if (service != null && System.Runtime.InteropServices.Marshal.IsComObject(service)) System.Runtime.InteropServices.Marshal.ReleaseComObject(service); }
        }

        /// <summary>The sign-in task is there, switched on and starts this copy of Docklet.</summary>
        internal static bool StartupTaskEnabled()
        {
            dynamic service = null;
            try
            {
                service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
                service.Connect();
                dynamic task = service.GetFolder("\\").GetTask(StartupTaskName);
                if (!(bool)task.Enabled) return false;
                foreach (dynamic action in task.Definition.Actions)
                {
                    string path = action.Path as string;
                    if (path != null && string.Equals(Path.GetFullPath(path.Trim('"')), Path.GetFullPath(Process.GetCurrentProcess().MainModule.FileName), StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                return false;
            }
            catch (Exception) { return false; }
            finally { if (service != null && System.Runtime.InteropServices.Marshal.IsComObject(service)) System.Runtime.InteropServices.Marshal.ReleaseComObject(service); }
        }

        private static string StartupFolder { get { return Environment.GetFolderPath(Environment.SpecialFolder.Startup); } }
        private static string ListenerShortcut { get { return Path.Combine(StartupFolder, "Docklet Hotkey.lnk"); } }
        // Shortcut names used by the builds called "Dock Studio"; the second, Turkish one by builds before 0.1.0.
        private static string[] LegacyListenerShortcuts
        {
            get { return new[] { Path.Combine(StartupFolder, "Dock Studio Hotkey.lnk"), Path.Combine(StartupFolder, "Dock Genel Kısayol.lnk") }; }
        }

        public static bool IsListenerStartupEnabled()
        {
            return File.Exists(ListenerShortcut) || LegacyListenerShortcuts.Any(File.Exists);
        }

        public static void SetListenerStartup(bool enable)
        {
            string helper = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppIdentity.HotkeyExe);
            ConfigureListenerShortcut(ListenerShortcut, helper, enable);
            foreach (string old in LegacyListenerShortcuts)
            {
                try { ConfigureListenerShortcut(old, helper, false); }
                catch (IOException) { } // The old name belongs to another program; leave it alone.
            }
        }

        /// <summary>
        /// After the rename to Docklet: sign-in entries left by an older build still point at Dock.exe or
        /// DockHotkey.exe. Rewrite them for this copy so sign-in keeps working, under the new names.
        /// </summary>
        public static void MigrateStartupEntries()
        {
            try
            {
                bool runLegacy;
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                    runLegacy = key != null && key.GetValue(AppRegName) == null && HasLegacyRunValue(key);
                if (runLegacy) SetStartup(true);
                // Move a working Run entry of this copy to the sign-in task, so docks come right after sign-in.
                else
                {
                    bool runOwn;
                    using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                        runOwn = key != null && IsOwnRunValue(key.GetValue(AppRegName)) && !RunEntryTurnedOff(AppRegName);
                    if (runOwn && !StartupTaskEnabled()) SetStartup(true);
                }
                if (!File.Exists(ListenerShortcut) && LegacyListenerShortcuts.Any(File.Exists)) SetListenerStartup(true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
        }

        internal static void ConfigureListenerShortcut(string path, string helper, bool enable)
        {
            if (!enable && !File.Exists(path)) return;
            if (enable && !File.Exists(helper)) throw new FileNotFoundException(AppIdentity.HotkeyExe, helper);
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            dynamic link = null;
            try
            {
                link = shell.CreateShortcut(path);
                string target = File.Exists(path) ? Path.GetFileName((string)link.TargetPath) : null;
                if (target != null && !string.Equals(target, AppIdentity.HotkeyExe, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(target, AppIdentity.LegacyHotkeyExe, StringComparison.OrdinalIgnoreCase))
                    throw new IOException(Localization.Text("Başlangıç kısayolu başka bir uygulamaya ait."));
                if (enable)
                {
                    link.TargetPath = helper;
                    link.WorkingDirectory = Path.GetDirectoryName(helper);
                    link.Save();
                }
                else File.Delete(path);
            }
            finally
            {
                if (link != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(link);
                System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
            }
        }

    }
}

