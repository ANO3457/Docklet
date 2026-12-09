using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfColor = System.Windows.Media.Color;

namespace DockApp
{
    public class AuraModePreset
    {
        public string Key { get; set; }
        private string _displayName;
        public string DisplayName { get { return _displayName == null ? null : Localization.Text(_displayName); } set { _displayName = value; } }
        private string _description;
        public string Description { get { return _description == null ? null : Localization.Text(_description); } set { _description = value; } }
        private string _badge;
        public string Badge { get { return _badge == null ? null : Localization.Text(_badge); } set { _badge = value; } }
        public bool IsSingleColor { get { return Key == "SingleBreathe" || Key == "StaticLight"; } }
        public bool UsesCustomColors { get; set; }
        public bool IsStealthReactive { get; set; }

        public static readonly AuraModePreset[] All = new AuraModePreset[]
        {
            new AuraModePreset
            {
                Key = "Off",
                DisplayName = "Kapalı",
                Description = "Dinamik ışık kapalı; seçili tema ve sabit kasa rengi kullanılır.",
                Badge = "Sabit",
                UsesCustomColors = false
            },
            new AuraModePreset
            {
                Key = "StaticLight",
                DisplayName = "Sabit Işık",
                Description = "Kasa çizgisi ve ray seçtiğin tek renkte sabit parlar; hareket etmez.",
                Badge = "Tek renk",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "SpectrumWave",
                DisplayName = "Gökkuşağı Dalgası",
                Description = "Tam spektrum renk dalgası kasa boyunca kesintisiz akar.",
                Badge = "RGB",
                UsesCustomColors = false
            },
            new AuraModePreset
            {
                Key = "PrismChase",
                DisplayName = "Prizma Kovalama",
                Description = "Sıkı renk bantları kasa boyunca birbirini takip eder.",
                Badge = "RGB",
                UsesCustomColors = false
            },
            new AuraModePreset
            {
                Key = "AuroraBorealis",
                DisplayName = "Kuzey Işıkları",
                Description = "Zümrüt, turkuaz ve mor tonlarında yumuşak dalgalanma.",
                Badge = "RGB",
                UsesCustomColors = false
            },
            new AuraModePreset
            {
                Key = "FireAndIce",
                DisplayName = "Ateş ve Buz",
                Description = "Bir uçtan sıcak kor tonları, diğer uçtan soğuk buz tonları akar.",
                Badge = "RGB",
                UsesCustomColors = false
            },
            new AuraModePreset
            {
                Key = "PastelDream",
                DisplayName = "Pastel Geçiş",
                Description = "Düşük doygunluklu yumuşak pastel renk geçişi.",
                Badge = "RGB",
                UsesCustomColors = false
            },
            new AuraModePreset
            {
                Key = "CursorPrismRGB",
                DisplayName = "Fare Gökkuşağı İzi",
                Description = "Boşta gizlenir; fare yaklaşınca prizma renkli iz bırakır.",
                Badge = "Fare",
                UsesCustomColors = false,
                IsStealthReactive = true
            },
            new AuraModePreset
            {
                Key = "DualColorWave",
                DisplayName = "Çoklu Renk Dalgası",
                Description = "Seçilen 2–7 renk arasında ileri-geri yumuşak dalga akışı.",
                Badge = "2–7 Renk",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "DockBreathe",
                DisplayName = "Fareyle uyan",
                Description = "Fare yaklaşınca Dock belirir ve ışık imleci takip eder. Uzaklaşınca simgelerle birlikte uykuya geçer.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "SingleBreathe",
                DisplayName = "Tek Renk Nefes",
                Description = "Kasa ışığı seçtiğin renkte yavaşça parlar ve söner.",
                Badge = "Tek renk",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "DualBreathe",
                DisplayName = "Senkron Nefes",
                Description = "Tüm kasa seçilen 2–7 renk arasında eşzamanlı nefes alır.",
                Badge = "2–7 Renk",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "CalmFade",
                DisplayName = "Sessiz Renk Geçişi",
                Description = "Tüm kasa seçtiğin renkler arasında çok yavaş, fark ettirmeden geçer; göz yormaz.",
                Badge = "2–7 Renk",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "ScannerComet",
                DisplayName = "Tarayıcı Işık",
                Description = "Uçtan uca hareket eden ışık çekirdeği ve renkli kuyruk.",
                Badge = "2–7 Renk",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "CyberPulse",
                DisplayName = "Karşıt Plazma",
                Description = "Seçilen renkler ters yönlü iki dalga halinde kesişir.",
                Badge = "2–7 Renk",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "CursorRadar",
                DisplayName = "Fare Takip İzi",
                Description = "1. renk zemininde farenin geçtiği yerde çoklu renk izi oluşur.",
                Badge = "Fare",
                UsesCustomColors = true
            },
            new AuraModePreset
            {
                Key = "CursorStealthWake",
                DisplayName = "Karanlıktan Uyanan Fare Işığı",
                Description = "Boşta gizlenir; farenin altında 1. renk, çevresinde diğer renkler uyanır.",
                Badge = "Fare",
                UsesCustomColors = true,
                IsStealthReactive = true
            },
            new AuraModePreset
            {
                Key = "ShockwaveRipple",
                DisplayName = "Tıklama Şok Dalgası",
                Description = "Seçim, tıklama ve tekerlek hareketiyle yayılan renk halkaları.",
                Badge = "Fare",
                UsesCustomColors = true
            }
        };

