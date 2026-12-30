using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>
    /// Blades of the mod Tales Untold (by treble) that fit the sheaths. They are numbers only: which blade, how far its foot stays above
    /// the mouth, and how deep the tip goes. In a game without that mod no weapon has such a blade, and nothing changes.
    /// </summary>
    public static class TalesUntoldBlades
    {
        const uint Short = 54946, Longsword = 53630, Dagger = 40329, Katana = 25405;

        static readonly KeyValuePair<uint, Pack.Fit>[] All =
        {
            Goes(62609u, Short, .051f, .684f, .0155f, -.041f), // Falchion Blade
            Goes(62611u, Short, .051f, .649f), // Leaf Blade
            Goes(62615u, Short, .051f, .739f), // Flame Blade
            Goes(62619u, Short, .051f, .684f), // Saw Blade
            Goes(62621u, Short, .051f, .589f), // Seax Blade
            Goes(62623u, Short, .051f, .719f), // Barbed Blade
            Goes(62713u, Short, .051f, .684f), // Twin Blade
            Goes(62715u, Short, .051f, .684f), // Rune Blade
            Goes(62717u, Short, .095f, .795f), // Estoc Blade
            Goes(64056u, Short, .051f, .7601f), // Elucidator Blade
            Goes(62601u, Longsword, .706f, .294f), // Dark Repulser Blade
            Goes(62635u, Dagger, .036f, .339f), // Kris Dagger Blade
            Goes(62637u, Dagger, .036f, .309f), // Chisel Dagger Blade
            Goes(62639u, Dagger, .036f, .349f), // Swordbreaker Blade
            Goes(62641u, Dagger, .036f, .364f), // Stiletto Blade
            Goes(62735u, Dagger, .036f, .339f), // Ox-Tongue Blade
            Goes(62737u, Dagger, .036f, .289f), // Shiv Blade
            Goes(62613u, Katana, .051f, .7561f), // Sabre Blade
        };

        // aside: a lopsided blade goes in turned round and this far off the middle; tip: how far off the middle its point then is
        static KeyValuePair<uint, Pack.Fit> Goes(uint blade, uint sheath, float above, float depth, float aside = 0, float tip = 0) => new KeyValuePair<uint, Pack.Fit>(sheath, new Pack.Fit
        {
            prefab = blade, position = new Vector3(aside, above, 0), rotation = Quaternion.Euler(180, 0, 0) * Quaternion.Euler(0, aside != 0 ? 180 : 0, 0), depth = depth, tip = tip
        });

        /// <summary>What the sheath takes, with these blades after its own.</summary>
        public static Pack.Fit[] With(uint sheath, Pack.Fit[] own) => own.Concat(All.Where(a => a.Key == sheath && !own.Any(f => f.prefab == a.Value.prefab)).Select(a => a.Value)).ToArray();
    }
}
