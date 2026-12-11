using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace DockApp
{
    /// <summary>
    /// A ready-made dock look. Applying one changes only how the dock looks: theme, frame, case, lights, rims and icon
    /// style. Shortcuts, name, position, orientation, length and behaviour switches stay as they are.
    /// </summary>
    public sealed class DesignPreset
    {
        public string Key, Name, Description;
        public string Theme, FrameStyle, ShellFillMode, ShellFillColor, GradientStart, GradientEnd;
        public string ShellAnimation = "Off";
        public int ShellAnimSpeedPercent = 100, ShellAnimIntensity = 40, ShellAnimAmount = 100;
        public string[] ShellAnimColors;
        public string IconShape, CardBackdropMode, EffectMode, ReactiveMode;
        public string[] AuraColors;
        public int AuraSpeedPercent = 100, AuraGlowPercent;
        public double OpacityPercent = 100;
        public string NeonColor, IconRimMode, IndicatorColor = "Auto";
        public string[] IconRimColors;
        public bool ShellAnimReverse;
        public string FrameCustomColor = "Auto";
        /// <summary>Sizes a saved look carries to other docks: icon size, case length and visible slots, and the name setting.
        /// Null for the ready-made looks (and looks saved before sizes were kept), which leave a dock's size alone.</summary>
        public int? IconSize, VisibleSlots;
        public double? TrackLengthPx;
        public string NameLabels;

        /// <summary>Key of the look that rolls everything at random on each click.</summary>
        public const string RandomKey = "Random";
        /// <summary>Saved looks have keys that start with this.</summary>
        public const string SavedPrefix = "Saved-";

        /// <summary>The colors that best show this look in a small preview.</summary>
        [ScriptIgnore]
        public IEnumerable<string> PreviewColors
        {
            get { return ShellAnimation != "Off" && ShellAnimColors != null ? ShellAnimColors : AuraColors; }
        }

        public void ApplyTo(DockProfile p)
        {
            p.Theme = Theme;
            p.FrameStyle = FrameStyle;
            p.ShellFillMode = ShellFillMode;
            p.ShellFillColor = ShellFillColor;
            p.GradientStart = GradientStart;
            p.GradientEnd = GradientEnd;
            p.ShellAnimation = ShellAnimation;
            p.ShellAnimSpeedPercent = ShellAnimSpeedPercent;
            p.ShellAnimIntensity = ShellAnimIntensity;
            p.ShellAnimAmount = ShellAnimAmount;
            p.ShellAnimReverse = ShellAnimReverse;
            p.ShellAnimColors = (ShellAnimColors ?? AuraColors).ToList();
            p.FrameCustomColor = string.IsNullOrEmpty(FrameCustomColor) ? "Auto" : FrameCustomColor;
            p.IconShape = IconShape;
            p.CardBackdropMode = CardBackdropMode;
            p.EffectMode = EffectMode;
            p.ReactiveMode = ReactiveMode;
            p.AuraColors = AuraColors.ToList();
            p.ReactiveColorA = AuraColors[0];
            p.ReactiveColorB = AuraColors.Length > 1 ? AuraColors[1] : AuraColors[0];
            p.AuraSpeedPercent = AuraSpeedPercent;
            p.AuraGlowPercent = AuraGlowPercent;
            p.AuraAffectFrame = true;
            p.AuraAffectIcons = true;
            p.OpacityPercent = OpacityPercent;
            p.NeonEnabled = IconRimMode != "None" && IconRimMode != "ThemeStatic";
            p.NeonColor = NeonColor;
            p.IconThemeTint = "Off";
            p.IconRimMode = IconRimMode;
            p.IconRimColors = IconRimColors.ToList();
            p.IndicatorColor = IndicatorColor;
            if (IconSize.HasValue)
            {
                p.IconSize = Math.Max(16, Math.Min(72, IconSize.Value));
                if (TrackLengthPx.HasValue && TrackLengthPx.Value > 0) p.TrackLengthPx = TrackLengthPx.Value;
                if (VisibleSlots.HasValue && VisibleSlots.Value > 0) p.VisibleSlots = VisibleSlots.Value;
                p.NameLabels = NameLabels;
            }
        }

        /// <summary>Captures a dock's current look under a name, without its shortcuts or place.</summary>
        public static DesignPreset FromProfile(string name, DockProfile p)
        {
            Func<List<string>, string[]> copy = l => (l == null || l.Count == 0) ? new[] { "Violet", "Cyan" } : l.ToArray();
            return new DesignPreset
            {
                Key = SavedPrefix + Guid.NewGuid().ToString("N").Substring(0, 10), Name = name, Description = "",
                Theme = p.Theme, FrameStyle = p.FrameStyle, ShellFillMode = p.ShellFillMode, ShellFillColor = p.ShellFillColor,
                GradientStart = p.GradientStart, GradientEnd = p.GradientEnd,
                ShellAnimation = string.IsNullOrEmpty(p.ShellAnimation) ? "Off" : p.ShellAnimation, ShellAnimSpeedPercent = p.ShellAnimSpeedPercent,
                ShellAnimIntensity = p.ShellAnimIntensity, ShellAnimAmount = p.ShellAnimAmount, ShellAnimReverse = p.ShellAnimReverse,
                ShellAnimColors = copy(p.ShellAnimColors), FrameCustomColor = p.FrameCustomColor,
                IconShape = p.IconShape, CardBackdropMode = p.CardBackdropMode, EffectMode = p.EffectMode, ReactiveMode = p.ReactiveMode,
                AuraColors = copy(p.AuraColors), AuraSpeedPercent = p.AuraSpeedPercent, AuraGlowPercent = p.AuraGlowPercent,
                OpacityPercent = p.OpacityPercent, NeonColor = p.NeonColor, IconRimMode = p.IconRimMode,
                IconRimColors = copy(p.IconRimColors), IndicatorColor = p.IndicatorColor,
                IconSize = p.IconSize, TrackLengthPx = p.TrackLengthPx, VisibleSlots = p.VisibleSlots, NameLabels = p.NameLabels
            };
        }

        /// <summary>True when a saved look still has everything it needs to be applied.</summary>
        public bool IsUsable
        {
            get
            {
                return !string.IsNullOrEmpty(Key) && !string.IsNullOrWhiteSpace(Name) && Theme != null && FrameStyle != null && ShellFillMode != null &&
                    IconShape != null && CardBackdropMode != null && EffectMode != null && ReactiveMode != null && IconRimMode != null &&
                    AuraColors != null && AuraColors.Length > 0 && IconRimColors != null && IconRimColors.Length > 0;
            }
        }

        private static readonly string[] FillModes = { "Theme", "Transparent", "Smoked", "Custom", "TwoTone", "Dotted", "Carbon", "Aurora", "Frost", "Blueprint", "Wallpaper" };
        private static readonly string[] Shapes = { "Auto", "Sharp", "Soft", "Squircle", "Pebble", "Circle" };
        private static readonly string[] Backdrops = { "None", "Auto", "TintedGlass", "Frosted", "Transparent", "AccentFill", "Outline", "Pearl" };

        /// <summary>
        /// Rolls a whole new look: theme, frame, case, animation, lights, rims, motion and every color. Colors are
        /// built around one random hue so the result still holds together.
        /// </summary>
        public static void Randomize(DockProfile p, Random rnd)
        {
            Func<string[], string> pick = a => a[rnd.Next(a.Length)];
            double baseHue = rnd.NextDouble() * 360;
            double[] offsets = pick(new[] { "analog", "triad", "split", "complement", "rainbow" }) == "analog" ? new[] { 0.0, 30, 60, -30 }
                : rnd.Next(4) == 0 ? new[] { 0.0, 120, 240 } : rnd.Next(3) == 0 ? new[] { 0.0, 150, 210 } : rnd.Next(2) == 0 ? new[] { 0.0, 180, 20 } : new[] { 0.0, 60, 120, 180, 240, 300 };
            Func<int, List<string>> colors = n =>
            {
                var list = new List<string>();
                for (int i = 0; i < n; i++)
                    list.Add(Hsv(baseHue + offsets[i % offsets.Length] + rnd.Next(-12, 13), 0.55 + rnd.NextDouble() * 0.4, 0.8 + rnd.NextDouble() * 0.2));
                return list;
            };
            p.Theme = ThemePalette.All[rnd.Next(ThemePalette.All.Length)].Key;
            p.FrameStyle = FrameStylePreset.All[rnd.Next(FrameStylePreset.All.Length)].Key;
            p.ShellFillMode = pick(FillModes);
            p.ShellFillColor = Hsv(baseHue, 0.5, 0.12 + rnd.NextDouble() * 0.12);
            p.GradientStart = Hsv(baseHue, 0.6, 0.35);
            p.GradientEnd = Hsv(baseHue + offsets[1], 0.6, 0.3);
            p.ShellAnimation = rnd.Next(6) == 0 ? "Off" : ShellAnimator.Modes[rnd.Next(ShellAnimator.Modes.Length)];
            p.ShellAnimSpeedPercent = rnd.Next(40, 161);
            p.ShellAnimIntensity = rnd.Next(35, 81);
            p.ShellAnimAmount = rnd.Next(60, 151);
            p.ShellAnimReverse = rnd.Next(2) == 0;
            p.ShellAnimColors = colors(rnd.Next(2, 6));
            p.FrameCustomColor = "Auto";
            p.IconShape = pick(Shapes);
            p.CardBackdropMode = pick(Backdrops);
            p.EffectMode = EffectPreset.All[rnd.Next(EffectPreset.All.Length)].Key;
            // "Fareyle uyan" hides the whole dock, icons too, while the pointer is away; a random roll must never
            // leave someone with a dock that seems to have lost its icons.
            var lights = AuraModePreset.All.Where(m => m.Key != "Off" && m.Key != "DockBreathe").ToArray();
            p.ReactiveMode = lights[rnd.Next(lights.Length)].Key;
            p.AuraColors = colors(rnd.Next(2, 6));
            p.ReactiveColorA = p.AuraColors[0];
            p.ReactiveColorB = p.AuraColors[1];
            p.AuraSpeedPercent = rnd.Next(40, 151);
            p.AuraGlowPercent = rnd.Next(10, 81);
            p.AuraAffectFrame = true;
            p.AuraAffectIcons = true;
            p.OpacityPercent = rnd.Next(88, 101);
            var rims = IconRimPreset.All.Select(m => m.Key).ToArray();
            p.IconRimMode = rims[rnd.Next(rims.Length)];
            p.IconRimColors = colors(rnd.Next(2, 5));
            p.NeonEnabled = p.IconRimMode != "None" && p.IconRimMode != "ThemeStatic";
            p.NeonColor = p.IconRimColors[0];
            p.IconThemeTint = "Off";
            p.IndicatorColor = p.AuraColors[0];
        }

        private static string Hsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360;
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return string.Format("#{0:X2}{1:X2}{2:X2}", (int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255), (int)Math.Round((b + m) * 255));
        }

        /// <summary>True when the dock already looks exactly like this preset.</summary>
        public bool Matches(DockProfile p)
        {
            return p.Theme == Theme && p.FrameStyle == FrameStyle && p.ShellFillMode == ShellFillMode &&
                p.ShellAnimation == ShellAnimation && p.IconShape == IconShape && p.CardBackdropMode == CardBackdropMode &&
                p.EffectMode == EffectMode && p.ReactiveMode == ReactiveMode && p.IconRimMode == IconRimMode &&
                p.AuraColors != null && p.AuraColors.SequenceEqual(AuraColors) &&
                p.IconRimColors != null && p.IconRimColors.SequenceEqual(IconRimColors) &&
                (!IconSize.HasValue || p.IconSize == IconSize.Value);
        }

        public static readonly DesignPreset[] All =
        {
            new DesignPreset
            {
                Key = "Magma", Name = "Magma", Description = "Sıvı cam, turuncu ve sarı ışık; kasa fare gelince uyanır.",
                Theme = "LiquidGlass", FrameStyle = "SpineRail", ShellFillMode = "Transparent", ShellFillColor = "#680004",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Squircle", CardBackdropMode = "None",
                EffectMode = "MacClassicLift", ReactiveMode = "CursorStealthWake",
                AuraColors = new[] { "MagmaOrange", "CyberYellow", "AuroraRGB" }, AuraSpeedPercent = 56, AuraGlowPercent = 30,
                NeonColor = "IceCyan", IconRimMode = "AuraSync", IconRimColors = new[] { "IceCyan", "Periwinkle" }, IndicatorColor = "Ultraviolet"
            },
            new DesignPreset
            {
                Key = "SolarEmber", Name = "Güneş közü", Description = "Turuncu kuzey ışıkları, tek neon ray ve büyüteç efekti.",
                Theme = "SolarEmber", FrameStyle = "SpineRail", ShellFillMode = "Transparent", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Auto", CardBackdropMode = "None",
                EffectMode = "Magnify", ReactiveMode = "AuroraBorealis",
                AuraColors = new[] { "MagmaOrange", "Gold", "Flame" }, AuraGlowPercent = 80,
                NeonColor = "MagmaOrange", IconRimMode = "None", IconRimColors = new[] { "MagmaOrange", "Gold" }
            },
            new DesignPreset
            {
                Key = "VioletNeon", Name = "Mor neon", Description = "Koyu kasa, çift neon çerçeve ve nefes alan mor simge kenarları.",
                Theme = "SolarEmber", FrameStyle = "DoubleNeonFrame", ShellFillMode = "Custom", ShellFillColor = "#100E14",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Auto", CardBackdropMode = "None",
                EffectMode = "Hybrid3DWave", ReactiveMode = "DualColorWave",
                AuraColors = new[] { "Ultraviolet", "Ultraviolet", "CyberYellow", "SunsetRGB", "Crimson" }, OpacityPercent = 94,
                NeonColor = "Purple", IconRimMode = "SoftBreathing", IconRimColors = new[] { "Purple", "Violet", "Flame", "Purple", "Violet", "Flame" }
            },
            new DesignPreset
            {
                Key = "NightIslands", Name = "Gece adaları", Description = "Koyu Windows görünümü, yuvarlak simgeler ve renk renk ışıltı.",
                Theme = "Win11Dark", FrameStyle = "FloatingIslands", ShellFillMode = "Theme", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Circle", CardBackdropMode = "None",
                EffectMode = "Magnify", ReactiveMode = "SpectrumWave",
                AuraColors = new[] { "IceCyan", "Cobalt", "Periwinkle" }, AuraGlowPercent = 21,
                NeonColor = "Crimson", IconRimMode = "ColorTwinkle",
                IconRimColors = new[] { "Crimson", "Purple", "SunsetRGB", "Violet", "LaserCyan", "CyberYellow", "ElectricBlue" }, IndicatorColor = "Magenta"
            },
            new DesignPreset
            {
                Key = "EmberScanner", Name = "Kor tarayıcı", Description = "Duvar kağıdı tonunda kasa, kesik neon çerçeve ve fareyi izleyen ateş tarayıcısı.",
                Theme = "LiquidGlass", FrameStyle = "DashedNeon", ShellFillMode = "Wallpaper", ShellFillColor = "#544568",
                GradientStart = "#90209F", GradientEnd = "#BA9D05", IconShape = "Pebble", CardBackdropMode = "Transparent",
                EffectMode = "Hybrid3DWave", ReactiveMode = "DockBreathe",
                ShellAnimation = "Visor", ShellAnimIntensity = 50, ShellAnimColors = new[] { "#FF4800", "#FF8A00", "#FFC300", "#D00000" },
                AuraColors = new[] { "#FF1611", "Amber" },
                NeonColor = "IceCyan", IconRimMode = "AuraSync", IconRimColors = new[] { "IceCyan", "Periwinkle" }, IndicatorColor = "Gold"
            },
            new DesignPreset
            {
                Key = "VioletBubbles", Name = "Mor baloncuklar", Description = "Yüzen adalar, ağır süzülen mor baloncuklar; simgeler fare yaklaşınca belirir.",
                Theme = "LiquidGlass", FrameStyle = "FloatingIslands", ShellFillMode = "Theme", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Soft", CardBackdropMode = "Transparent",
                EffectMode = "FishEye", ReactiveMode = "StaticLight",
                ShellAnimation = "Bubbles", ShellAnimSpeedPercent = 33, ShellAnimIntensity = 56, ShellAnimAmount = 106,
                ShellAnimColors = new[] { "#2E1A87", "#7B2CBF", "#C77DFF", "#48BFE3", "#F72585" },
                AuraColors = new[] { "CyberRGB", "#8848DA", "#C854FE" }, AuraSpeedPercent = 51, OpacityPercent = 94,
                NeonColor = "CyberRGB", IconRimMode = "ApproachReveal", IconRimColors = new[] { "CyberRGB", "Amber", "CyberRGB", "Amber" }, IndicatorColor = "Gold"
            },
            // Lively looks: brighter colors and more movement.
            new DesignPreset
            {
                Key = "NeonParty", Name = "Neon parti", Description = "Akan RGB kasa, dönen gökkuşağı kenarlar ve nabız gibi atan neon ışık.",
                Theme = "CyberHUD", FrameStyle = "DoubleNeonFrame", ShellFillMode = "Smoked", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Squircle", CardBackdropMode = "None",
                EffectMode = "CrispPop", ReactiveMode = "CyberPulse",
                ShellAnimation = "RgbFlow", ShellAnimSpeedPercent = 120, ShellAnimIntensity = 60, ShellAnimColors = new[] { "#00F0FF", "#FF2BD6", "#7C3AED" },
                AuraColors = new[] { "LaserCyan", "Magenta", "Ultraviolet" }, AuraSpeedPercent = 120, AuraGlowPercent = 60,
                NeonColor = "LaserCyan", IconRimMode = "RainbowSpin", IconRimColors = new[] { "LaserCyan", "Magenta" }, IndicatorColor = "LaserCyan"
            },
            new DesignPreset
            {
                Key = "AuroraDance", Name = "Kuzey ışığı dansı", Description = "Kapsülde dalgalanan kuzey ışıkları, dalga hareketi ve kuyruklu kenarlar.",
                Theme = "ArcticAurora", FrameStyle = "CapsulePill", ShellFillMode = "Theme", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Circle", CardBackdropMode = "None",
                EffectMode = "MacWave", ReactiveMode = "AuroraBorealis",
                ShellAnimation = "Aurora", ShellAnimIntensity = 65, ShellAnimColors = new[] { "#00F5A0", "#00D9F5", "#7B61FF", "#C3F0CA" },
                AuraColors = new[] { "AuroraRGB", "AquaMint", "Violet" }, AuraGlowPercent = 55,
                NeonColor = "AquaMint", IconRimMode = "CometTail", IconRimColors = new[] { "AquaMint", "Violet" }, IndicatorColor = "AquaMint"
            },
            new DesignPreset
            {
                Key = "RetroWave", Name = "Retro dalga", Description = "Mor-pembe geçişli zırh kasa, müziğe oynar gibi ekolayzer ve ikiz kuyruklu yıldız.",
                Theme = "Synthwave", FrameStyle = "HexTech", ShellFillMode = "TwoTone", ShellFillColor = "#544568",
                GradientStart = "#2B1055", GradientEnd = "#D53A9D", IconShape = "Soft", CardBackdropMode = "None",
                EffectMode = "Hybrid3DWave", ReactiveMode = "PrismChase",
                ShellAnimation = "Equalizer", ShellAnimSpeedPercent = 110, ShellAnimIntensity = 65, ShellAnimColors = new[] { "#FF6AD5", "#C774E8", "#AD8CFF", "#8795E8", "#94D0FF" },
                AuraColors = new[] { "HotPink", "Violet", "ElectricBlue" }, AuraGlowPercent = 50,
                NeonColor = "HotPink", IconRimMode = "TwinComet", IconRimColors = new[] { "HotPink", "ElectricBlue" }, IndicatorColor = "HotPink"
            },
            new DesignPreset
            {
                Key = "FireIce", Name = "Ateş ve buz", Description = "Karbon kasada plazma, sıcak-soğuk ışık ve içi dolan neon kenarlar.",
                Theme = "CarbonROG", FrameStyle = "SplitSideRails", ShellFillMode = "Carbon", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Sharp", CardBackdropMode = "None",
                EffectMode = "GlowFocus", ReactiveMode = "FireAndIce",
                ShellAnimation = "Plasma", ShellAnimSpeedPercent = 90, ShellAnimIntensity = 60, ShellAnimColors = new[] { "#FF4D00", "#FFB000", "#00C2FF", "#7DF9FF" },
                AuraColors = new[] { "FireIceRGB", "Flame", "IceCyan" }, AuraGlowPercent = 55,
                NeonColor = "Flame", IconRimMode = "LiquidNeonFill", IconRimColors = new[] { "Flame", "IceCyan" }, IndicatorColor = "IceCyan"
            },
            new DesignPreset
            {
                Key = "MatrixRain", Name = "Matrix yağmuru", Description = "Koyu yeşil kasada yağan kod damlaları, tarayıcı ışık ve lazer köşeler.",
                Theme = "EmeraldMatrix", FrameStyle = "OutlineOnly", ShellFillMode = "Custom", ShellFillColor = "#04100A",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Sharp", CardBackdropMode = "None",
                EffectMode = "SpotlightZoom", ReactiveMode = "ScannerComet",
                ShellAnimation = "Rain", ShellAnimSpeedPercent = 120, ShellAnimIntensity = 65, ShellAnimColors = new[] { "#00FF41", "#008F11", "#A8FF60" },
                AuraColors = new[] { "MatrixGreen", "ToxicGreen" }, AuraGlowPercent = 50,
                NeonColor = "MatrixGreen", IconRimMode = "LaserBrackets", IconRimColors = new[] { "MatrixGreen", "Lime" }, IndicatorColor = "MatrixGreen"
            },
            new DesignPreset
            {
                Key = "GalaxyComet", Name = "Galaksi kuyruklu yıldızı", Description = "Kuzey ışıklı cam şeritte süzülen kuyruklu yıldızlar ve şok dalgası.",
                Theme = "HoloPrism", FrameStyle = "GlassBar", ShellFillMode = "Aurora", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Pebble", CardBackdropMode = "None",
                EffectMode = "Barrel3D", ReactiveMode = "ShockwaveRipple",
                ShellAnimation = "Comet", ShellAnimSpeedPercent = 110, ShellAnimIntensity = 65, ShellAnimColors = new[] { "#FFD166", "#EF476F", "#8338EC", "#3A86FF" },
                AuraColors = new[] { "Gold", "HotPink", "RoyalBlue" }, AuraGlowPercent = 50,
                NeonColor = "Gold", IconRimMode = "HoverComet", IconRimColors = new[] { "Gold", "RoyalBlue" }, IndicatorColor = "Gold"
            },
            // Calm looks: soft colors, slow motion and low glow that are easy on the eyes.
            new DesignPreset
            {
                Key = "LavenderMist", Name = "Lavanta sisi", Description = "Füme kapsül, yavaşça akan lila kuzey ışıkları ve yumuşak simge parıltısı.",
                Theme = "MacDark", FrameStyle = "CapsulePill", ShellFillMode = "Smoked", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Squircle", CardBackdropMode = "None",
                EffectMode = "Breeze", ReactiveMode = "CalmFade",
                ShellAnimation = "Aurora", ShellAnimSpeedPercent = 50, ShellAnimIntensity = 30, ShellAnimColors = new[] { "#B8A9E3", "#9FB4E8", "#E3C7F0" },
                AuraColors = new[] { "PastelLilac", "MatteLavender", "Periwinkle" }, AuraSpeedPercent = 60, AuraGlowPercent = 25,
                NeonColor = "PastelLilac", IconRimMode = "HoverGlow", IconRimColors = new[] { "PastelLilac", "Periwinkle" }, IndicatorColor = "PastelLilac"
            },
            new DesignPreset
            {
                Key = "SageCalm", Name = "Adaçayı", Description = "Buzlu cam şerit, mat yeşil tonlar ve yavaşça nefes alan kasa.",
                Theme = "Win11Dark", FrameStyle = "GlassBar", ShellFillMode = "Smoked", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Soft", CardBackdropMode = "None",
                EffectMode = "Magnify", ReactiveMode = "SingleBreathe",
                ShellAnimation = "Breathe", ShellAnimSpeedPercent = 50, ShellAnimIntensity = 30, ShellAnimColors = new[] { "#8FB996", "#A7C4A0", "#6B9080" },
                AuraColors = new[] { "MatteSage", "MatteOlive" }, AuraSpeedPercent = 50, AuraGlowPercent = 20,
                NeonColor = "MatteSage", IconRimMode = "None", IconRimColors = new[] { "MatteSage", "MatteOlive" }, IndicatorColor = "MatteSage"
            },
            new DesignPreset
            {
                Key = "OceanBreeze", Name = "Okyanus esintisi", Description = "Derin mavi kapsül, ağır dalgalar ve nefes alan su yeşili kenarlar.",
                Theme = "DeepOcean", FrameStyle = "CapsulePill", ShellFillMode = "Theme", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Circle", CardBackdropMode = "None",
                EffectMode = "MacWave", ReactiveMode = "AuroraBorealis",
                ShellAnimation = "Waves", ShellAnimSpeedPercent = 50, ShellAnimIntensity = 30, ShellAnimColors = new[] { "#4EA8DE", "#56CFE1", "#72EFDD" },
                AuraColors = new[] { "MatteSteelBlue", "AquaMint", "IceCyan" }, AuraSpeedPercent = 50, AuraGlowPercent = 25,
                NeonColor = "AquaMint", IconRimMode = "SoftBreathing", IconRimColors = new[] { "AquaMint", "IceCyan" }, IndicatorColor = "AquaMint"
            },
            new DesignPreset
            {
                Key = "CottonCandy", Name = "Pamuk şeker", Description = "Pastel pembe ve mavi; ateş böcekleri süzülür, simgeler hafifçe ışıldar.",
                Theme = "SakuraBlossom", FrameStyle = "CapsulePill", ShellFillMode = "Smoked", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Pebble", CardBackdropMode = "None",
                EffectMode = "HopHover", ReactiveMode = "PastelDream",
                ShellAnimation = "Fireflies", ShellAnimSpeedPercent = 60, ShellAnimIntensity = 35, ShellAnimColors = new[] { "#FFC8DD", "#BDE0FE", "#CDB4DB" },
                AuraColors = new[] { "Sakura", "PastelLilac", "MatteDustyRose" }, AuraSpeedPercent = 60, AuraGlowPercent = 30,
                NeonColor = "Sakura", IconRimMode = "Twinkle", IconRimColors = new[] { "Sakura", "PastelLilac" }, IndicatorColor = "Sakura"
            },
            new DesignPreset
            {
                Key = "WarmSand", Name = "Kum ve kahve", Description = "Kabartmalı tepsi, sıcak kum tonları; animasyon yok, dikkat dağıtmaz.",
                Theme = "ObsidianGold", FrameStyle = "BevelSlab", ShellFillMode = "Smoked", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Soft", CardBackdropMode = "None",
                EffectMode = "GlowFocus", ReactiveMode = "CalmFade",
                AuraColors = new[] { "MatteSand", "Champagne", "MatteTerracotta" }, AuraSpeedPercent = 50, AuraGlowPercent = 20,
                NeonColor = "Champagne", IconRimMode = "HoverGlow", IconRimColors = new[] { "Champagne", "MatteSand" }, IndicatorColor = "Champagne"
            },
            new DesignPreset
            {
                Key = "NightBlue", Name = "Gece mavisi", Description = "İnce çizgili koyu kasa, sakin yıldızlar ve yavaş nefes alan mavi ışık.",
                Theme = "TokyoNight", FrameStyle = "OutlineOnly", ShellFillMode = "Theme", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Squircle", CardBackdropMode = "None",
                EffectMode = "Magnify", ReactiveMode = "DualBreathe",
                ShellAnimation = "Stars", ShellAnimSpeedPercent = 50, ShellAnimIntensity = 30, ShellAnimColors = new[] { "#A9B8FF", "#7AA2F7", "#BB9AF7" },
                AuraColors = new[] { "MatteNavy", "Periwinkle" }, AuraSpeedPercent = 45, AuraGlowPercent = 20,
                NeonColor = "Periwinkle", IconRimMode = "None", IconRimColors = new[] { "Periwinkle", "MatteNavy" }, IndicatorColor = "Periwinkle"
            },
            new DesignPreset
            {
                Key = "PeachLava", Name = "Şeftali lambası", Description = "Sıcak şeftali tonları, yavaşça yükselip alçalan lav damlaları.",
                Theme = "SakuraBlossom", FrameStyle = "CapsulePill", ShellFillMode = "Smoked", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Pebble", CardBackdropMode = "None",
                EffectMode = "HopHover", ReactiveMode = "CalmFade",
                ShellAnimation = "Lava", ShellAnimSpeedPercent = 55, ShellAnimIntensity = 60, ShellAnimColors = new[] { "#FFB38A", "#FF8FA3", "#FFD6A5" },
                AuraColors = new[] { "MatteTerracotta", "MatteDustyRose", "Champagne" }, AuraSpeedPercent = 50, AuraGlowPercent = 20,
                NeonColor = "MatteDustyRose", IconRimMode = "HoverGlow", IconRimColors = new[] { "MatteDustyRose", "Champagne" }, IndicatorColor = "Champagne"
            },
            new DesignPreset
            {
                Key = "RainyCafe", Name = "Yağmurlu kafe", Description = "Kehribar ışıklar önünde camdan süzülen damlalar, sıcak ve dingin.",
                Theme = "ObsidianGold", FrameStyle = "GlassBar", ShellFillMode = "Smoked", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Soft", CardBackdropMode = "None",
                EffectMode = "Magnify", ReactiveMode = "SingleBreathe",
                ShellAnimation = "GlassRain", ShellAnimSpeedPercent = 60, ShellAnimIntensity = 60, ShellAnimColors = new[] { "#E0A458", "#C97B63", "#F2D0A4" },
                AuraColors = new[] { "Champagne", "MatteSand" }, AuraSpeedPercent = 45, AuraGlowPercent = 20,
                NeonColor = "Champagne", IconRimMode = "None", IconRimColors = new[] { "Champagne", "MatteSand" }, IndicatorColor = "Champagne"
            },
            new DesignPreset
            {
                Key = "MintSea", Name = "Nane denizi", Description = "Açık turkuaz gökyüzü, solgun bir güneş ve ağır ağır gelen dalgalar.",
                Theme = "DeepOcean", FrameStyle = "CapsulePill", ShellFillMode = "Theme", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Circle", CardBackdropMode = "None",
                EffectMode = "MacWave", ReactiveMode = "CalmFade",
                ShellAnimation = "Sea", ShellAnimSpeedPercent = 55, ShellAnimIntensity = 65, ShellAnimColors = new[] { "#9EE6D8", "#5FC4C4", "#FFF1B5" },
                AuraColors = new[] { "AquaMint", "IceCyan" }, AuraSpeedPercent = 45, AuraGlowPercent = 20,
                NeonColor = "AquaMint", IconRimMode = "SoftBreathing", IconRimColors = new[] { "AquaMint", "IceCyan" }, IndicatorColor = "AquaMint"
            },
            new DesignPreset
            {
                Key = "AutumnLeaves", Name = "Sonbahar", Description = "Hardal ve kiremit tonları, dönerek süzülen yapraklar.",
                Theme = "Win11Dark", FrameStyle = "BevelSlab", ShellFillMode = "Smoked", ShellFillColor = "#544568",
                GradientStart = "#544568", GradientEnd = "#204B66", IconShape = "Squircle", CardBackdropMode = "None",
                EffectMode = "Breeze", ReactiveMode = "CalmFade",
                ShellAnimation = "Leaves", ShellAnimSpeedPercent = 55, ShellAnimIntensity = 60, ShellAnimColors = new[] { "#7A8450", "#E9A23B", "#C8553D", "#F4D35E" },
                AuraColors = new[] { "MatteOlive", "MatteTerracotta", "MatteSand" }, AuraSpeedPercent = 45, AuraGlowPercent = 20,
                NeonColor = "MatteSand", IconRimMode = "HoverGlow", IconRimColors = new[] { "MatteSand", "MatteTerracotta" }, IndicatorColor = "MatteSand"
            },
        };
    }
}
