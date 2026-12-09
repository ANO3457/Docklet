using System;
using System.Collections.Generic;
using System.Linq;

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

        /// <summary>The colors that best show this look in a small preview.</summary>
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
            p.ShellAnimReverse = false;
            p.ShellAnimColors = (ShellAnimColors ?? AuraColors).ToList();
            p.FrameCustomColor = "Auto";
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
        }

        /// <summary>True when the dock already looks exactly like this preset.</summary>
        public bool Matches(DockProfile p)
        {
            return p.Theme == Theme && p.FrameStyle == FrameStyle && p.ShellFillMode == ShellFillMode &&
                p.ShellAnimation == ShellAnimation && p.IconShape == IconShape && p.CardBackdropMode == CardBackdropMode &&
                p.EffectMode == EffectMode && p.ReactiveMode == ReactiveMode && p.IconRimMode == IconRimMode &&
                p.AuraColors != null && p.AuraColors.SequenceEqual(AuraColors) &&
                p.IconRimColors != null && p.IconRimColors.SequenceEqual(IconRimColors);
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
        };
    }
}