        public static AuraModePreset Get(string key)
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

    internal static class AuraColorMath
    {
        public static WpfColor FromHsv(double h, double s, double v)
        {
            h = ((h % 360.0) + 360.0) % 360.0;
            if (s < 0.0) s = 0.0; if (s > 1.0) s = 1.0;
            if (v < 0.0) v = 0.0; if (v > 1.0) v = 1.0;

            double c = v * s;
            double x = c * (1.0 - Math.Abs(((h / 60.0) % 2.0) - 1.0));
            double m = v - c;

            double r1, g1, b1;
            if (h < 60.0)       { r1 = c; g1 = x; b1 = 0; }
            else if (h < 120.0) { r1 = x; g1 = c; b1 = 0; }
            else if (h < 180.0) { r1 = 0; g1 = c; b1 = x; }
            else if (h < 240.0) { r1 = 0; g1 = x; b1 = c; }
            else if (h < 300.0) { r1 = x; g1 = 0; b1 = c; }
            else                { r1 = c; g1 = 0; b1 = x; }

            return WpfColor.FromRgb(
                (byte)Math.Round((r1 + m) * 255.0),
                (byte)Math.Round((g1 + m) * 255.0),
                (byte)Math.Round((b1 + m) * 255.0));
        }

        public static WpfColor MixVibrant(WpfColor a, WpfColor b, double t)
        {
            if (t <= 0.0) return a;
            if (t >= 1.0) return b;

            double ar = a.R / 255.0, ag = a.G / 255.0, ab = a.B / 255.0;
            double br = b.R / 255.0, bg = b.G / 255.0, bb = b.B / 255.0;

            double rr = Math.Sqrt(ar * ar * (1.0 - t) + br * br * t);
            double gg = Math.Sqrt(ag * ag * (1.0 - t) + bg * bg * t);
            double bb2 = Math.Sqrt(ab * ab * (1.0 - t) + bb * bb * t);

            return WpfColor.FromRgb(
                (byte)Math.Min(255, Math.Round(rr * 255.0)),
                (byte)Math.Min(255, Math.Round(gg * 255.0)),
                (byte)Math.Min(255, Math.Round(bb2 * 255.0)));
        }

        public static WpfColor ScaleBrightness(WpfColor c, double brightness)
        {
            if (brightness < 0.0) brightness = 0.0;
            if (brightness > 1.35) brightness = 1.35;
            return WpfColor.FromRgb(
                (byte)Math.Min(255, Math.Round(c.R * brightness)),
                (byte)Math.Min(255, Math.Round(c.G * brightness)),
                (byte)Math.Min(255, Math.Round(c.B * brightness)));
        }

        // Smooth back-and-forth (Git-Gel: 0 -> 1 -> ... -> N-1 -> ... -> 1 -> 0) across 2..7 colors!
        public static WpfColor SamplePingPong(WpfColor[] cols, int count, double pos)
        {
            if (cols == null || count <= 0) return WpfColor.FromRgb(34, 211, 238);
            if (count == 1) return cols[0];

            double span = count - 1.0;
            double period = 2.0 * span;
            double m = ((pos % period) + period) % period;
            double idxFloat = (m <= span) ? m : (period - m);

            int i0 = (int)Math.Floor(idxFloat);
            if (i0 < 0) return cols[0];
            if (i0 >= count - 1) return cols[count - 1];

            double f = idxFloat - i0;
            f = f * f * (3.0 - 2.0 * f); // Smoothstep dwell on each color stop!
            return MixVibrant(cols[i0], cols[i0 + 1], f);
        }

