using System.Linq;
using Alta.Crafting;
using HarmonyLib;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>
    /// The crafting deck only notices ingredients held within about 0.7 m of its middle. The longest sheath reaches further than
    /// that, so while one of our pages lies on the deck its catch area grows to the ends of that sheath. Every other recipe keeps the game's own.
    /// </summary>
    public static class SheathDeck
    {
        const string AreaName = "Drop Area"; const float Usual = .75f, UsualHeight = 1.75f, Spare = .15f, AboveTable = .62f;

        /// <summary>Starts watching the decks.</summary>
        public static void Hook(HarmonyLib.Harmony h)
        {
            var after = new HarmonyMethod(typeof(SheathDeck), nameof(Fit));
            h.Patch(AccessTools.Method(typeof(GenericCraftingStation), "SetupLOD"), postfix: after); h.Patch(AccessTools.Method(typeof(GenericCraftingStation), "ClearLOD"), postfix: after);
        }

        /// <summary>How wide the catch area must be for pieces lying this far from the middle; never less than the game's own.</summary>
        public static float ReachFor(float farthest) => Mathf.Max(Usual, Mathf.Sqrt((farthest + Spare) * (farthest + Spare) + AboveTable * AboveTable));

        static void Fit(GenericCraftingStation __instance, IProject ___currentProject)
        {
            var area = __instance.GetComponentsInChildren<CapsuleCollider>(true).FirstOrDefault(c => c.isTrigger && c.name == AreaName); if (!area) return;
            float reach = Usual;
            if (___currentProject != null && Register.Recipes.Contains(___currentProject.Recipe))
            {
                var mid = __instance.PiecesParent.position; float far = ___currentProject.MappedPieces.Values.Max(p => Vector3.ProjectOnPlane(p.CenterPosition - mid, Vector3.up).magnitude); if (far > .65f) reach = ReachFor(far);
            }
            area.radius = reach; area.height = Mathf.Max(UsualHeight, reach * 2);
        }
    }
}
