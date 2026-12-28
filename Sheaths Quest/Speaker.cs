using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Township.Sheaths
{
    /// <summary>One recording, as plain numbers.</summary>
    public sealed class Clip
    {
        /// <summary>Its name.</summary>
        public string name;
        /// <summary>The recording, one ear only, from -1 to 1.</summary>
        public float[] data;
        /// <summary>Samples a second.</summary>
        public int rate;
        /// <summary>How long it lasts, in seconds.</summary>
        public float Length => data.Length / (float)rate;
    }

    /// <summary>One sound that is playing. The game's side sets the numbers, the speaker's side reads them.</summary>
    public sealed class Tone
    {
        internal readonly Clip clip; internal readonly bool loop; internal double at; internal volatile bool ended; volatile int fed = Environment.TickCount;
        internal float nowLeft, nowRight, low1, low2; internal bool begun;
        /// <summary>How loud in each ear.</summary>
        public volatile float left, right;
        /// <summary>How fast it runs: 1 is as recorded.</summary>
        public volatile float pitch = 1;
        /// <summary>Everything above this many cycles a second is taken off. 0 leaves it as it is.</summary>
        public volatile float dull;
        /// <summary>Set to let it die away.</summary>
        public volatile bool stop;
        /// <summary>A sound that goes round must be told now and then to go on, or it would never end when its sheath is gone.</summary>
        public void Feed() { fed = Environment.TickCount; }
        internal bool Lost => loop && Environment.TickCount - fed > 400;
        /// <summary>Whether it is over.</summary>
        public bool Over => ended;
        /// <summary>A sound from this recording.</summary>
        public Tone(Clip clip, bool loop, float from) { this.clip = clip; this.loop = loop; at = Math.Clamp(from, 0, 0.95f) * clip.data.Length; }
    }

    /// <summary>Adds sounds together. Knows nothing of the game or the headset, so it can be tested anywhere.</summary>
    public sealed class Mixer
    {
        const int Most = 16; readonly List<Tone> tones = new List<Tone>(); readonly object gate = new object();

        /// <summary>Starts a sound.</summary>
        public void Add(Tone t) { lock (gate) { if (tones.Count >= Most) tones.RemoveAt(0); tones.Add(t); } }

        /// <summary>Whether nothing plays.</summary>
        public bool Quiet { get { lock (gate) return tones.Count == 0; } }

        /// <summary>Stops all.</summary>
        public void Clear() { lock (gate) tones.Clear(); }

        /// <summary>Fills this many moments, left and right in turn.</summary>
        public void Fill(float[] into, int frames, int rate)
        {
            Array.Clear(into, 0, frames * 2);
            lock (gate)
            {
                for (int i = tones.Count - 1; i >= 0; i--) { One(tones[i], into, frames, rate); if (tones[i].ended) tones.RemoveAt(i); }
            }
            for (int i = 0; i < frames * 2; i++) { float x = into[i]; into[i] = x > 0.8f ? 0.8f + 0.2f * MathF.Tanh((x - 0.8f) * 5) : x < -0.8f ? -0.8f + 0.2f * MathF.Tanh((x + 0.8f) * 5) : x; } // never harsher than full
        }

        static void One(Tone t, float[] into, int frames, int rate)
        {
            var d = t.clip.data; int n = d.Length; if (n < 2) { t.ended = true; return; }
            bool stop = t.stop || t.Lost; float l = stop ? 0 : t.left, r = stop ? 0 : t.right; if (!t.begun) { t.begun = true; t.nowLeft = l; t.nowRight = r; } // a click must start at once
            float dl = (l - t.nowLeft) / frames, dr = (r - t.nowRight) / frames; double step = t.pitch * t.clip.rate / rate; float cut = t.dull, k = cut > 0 ? 1 - MathF.Exp(-2 * MathF.PI * Math.Min(cut, rate * 0.45f) / rate) : 1;
            for (int i = 0; i < frames; i++)
            {
                int a = (int)t.at; if (a >= n) { if (!t.loop) { t.ended = true; return; } t.at -= n; a = (int)t.at; }
                int b = a + 1 < n ? a + 1 : t.loop ? 0 : a; float x = d[a] + (d[b] - d[a]) * (float)(t.at - a); t.at += step;
                if (k < 1) { t.low1 += k * (x - t.low1); t.low2 += k * (t.low1 - t.low2); x = t.low2; }
                t.nowLeft += dl; t.nowRight += dr; into[i * 2] += x * t.nowLeft; into[i * 2 + 1] += x * t.nowRight;
            }
            if (stop) t.ended = true;
        }
    }

    /// <summary>
    /// The mod's own way out to the headset's speakers. The Quest game is built with Unity's sound switched off, so an AudioSource there is silent;
    /// the game's own sounds come from another engine that only plays what is in its sound bank.
    /// This thread must never touch anything of the game's.
    /// </summary>
    public static class Speaker
    {
        const string Lib = "libaaudio.so"; const int Float = 2, LowLatency = 12, Game = 14, Sonification = 4; const long Patience = 200_000_000; const float Rest = 20;
        [DllImport(Lib)] static extern int AAudio_createStreamBuilder(out IntPtr b);
        [DllImport(Lib)] static extern void AAudioStreamBuilder_setChannelCount(IntPtr b, int n);
        [DllImport(Lib)] static extern void AAudioStreamBuilder_setSampleRate(IntPtr b, int n);
        [DllImport(Lib)] static extern void AAudioStreamBuilder_setFormat(IntPtr b, int n);
        [DllImport(Lib)] static extern void AAudioStreamBuilder_setPerformanceMode(IntPtr b, int n);
        [DllImport(Lib)] static extern void AAudioStreamBuilder_setUsage(IntPtr b, int n);
        [DllImport(Lib)] static extern void AAudioStreamBuilder_setContentType(IntPtr b, int n);
        [DllImport(Lib)] static extern int AAudioStreamBuilder_openStream(IntPtr b, out IntPtr s);
        [DllImport(Lib)] static extern int AAudioStreamBuilder_delete(IntPtr b);
        [DllImport(Lib)] static extern int AAudioStream_requestStart(IntPtr s);
        [DllImport(Lib)] static extern int AAudioStream_requestStop(IntPtr s);
        [DllImport(Lib)] static extern int AAudioStream_close(IntPtr s);
        [DllImport(Lib)] static extern int AAudioStream_getFramesPerBurst(IntPtr s);
        [DllImport(Lib)] static extern int AAudioStream_getSampleRate(IntPtr s);
        [DllImport(Lib)] static extern int AAudioStream_getChannelCount(IntPtr s);
        [DllImport(Lib)] static extern int AAudioStream_getFormat(IntPtr s);
        [DllImport(Lib)] static extern int AAudioStream_setBufferSizeInFrames(IntPtr s, int n);
        [DllImport(Lib)] static extern unsafe int AAudioStream_write(IntPtr s, float* from, int frames, long wait);

        static readonly Mixer mixer = new Mixer(); static readonly AutoResetEvent wake = new AutoResetEvent(false); static Thread thread; static int failures; static volatile string news;

        /// <summary>Something to put in the log, once: the thread leaves it here, as the log is the game's side.</summary>
        public static string News { get { var n = news; news = null; return n; } }

        /// <summary>Starts a sound.</summary>
        public static void Play(Tone t)
        {
            if (failures > 5) return; mixer.Add(t);
            if (thread == null) { thread = new Thread(Run) { IsBackground = true, Name = "Sheath sounds", Priority = ThreadPriority.AboveNormal }; thread.Start(); }
            wake.Set();
        }

        static void Run()
        {
            while (failures <= 5)
            {
                wake.WaitOne(); if (mixer.Quiet) continue;
                try { if (Stream()) failures = 0; else failures++; } catch (Exception e) { failures = 99; news = "no sound: " + e.GetType().Name + " " + e.Message; }
                if (failures > 0) { mixer.Clear(); Thread.Sleep(300); }
            }
            mixer.Clear();
        }

        // opens the way out, plays until nothing has played for a while, and closes it. False when that did not work
        static unsafe bool Stream()
        {
            int e = AAudio_createStreamBuilder(out var b); if (e != 0) { news = "no sound: no builder, " + e; return false; }
            IntPtr s; try { AAudioStreamBuilder_setChannelCount(b, 2); AAudioStreamBuilder_setSampleRate(b, 48000); AAudioStreamBuilder_setFormat(b, Float); AAudioStreamBuilder_setPerformanceMode(b, LowLatency); AAudioStreamBuilder_setUsage(b, Game); AAudioStreamBuilder_setContentType(b, Sonification); e = AAudioStreamBuilder_openStream(b, out s); } finally { AAudioStreamBuilder_delete(b); }
            if (e != 0) { news = "no sound: it does not open, " + e; return false; }
            try
            {
                int rate = AAudioStream_getSampleRate(s), burst = Math.Clamp(AAudioStream_getFramesPerBurst(s), 64, 2048), ears = AAudioStream_getChannelCount(s), kind = AAudioStream_getFormat(s); if (ears != 2 || kind != Float || rate < 8000) { news = $"no sound: {ears} channels, kind {kind}, {rate} Hz"; return false; }
                int size = AAudioStream_setBufferSizeInFrames(s, Math.Max(burst * 4, rate / 60)); e = AAudioStream_requestStart(s); if (e != 0) { news = "no sound: it does not start, " + e; return false; }
                if (first) { first = false; news = $"sound is on: {rate} Hz, {burst} at a time, {size} ahead"; }
                var part = new float[burst * 2]; long quiet = 0; int stuck = 0;
                while (quiet < rate * Rest)
                {
                    if (mixer.Quiet) quiet += burst; else quiet = 0; mixer.Fill(part, burst, rate); int done = 0;
                    fixed (float* p = part) while (done < burst)
                    {
                        int n = AAudioStream_write(s, p + done * 2, burst - done, Patience); if (n < 0) { news = "sound stopped, " + n + "; it starts again with the next one"; return true; } // headset off, or other speakers
                        if (n == 0 && ++stuck > 10) return true; if (n > 0) stuck = 0; done += n;
                    }
                }
                AAudioStream_requestStop(s); return true;
            }
            finally { AAudioStream_close(s); }
        }
        static bool first = true;
    }
}
