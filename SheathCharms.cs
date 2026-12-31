using System.Collections.Generic;
using System.Linq;
using Alta.Crafting;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>
    /// The places for bag medallions on a sheath: the bag's own kind of slot, one on each face, just under the mouth.
    /// Hold the sheath in one hand and a medallion to it with the other, let go of the medallion, and hammer its nails in, as on a bag.
    /// Whatever goes on a bag there goes on here, medallions of other mods too.
    /// </summary>
    public class SheathCharms : MonoBehaviour
    {
        /// <summary>The bag's slot for medallions, by the name of its kind.</summary>
        public const string Kind = "Slot Bag Pin Collectible Attach";
        /// <summary>The numbers of the two slots. Saves go by them: never change them.</summary>
        public const int Front = 31454, Back = 31455;
        /// <summary>How far under the mouth they are, in metres.</summary>
        public const float Under = 0.07f;

        CraftingPart part; Pickup pickup; Sheath sheath; bool small;
        static readonly System.Reflection.MethodInfo SetSize = AccessTools.PropertySetter(typeof(CraftingPart), nameof(CraftingPart.Size));

        /// <summary>The sheath as something that parts go on.</summary>
        public CraftingPart Part => part ? part : part = GetComponent<CraftingPart>();

        void Awake() { pickup = GetComponent<Pickup>(); sheath = GetComponent<Sheath>(); Part.OnCrafted += Changed; Part.OnDecrafted += Changed; }
        void OnDestroy() { if (part) { part.OnCrafted -= Changed; part.OnDecrafted -= Changed; } }

        // a medallion counts as less than nothing in size, and the slot on the back takes nothing smaller than a sheath: so hanging one on changes neither its size nor how it is stored
        void Changed(CraftingPart _, bool isLoad) { SetSize.Invoke(part, new object[] { pickup.Item.Size }); pickup.StoreScaleModifier = 1; pickup.StoredScaleOffset = Vector3.zero; }

        void Update() { if (!SheathMod.Server) Offer(); }

        // ---------------------------------------------------------------- not in each other's way

        // a medallion's chain and its nails hang on bodies that nothing can push back, so wherever they touch the sheath they would shove it away
        class Close { public CraftingPart charm; public float ago; public readonly List<Collider> shapes = new List<Collider>(); }
        readonly List<Close> close = new List<Close>(); readonly List<Collider> own = new List<Collider>(); static readonly List<Collider> found = new List<Collider>();
        /// <summary>How far from its place a medallion must be before it knocks against the sheath again, in metres.</summary>
        const float Clear = 0.3f;

        void FixedUpdate()
        {
            if (!part) return;
            foreach (var s in part.Slots) { if (s.ConnectedPart) Near(s.ConnectedPart); else { var t = s.transform; for (int i = 0; i < t.childCount; i++) if (t.GetChild(i).TryGetComponent<CraftingPart>(out var nailed)) Near(nailed); } } // one that is being nailed on only hangs under the slot
            var held = Held(null, out _); if (held) Near(held);
            for (int i = close.Count - 1; i >= 0; i--)
            {
                var c = close[i]; if (!c.charm) { close.RemoveAt(i); continue; }
                bool pass = c.ago < 0.5f || !Away(c.charm); c.ago += Time.fixedDeltaTime; Pass(c, pass); if (!pass) close.RemoveAt(i);
            }
        }

        void Near(CraftingPart charm) { foreach (var c in close) if (c.charm == charm) { c.ago = 0; return; } close.Add(new Close { charm = charm }); }

        // far enough from both places, and from the whole sheath, that nothing is overlapping when they can touch again
        bool Away(CraftingPart charm)
        {
            foreach (var s in part.Slots) if ((s.transform.position - charm.transform.position).sqrMagnitude < Clear * Clear) return false;
            Own(); charm.GetComponentsInChildren(false, found); foreach (var a in own) if (On(a)) foreach (var b in found) if (On(b) && a.bounds.Intersects(b.bounds)) return false; return true;
        }

        static bool On(Collider c) => c && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy;
        // the sheath's own shapes; those of a medallion that is on count as the sheath's to the game, so they are left out
        void Own() { if (own.Count > 0) return; GetComponentsInChildren(true, own); own.RemoveAll(c => c.isTrigger || c.GetComponentInParent<Pickup>() != pickup); }

        // the game forgets what may pass what whenever a shape is switched off and on, so this looks each time
        void Pass(Close c, bool pass)
        {
            Own(); c.charm.GetComponentsInChildren(false, c.shapes); Pass(own, c.shapes, pass); var weapon = sheath ? sheath.Blade : null; if (weapon) Pass(weapon.Colliders, c.shapes, pass);
        }
        static void Pass(IEnumerable<Collider> these, List<Collider> those, bool pass) { foreach (var a in these) if (On(a)) foreach (var b in those) if (On(b) && Physics.GetIgnoreCollision(a, b) != pass) Physics.IgnoreCollision(a, b, pass); }

        // the medallion that somebody holds in one hand while the other holds this sheath
        CraftingPart Held(PlayerController who, out PlayerController holder)
        {
            holder = null; if (!pickup.IsInteractedWith) return null;
            foreach (var hand in pickup.Interactors)
            {
                if (!hand || !hand.Controller || !hand.Controller.PlayerController || who && hand.Controller.PlayerController != who) continue; var other = hand.Controller.Hand ? hand.Controller.Hand.OtherHand : null; var held = other && other.Interactor ? other.Interactor.InteractingWith as Pickup : null;
                var charm = held ? held.CraftingPart : null; if (charm && charm != part && Takes(charm)) { holder = hand.Controller.PlayerController; return charm; }
            }
            return null;
        }

        // shows where it goes when both are in the hands of whoever plays here, whichever was picked up first
        void Offer()
        {
            if (!pickup.IsInteractedWith || part.PotentialConnection != null) return; var me = PlayerController.Current; if (!me) return;
            var charm = Held(me, out _); if (charm && charm.PotentialConnection == null) CraftingOptions.Create(me, part, charm);
        }

        /// <summary>Whether there is a free place for this.</summary>
        public bool Takes(CraftingPart charm) => charm.Insert && !charm.Insert.ConnectedSlot && charm.Insert.IsAvailable() && Part.Slots.Any(s => s.IsAvailable() && s.Supports(charm.Insert.Type));

        // chains are not made to be shrunk: put away in a bag they hang still, and swing again when the sheath comes out
        void LateUpdate()
        {
            if (SheathMod.Server) return; bool now = transform.lossyScale.y < 0.98f; if (!now && !small) return; small = now;
            foreach (var s in part.Slots)
            {
                var charm = s.ConnectedPart; if (!charm) continue; var like = PrefabManager.GetPrefab(charm.Entity.Prefab.Hash); if (!like) continue; var bodies = Swinging(charm.transform); var as1 = Swinging(like.transform); if (bodies.Count != as1.Count) continue;
                for (int i = 0; i < bodies.Count; i++) { bodies[i].isKinematic = now; bodies[i].transform.localPosition = as1[i].transform.localPosition; bodies[i].transform.localRotation = as1[i].transform.localRotation; }
            }
        }
        static List<Rigidbody> Swinging(Transform of) => of.GetComponentsInChildren<Rigidbody>(true).Where(b => b.transform != of && b.GetComponent<Joint>()).ToList();

        // ---------------------------------------------------------------- making them

        /// <summary>Puts the slots on a sheath that is being made. Its other parts must be numbered already.</summary>
        internal static void Add(GameObject g, Pack.One s, JointSlot like, List<NetworkEntity> kept)
        {
            var pick = g.GetComponent<Pickup>(); var net = g.GetComponent<NetworkEntity>(); var made = new List<JointSlot>(); float y = -Under; var skin = Skin(s); Side(skin, y, out float left, out float right); float x = (left + right) / 2;
            foreach (bool front in new[] { true, false })
            {
                var o = Object.Instantiate(like.gameObject, g.transform, false); o.name = Kind + (front ? "" : " Back"); o.SetActive(true); o.transform.localPosition = new Vector3(x, y, Face(skin, x, y, front)); o.transform.localRotation = Quaternion.Euler(0, front ? 0 : 180, 0); o.transform.localScale = Vector3.one;
                foreach (var c in o.GetComponentsInChildren<CraftingPart>(true)) Object.DestroyImmediate(c.gameObject);
                var e = o.GetComponent<NetworkEntity>(); int hash = front ? Front : Back; if (kept.Any(k => k.Hash == hash)) throw new System.Exception("part number " + hash + " is taken"); Register.Set(e, "hash", hash); Register.Set(e, "embeddedId", kept.Count); Register.Set(e, "prefab", null); kept.Add(e); made.Add(o.GetComponent<JointSlot>());
            }
            var part = g.AddComponent<CraftingPart>(); Register.Set(part, "entity", net); Register.Set(part, "length", s.fits[0].depth); Register.Set(part, "lengthAxis", Vector3.up); Register.Set(part, "isBasedOnInteraction", false); Register.Set(part, "canStoreFlipped", false);
            Register.Set(part, "networkRigidbody", g.GetComponent<NetworkRigidbody>()); Register.Set(part, "pickup", pick); Register.Set(part, "slots", made.ToArray()); Register.Set(part, "impactorMaps", new Alta.Impact.ImpactorMap[0]); Register.Set(part, "hitDependants", new Component[0]);
            Register.Set(pick, "craftingPart", part); var all = ((System.Collections.IEnumerable)Register.Get(net, "networkEntityBehaviours")).Cast<object>().ToList(); all.Add(part); Register.Set(net, "networkEntityBehaviours", all);
            var result = g.GetComponent<GenericCraftingResult>(); Register.Set(result, "blockDecrafting", new Object[] { g.GetComponentInChildren<Alta.Inventory.PickupDock>(true), part }); ((ISerializationCallbackReceiver)result).OnAfterDeserialize(); // not taken apart with a medallion on
            g.AddComponent<SheathCharms>();
        }

        /// <summary>The bag's own slot, to copy.</summary>
        public static JointSlot Find(IEnumerable<NetworkPrefab> prefabs)
        {
            JointSlot found = null; foreach (var p in prefabs) { if (!p || p.name != "Bag" && p.name != "Hoarder Bag") continue; var s = p.GetComponentsInChildren<JointSlot>(true).FirstOrDefault(j => j.Types.Any(t => t && t.name == Kind)); if (s && (!found || p.name == "Bag")) found = s; }
            return found;
        }

        // its nearest look, as corners three by three
        static List<Vector3> Skin(Pack.One s)
        {
            var l = new List<Vector3>(); foreach (var p in s.pieces) foreach (var k in p.looks) { if (k.name.EndsWith("_LOD1")) continue; var m = s.meshes[k.mesh]; var v = m.vertices; foreach (int i in m.triangles) l.Add(v[i]); } return l;
        }
        static void Side(List<Vector3> t, float y, out float left, out float right)
        {
            left = float.MaxValue; right = float.MinValue; for (int i = 0; i < t.Count; i += 3) for (int k = 0; k < 3; k++) { var a = t[i + k]; var b = t[i + (k + 1) % 3]; if ((a.y - y) * (b.y - y) > 0 || a.y == b.y) continue; float x = Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y)); left = Mathf.Min(left, x); right = Mathf.Max(right, x); }
            if (left > right) left = right = 0;
        }
        // how far out the face is, around the pin rather than at one point, so it does not sink into a rim
        static float Face(List<Vector3> t, float x, float y, bool front)
        {
            float best = 0; foreach (var at in new[] { Vector2.zero, new Vector2(.012f, 0), new Vector2(-.012f, 0), new Vector2(0, .012f), new Vector2(0, -.012f) })
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector2 a = t[i], b = t[i + 1], c = t[i + 2], p = new Vector2(x, y) + at; float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(d) < 1e-10f) continue;
                    float u = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / d, v = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / d, w = 1 - u - v; if (u < 0 || v < 0 || w < 0) continue;
                    float z = u * t[i].z + v * t[i + 1].z + w * t[i + 2].z; best = front ? Mathf.Max(best, z) : Mathf.Min(best, z);
                }
            return best;
        }
    }
}
