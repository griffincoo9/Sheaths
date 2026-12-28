using Il2CppAlta.Utilities;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>How loud things are, and from which side they are heard.</summary>
    public static class BeastVoice
    {
        /// <summary>How loud the player has the game's effects, from 0 to 1.</summary>
        public static float Loudness => AudioManager.Instance && AudioManager.Instance.IsMuted ? 0 : Mathf.Clamp01(SettingsManager.GameConfig.Settings.AudioFXVolumeMultiplier);

        /// <summary>How loud something there is in each ear.</summary>
        public static Vector2 Ears(Vector3 at, float near, float far)
        {
            var pc = PlayerController.Current; if (!pc || !pc.Head) return new Vector2(.7f, .7f); var way = at - pc.Head.position; float d = way.magnitude; return Ears(d < 0.01f ? 0 : Vector3.Dot(pc.Head.right, way / d), d, near, far);
        }

        /// <summary>The same from numbers: side from -1, left, to 1, right.</summary>
        public static Vector2 Ears(float side, float distance, float near, float far)
        {
            float loud = 1 - Mathf.Clamp01((distance - near) / (far - near)); side *= 0.75f * Mathf.Clamp01(distance / 0.25f); // the far ear still hears some of it
            float turn = (side + 1) * Mathf.PI / 4; return new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * loud;
        }
    }
}
