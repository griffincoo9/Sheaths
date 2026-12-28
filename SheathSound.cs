using System.Collections.Generic;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>What a sheath sounds like, mixed from the game's own blade recordings.</summary>
    public class SheathSound
    {
        const float Near = 0.5f, Far = 14, FullSpeed = 2;
        static readonly Dictionary<string, AudioClip[]> sets = new Dictionary<string, AudioClip[]>(); static readonly Dictionary<string, int> last = new Dictionary<string, int>();
        /// <summary>All of them, from inside the mod.</summary>
        public static AudioClip[] Files = new AudioClip[0];
        AudioSource voice; AudioLowPassFilter dull;

        /// <summary>The sounds with this name: one of several, so that it is not the same each time.</summary>
        public static AudioClip[] Set(string name) { if (!sets.TryGetValue(name, out var s) || s.Length == 0 || !s[0]) sets[name] = s = System.Array.FindAll(Files, c => c.name.StartsWith(name)); return s; }

        /// <summary>How loud the slide is at this speed, in metres a second. A slow draw whispers.</summary>
        public static float SlideLoudness(float speed) => 0.8f * Mathf.Pow(Mathf.Clamp01(speed / FullSpeed), 0.7f);

        /// <summary>How high the sound is for a blade this long, in metres: a dagger is brighter than a great sword.</summary>
        public static float Size(float length) => Mathf.Lerp(1.12f, 0.88f, Mathf.InverseLerp(0.25f, 1.1f, length));

        /// <summary>Plays one of the short sounds.</summary>
        public static void Play(string name, Vector3 at, float loud, float pitch)
        {
            var set = Set(name); loud *= BeastVoice.Loudness; if (set.Length == 0 || loud <= 0.01f) return; BeastVoice.Ears();
            int i = Random.Range(0, set.Length); if (set.Length > 1 && last.TryGetValue(name, out int was) && i == was) i = (i + 1) % set.Length; last[name] = i;
            var from = new GameObject("Sheath " + name).AddComponent<AudioSource>(); from.transform.position = at; Shape(from); from.clip = set[i]; from.volume = loud; from.pitch = pitch * Random.Range(0.97f, 1.03f); from.Play(); Object.Destroy(from.gameObject, set[i].length / from.pitch + 0.2f);
        }

        /// <summary>One step of the blade sliding at this speed. At 0 it dies away.</summary>
        public void Slide(GameObject on, float speed, float length, float dt)
        {
            if (!voice)
            {
                if (speed < 0.05f) return; var set = Set("Slide"); if (set.Length == 0) return;
                voice = new GameObject("Slide sound").AddComponent<AudioSource>(); voice.transform.SetParent(on.transform, false); Shape(voice); voice.clip = set[0]; voice.loop = true; voice.volume = 0; dull = voice.gameObject.AddComponent<AudioLowPassFilter>();
            }
            float loud = SlideLoudness(speed) * BeastVoice.Loudness; if (loud > 0) BeastVoice.Ears();
            voice.volume = Mathf.MoveTowards(voice.volume, loud, dt * (loud > voice.volume ? 9 : 5));
            if (voice.volume <= 0.005f) { if (voice.isPlaying) voice.Stop(); return; }
            // a quick blade rings bright, a slow one is mostly leather
            voice.pitch = Size(length) * Mathf.Lerp(0.92f, 1.08f, speed / 3); dull.cutoffFrequency = Mathf.Lerp(1800, 12800, speed / 2.2f);
            if (!voice.isPlaying) { voice.time = Random.Range(0, voice.clip.length * 0.9f); voice.Play(); }
        }

        static void Shape(AudioSource s) { s.playOnAwake = false; s.spatialBlend = 1; s.minDistance = Near; s.maxDistance = Far; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0; }
    }
}
