// Written with AI assistance (Claude); to be reviewed by Baha.
// Generates in code the sounds used when there is no audio file (44.1 kHz, mono).
// Only returns sample arrays (float[]); no Unity dependency, AudioManager turns them into AudioClips.
// Loop sounds (ambience, tension underscore) are generated so there is no jump at the start-end seam;
// short effects get a fade-in/out envelope to avoid clicks/pops.

using System;

namespace GameStudio
{
    public static class AudioSynth
    {
        public const int SampleRate = 44100;

        private const double TwoPi = Math.PI * 2.0;

        // The peak of every sound stays within this limit (no clipping).
        private const float PeakLimit = 0.9f;

        // ---------------------------------------------------------------
        // Loop sounds
        // ---------------------------------------------------------------

        // Ambience: fluorescent lamp buzz + low room hum. 4 s loop.
        // All buzz frequencies complete whole periods in 4 s; the hum (noise) is joined with a start-end crossfade.
        public static float[] AmbientRoom()
        {
            const double seconds = 4.0;
            int n = (int)(seconds * SampleRate);
            int fade = SampleRate / 2; // 0.5 s crossfade
            float[] data = new float[n];

            // 1) Lamp buzz (50 Hz and harmonics; weighted at 100 Hz, like a real fluorescent).
            //    Flicker frequencies are multiples of 0.25 Hz → whole periods in 4 s.
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double flicker = 1.0
                    + 0.10 * Math.Sin(TwoPi * 0.5 * t)
                    + 0.05 * Math.Sin(TwoPi * 1.75 * t + 1.3)
                    + 0.03 * Math.Sin(TwoPi * 6.25 * t + 0.4);
                double hum =
                      0.30 * Math.Sin(TwoPi * 50.0 * t)
                    + 0.55 * Math.Sin(TwoPi * 100.0 * t + 0.7)
                    + 0.20 * Math.Sin(TwoPi * 150.0 * t + 1.9)
                    + 0.14 * Math.Sin(TwoPi * 200.0 * t + 0.2)
                    + 0.12 * Math.Sin(TwoPi * 300.0 * t + 2.4)
                    + 0.07 * Math.Sin(TwoPi * 400.0 * t + 1.1);
                // Note: the 200–400 Hz partials are kept a bit strong so they are audible on small speakers too.
                data[i] = (float)(hum * flicker);
            }
            Normalize(data, 1f);

            // 2) Room hum: twice low-passed noise (dark, "brown" sound).
            float[] room = LowNoise(n + fade, 0.012, 0.03, 1234);
            float[] roomLoop = CrossfadeLoop(room, n, fade);
            Normalize(roomLoop, 1f);

            for (int i = 0; i < n; i++)
            {
                data[i] = 0.40f * data[i] + 0.60f * roomLoop[i];
            }
            Normalize(data, PeakLimit);
            return data;
        }