        // Clamped [0..1] multi-stop thermal/spatial gradient across cols[0] .. cols[count-1]
        public static WpfColor SampleGradientClamped(WpfColor[] cols, int count, double t)
        {
            if (cols == null || count <= 0) return WpfColor.FromRgb(34, 211, 238);
            if (count == 1 || t <= 0.0) return cols[0];
            if (t >= 1.0) return cols[count - 1];

            double scaled = t * (count - 1);
            int i0 = (int)Math.Floor(scaled);
            if (i0 >= count - 1) return cols[count - 1];
            double f = scaled - i0;
            return MixVibrant(cols[i0], cols[i0 + 1], f);
        }

        /// <summary>Lowest brightness of the single-color breath, so the case keeps a soft glow instead of going black.</summary>
        public const double SingleBreatheFloor = 0.32;

        /// <summary>Brightness of the single-color breath: eased between the floor and full color, never fully dark.</summary>
        public static double SingleBreatheLevel(double phase)
        {
            double t = (1.0 - Math.Cos(phase)) * 0.5;
            double eased = t * t * (3.0 - 2.0 * t);
            return SingleBreatheFloor + (1.0 - SingleBreatheFloor) * eased;
        }

        /// <summary>Calm brightness of the quiet color fade: soft enough to sit in the corner of the eye.</summary>
        public const double CalmFadeLevel = 0.62;

        /// <summary>
        /// Quiet color fade: the whole case glides from one chosen color to the next, about 12 seconds per
        /// color at normal speed, lingering on each. The cycle length is a whole number of colors that fits the
        /// phase wrap exactly, so the fade never jumps.
        /// </summary>
        public static WpfColor CalmFadeColor(WpfColor[] palette, int count, double phase)
        {
            if (palette == null || count <= 0) return ScaleBrightness(WpfColor.FromRgb(34, 211, 238), CalmFadeLevel);
            if (count == 1) return ScaleBrightness(palette[0], CalmFadeLevel);
            double steps = count * Math.Max(1.0, Math.Round(72.0 / count));
            double pos = (((phase / (Math.PI * 400.0)) * steps) % count + count) % count;
            int i0 = (int)Math.Floor(pos) % count;
            int i1 = (i0 + 1) % count;
            double f = pos - Math.Floor(pos);
            f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0); // smootherstep: long rest on each color
            return ScaleBrightness(MixVibrant(palette[i0], palette[i1], f), CalmFadeLevel);
        }

