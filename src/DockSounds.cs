using System;
using System.IO;
using System.Media;

namespace DockApp
{
    /// <summary>A short, soft "pop" for launching a shortcut, synthesized once so no sound file has to ship.</summary>
    internal static class DockSounds
    {
        private static SoundPlayer _pop;

        internal static void PlayLaunch()
        {
            try
            {
                if (_pop == null)
                {
                    _pop = new SoundPlayer(new MemoryStream(BuildPop()));
                    _pop.Load();
                }
                _pop.Play(); // Asynchronous; a new launch restarts it.
            }
            catch (InvalidOperationException) { }
            catch (IOException) { }
        }

        /// <summary>A 16-bit mono WAV: a quick downward pitch sweep with an exponential fade, about 90 ms.</summary>
        internal static byte[] BuildPop()
        {
            const int rate = 44100;
            int samples = rate * 90 / 1000;
            var data = new short[samples];
            double phase = 0;
            for (int i = 0; i < samples; i++)
            {
                double t = i / (double)rate;
                double freq = 520 + 380 * Math.Exp(-t * 45);
                phase += 2 * Math.PI * freq / rate;
                double attack = Math.Min(1.0, i / (rate * 0.004));
                double env = attack * Math.Exp(-t * 42);
                data[i] = (short)(Math.Sin(phase) * env * 0.28 * short.MaxValue);
            }
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                int bytes = samples * 2;
                w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                w.Write(36 + bytes);
                w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                w.Write(16);
                w.Write((short)1);      // PCM
                w.Write((short)1);      // mono
                w.Write(rate);
                w.Write(rate * 2);      // byte rate
                w.Write((short)2);      // block align
                w.Write((short)16);     // bits per sample
                w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                w.Write(bytes);
                foreach (short s in data) w.Write(s);
                w.Flush();
                return ms.ToArray();
            }
        }
    }
}