        // Tension underscore: very low drone with a slow pulse. Beating of 55 Hz and 55.5 Hz (0.5 Hz pulse).
        // All frequencies complete whole periods in 6 s → seamless loop.
        public static float[] Tension()
        {
            const double seconds = 6.0;
            int n = (int)(seconds * SampleRate);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double s =
                      0.50 * Math.Sin(TwoPi * 55.0 * t)
                    + 0.50 * Math.Sin(TwoPi * 55.5 * t + 0.5)
                    + 0.18 * Math.Sin(TwoPi * 110.0 * t + 1.0)
                    + 0.15 * Math.Sin(TwoPi * 110.5 * t + 2.0)
                    + 0.06 * Math.Sin(TwoPi * 165.0 * t + 0.3)
                    + 0.10 * Math.Sin(TwoPi * 220.0 * t + 0.8)   // audibility on small speakers
                    + 0.08 * Math.Sin(TwoPi * 220.5 * t + 1.7);
                // Soft saturation: adds some "warmth", limits the peak.
                data[i] = (float)Math.Tanh(s * 1.2);
            }
            Normalize(data, PeakLimit);
            return data;
        }

        // ---------------------------------------------------------------
        // Short effects
        // ---------------------------------------------------------------

        // Clock tick: one short tick (40 ms). AudioManager lowers the pitch a bit for the tock.
        public static float[] Tick()
        {
            int n = Samples(0.04);
            float[] data = new float[n];
            Random rng = new Random(7);
            double lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double noise = rng.NextDouble() * 2.0 - 1.0;
                lp += 0.35 * (noise - lp);
                double env = Math.Exp(-t * 180.0);
                double ping = Math.Sin(TwoPi * 2400.0 * t) * Math.Exp(-t * 120.0);
                double body = Math.Sin(TwoPi * 900.0 * t) * Math.Exp(-t * 90.0);
                data[i] = (float)(0.5 * lp * env + 0.35 * ping + 0.3 * body);
            }
            return Finish(data, 0.001, 0.008);
        }

        // Player message: typewriter key (strike + short metallic ring + small return click).
        public static float[] Typewriter()
        {
            int n = Samples(0.09);
            float[] data = new float[n];
            Random rng = new Random(11);
            double prev = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double noise = rng.NextDouble() * 2.0 - 1.0;
                double hp = noise - prev; // simple high-pass: sharp strike
                prev = noise;
                double strike = hp * Math.Exp(-t * 260.0);
                double ring = Math.Sin(TwoPi * 1850.0 * t) * Math.Exp(-t * 70.0);
                double t2 = t - 0.035;
                double back = t2 > 0 ? hp * 0.45 * Math.Exp(-t2 * 320.0) : 0.0;
                data[i] = (float)(0.55 * strike + 0.18 * ring + back);
            }
            return Finish(data, 0.001, 0.01);
        }

        // Suspect reply: soft short tone.
        public static float[] Reply()
        {
            int n = Samples(0.35);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double env = Math.Exp(-t * 9.0);
                double s = Math.Sin(TwoPi * 392.0 * t) + 0.25 * Math.Sin(TwoPi * 784.0 * t + 0.4);
                data[i] = (float)(s * env);
            }
            return Finish(data, 0.02, 0.05);
        }

        // Partner hint: two-note low cue (220 Hz → 294 Hz).
        public static float[] Hint()
        {
            int n = Samples(0.6);
            float[] data = new float[n];
            AddNote(data, 0.00, 0.30, 220.0, 7.0, 0.8);
            AddNote(data, 0.22, 0.38, 293.66, 6.0, 0.8);
            return Finish(data, 0.01, 0.06);
        }

        // Accusation: dull thud (sine dropping from 110 Hz to 45 Hz + short dark noise).
        public static float[] Accuse()
        {
            int n = Samples(0.6);
            float[] data = new float[n];
            Random rng = new Random(23);
            double phase = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double f = 45.0 + 65.0 * Math.Exp(-t * 18.0);
                phase += TwoPi * f / SampleRate;
                double body = Math.Sin(phase) * Math.Exp(-t * 6.5);
                double noise = rng.NextDouble() * 2.0 - 1.0;
                lp += 0.08 * (noise - lp);
                double hit = lp * Math.Exp(-t * 60.0) * 3.0;
                data[i] = (float)(body + 0.5 * hit);
            }
            return Finish(data, 0.002, 0.06);
        }

        // Suspect switching to Rattled: short tense hit (semitone cluster + low thump).
        public static float[] Rattled()
        {
            int n = Samples(0.5);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double swell = Math.Min(1.0, t / 0.04) * Math.Exp(-t * 7.0);
                double cluster = Math.Sin(TwoPi * 233.08 * t) + Math.Sin(TwoPi * 246.94 * t + 0.6)
                               + 0.5 * Math.Sin(TwoPi * 349.23 * t + 1.2);
                double thump = Math.Sin(TwoPi * 65.0 * t) * Math.Exp(-t * 14.0);
                data[i] = (float)(0.35 * cluster * swell + 0.8 * thump);
            }
            return Finish(data, 0.003, 0.06);
        }

        // Last 30 seconds warning: low bell struck twice (tritone interval, uneasy).
        public static float[] Warning()
        {
            int n = Samples(1.3);
            float[] data = new float[n];
            AddBell(data, 0.00, 0.9, 330.0);
            AddBell(data, 0.40, 0.9, 330.0);
            return Finish(data, 0.003, 0.1);
        }

        // Win: short rising motif.
        public static float[] Win()
        {
            int n = Samples(1.2);
            float[] data = new float[n];
            AddNote(data, 0.00, 0.30, 261.63, 6.0, 0.6);
            AddNote(data, 0.14, 0.30, 329.63, 6.0, 0.6);
            AddNote(data, 0.28, 0.30, 392.00, 6.0, 0.6);
            AddNote(data, 0.42, 0.75, 523.25, 3.5, 0.7);
            return Finish(data, 0.005, 0.12);
        }

        // Lose: short falling motif (minor, heavy).
        public static float[] Lose()
        {
            int n = Samples(1.5);
            float[] data = new float[n];
            AddNote(data, 0.00, 0.40, 311.13, 5.0, 0.6);
            AddNote(data, 0.22, 0.40, 261.63, 5.0, 0.6);
            AddNote(data, 0.44, 0.40, 233.08, 5.0, 0.6);
            AddNote(data, 0.66, 0.80, 155.56, 2.8, 0.75);
            return Finish(data, 0.005, 0.15);
        }

        // Error: short flat tone.
        public static float[] Error()
        {
            int n = Samples(0.22);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double env = Math.Exp(-t * 14.0);
                double s = Math.Sin(TwoPi * 146.83 * t) + 0.3 * Math.Sin(TwoPi * 440.5 * t)
                         + 0.15 * Math.Sin(TwoPi * 734.0 * t);
                data[i] = (float)(s * env);
            }
            return Finish(data, 0.005, 0.04);
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------

        private static int Samples(double seconds)
        {
            return Math.Max(1, (int)(seconds * SampleRate));
        }

        // Soft note: short attack, exponential decay, light harmonics (near-triangle timbre).
        private static void AddNote(float[] data, double start, double length, double freq, double decay, double gain)
        {
            int s0 = (int)(start * SampleRate);
            int count = (int)(length * SampleRate);
            int release = Math.Max(1, (int)(0.03 * SampleRate));
            for (int k = 0; k < count && s0 + k < data.Length; k++)
            {
                double t = (double)k / SampleRate;
                double env = Math.Min(1.0, t / 0.01) * Math.Exp(-t * decay);
                int left = count - k;
                if (left < release) env *= (double)left / release; // soft note end too
                double s = Math.Sin(TwoPi * freq * t)
                         + 0.18 * Math.Sin(TwoPi * freq * 2.0 * t + 0.3)
                         + 0.08 * Math.Sin(TwoPi * freq * 3.0 * t + 0.9);
                data[s0 + k] += (float)(gain * s * env);
            }
        }

        // Bell: inharmonic partials (bell timbre) + tritone.
        private static void AddBell(float[] data, double start, double length, double freq)
        {
            int s0 = (int)(start * SampleRate);
            int count = (int)(length * SampleRate);
            for (int k = 0; k < count && s0 + k < data.Length; k++)
            {
                double t = (double)k / SampleRate;
                double env = Math.Min(1.0, t / 0.004) * Math.Exp(-t * 5.0);
                double s = Math.Sin(TwoPi * freq * t)
                         + 0.6 * Math.Sin(TwoPi * freq * 1.414 * t + 0.5)  // tritone
                         + 0.3 * Math.Sin(TwoPi * freq * 2.76 * t + 1.1)
                         + 0.15 * Math.Sin(TwoPi * freq * 5.4 * t) * Math.Exp(-t * 12.0);
                data[s0 + k] += (float)(0.5 * s * env);
            }
        }

        // Twice low-passed white noise (a1, a2: one-pole filter coefficients).
        private static float[] LowNoise(int n, double a1, double a2, int seed)
        {
            float[] data = new float[n];
            Random rng = new Random(seed);
            double y1 = 0, y2 = 0;
            // Run the filter idle for a bit first so it settles (no rise from silence at the start).
            for (int i = 0; i < 4000; i++)
            {
                double x = rng.NextDouble() * 2.0 - 1.0;
                y1 += a1 * (x - y1);
                y2 += a2 * (y1 - y2);
            }
            for (int i = 0; i < n; i++)
            {
                double x = rng.NextDouble() * 2.0 - 1.0;
                y1 += a1 * (x - y1);
                y2 += a2 * (y1 - y2);
                data[i] = (float)y2;
            }
            return data;
        }

        // src must be at least loopLength + fade long. Over the first 'fade' samples the start is mixed at equal power
        // with src's continuation after loopLength; so going from the last sample to the first
        // is the natural continuation of the uninterrupted noise.
        private static float[] CrossfadeLoop(float[] src, int loopLength, int fade)
        {
            float[] dst = new float[loopLength];
            Array.Copy(src, dst, loopLength);
            for (int i = 0; i < fade; i++)
            {
                double w = (double)i / fade;                 // 0 → 1
                double gIn = Math.Sin(w * Math.PI * 0.5);    // start rises
                double gOut = Math.Cos(w * Math.PI * 0.5);   // continuation falls
                dst[i] = (float)(src[i] * gIn + src[loopLength + i] * gOut);
            }
            return dst;
        }

        // Scales the peak to 'peak' (only if not silent).
        private static void Normalize(float[] data, float peak)
        {
            float max = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float a = Math.Abs(data[i]);
                if (a > max) max = a;
            }
            if (max < 1e-6f) return;
            float scale = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= scale;
        }

        // Shared finish for short effects: scale to the peak limit, apply the fade-in/out envelope.
        private static float[] Finish(float[] data, double attack, double release)
        {
            Normalize(data, PeakLimit);
            int a = Math.Min(data.Length, Math.Max(1, (int)(attack * SampleRate)));
            int r = Math.Min(data.Length, Math.Max(1, (int)(release * SampleRate)));
            for (int i = 0; i < a; i++) data[i] *= (float)i / a;
            for (int i = 0; i < r; i++) data[data.Length - 1 - i] *= (float)i / r;
            return data;
        }
    }
}
