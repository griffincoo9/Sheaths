using System;
using System.Collections.Generic;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>
    /// How heavy a sheath feels in the hand. The game moves a held thing straight to the hand whatever it weighs, so a heavy one is made to follow
    /// more slowly: a longer sheath more so, one with a weapon in it even more, and one held with both hands less.
    /// </summary>
    public class SheathHeft
    {
        /// <summary>How much slower each unit of weight makes it. 0 is weightless, as the game does it.</summary>
        public const float Drag = 3;
        /// <summary>However heavy it is, it follows at least this well, as a part of the game's own.</summary>
        public const float Least = 0.2f;
        /// <summary>A weapon's weight counts this much, up to the most, as the game's numbers for weapons are far larger.</summary>
        public const float Inside = 0.1f, Most = 0.6f;
        /// <summary>How much heavier it is than its number when it knocks against things.</summary>
        public const float Solid = 2.5f;

        readonly Dictionary<IntPtr, Vector2> own = new Dictionary<IntPtr, Vector2>();

        /// <summary>How well a sheath of this weight follows, from <see cref="Least"/> to 1.</summary>
        public static float Follow(float sheath, float weapon, int hands) =>
            Mathf.Max(Least, 1 / (1 + Drag * (sheath + Mathf.Min(weapon * Inside, Most)) / Mathf.Max(1, hands)));

        /// <summary>Sets how the hands on it move it. Only for hands of the player whose game this is.</summary>
        public void Feel(Pickup sheath, Pickup weapon)
        {
            if (!sheath.IsInteractedWith) { if (own.Count > 0) own.Clear(); return; }
            float follow = Follow(sheath.RawWeight, weapon ? weapon.TotalWeight : 0, sheath.JointManager.Joints.Count);
            foreach (var j in sheath.JointManager.Joints)
            {
                if (!j.Key || !j.Key.IsLocal || !j.Value || !(j.Value.TryCast<VelocityJoint>() is VelocityJoint v)) continue;
                if (!own.TryGetValue(v.Pointer, out var was)) own[v.Pointer] = was = new Vector2(v.PositionMultiplier, v.RotationMultiplier); // the game's own numbers for this hand
                v.PositionMultiplier = was.x * follow; v.RotationMultiplier = was.y * follow;
            }
        }
    }
}