        public static WpfColor SampleZone(
            string mode,
            double u,
            double phase,
            WpfColor[] palette,
            int paletteCount,
            double cursorU,
            double cursorProximity,
            double trailHeat,
            double rippleEnergy,
            out double alphaBoost)
        {
            alphaBoost = 1.0;
            if (u < 0.0) u = 0.0;
            if (u > 1.0) u = 1.0;

            WpfColor col0 = (palette != null && paletteCount > 0) ? palette[0] : WpfColor.FromRgb(34, 211, 238);

            // ==================== 1. SELF-CONTAINED FIXED RGB MODES ====================
            if (string.Equals(mode, "SpectrumWave", StringComparison.OrdinalIgnoreCase))
            {
                return FromHsv(u * 260.0 - phase * 95.0, 0.94, 1.0);
            }

            if (string.Equals(mode, "PrismChase", StringComparison.OrdinalIgnoreCase))
            {
                return FromHsv(u * 720.0 - phase * 185.0, 0.98, 1.0);
            }

            if (string.Equals(mode, "AuroraBorealis", StringComparison.OrdinalIgnoreCase))
            {
                double w1 = 0.5 + 0.5 * Math.Sin(u * 4.2 - phase * 1.9);
                double w2 = 0.5 + 0.5 * Math.Sin(u * 2.7 + phase * 1.3);
                WpfColor cEmerald = WpfColor.FromRgb(16, 245, 160);
                WpfColor cCyan    = WpfColor.FromRgb(0, 220, 255);
                WpfColor cViolet  = WpfColor.FromRgb(168, 85, 247);
                WpfColor cRose    = WpfColor.FromRgb(244, 114, 182);
                return MixVibrant(MixVibrant(cEmerald, cCyan, w1), MixVibrant(cViolet, cRose, w1), w2);
            }

            if (string.Equals(mode, "FireAndIce", StringComparison.OrdinalIgnoreCase))
            {
                double clash = 0.5 + 0.5 * Math.Sin(u * Math.PI * 2.5 - phase * 2.4);
                double flicker = 0.5 + 0.5 * Math.Cos(u * 6.0 + phase * 4.2);
                WpfColor fire = MixVibrant(WpfColor.FromRgb(255, 28, 28), WpfColor.FromRgb(255, 180, 0), flicker * 0.65);
                WpfColor ice  = MixVibrant(WpfColor.FromRgb(0, 235, 255), WpfColor.FromRgb(80, 140, 255), (1.0 - flicker) * 0.65);
                return MixVibrant(fire, ice, clash);
            }

            if (string.Equals(mode, "PastelDream", StringComparison.OrdinalIgnoreCase))
            {
                return FromHsv(u * 280.0 - phase * 80.0, 0.52, 1.0);
            }

            if (string.Equals(mode, "CursorPrismRGB", StringComparison.OrdinalIgnoreCase))
            {
                double d = Math.Abs(u - cursorU);
                double liveSpot = cursorProximity * Math.Exp(-(d * d) / (2.0 * 0.11 * 0.11));
                double energy = Math.Min(1.25, Math.Max(trailHeat, liveSpot) + rippleEnergy * 0.75);
                alphaBoost = Math.Min(1.30, energy * 1.15);
                double hue = (u * 300.0 - phase * 110.0 + (1.0 - Math.Min(1.0, energy)) * 75.0);
                WpfColor rainbow = FromHsv(hue, Math.Max(0.35, 0.96 - liveSpot * 0.30), Math.Min(1.0, 0.15 + energy * 0.95));
                return MixVibrant(rainbow, WpfColor.FromRgb(255, 255, 255), Math.Max(0.0, liveSpot - 0.55) * 0.45);
            }

            // ==================== 2. CUSTOMIZABLE 2-7 MULTI-COLOR MODES ====================
            if (string.Equals(mode, "DualColorWave", StringComparison.OrdinalIgnoreCase))
            {
                // Multi-stop Git-Gel traveling wave across all 2..7 chosen colors!
                double travelPos = (phase * 0.82) - (u * Math.Max(1.15, (paletteCount - 1) * 0.72));
                return SamplePingPong(palette, paletteCount, travelPos);
            }

            if (mode == "DockBreathe")
            {
                double distance = u - cursorU;
                double highlight = cursorProximity * Math.Exp(-distance * distance / 0.04);
                // One color lights the whole case; with 2–7 colors the first sits under the pointer and the rest
                // spread out to both sides as a mirror (blue, green → green · blue · green). With the pointer
                // away the center glides back to the middle of the case.
                double center = 0.5 + (Math.Max(0.0, Math.Min(1.0, cursorU)) - 0.5) * Math.Min(1.0, cursorProximity * 2.0);
                WpfColor along = paletteCount > 1 ? SampleGradientClamped(palette, paletteCount, Math.Min(1.0, Math.Abs(u - center) * 2.0)) : col0;
                return ScaleBrightness(along, 0.5 + 0.5 * highlight);
            }
            if (string.Equals(mode, "SingleBreathe", StringComparison.OrdinalIgnoreCase))
                return ScaleBrightness(col0, SingleBreatheLevel(phase));

            if (string.Equals(mode, "StaticLight", StringComparison.OrdinalIgnoreCase))
                return col0;

            if (string.Equals(mode, "CalmFade", StringComparison.OrdinalIgnoreCase))
                return CalmFadeColor(palette, paletteCount, phase);

            if (string.Equals(mode, "DualBreathe", StringComparison.OrdinalIgnoreCase))
            {
                // Synchronized Git-Gel breathing across all 2..7 chosen colors!
                double cyclePos = phase * 0.62;
                double lum = 0.74 + 0.26 * (0.5 + 0.5 * Math.Sin(phase * 2.4));
                return ScaleBrightness(SamplePingPong(palette, paletteCount, cyclePos), lum);
            }

            if (string.Equals(mode, "ScannerComet", StringComparison.OrdinalIgnoreCase))
            {
                double head = 0.5 + 0.46 * Math.Sin(phase * 1.85);
                double dist = Math.Abs(u - head);
                double core = Math.Exp(-(dist * dist) / (2.0 * 0.115 * 0.115));
                double tail = Math.Exp(-(dist * dist) / (2.0 * 0.34 * 0.34));

                WpfColor headCol = SamplePingPong(palette, paletteCount, phase * 0.55 + 0.9);
                WpfColor wakeCol = SamplePingPong(palette, paletteCount, phase * 0.55);
                WpfColor baseAmbient = ScaleBrightness(wakeCol, 0.24 + 0.52 * tail);
                WpfColor hotCore = MixVibrant(headCol, WpfColor.FromRgb(255, 255, 255), core * 0.20);
                alphaBoost = 0.75 + 0.50 * core;
                return MixVibrant(baseAmbient, hotCore, core);
            }

            if (string.Equals(mode, "CyberPulse", StringComparison.OrdinalIgnoreCase))
            {
                double p1 = phase * 0.95 - u * 1.85;
                double p2 = phase * 0.72 + u * 1.45 + 1.0;
                WpfColor waveA = SamplePingPong(palette, paletteCount, p1);
                WpfColor waveB = SamplePingPong(palette, paletteCount, p2);
                double clash = 0.5 + 0.5 * Math.Sin(u * 5.2 - phase * 2.7);
                return MixVibrant(waveA, waveB, clash);
            }

            if (string.Equals(mode, "CursorRadar", StringComparison.OrdinalIgnoreCase))
            {
                // Calm breathing Color 1 ambient -> liquid thermal trail flows through Color 2 .. Color N -> white-hot cursor core!
                double idlePulse = 0.48 + 0.14 * Math.Sin(phase * 1.35 + u * 2.2);
                WpfColor resting = ScaleBrightness(col0, idlePulse);

                double d = Math.Abs(u - cursorU);
                double liveCore = cursorProximity * Math.Exp(-(d * d) / (2.0 * 0.095 * 0.095));
                double heat = Math.Min(1.0, Math.Max(trailHeat, liveCore) + rippleEnergy * 0.65);

                if (heat <= 0.008)
                {
                    alphaBoost = 0.78;
                    return resting;
                }

                // Map thermal heat [0..1] across user's 2..7 color stops!
                WpfColor thermal = SampleGradientClamped(palette, paletteCount, Math.Min(1.0, 0.18 + heat * 0.88));
                WpfColor blazing = MixVibrant(thermal, WpfColor.FromRgb(255, 255, 255), Math.Max(0.0, liveCore - 0.50) * 0.42);
                alphaBoost = 0.80 + 0.50 * heat;
                return MixVibrant(resting, blazing, Math.Min(1.0, heat * 1.18));
            }

            if (string.Equals(mode, "CursorStealthWake", StringComparison.OrdinalIgnoreCase))
            {
                // 100% stealth when idle; wakes up along cursor proximity, liquid trail, and hover/click ripples!
                // Color 1 (palette[0]) is the primary bright core right under the cursor;
                // Colors 2..N flow smoothly outward into the trailing halo so every selected stop is clearly visible.
                double d = Math.Abs(u - cursorU);
                double liveCore = cursorProximity * Math.Exp(-(d * d) / (2.0 * 0.125 * 0.125));
                double heat = Math.Min(1.0, Math.Max(trailHeat, liveCore) + rippleEnergy * 0.78);

                if (heat <= 0.004)
                {
                    alphaBoost = 0.0;
                    return ScaleBrightness(col0, 0.0);
                }

                // Smooth visibility curve so outer trail colors (2..N) stay vivid instead of fading to invisible black.
                double vis = Math.Pow(heat, 0.58);
                alphaBoost = Math.Min(1.30, vis * 1.25);

                // Invert thermal mapping: hottest core (heat -> 1) = palette[0] (1st color), outer trail (heat -> 0) = palette[N-1].
                double palettePos = Math.Max(0.0, Math.Min(1.0, 1.0 - Math.Pow(heat, 0.85)));
                WpfColor thermal = SampleGradientClamped(palette, paletteCount, palettePos);
                WpfColor ignited = ScaleBrightness(thermal, Math.Min(1.18, 0.42 + vis * 0.76));
                return MixVibrant(ignited, WpfColor.FromRgb(255, 255, 255), Math.Max(0.0, liveCore - 0.68) * 0.24);
            }

            if (string.Equals(mode, "ShockwaveRipple", StringComparison.OrdinalIgnoreCase))
            {
                // Calm multi-stop drift + multi-wave bouncing shockwave rings & subtle cursor presence!
                double drift = 0.5 + 0.5 * Math.Sin(phase * 0.55 + u * 1.4);
                WpfColor ambient = ScaleBrightness(SampleGradientClamped(palette, paletteCount, drift * 0.35), 0.46);

                double d = Math.Abs(u - cursorU);
                double cursorHalo = cursorProximity * Math.Exp(-(d * d) / (2.0 * 0.12 * 0.12)) * 0.45;
                double burstLevel = Math.Min(1.25, rippleEnergy + cursorHalo);

                if (burstLevel > 0.01)
                {
                    WpfColor ringCol = SamplePingPong(palette, paletteCount, phase * 0.9 + u * (paletteCount - 1) + 0.8);
                    WpfColor hotRing = MixVibrant(ringCol, WpfColor.FromRgb(255, 255, 255), Math.Min(0.38, rippleEnergy * 0.32));
                    alphaBoost = 0.72 + 0.58 * Math.Min(1.0, burstLevel);
                    return MixVibrant(ambient, hotRing, Math.Min(1.0, burstLevel * 1.15));
                }
                alphaBoost = 0.70;
                return ambient;
            }

            return col0;
        }
    }

