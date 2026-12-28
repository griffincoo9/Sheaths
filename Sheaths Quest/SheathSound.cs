using System.Collections.Generic;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>What a sheath sounds like, mixed from the game's own blade recordings.</summary>
    public class SheathSound
    {
        const float Near = 0.5f, Far = 14, FullSpeed = 2;
        static readonly Dictionary<string, Clip[]> sets = new Dictionary<string, Clip[]>(); static readonly Dictionary<string, int> last = new Dictionary<string, int>();
        /// <summary>All of them, from inside the mod.</summary>
        public static Clip[] Files = new Clip[0];
        Tone voice; float loudness; static bool told;

        /// <summary>The sounds with this name: one of several, so that it is not the same each time.</summary>
        public static Clip[] Set(string name) { if (!sets.TryGetValue(name, out var s)) sets[name] = s = System.Array.FindAll(Files, c => c.name.StartsWith(name)); return s; }

        // once, so that a silent headset can be explained from the log
        static void Tell(string name, float loud) { if (told) return; told = true; MelonLoader.MelonLogger.Msg($"Sheaths: first sound {name}, {loud:0.00} loud, of {Files.Length}; the game's effects are at {BeastVoice.Loudness:0.00}"); }

        /// <summary>How loud the slide is at this speed, in metres a second. A slow draw whispers.</summary>
        public static float SlideLoudness(float speed) => 0.8f * Mathf.Pow(Mathf.Clamp01(speed / FullSpeed), 0.7f);

        /// <summary>How high the sound is for a blade this long, in metres: a dagger is brighter than a great sword.</summary>
        public static float Size(float length) => Mathf.Lerp(1.12f, 0.88f, Mathf.InverseLerp(0.25f, 1.1f, length));

        /// <summary>Plays one of the short sounds.</summary>
        public static void Play(string name, Vector3 at, float loud, float pitch)
        {
            var set = Set(name); loud *= BeastVoice.Loudness; Tell(name, loud); if (set.Length == 0 || loud <= 0.01f) return;
            int i = Random.Range(0, set.Length); if (set.Length > 1 && last.TryGetValue(name, out int was) && i == was) i = (i + 1) % set.Length; last[name] = i;
            var ears = BeastVoice.Ears(at, Near, Far) * loud; Speaker.Play(new Tone(set[i], false, 0) { left = ears.x, right = ears.y, pitch = pitch * Random.Range(0.97f, 1.03f) });
        }

        /// <summary>One step of the blade sliding at this speed. At 0 it dies away.</summary>
        public void Slide(GameObject on, float speed, float length, float dt)
        {
            if (voice != null && voice.Over) voice = null; if (voice == null && speed < 0.05f) { loudness = 0; return; } float loud = SlideLoudness(speed) * BeastVoice.Loudness;
            loudness = Mathf.MoveTowards(loudness, loud, dt * (loud > loudness ? 9 : 5)); if (loudness <= 0.005f) { Hush(); return; }
            bool begin = voice == null; if (begin) { var set = Set("Slide"); if (set.Length == 0) return; Tell("Slide", loud); voice = new Tone(set[0], true, Random.Range(0, 0.9f)); }
            // a quick blade rings bright, a slow one is mostly leather
            voice.pitch = Size(length) * Mathf.Lerp(0.92f, 1.08f, speed / 3); voice.dull = Mathf.Lerp(1800, 12800, speed / 2.2f); var ears = BeastVoice.Ears(on.transform.position, Near, Far) * loudness; voice.left = ears.x; voice.right = ears.y; voice.Feed();
            if (begin) Speaker.Play(voice);
        }

        /// <summary>Ends the slide, also when the sheath is taken away.</summary>
        public void Hush() { if (voice != null) voice.stop = true; voice = null; loudness = 0; }
    }
}
