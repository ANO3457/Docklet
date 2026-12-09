using System;
using System.Collections.Generic;
using WpfColor = System.Windows.Media.Color;

namespace DockApp
{
    /// <summary>
    /// Random colors for "Renk Renk Işıltı". Each icon keeps its current color and the one it will fade into;
    /// when a new glow starts, it picks a fresh "next" color at random. The pick never repeats the icon's own
    /// color and, when there are enough colors, avoids the color the neighbouring icons are fading into.
    /// The color only changes while the rim is dim, so the randomness never shows as a jump.
    /// </summary>
    internal sealed class TwinkleColorPicker
    {
        private readonly Random _rnd;
        private int[] _cur = new int[0], _next = new int[0];
        private long[] _cycle = new long[0];
        private int _count = -1;
        private readonly List<int> _options = new List<int>(8);

        internal TwinkleColorPicker() : this(Environment.TickCount) { }
        internal TwinkleColorPicker(int seed) { _rnd = new Random(seed); }

        internal WpfColor ColorFor(int index, int icons, long cycle, double blend, WpfColor[] cols, int count)
        {
            if (count <= 0) return WpfColor.FromRgb(0, 240, 255);
            if (count == 1) return cols[0];
            Ensure(Math.Max(icons, index + 1), count);
            if (_cycle[index] == long.MinValue)
            {
                _cycle[index] = cycle;
                _cur[index] = Pick(index, -1);
                _next[index] = Pick(index, _cur[index]);
            }
            else if (cycle != _cycle[index])
            {
                // A new glow: the color we were fading into becomes current. A jump of several cycles (sleep,
                // time skip) just picks again; the rim is dim at a cycle edge, so nothing visibly jumps.
                _cur[index] = cycle == _cycle[index] + 1 ? _next[index] : Pick(index, _cur[index]);
                _next[index] = Pick(index, _cur[index]);
                _cycle[index] = cycle;
            }
            return blend <= 0.0 ? cols[_cur[index]] : AuraColorMath.MixVibrant(cols[_cur[index]], cols[_next[index]], blend);
        }

        internal int CurrentIndexForTest(int index) { return index < _cur.Length ? _cur[index] : -1; }

        private void Ensure(int icons, int count)
        {
            if (count != _count || icons > _cur.Length)
            {
                int old = count == _count ? _cur.Length : 0;
                Array.Resize(ref _cur, icons);
                Array.Resize(ref _next, icons);
                Array.Resize(ref _cycle, icons);
                for (int i = old; i < icons; i++) _cycle[i] = long.MinValue;
                _count = count;
            }
        }

        private int Pick(int index, int avoid)
        {
            _options.Clear();
            for (int c = 0; c < _count; c++)
            {
                if (c == avoid) continue;
                if (_count > 3 && Neighbour(index - 1, c)) continue;
                if (_count > 3 && Neighbour(index + 1, c)) continue;
                _options.Add(c);
            }
            if (_options.Count == 0)
                for (int c = 0; c < _count; c++) if (c != avoid) _options.Add(c);
            if (_options.Count == 0) return 0;
            return _options[_rnd.Next(_options.Count)];
        }

        private bool Neighbour(int i, int c)
        {
            if (i < 0 || i >= _cur.Length || _cycle[i] == long.MinValue) return false;
            return _next[i] == c;
        }
    }
}