    public class IconRimPreset
    {
        public string Key { get; set; }
        private string _displayName;
        public string DisplayName { get { return _displayName == null ? null : Localization.Text(_displayName); } set { _displayName = value; } }
        private string _description;
        public string Description { get { return _description == null ? null : Localization.Text(_description); } set { _description = value; } }
        private string _badge;
        public string Badge { get { return _badge == null ? null : Localization.Text(_badge); } set { _badge = value; } }
        public bool UsesCustomColors { get; set; }
        /// <summary>The rim style this mode draws with; null means its own key.</summary>
        public string DrawAs { get; set; }
        public string DrawKey { get { return DrawAs ?? Key; } }
        /// <summary>Icons and their rims stay hidden and fade in as the pointer comes near.</summary>
        public bool RevealsOnApproach { get; set; }

        public static readonly IconRimPreset[] All = new IconRimPreset[]
        {
            new IconRimPreset
            {
                Key = "None",
                DisplayName = "Çerçevesiz Sade",
                Description = "Simgenin etrafında kenar ışığı olmaz; en sade temiz görünüm.",
                Badge = "Sade",
                UsesCustomColors = false
            },
            new IconRimPreset
            {
                Key = "ApproachReveal",
                DisplayName = "Yaklaşınca Beliren Simgeler",
                Description = "Simgeler ve kenar ışıkları gizli durur, yalnız kasa görünür. Fare yaklaştıkça en yakın simgeler seçtiğin renkteki kenarlarıyla belirir.",
                Badge = "1–7 Renk",
                UsesCustomColors = true,
                DrawAs = "StaticCustom",
                RevealsOnApproach = true
            },
            new IconRimPreset
            {
                Key = "StaticCustom",
                DisplayName = "Sabit Parlayan Neon Çerçeve",
                Description = "Dönmeden sabit ve canlı parlayan neon kenar (1 tek renk veya 2–7 renkli gradyan).",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "CometTail",
                DisplayName = "Kuyruğunu Takip Eden Lazer",
                Description = "Yükleme halkası gibi ipeksi geçişli parlak ışık simgenin 4 köşesinde kendi kuyruğunu kovalar.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "CustomRingSpin",
                DisplayName = "360° Dönen Seçili Renkler",
                Description = "Seçtiğin 1–7 renk kesintisiz tam halka halinde simge etrafında ritmik olarak döner.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "RainbowSpin",
                DisplayName = "360° Dönen Gökkuşağı Çemberi",
                Description = "Tam kesintisiz 360° canlı gökkuşağı RGB halkası simgenin tüm kenarlarında döner.",
                Badge = "Hazır RGB",
                UsesCustomColors = false
            },
            new IconRimPreset
            {
                Key = "LaserBrackets",
                DisplayName = "Taktiksel 4 Köşe Kıskacı",
                Description = "Düz kenarlar açık kalır; yalnız simgenin 4 köşesi keskin HUD nişangâhı gibi parlar.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "SoftBreathing",
                DisplayName = "Yumuşak Nefes Alıp Verme",
                Description = "Simgelerin kenar ışığı sakin ve derin bir ritimle yavaşça sönüp tekrar parlar.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "HeartbeatPulse",
                DisplayName = "Kalp Atışı / Reaktör Nabzı",
                Description = "Dönmez; simgeler boyunca sırayla belirgin çift vuruşlu (güm-güm) neon nabzı atar.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "LiquidNeonFill",
                DisplayName = "Enerji Şarjı (Dikey Tarama)",
                Description = "Alttan yukarıya doğru plazma kalkanı gibi dolup boşalan dikey ışık dalgası.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "HoverComet",
                DisplayName = "Fare Yaklaşınca Dönen Kuyruk",
                Description = "Boşta gizli durur; farenin yaklaştığı simgenin etrafında hızlı lazer kuyruk ateşlenir.",
                Badge = "Fare + 1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "TwinComet",
                DisplayName = "İkiz Kuyruklu Yıldız",
                Description = "İki parlak kuyruk simgenin karşı köşelerinden birbirini kovalayarak döner.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "DashedOrbit",
                DisplayName = "Kesik Çizgili Yörünge",
                Description = "Halka sekiz parçaya bölünür; parçalar simgenin etrafında yavaşça döner.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "HoverGlow",
                DisplayName = "Üzerine Gelince Yanan Kenar",
                Description = "Boşta tamamen sade; fare hangi simgenin üstündeyse yalnız onun kenarı yumuşakça yanar.",
                Badge = "Fare + 1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "Twinkle",
                DisplayName = "Yıldız Işıltısı",
                Description = "Her simgenin kenarı kendi ritminde, gece gökyüzündeki yıldızlar gibi parıldar.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "ColorTwinkle",
                DisplayName = "Renk Renk Işıltı",
                Description = "Her simgenin kenarı kendi sakin ritminde yanıp söner; her parıltıda seçtiğin renklerin sıradakine yumuşakça geçer.",
                Badge = "1–7 Renk",
                UsesCustomColors = true
            },
            new IconRimPreset
            {
                Key = "AuraSync",
                DisplayName = "Kasa Aura Dalgasıyla Senkron",
                Description = "Kasa RGB dalgası ve sıvı fare izi simge kenarlarından da sırayla akar.",
                Badge = "Aura Senkron",
                UsesCustomColors = false
            }
        };

