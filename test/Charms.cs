using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Alta.Crafting;
using Alta.Networking;
using HarmonyLib;
using Township.Sheaths;
using UnityEngine;
using Object = UnityEngine.Object;

// bag medallions on the sheaths, with the game's own medallion
public partial class SheathTry
{
    static bool CharmsOnly => Environment.GetEnvironmentVariable("ATT_CHARMS") == "1"; const uint Medal = 11582;
    IEnumerator Charms()
    {
        h.Patch(AccessTools.PropertyGetter(typeof(NetworkEntity), "Spawner"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Lies))); foreach (var l in AccessTools.GetDeclaredMethods(typeof(JointInsert)).Where(x => x.Name.EndsWith("Lines") && x.ReturnType == typeof(void))) h.Patch(l, prefix: new HarmonyMethod(typeof(SheathTry), nameof(Skip))); /* the game draws these with particles that are not here */ Physics.autoSimulation = false; NetworkSceneManager.IsServer = false; var bag = PrefabManager.GetPrefab("bag"); var bagSlot = SheathCharms.Find(new[] { bag }); Check(bag && bagSlot && bag.GetComponent<CraftingPart>().Slots.Contains(bagSlot) && bagSlot.Entity.Hash == 31454, "the game's bag still has its own slot"); int n = 0;
        foreach (var p in Register.Prefabs)
        {
            var o = Instantiate(p, new Vector3(n * .42f, 0, 0), Quaternion.Euler(0, 180, 0)); var rb = o.GetComponent<Rigidbody>(); rb.isKinematic = true; var s = o.GetComponent<Sheath>(); s.enabled = false; var pick = o.GetComponent<Pickup>(); var c = o.GetComponent<SheathCharms>(); var part = o.GetComponent<CraftingPart>(); string who = p.name + ": "; o.GetComponent<LODGroup>().ForceLOD(0); n++;
            Check(c && part && pick.CraftingPart == part && part.Pickup == pick && part.Slots.Length == 2 && part.Slots.All(x => x.CraftingPart == part && x.Types.Single().name == SheathCharms.Kind && !x.IsGlowing) && part.Slots.Select(x => (int)x.Entity.Hash).SequenceEqual(new[] { 31454, 31455 }) && part.Entity == o.Entity, who + "two places, at " + string.Join(" and ", part.Slots.Select(x => x.transform.localPosition.ToString("F3"))));
            Check(((IEnumerable)F(o.Entity, "networkEntityBehaviours")).Cast<object>().Last() == (object)part && o.Embedded.Count(e => e.GetComponent<JointSlot>()) == 2 && part.Slots.All(x => ((IEnumerable)F(x.Entity, "networkEntityBehaviours")).Cast<object>().Single() == (object)x), who + "they are known to the network"); AccessTools.Method(typeof(NetworkPrefab), "UpdateEntityEmbeddedIds").Invoke(o, null); var byNumber = F(o, "embeddedHashes") as System.Collections.Generic.Dictionary<uint, NetworkEntity>; Check(byNumber != null && byNumber.TryGetValue(31454, out var s1) && s1 == part.Slots[0].Entity && byNumber.TryGetValue(31455, out var s2) && s2 == part.Slots[1].Entity && byNumber.Count == o.Embedded.Count, who + "a save finds them by their numbers, and no two parts share one");
            float before = pick.TotalWeight; int cols = pick.Colliders.Count; var res = o.GetComponent<GenericCraftingResult>(); var blocks = (IBlockGenericDecrafting[])F(res, "blockDecraftingComponents"); Check(blocks.Length == 2 && blocks.All(b => b != null) && !pick.IsCrafted && ((IBlockGenericDecrafting)part).CanDecraft, who + "bare, it can be taken apart on the deck");
            var ms = new CraftingPart[2]; for (int i = 0; i < 2; i++)
            {
                var m = Instantiate(PrefabManager.GetPrefab(Medal)).GetComponent<CraftingPart>(); ms[i] = m; bool takes = c.Takes(m); bool on = part.Slots[i].TryConnect(m, false); yield return null;
                var outw = o.transform.TransformDirection(i == 0 ? Vector3.forward : Vector3.back); Check(takes && on && part.Slots[i].ConnectedPart == m && m.transform.IsChildOf(o.transform) && Vector3.Dot(m.transform.forward, outw) > .999f && Vector3.Dot(m.transform.up, Vector3.up) > .999f, who + (i == 0 ? "front" : "back") + " medallion is on, and faces out");
            }
            var third = Instantiate(PrefabManager.GetPrefab(Medal)).GetComponent<CraftingPart>(); Check(!c.Takes(third), who + "no third one fits"); Object.DestroyImmediate(third.gameObject);
            Check(part.Size == pick.Item.Size && part.Size >= 4 && pick.StoreScaleModifier == 1 && pick.StoredScaleOffset == Vector3.zero, who + "still counts as size " + part.Size + ", so it goes on the back"); Check(pick.IsCrafted && !((IBlockGenericDecrafting)part).CanDecraft, who + "with a medallion it is not taken apart on the deck"); Check(pick.TotalWeight > before && pick.Colliders.Count > cols, who + $"weighs {before:F2}, with two {pick.TotalWeight:F2}; {pick.Colliders.Count - cols} more colliders, which a blade passes");
            { // a blade going in passes the medallions
                var fit = s.Fits.First(q => PrefabManager.GetPrefab(q.prefab)); var w = Instantiate(PrefabManager.GetPrefab(fit.prefab)).GetComponent<Pickup>(); var ig = AccessTools.Method(typeof(Sheath), "Ignore"); var mine = w.GetComponentsInChildren<Collider>(true).Where(k => k.enabled && k.gameObject.activeInHierarchy && !k.isTrigger).ToArray(); var theirs = ms.SelectMany(m => m.GetComponentsInChildren<Collider>(true)).Where(k => k.enabled && k.gameObject.activeInHierarchy && !k.isTrigger).ToArray();
                ig.Invoke(s, new object[] { w, true }); int hit = mine.Sum(k => theirs.Count(z => !Physics.GetIgnoreCollision(k, z) && !Physics.GetIgnoreLayerCollision(k.gameObject.layer, z.gameObject.layer))); Check(mine.Length > 0 && theirs.Length > 0 && hit == 0, who + $"a blade going in passes the medallions: {mine.Length} against {theirs.Length}, {hit} can touch"); Object.DestroyImmediate(w.gameObject);
            }
            // worn and swung about
            var swing = o.GetComponentsInChildren<Rigidbody>(true).Where(b => b.GetComponent<Joint>() && !b.isKinematic).ToArray(); float far = 0, shake = 0; var home = o.transform.position; Physics.gravity = new Vector3(0, -9.81f, 0);
            for (int i = 0; i < 400; i++) { if (i < 200) { o.transform.position = home + new Vector3(0, 0, .15f * Mathf.Sin(i * .06f)); o.transform.rotation = Quaternion.Euler(20 * Mathf.Sin(i * .05f), 180, 0); } else { o.transform.position = home; o.transform.rotation = Quaternion.Euler(0, 180, 0); } Physics.SyncTransforms(); Physics.Simulate(.01f); foreach (var b in swing) { far = Mathf.Max(far, ms.Min(m => (b.position - m.transform.position).magnitude)); if (i > 330) shake = Mathf.Max(shake, b.velocity.magnitude); } }
            Check(swing.Length >= 6 && far < .16f, who + $"{swing.Length} links swing and hold together, {far * 100:F1} cm at most from the pin"); Check(shake < .15f, who + $"and they come to rest: {shake * 100:F1} cm/s");
            // put away in a bag: shrunk, then back
            var late = AccessTools.Method(typeof(SheathCharms), "LateUpdate"); o.transform.localScale = Vector3.one * .4f; late.Invoke(c, null); for (int i = 0; i < 60; i++) { Physics.SyncTransforms(); Physics.Simulate(.01f); late.Invoke(c, null); } bool still = swing.All(b => b.isKinematic) && swing.All(b => ms.Any(m => (b.position - m.transform.position).magnitude < .06f));
            o.transform.localScale = Vector3.one; late.Invoke(c, null); bool free = swing.All(b => !b.isKinematic); float apart = 0; for (int i = 0; i < 100; i++) { Physics.SyncTransforms(); Physics.Simulate(.01f); late.Invoke(c, null); apart = Mathf.Max(apart, swing.Max(b => ms.Min(m => (b.position - m.transform.position).magnitude))); } if (!Bare) Check(still && free && apart < .16f, who + $"shrunk in a bag they hang still ({still}), and swing again after ({free}, {apart * 100:F1} cm)");
            // the back one comes off
            if (n == 2) { bool off = part.Slots[1].TryDisconnect(false); yield return null; Check(off && !part.Slots[1].IsUsed && part.Slots[0].IsUsed && pick.IsCrafted && ms[1].GetComponent<Rigidbody>() && !ms[1].transform.IsChildOf(o.transform) && part.Size == pick.Item.Size, who + "one comes off, the other stays"); part.Slots[0].TryDisconnect(false); yield return null; Check(!pick.IsCrafted && ((IBlockGenericDecrafting)part).CanDecraft && part.Size == pick.Item.Size && pick.Colliders.Count == cols && Mathf.Abs(pick.TotalWeight - before) < .001f, who + "both off, it is as before"); part.Slots[0].TryConnect(ms[0], false); }
        }
        // two hands: whichever was picked up first, the places light up
        {
            var d = Make("player", false, 54946u, 38566u); Hands(d); var c = d.sheath.GetComponent<SheathCharms>(); var m = Instantiate(PrefabManager.GetPrefab(Medal)).GetComponent<Pickup>(); var offer = AccessTools.Method(typeof(SheathCharms), "Offer"); Cur.SetValue(null, d.me);
            offer.Invoke(c, null); Check(c.Part.PotentialConnection == null, "nothing lights up with empty hands"); Take(d.sword, m); offer.Invoke(c, null); Check(c.Part.PotentialConnection == null, "nor with just the medallion"); Take(d.hold, d.sheath);
            string why = ""; try { offer.Invoke(c, null); } catch (Exception e) { why = " " + (e.InnerException ?? e); } if (Bare) Check(c.Part.PotentialConnection != null, "a server can work out the offer too" + why); else Check(c.Part.PotentialConnection != null && m.CraftingPart.PotentialConnection == c.Part.PotentialConnection && c.Part.Slots.All(x => x.IsGlowing), "both in hand: both places light up" + why); c.Part.PotentialConnection?.Destroy(); Check(c.Part.Slots.All(x => !x.IsGlowing), "and go out after"); Drop(d.sword, m); Take(d.sword, d.blade); offer.Invoke(c, null); Check(c.Part.PotentialConnection == null, "a sword in the other hand lights nothing up");
            Object.DestroyImmediate(m.gameObject); Object.DestroyImmediate(d.blade.gameObject); Object.DestroyImmediate(d.sheath.gameObject); Cur.SetValue(null, null);
        }
        if (!Bare)
        {
            var sun = new GameObject("sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(40, -25, 0); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .55f, .6f); yield return null; yield return null;
            Shot("charms_back", new Vector3((n - 1) * .21f, -.3f, -2.1f), new Vector3((n - 1) * .21f, -.3f, 0)); Shot("charms_front", new Vector3((n - 1) * .21f, -.3f, 2.1f), new Vector3((n - 1) * .21f, -.3f, 0)); Shot("charms_near", new Vector3(.55f, .1f, .75f), new Vector3(.25f, -.15f, 0)); Shot("charms_side", new Vector3(1.05f + .84f, -.12f, .05f), new Vector3(.84f, -.15f, 0)); Say("pictures made");
        }
    }
    // a world that only knows where loose things lie
    static object ground;
    static bool Lies(ref object __result, MethodBase __originalMethod) { if (ground == null) { var y = ((MethodInfo)__originalMethod).ReturnType; var real = y.Assembly.GetTypes().First(k => !k.IsAbstract && y.IsAssignableFrom(k)); ground = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(real); AccessTools.Property(y, "DefaultSpawnedFolder").SetValue(ground, new GameObject("loose").transform, null); } __result = ground; return false; }
    static void Hands(Side d) // the hands know each other the way the game's do
    {
        foreach (var i in new[] { d.sword, d.hold }) { var g = new GameObject("hand"); g.SetActive(false); g.transform.SetParent(i.transform, false); var h = g.AddComponent<Alta.Character.Hand>(); S(h, "controller", i.Controller); S(i.Controller, "hand", h); var f = AccessTools.GetDeclaredFields(typeof(Alta.Character.Hand)).FirstOrDefault(x => x.FieldType == typeof(HandIndex)); if (f != null) f.SetValue(h, i == d.hold ? HandIndex.Left : HandIndex.Right); }
    }
}
