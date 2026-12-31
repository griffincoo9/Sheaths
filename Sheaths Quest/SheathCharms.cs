using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppAlta.Crafting;
using Il2CppAlta.Inventory;
using Il2CppAlta.Networking;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Township.Sheaths
{
    /// <summary>
    /// The places for bag medallions on a sheath: the bag's own kind of slot, one on each face, just under the mouth.
    /// Hold the sheath in one hand and a medallion to it with the other, let go of the medallion, and hammer its nails in, as on a bag.
    /// Whatever goes on a bag there goes on here, medallions of other mods too.
    /// </summary>
    public class SheathCharms
    {
        /// <summary>The bag's slot for medallions, by the name of its kind.</summary>
        public const string Kind = "Slot Bag Pin Collectible Attach";
        /// <summary>The numbers of the two slots. Saves go by them, and they are the same as on the PC: never change them.</summary>
        public const int Front = 31454, Back = 31455;
        /// <summary>The bags that have such a slot, by the number of their prefab.</summary>
        public const uint Bag = 35324, HoarderBag = 54214;
        /// <summary>How far under the mouth they are, in metres.</summary>
        public const float Under = 0.07f;

        readonly CraftingPart part; readonly Pickup pickup; readonly Transform transform; readonly Sheath sheath; CraftingChanged changed; bool small, broken, stuck;

        SheathCharms(CraftingPart on, Pickup of, Sheath it) { part = on; pickup = of; transform = on.transform; sheath = it; }

        /// <summary>For a sheath that has the slots; null for one that has none.</summary>
        public static SheathCharms On(SheathHost host, Sheath it)
        {
            try
            {
                var pickup = host.GetComponent<Pickup>(); var part = host.GetComponent<CraftingPart>(); if (!pickup || !part) return null; var c = new SheathCharms(part, pickup, it);
                c.changed = (Action<CraftingPart, bool>)c.Changed; part.add_OnCrafted(c.changed); part.add_OnDecrafted(c.changed); return c;
            }
            catch (Exception e) { MelonLogger.Error("Sheaths: trouble with the places for medallions: " + e); return null; }
        }

        /// <summary>Lets go.</summary>
        public void Off() { if (part && changed != null) { part.remove_OnCrafted(changed); part.remove_OnDecrafted(changed); } changed = null; }

        // a medallion counts as less than nothing in size, and the slot on the back takes nothing smaller than a sheath: so hanging one on changes neither its size nor how it is stored
        void Changed(CraftingPart _, bool isLoad) { part.Size = pickup.Item.Size; pickup.StoreScaleModifier = 1; pickup.StoredScaleOffset = Vector3.zero; }

        /// <summary>Every frame. Trouble here is said once, and the sheath goes on without it.</summary>
        public void Tick() { if (broken) return; try { Offer(); Hush(); } catch (Exception e) { broken = true; MelonLogger.Error("Sheaths: trouble with a medallion: " + e); } }

        // ---------------------------------------------------------------- not in each other's way

        // a medallion's chain and its nails hang on bodies that nothing can push back, so wherever they touch the sheath they would shove it away
        class Close { public CraftingPart charm; public float ago; public int children = -1, age, told, sign; public readonly List<Collider> shapes = new List<Collider>(); }
        readonly List<Close> close = new List<Close>(); readonly List<Collider> own = new List<Collider>();
        /// <summary>How far from its place a medallion must be before it knocks against the sheath again, in metres.</summary>
        const float Clear = 0.3f;

        /// <summary>Every step of the physics. Trouble here is said once, and the sheath goes on without it.</summary>
        public void Step() { if (stuck) return; try { KeepApart(); } catch (Exception e) { stuck = true; MelonLogger.Error("Sheaths: trouble with a medallion in the way: " + e); } }

        void KeepApart()
        {
            if (!part || !pickup) return;
            foreach (var s in part.slots)
            {
                if (!s) continue; var on = s.ConnectedPart; if (on) { Near(on); continue; }
                var t = s.transform; for (int i = 0, n = t.childCount; i < n; i++) { var nailed = t.GetChild(i).GetComponent<CraftingPart>(); if (nailed) Near(nailed); } // one that is being nailed on only hangs under the slot
            }
            var held = Held(null); if (held) Near(held);
            for (int i = close.Count - 1; i >= 0; i--)
            {
                var c = close[i]; if (!c.charm) { close.RemoveAt(i); continue; }
                Look(c); bool pass = c.ago < 0.5f || !Away(c); c.ago += Time.fixedDeltaTime; var weapon = sheath.Blade;
                int sign = (pass ? 1 : 2) + (c.charm.Insert && c.charm.Insert.ConnectedSlot ? 4 : 0); foreach (var a in own) sign = Sign(sign, a); foreach (var b in c.shapes) sign = Sign(sign, b); if (weapon) foreach (var a in weapon.Colliders) sign = Sign(sign, a);
                if (sign == c.sign && --c.told > 0) continue; c.sign = sign; c.told = 5; Pass(own, c.shapes, pass); if (weapon) foreach (var a in weapon.Colliders) if (Solid(a)) Pass(a, c.shapes, pass); if (!pass) close.RemoveAt(i);
            }
        }

        void Near(CraftingPart charm) { foreach (var c in close) if (c.charm && c.charm.Pointer == charm.Pointer) { c.ago = 0; return; } close.Add(new Close { charm = charm }); }

        // its shapes, looked up again when nails come or go, and now and then
        void Look(Close c)
        {
            if (own.Count == 0) foreach (var a in transform.GetComponentsInChildren<Collider>(true)) { if (!a || a.isTrigger) continue; var of = a.GetComponentInParent<Pickup>(); if (of && of.Pointer == pickup.Pointer) own.Add(a); } // those of a medallion that is on count as the sheath's to the game, so they are left out
            int n = c.charm.transform.childCount; if (n == c.children && --c.age > 0) return; c.children = n; c.age = 25; c.shapes.Clear(); foreach (var b in c.charm.GetComponentsInChildren<Collider>(true)) if (b) c.shapes.Add(b);
        }

        // far enough from both places, and from the whole sheath, that nothing is overlapping when they can touch again
        bool Away(Close c)
        {
            foreach (var s in part.slots) if (s && (s.transform.position - c.charm.transform.position).sqrMagnitude < Clear * Clear) return false;
            foreach (var a in own) if (Solid(a)) { var box = a.bounds; foreach (var b in c.shapes) if (Solid(b) && box.Intersects(b.bounds)) return false; } return true;
        }

        static bool Solid(Collider c) => c && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy;
        // the game forgets what may pass what whenever a shape is switched off and on, so it is told again when any of them changes, and every few steps. Asking it what it still knows may not work on the headset
        static int Sign(int so, Collider c) => unchecked(so * 31 + (Solid(c) ? c.GetInstanceID() : 7));
        static void Pass(List<Collider> these, List<Collider> those, bool pass) { foreach (var a in these) if (Solid(a)) Pass(a, those, pass); }
        static void Pass(Collider a, List<Collider> those, bool pass) { foreach (var b in those) if (Solid(b)) Physics.IgnoreCollision(a, b, pass); }

        // shows where it goes when both are in the hands of whoever plays here, whichever was picked up first
        void Offer()
        {
            if (!pickup || !pickup.IsInteractedWith || part.PotentialConnection != null) return; var me = PlayerController.Current; if (!me) return;
            var charm = Held(me); if (charm && charm.PotentialConnection == null) CraftingOptions.Create(me, part, charm);
        }

        // the medallion that somebody, or just this player, holds in one hand while the other holds this sheath
        CraftingPart Held(PlayerController who)
        {
            if (!pickup.IsInteractedWith) return null;
            foreach (var hand in pickup.Interactors)
            {
                if (!hand || !hand.Controller) continue; var whose = hand.Controller.PlayerController; if (!whose || who && whose.Pointer != who.Pointer) continue; var own = hand.Controller.Hand; var other = own ? own.OtherHand : null; var there = other ? other.Interactor : null; var thing = there ? there.InteractingWith : null; var held = thing ? thing.TryCast<Pickup>() : null;
                var charm = held ? held.CraftingPart : null; if (charm && charm.Pointer != part.Pointer && Takes(charm)) return charm;
            }
            return null;
        }

        // whether there is a free place for this
        bool Takes(CraftingPart charm)
        {
            var insert = charm.Insert; if (!insert || insert.ConnectedSlot || !insert.IsAvailable(false)) return false; var type = insert.Type; if (!type) return false;
            foreach (var s in part.slots) if (s && s.IsAvailable(false) && s.Supports(type)) return true; return false;
        }

        // chains are not made to be shrunk: put away in a bag they hang still, and swing again when the sheath comes out
        void Hush()
        {
            bool now = transform.lossyScale.y < 0.98f; if (!now && !small) return; small = now;
            foreach (var s in part.slots)
            {
                var charm = s ? s.ConnectedPart : null; if (!charm) continue; var like = Register.Prefab(charm.Entity.Prefab.Hash); if (!like) continue; var bodies = Swinging(charm.transform); var as1 = Swinging(like.transform); if (bodies.Count != as1.Count) continue;
                for (int i = 0; i < bodies.Count; i++) { bodies[i].isKinematic = now; bodies[i].transform.localPosition = as1[i].transform.localPosition; bodies[i].transform.localRotation = as1[i].transform.localRotation; }
            }
        }
        static List<Rigidbody> Swinging(Transform of) { var l = new List<Rigidbody>(); foreach (var b in of.GetComponentsInChildren<Rigidbody>(true)) if (b.transform.Pointer != of.Pointer && b.GetComponent<Joint>()) l.Add(b); return l; }

        // ---------------------------------------------------------------- making them

        /// <summary>Puts the slots on a sheath that is being made. Its other parts must be numbered already.</summary>
        internal static void Add(GameObject g, Pack.One s, JointSlot like, Il2CppSystem.Collections.Generic.List<NetworkEntity> kept, PickupDock dock, GenericCraftingResult result)
        {
            var pick = g.GetComponent<Pickup>(); var net = g.GetComponent<NetworkEntity>(); var made = new List<JointSlot>(); float y = -Under; var skin = Skin(s); Side(skin, y, out float left, out float right); float x = (left + right) / 2; var part = g.AddComponent<CraftingPart>();
            foreach (bool front in new[] { true, false })
            {
                var o = Object.Instantiate(like.gameObject, g.transform, false); o.name = Kind + (front ? "" : " Back"); o.SetActive(true); o.transform.localPosition = new Vector3(x, y, Face(skin, x, y, front)); o.transform.localRotation = Quaternion.Euler(0, front ? 0 : 180, 0); o.transform.localScale = Vector3.one;
                foreach (var c in o.GetComponentsInChildren<CraftingPart>(true)) Object.DestroyImmediate(c.gameObject);
                var e = o.GetComponent<NetworkEntity>(); int hash = front ? Front : Back; foreach (var k in kept) if (k.hash == hash) throw new Exception("part number " + hash + " is taken"); e.hash = hash; e.embeddedId = kept.Count; e.prefab = null; kept.Add(e); var slot = o.GetComponent<JointSlot>(); slot.craftingPart = part; made.Add(slot);
            }
            part.entity = net; part.length = s.fits[0].depth; part.lengthAxis = Vector3.up; part.isBasedOnInteraction = false; part.canStoreFlipped = false; part.networkRigidbody = g.GetComponent<NetworkRigidbody>(); part.pickup = pick; part.slots = made.ToArray();
            part.impactorMaps = new Il2CppReferenceArray<Il2CppAlta.Impact.ImpactorMap>((long)0); part.hitDependants = new Il2CppReferenceArray<Component>((long)0); pick.craftingPart = part;
            var all = new List<MonoBehaviour>(); var had = net.networkEntityBehaviours; if (had != null) foreach (var b in had) if (b) all.Add(b); all.Add(part); net.networkEntityBehaviours = all.ToArray();
            result.blockDecrafting = new MonoBehaviour[] { dock, part }; result.UnityEngine_ISerializationCallbackReceiver_OnAfterDeserialize(); // not taken apart with a medallion on
        }

        /// <summary>The bag's own slot, to copy.</summary>
        internal static JointSlot Find()
        {
            foreach (uint number in new[] { Bag, HoarderBag })
            {
                var p = Register.Prefab(number); if (!p) continue;
                foreach (var j in p.GetComponentsInChildren<JointSlot>(true)) { var types = j.types; if (types == null) continue; for (int i = 0; i < types.Count; i++) if (types[i] && types[i].name == Kind) return j; }
            }
            return null;
        }

        // its nearest look, as corners three by three
        static List<Vector3> Skin(Pack.One s)
        {
            var l = new List<Vector3>(); foreach (var p in s.pieces) foreach (var k in p.looks) { if (k.name.EndsWith("_LOD1")) continue; var m = s.meshes[k.mesh]; Vector3[] v = m.vertices; int[] t = m.triangles; foreach (int i in t) l.Add(v[i]); } return l;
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