        public static IconRimPreset Get(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                if (string.Equals(key, "DualComet", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(key, "MultiSnake", StringComparison.OrdinalIgnoreCase)) key = "CometTail";
                else if (string.Equals(key, "RainbowComet", StringComparison.OrdinalIgnoreCase)) key = "RainbowSpin";
                else if (string.Equals(key, "ThemeStatic", StringComparison.OrdinalIgnoreCase)) key = "StaticCustom";

                for (int i = 0; i < All.Length; i++)
                    if (string.Equals(All[i].Key, key, StringComparison.OrdinalIgnoreCase))
                        return All[i];
            }
            return All[0];
        }
    }

    internal static class ConicRimRenderer
    {
        private const int TexSize = 128;
        private static readonly double[] Angle01 = BuildAngleLut();

        private static double[] BuildAngleLut()
        {
            var lut = new double[TexSize * TexSize];
            const double center = (TexSize - 1) * 0.5;
            for (int y = 0; y < TexSize; y++)
            {
                double dy = y - center;
                for (int x = 0; x < TexSize; x++)
                {
                    double dx = x - center;
                    double ang = Math.Atan2(dy, dx); // [-PI .. PI]
                    lut[y * TexSize + x] = (ang + Math.PI) / (2.0 * Math.PI); // [0 .. 1)
                }
            }
            return lut;
        }

