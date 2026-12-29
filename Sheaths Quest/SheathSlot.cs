using Il2CppAlta.Inventory;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>
    /// How a sheath hangs in the side slot of a bag, and the numbers of the help it gives while it is in a slot.
    /// Upright beside a bag a blade would have to rise further than an arm reaches, so there it leans forward over the shoulder.
    /// </summary>
    public static class SheathSlot
    {
        /// <summary>How far one this long leans forward, in degrees. A very long one leans further, to stay clear of the ground.</summary>
        public static float Lean(float length) => Mathf.Lerp(35, 57, Mathf.InverseLerp(1.4f, 2, length));
        /// <summary>Where the handle comes, from the slot: forward, up and away from the bag, in metres. About shoulder height on a worn bag.</summary>
        public static readonly Vector3 Handle = new Vector3(0.10f, 0.31f, 0.04f);
        /// <summary>From the top of the sheath to the middle of the handle, in metres.</summary>
        public const float Grip = 0.12f;

        /// <summary>The Longsword Sheath's number: this one helps in a hand as well.</summary>
        public const uint Long = 53630;

        /// <summary>Help going in: how far the tip may miss the mouth, how far above and below it is caught, all in metres, and how far it may point away, in degrees.</summary>
        public const float Miss = 0.13f, Above = 0.08f, Below = 0.22f, Angle = 55;
        /// <summary>A tip that passes quicker than this is a swing, in metres a second.</summary>
        public const float Quick = 3;
        /// <summary>With no more than this left to go it is drawn home, this fast, in metres and metres a second.</summary>
        public const float Rest = 0.35f, Speed = 1.6f;
        /// <summary>Pulling back this far stops the help, in metres.</summary>
        public const float Back = 0.06f;

        /// <summary>Where a sheath belongs in this slot, seen from the slot, or false if the game's own way will do.</summary>
        public static bool Leans(PickupDock dock, Item item, float open, float deep, out Pose at)
        {
            at = Pose.identity; if (!dock || !item || !dock.Settings || !dock.SnapPoint || !dock.Settings.name.StartsWith("Tool ")) return false;
            Pickup bag = null; for (var t = dock.transform; t; t = t.parent) { var p = t.GetComponent<Pickup>(); if (p) bag = p; } if (!bag) return false; // a rack on a wall
            float ahead = Vector3.Dot(dock.SnapPoint.TransformVector(Vector3.right).normalized, bag.transform.forward); if (Mathf.Abs(ahead) < 0.5f) return false;
            at = Leaning(Mathf.Sign(ahead), open, deep, Quaternion.Euler(item.GetPositioning(dock.Settings, false, false).StoreEuler)); return true;
        }

        /// <summary>The same, for a slot whose right side points forward (1) or back (-1).</summary>
        public static Pose Leaning(float side, float open, float deep, Quaternion turned)
        {
            var lean = Quaternion.Euler(0, 0, -Lean(open + deep) * side); return new Pose(new Vector3(Handle.x * side, Handle.y, Handle.z) + lean * Vector3.down * (open + Grip), lean * turned);
        }
    }
}
