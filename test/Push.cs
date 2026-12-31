using System;
using System.Collections;
using System.Linq;
using Alta.Crafting;
using Alta.Networking;
using HarmonyLib;
using Township.Sheaths;
using UnityEngine;
using Object = UnityEngine.Object;

// a medallion and its nails must not push the sheath they are on. Here the sheath floats freely, so any push shows
public partial class SheathTry
{
    static bool PushOnly => Environment.GetEnvironmentVariable("ATT_PUSH") == "1";
    static readonly System.Reflection.MethodInfo CharmFixed = AccessTools.Method(typeof(SheathCharms), "FixedUpdate"), Nailing = AccessTools.Method(typeof(ConfirmationCraftingPart), "SetupNailing"), PopOff = AccessTools.Method(typeof(ConfirmationCraftingPart), "Popout");
    static GenericCraftingNail[] NailsOf(CraftingPart m) => F(m, "nails") as GenericCraftingNail[];
    static Collider[] Solid(Component of) => of.GetComponentsInChildren<Collider>().Where(k => k.enabled && !k.isTrigger).ToArray();
    static void Plain(ref bool isPlayingEffects) => isPlayingEffects = false;
    static bool Zero(ref float __result) { __result = 0; return false; }
    static int Touching(Collider[] a, Collider[] b) => a.Sum(k => b.Count(z => k != z && !Physics.GetIgnoreCollision(k, z) && !Physics.GetIgnoreLayerCollision(k.gameObject.layer, z.gameObject.layer)));
    static void Float(Rigidbody b) { b.isKinematic = false; b.useGravity = false; b.drag = b.angularDrag = 0; b.velocity = b.angularVelocity = Vector3.zero; }
    IEnumerator Push()
    {
        Physics.autoSimulation = false; Physics.gravity = new Vector3(0, -9.81f, 0); NetworkSceneManager.IsServer = false; Say("pushing");
        h.Patch(AccessTools.PropertyGetter(typeof(NetworkEntity), "Spawner"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Lies))); foreach (var l in AccessTools.GetDeclaredMethods(typeof(JointInsert)).Where(x => x.Name.EndsWith("Lines") && x.ReturnType == typeof(void))) h.Patch(l, prefix: new HarmonyMethod(typeof(SheathTry), nameof(Skip)));
        h.Patch(AccessTools.PropertyGetter(typeof(GenericCraftingSettings), "TimeBeforeSound"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Zero))); foreach (var l in AccessTools.GetDeclaredMethods(typeof(GenericCraftingSettings)).Where(x => x.Name == "GetNailEffect" || x.Name == "PlayTimeEndingSound")) h.Patch(l, prefix: new HarmonyMethod(typeof(SheathTry), nameof(Skip))); /* these need a file of settings that is not here */
        h.Patch(AccessTools.Method(typeof(JointSlot), "TryConnect"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Plain))); // no sparks
        var ways = new[] { ("upright", Quaternion.identity), ("on its back", Quaternion.Euler(90, 0, 0)), ("on its face", Quaternion.Euler(-90, 0, 0)), ("upside down", Quaternion.Euler(0, 0, 180)) };
        foreach (var p in Register.Prefabs)
        {
            float nailPush = 0, nailTurn = 0, onPush = 0, onTurn = 0; int nails = 0, hits = 0, runs = 0, done = 0; double cost = 0; int steps = 0; string worstNail = "", worstOn = ""; bool hammer = true, again = true;
            foreach (bool front in new[] { true, false }) foreach (var (way, turn) in ways)
            {
                var o = Instantiate(p, new Vector3(0, 5, 0), turn); var s = o.GetComponent<Sheath>(); s.enabled = false; var c = o.GetComponent<SheathCharms>(); var part = o.GetComponent<CraftingPart>(); var rb = o.GetComponent<Rigidbody>(); Float(rb); var slot = part.Slots[front ? 0 : 1]; var own = Solid(o);
                var m = Instantiate(PrefabManager.GetPrefab(Medal)).GetComponent<ConfirmationCraftingPart>(); runs++; yield return null;
                void Go(int n) { for (int i = 0; i < n; i++) { var w = System.Diagnostics.Stopwatch.StartNew(); CharmFixed?.Invoke(c, null); cost += w.Elapsed.TotalMilliseconds; steps++; Physics.SyncTransforms(); Physics.Simulate(.01f); } }
                Nailing.Invoke(m, new object[] { slot }); var ns = NailsOf(m); nails += ns == null ? 0 : ns.Length; var at = o.transform.position; var r = o.transform.rotation; Go(100);
                float push = (o.transform.position - at).magnitude, tilt = Quaternion.Angle(o.transform.rotation, r); if (push > nailPush) { nailPush = push; worstNail = (front ? "front " : "back ") + way; } nailTurn = Mathf.Max(nailTurn, tilt); hits += Touching(own, Solid(m));
                var tool = GameObject.CreatePrimitive(PrimitiveType.Cube); foreach (var q in ns) foreach (var k in Solid(q)) hammer &= !Physics.GetIgnoreCollision(k, tool.GetComponent<Collider>()); Object.DestroyImmediate(tool);
                Float(rb); foreach (var q in ns) q.ApplyDamage(1); if (slot.ConnectedPart == m && NailsOf(m) == null) done++; yield return null; Float(rb); at = o.transform.position; r = o.transform.rotation; Float(rb); Go(200);
                push = (o.transform.position - at).magnitude; tilt = Quaternion.Angle(o.transform.rotation, r); if (push > onPush) { onPush = push; worstOn = (front ? "front " : "back ") + way; } onTurn = Mathf.Max(onTurn, tilt);
                if (slot.ConnectedPart == m) { slot.TryDisconnect(false); yield return null; m.transform.position = new Vector3(3, 5, 0); foreach (var b in m.GetComponentsInChildren<Rigidbody>()) b.isKinematic = true; Physics.SyncTransforms(); Go(80); again &= Touching(own, Solid(m)) == own.Length * Solid(m).Length; }
                Object.DestroyImmediate(m.gameObject); Object.DestroyImmediate(o.gameObject);
            }
            string who = p.name + ": "; Check(nails == runs * 2 && done == runs, who + $"{runs} medallions, two nails each ({nails}), all hammered in ({done})");
            Check(nailPush < .001f && nailTurn < .2f && hits == 0, who + $"while it is being nailed on, the sheath is pushed {nailPush * 100:F2} cm and turned {nailTurn:F1} degrees at most ({worstNail}); {hits} pairs can touch");
            Check(onPush < .001f && onTurn < .2f, who + $"with it on, the sheath is pushed {onPush * 100:F2} cm and turned {onTurn:F1} degrees at most in two seconds ({worstOn})");
            Check(hammer, who + "a hammer still hits the nails"); Check(again, who + "taken off and away, the two knock against each other again"); Say($"{p.name}: {cost / Mathf.Max(1, steps):F3} ms a step");
        }
        { // held to it with the other hand, a weapon inside
            var d = Make("player", false, 54946u, 38566u); Hands(d); var c = d.sheath.GetComponent<SheathCharms>(); var part = c.Part; d.Do(() => d.blade.DockInto(null, d.s.Dock, 1, true)); yield return null; yield return null;
            var m = Instantiate(PrefabManager.GetPrefab(Medal)).GetComponent<ConfirmationCraftingPart>(); Cur.SetValue(null, d.me); NetworkSceneManager.IsServer = false; var rb = d.sheath.Rigidbody; var mb = m.Pickup.Rigidbody; var offer = AccessTools.Method(typeof(SheathCharms), "Offer");
            var slot = part.Slots[0]; var far = slot.transform.position + d.sheath.transform.forward * .2f; m.transform.SetPositionAndRotation(far, d.sheath.transform.rotation); mb.isKinematic = true; Float(rb); Take(d.hold, d.sheath); Take(d.sword, m.Pickup); offer.Invoke(c, null); Check(part.PotentialConnection != null, "medallion in the other hand: the places light up"); var own = Solid(d.sheath).Where(k => !k.transform.IsChildOf(d.blade.transform)).ToArray(); var at = d.sheath.transform.position; var r = d.sheath.transform.rotation;
            for (int i = 0; i < 100; i++) { mb.MovePosition(Vector3.Lerp(far, slot.transform.position, i / 60f)); CharmFixed?.Invoke(c, null); Physics.Simulate(.01f); }
            float push = (d.sheath.transform.position - at).magnitude; Check(push < .001f && Quaternion.Angle(r, d.sheath.transform.rotation) < .2f, $"held against the sheath, it pushes it {push * 100:F2} cm away"); Check(d.s.Blade == d.blade && Touching(Solid(d.blade), Solid(m)) == 0, $"nor does it knock against the weapon inside ({Solid(d.blade).Length} shapes are on)");
            part.PotentialConnection?.Destroy(); Drop(d.sword, m.Pickup); Float(rb); d.sheath.transform.SetPositionAndRotation(at, r); Nailing.Invoke(m, new object[] { slot }); for (int i = 0; i < 60; i++) { CharmFixed?.Invoke(c, null); Physics.SyncTransforms(); Physics.Simulate(.01f); }
            Float(rb); at = d.sheath.transform.position; PopOff.Invoke(m, null); m.Pickup.Rigidbody.useGravity = true; for (int i = 0; i < 100; i++) { CharmFixed?.Invoke(c, null); Physics.SyncTransforms(); Physics.Simulate(.01f); }
            push = (d.sheath.transform.position - at).magnitude; Check(push < .001f, $"left unnailed it drops off without a push: {push * 100:F2} cm"); Check(Touching(own, Solid(m)) > 0, "and knocks against the sheath again once it is away");
            Object.DestroyImmediate(m.gameObject);
        }
    }
}