        private static int PackPremultipliedBgra(WpfColor c, double alpha01)
        {
            if (alpha01 <= 0.002) return 0;
            if (alpha01 > 1.0) alpha01 = 1.0;
            int a = (int)Math.Round(alpha01 * 255.0);
            int r = (c.R * a) / 255;
            int g = (c.G * a) / 255;
            int b = (c.B * a) / 255;
            return (a << 24) | (r << 16) | (g << 8) | b;
        }

        private static void EvalCometArc(double theta, WpfColor[] cols, int count, out WpfColor col, out double alpha)
        {
            // Silky continuous loading-spinner arc: 0% transparent tail -> smooth cubic ramp -> luminous rounded tip (ZERO steps!)
            const double tailStart = 0.24;
            const double headPeak  = 0.965;
            if (theta < tailStart)
            {
                col = cols[0];
                alpha = 0.0;
                return;
            }
            if (theta > headPeak)
            {
                double noseT = (1.0 - theta) / (1.0 - headPeak); // 1.0 -> 0.0 smoothly over 12 deg
                alpha = noseT * noseT * (3.0 - 2.0 * noseT);
                WpfColor headBase = (count > 0) ? cols[count - 1] : WpfColor.FromRgb(0, 240, 255);
                col = AuraColorMath.MixVibrant(headBase, Colors.White, 0.20 * alpha);
                return;
            }

            double t = (theta - tailStart) / (headPeak - tailStart); // 0.0 at tail end -> 1.0 at smooth head
            alpha = Math.Pow(t, 1.85); // Silky continuous fade-in like a modern loading spinner!
            WpfColor body = (count <= 1)
                ? AuraColorMath.ScaleBrightness(cols[0], 0.55 + 0.45 * t)
                : AuraColorMath.SampleGradientClamped(cols, count, t);
            double gentleSheen = Math.Pow(t, 6.0) * 0.20;
            col = (gentleSheen > 0.005) ? AuraColorMath.MixVibrant(body, Colors.White, gentleSheen) : body;
        }

