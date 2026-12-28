using Alta.Utilities;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>How loud things are, and from where they are heard.</summary>
    public static class BeastVoice
    {
        static float next;
        /// <summary>How loud the player has the game's effects, from 0 to 1.</summary>
        public static float Loudness => AudioManager.Instance && AudioManager.Instance.IsMuted ? 0 : Mathf.Clamp01(SettingsManager.GameConfig.Settings.AudioFXVolumeMultiplier);

        /// <summary>The game hears through its own sound engine, so make sure Unity hears from the player's head too.</summary>
        public static void Ears()
        {
            if (Time.time < next) return; next = Time.time + 5; var pc = PlayerController.Current; if (!pc || !pc.Head) return; AudioListener good = null;
            foreach (var e in Object.FindObjectsOfType<AudioListener>()) if (e.isActiveAndEnabled) { if (!good && (e.transform.position - pc.Head.position).sqrMagnitude < 1) good = e; else e.enabled = false; }
            if (!good) { good = pc.Head.GetComponent<AudioListener>(); if (!good) good = pc.Head.gameObject.AddComponent<AudioListener>(); good.enabled = true; }
        }
    }
}