        public static WriteableBitmap CreateConicTexture(string rimMode, WpfColor[] cols, int count)
        {
            if (cols == null || count <= 0)
            {
                cols = new WpfColor[] { WpfColor.FromRgb(0, 240, 255) };
                count = 1;
            }

            var pixels = new int[TexSize * TexSize];
            int total = TexSize * TexSize;

            for (int idx = 0; idx < total; idx++)
            {
                double th = Angle01[idx];
                WpfColor c = cols[0];
                double alpha = 1.0;

                if (string.Equals(rimMode, "CometTail", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(rimMode, "HoverComet", StringComparison.OrdinalIgnoreCase))
                {
                    EvalCometArc(th, cols, count, out c, out alpha);
                }
                else if (string.Equals(rimMode, "TwinComet", StringComparison.OrdinalIgnoreCase))
                {
                    // Two half-length comets, one on each half of the ring.
                    EvalCometArc((th * 2.0) % 1.0, cols, count, out c, out alpha);
                }
                else if (string.Equals(rimMode, "DashedOrbit", StringComparison.OrdinalIgnoreCase))
                {
                    double seg = th * 8.0;
                    int segIdx = (int)Math.Floor(seg) % 8;
                    double f = seg - Math.Floor(seg);
                    // Each dash fills 62% of its slot with soft ends so the ring reads as clean segments.
                    alpha = f < 0.62 ? Math.Min(1.0, Math.Min(f, 0.62 - f) / 0.06) : 0.0;
                    c = cols[segIdx % count];
                }
                else if (string.Equals(rimMode, "CustomRingSpin", StringComparison.OrdinalIgnoreCase))
                {
                    if (count <= 1)
                    {
                        double wave = 0.55 + 0.45 * (0.5 + 0.5 * Math.Sin(th * Math.PI * 2.0));
                        c = AuraColorMath.ScaleBrightness(cols[0], wave);
                    }
                    else
                    {
                        double pos = th * count;
                        int idx0 = ((int)Math.Floor(pos)) % count;
                        int idx1 = (idx0 + 1) % count;
                        double frac = pos - Math.Floor(pos);
                        c = AuraColorMath.MixVibrant(cols[idx0], cols[idx1], frac);
                    }
                    alpha = 1.0;
                }
                else if (string.Equals(rimMode, "RainbowSpin", StringComparison.OrdinalIgnoreCase))
                {
                    c = AuraColorMath.FromHsv(th * 360.0, 0.96, 1.0);
                    alpha = 1.0;
                }
                else if (string.Equals(rimMode, "LaserBrackets", StringComparison.OrdinalIgnoreCase))
                {
                    // Tactical 4-Corner HUD Brackets: ONLY the 4 corners (45, 135, 225, 315 deg) ignite, flat sides stay open!
                    double quad = th * 4.0;
                    int cornerIdx = ((int)Math.Floor(quad)) % 4;
                    double frac = quad - Math.Floor(quad);
                    double cDist = Math.Abs(frac - 0.5); // 0.0 right at the 45-degree corner diagonal, 0.5 at side midpoint!
                    if (cDist >= 0.21)
                    {
                        alpha = 0.0;
                    }
                    else
                    {
                        alpha = (cDist <= 0.155) ? 1.0 : (1.0 - (cDist - 0.155) / 0.055);
                        WpfColor baseC = cols[cornerIdx % count];
                        double tipHot = Math.Max(0.0, 1.0 - cDist / 0.12);
                        c = AuraColorMath.MixVibrant(baseC, Colors.White, tipHot * 0.34);
                    }
                }
                else if (string.Equals(rimMode, "HeartbeatPulse", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(rimMode, "SoftBreathing", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(rimMode, "StaticCustom", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(rimMode, "HoverGlow", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(rimMode, "Twinkle", StringComparison.OrdinalIgnoreCase))
                {
                    if (count == 1)
                    {
                        c = cols[0];
                        alpha = 1.0;
                    }
                    else
                    {
                        double scaled = th * count;
                        int i0 = (int)Math.Floor(scaled) % count;
                        int i1 = (i0 + 1) % count;
                        double f = scaled - Math.Floor(scaled);
                        c = AuraColorMath.MixVibrant(cols[i0], cols[i1], f);
                        alpha = 1.0;
                    }
                }

                pixels[idx] = PackPremultipliedBgra(c, alpha);
            }

            var bmp = new WriteableBitmap(TexSize, TexSize, 96, 96, PixelFormats.Pbgra32, null);
            bmp.WritePixels(new Int32Rect(0, 0, TexSize, TexSize), pixels, TexSize * 4, 0);
            bmp.Freeze();
            return bmp;
        }
    }
}
