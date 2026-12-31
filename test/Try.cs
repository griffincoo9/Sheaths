using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Text; using Alta; using Alta.Crafting; using Alta.Inventory; using Alta.Networking; using Alta.Pages; using HarmonyLib; using UnityEngine; using Township.Sheaths; using Object = UnityEngine.Object;
public partial class SheathTry : MonoBehaviour
{
    static StringBuilder log = new StringBuilder(); static void Say(string s) { log.AppendLine(s); File.WriteAllText("Out/try.txt", log.ToString()); }
    static void Check(bool ok, string what) => Say((ok ? "PASS " : "FAIL ") + what);
    static object F(object on, string f) => AccessTools.Field(on.GetType(), f).GetValue(on); static void S(object on, string f, object v) => AccessTools.Field(on.GetType(), f).SetValue(on, v);
    static bool All => Environment.GetEnvironmentVariable("ATT_ALL") == "1"; static bool Bare => Environment.GetEnvironmentVariable("ATT_ALL") == "2"; static bool Yes(ref bool __result) { __result = true; return false; }
    public static void Go() { AccessTools.Field(AccessTools.TypeByName("UnityEngineInternal.Input.NativeInputSystem"), "onUpdate").SetValue(null, null); new GameObject("try").AddComponent<SheathTry>(); }
    IEnumerator Start()
    {
        Application.logMessageReceived += (m, s, t) => { if (t == LogType.Exception || t == LogType.Error) errors.Add(m.Split('\n')[0] + " @ " + string.Join(" < ", s.Split('\n').Take(4).ToArray())); };
        bool ok = true; try { Setup(); } catch (Exception e) { Check(false, "setup " + e); ok = false; }
        yield return null; if (ok) { try { Lists(); } catch (Exception e) { Check(false, "lists " + e); } try { SkillLists(); } catch (Exception e) { Check(false, "skill lists " + e); } foreach (var s in Register.Prefabs) try { Thing(s); } catch (Exception e) { Check(false, s.name + " " + e); } if (Tales) try { Fits(); } catch (Exception e) { Check(false, "tales " + e); } yield return null; if (CharmsOnly) yield return Safe(Charms()); else if (PushOnly) yield return Safe(Push()); else { if (!All) yield return Safe(Slides()); if (!Bare) yield return Safe(Tales ? TalePictures() : Pictures()); } }
        foreach (var g in errors.GroupBy(e => e).Take(12)) Say("error x" + g.Count() + ": " + g.Key); Say("done"); System.Diagnostics.Process.GetCurrentProcess().Kill(); Type.GetType("UnityEditor.EditorApplication, UnityEditor").GetMethod("Exit").Invoke(null, new object[] { 0 });
    }
    // one step after another, and an error ends it at once rather than leaving it hanging
    static IEnumerator Safe(IEnumerator top)
    {
        Time.captureFramerate = 100; // as fast as it can go, but the same every time
        var stack = new Stack<IEnumerator>(); stack.Push(top); float end = Time.realtimeSinceStartup + 150;
        while (stack.Count > 0)
        {
            object at = null; try { if (Time.realtimeSinceStartup > end) throw new Exception("more than a minute"); if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } at = stack.Peek().Current; } catch (Exception e) { Check(false, "stopped: " + e); yield break; }
            if (at is IEnumerator more) stack.Push(more); else yield return at;
        }
    }
    // the game's own message about docking goes nowhere: the test passes it on itself
    static bool patched; static void Wire(Pickup x)
    {
        var dk = F(x, "docker"); var f = AccessTools.Field(dk.GetType(), "requestDock"); f.SetValue(dk, System.Runtime.Serialization.FormatterServices.GetUninitializedObject(f.FieldType));
        if (patched) return; patched = true; foreach (var m in f.FieldType.GetMethods().Where(m => m.Name == "SendToChunks")) h.Patch(m.DeclaringType == f.FieldType ? m : AccessTools.Method(m.DeclaringType, m.Name, m.GetParameters().Select(q => q.ParameterType).ToArray()), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Skip)));
    }
    static readonly Dictionary<PlayerController, Transform> folders = new Dictionary<PlayerController, Transform>();
    static bool Folder(Interactor __instance, ref Transform __result) { var p = __instance.Controller.PlayerController; if (!folders.TryGetValue(p, out var f) || !f) folders[p] = f = new GameObject(p.name + " folder").transform; __result = f; return false; } // the pretend players are asleep, and what they hold must not be
    static bool Nothing(ref Item __result) { __result = null; return false; }
    static readonly List<string> errors = new List<string>();
    static HarmonyLib.Harmony h = new HarmonyLib.Harmony("try");
    static void Setup()
    {
        if (!Bare) { AccessTools.Field(typeof(ApplicationManager), "needsToCache").SetValue(null, false); AccessTools.Field(typeof(ApplicationManager), "isHeadless").SetValue(null, false); } // a run without a window counts as a server otherwise
        if (!Bare) h.Patch(AccessTools.Method(typeof(PrefabManager), "RemoveAllMaterialsAndMeshesOnPrefabs"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Skip))); // it thinks that a run without a window is a server
        PrefabManager.PrepareSpawnSetups(); var map = Register.Map; if (CharmsOnly) Meshes("before"); Say("game prefabs here: " + map.Count);
        if (Tales) StandIns(map);
        if (All) foreach (uint n in new uint[] { 52114, 64952 }) { var d = new GameObject("stand-in " + n); d.SetActive(false); var p = d.AddComponent<NetworkPrefab>(); S(p, "hash", (int)n); map[n] = p; }
        h.Patch(AccessTools.PropertyGetter(typeof(CommonPrefabs), "PouchItem"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Nothing)));
        h.Patch(AccessTools.PropertyGetter(typeof(Interactor), "Folder"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Folder)));
        foreach (var n in new[] { "GenerateSerializedData", "ChangePickupsSaveMode", "CreateNewImage", "OnQuantityChanged" }) h.Patch(AccessTools.Method(typeof(PickupDock), n), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Skip))); h.Patch(AccessTools.Method(typeof(GameTaskManager), "ActionExecuted"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Skip))); // saving and quests have nothing to work with here
        if (Bare) h.Patch(AccessTools.PropertyGetter(typeof(ApplicationManager), "IsHeadless"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Yes)));
        Check(SheathMod.Server == Bare, "knows that it is " + (Bare ? "a server without a screen" : "a game with a screen"));
        new HarmonyLib.Harmony("own-hand").Patch(AccessTools.PropertyGetter(typeof(Interactor), "IsLocal"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(OwnHand))); // before anything that asks is compiled, or it keeps the real answer
        SheathMod.Start(h); SheathMod.Serve(); PrefabManager.PrepareSpawnSetups(); if (CharmsOnly) Meshes("after");
        h.Patch(AccessTools.PropertyGetter(typeof(BeastVoice), "Loudness"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Quiet))); h.Patch(AccessTools.Method(typeof(BeastVoice), "Ears"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Skip)));
        h.Patch(AccessTools.Method(typeof(SheathServer), "Entity"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Find))); h.Patch(AccessTools.Method(typeof(SheathServer), "All"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(ToAll))); h.Patch(AccessTools.Method(typeof(Net), "Tell", new[] { typeof(Township.Sheaths.Say), typeof(byte[]) }), prefix: new HarmonyMethod(typeof(SheathTry), nameof(ToServer)));
    }
    static bool Quiet(ref float __result) { __result = 0; return false; } static bool Skip() => false;

    static void Lists()
    {
        Check(Register.Prefabs.Count == (All ? 7 : 5), "added: " + string.Join(", ", Register.Prefabs.Select(p => p.name))); Check(Register.Without.Count == (All ? 0 : 2), "left out: " + string.Join(", ", Register.Without));
        if (!Bare) Check(SheathSound.Files.Length == 17 && SheathSound.Files.All(c => c && c.length > .05f) && SheathSound.Set("Draw").Length == 4, "17 sounds");
        foreach (var p in Register.Prefabs) { var i = p.GetComponent<Pickup>().Item; Check(PrefabManager.GetPrefab(p.Hash) == p && PrefabManager.GetPrefab(p.name.ToLower().Replace(" ", "")) == p && HashedGeneralValue<Item>.Get(i.Hash) == i && i.name == p.name && HashedGeneralValue<Glyph>.Get(i.Glyph.Hash) == i.Glyph && (Bare || i.Glyph.Sprite), p.name + " is found by number and by name; item " + i.Hash + (Bare ? "" : ", picture " + i.Glyph.Sprite.rect.width + " px at " + i.Glyph.Sprite.pixelsPerUnit)); }
        var donor = HashedGeneralValue<GenericCraftingRecipe>.All.First(r => r.name == "Standard Quiver Crafting Recipe"); var q = donor.Pieces.SelectMany(p => new[] { p.mesh.name }).Count(); Check(q == 9 && donor.Pieces.All(p => p.source), "the quiver's own recipe is untouched");
        var quiver = PrefabManager.GetPrefab("quiver"); Check(quiver.GetComponentsInChildren<PhysicalMaterialPart>(true).Length == 9 && !quiver.GetComponent<Sheath>() && quiver.GetComponentInChildren<PickupDock>(true).Settings.name == "Quiver Arrow Dock" && quiver.GetComponent<Pickup>().Item.name == "Quiver", "the quiver itself is untouched");
        var books = HashedGeneralValue<PageCollection>.All.Where(b => ((Object[])F(b, "pageBases")).Contains(donor)).ToArray(); Check(books.Length > 0 && Register.Recipes.All(r => books.All(b => ((Object[])F(b, "pageBases")).Count(x => x == r) == 1)), "pages are in " + string.Join(", ", books.Select(b => b.name)));
        foreach (var r in Register.Recipes)
        {
            var made = PrefabManager.GetPrefab(r.ResultHash); var parts = made.GetComponent<GenericCraftingResult>().Parts; var steps = r.Pieces.Select(p => p.level).Distinct().OrderBy(x => x).ToArray();
            Check(GenericCraftingRecipe.GetRecipe(made) == r && steps.SequenceEqual(Enumerable.Range(0, steps.Length)) && r.Pieces.All(p => p.source && p.source.Prefab && p.mesh && p.collisionMesh && p.nailSettings.nailDefinition) && steps.Skip(1).All(x => r.Pieces.Where(p => p.level == x).Any(p => p.nailSettings.nails.Length > 0)) && r.Pieces.Select(p => p.resultHash).OrderBy(x => x).SequenceEqual(parts.Keys.OrderBy(x => x)), r.name + ": " + string.Join(", ", r.Pieces.GroupBy(p => p.level + " " + p.source.name).Select(g => g.Count() + "x " + g.Key)) + "; " + r.Pieces.Sum(p => p.nailSettings.nails.Length) + " nails");
            Say("   recipe " + (GenericCraftingRecipe.GetRecipe(made) == r) + ", steps " + string.Join(",", steps) + ", ingredients " + r.Pieces.All(p => p.source && p.source.Prefab) + ", meshes " + r.Pieces.All(p => p.mesh && p.collisionMesh) + ", nails by step " + string.Join(",", r.Pieces.Select(p => p.level + ":" + p.nailSettings.nails.Length)) + " (quiver " + string.Join(",", donor.Pieces.Select(p => p.level + ":" + p.nailSettings.nails.Length)) + ")" + ", nail kind " + r.Pieces.All(p => p.nailSettings.nailDefinition) + " (quiver's own: " + donor.Pieces.All(p => p.nailSettings.nailDefinition) + "), parts " + string.Join(",", r.Pieces.Select(p => p.resultHash)) + " / " + string.Join(",", parts.Keys));
            // the source must be allowed to be the stuff the part shows
            foreach (var p in r.Pieces) { var sp = p.source.Prefab.GetComponentInChildren<PhysicalMaterialPart>(true); if (!sp) Check(false, p.source.name + " has no material of its own"); }
        }
    }

    static void Thing(NetworkPrefab p)
    {
        var o = Instantiate(p); var s = o.GetComponent<Sheath>(); var pick = o.GetComponent<Pickup>(); var it = Register.Known[p.Hash]; var dock = s.Dock; var parts = o.GetComponentsInChildren<PhysicalMaterialPart>(true); var skins = o.GetComponentsInChildren<Renderer>(true).Where(r => !r.GetComponentInParent<Alta.Crafting.JointSlot>()).ToArray(); var lights = o.GetComponentsInChildren<Alta.Crafting.JointSlot>(true).Select(j => j.Glow ? j.Glow.GetComponentInChildren<Renderer>(true) : null).ToArray(); Check(lights.Length == 2 && Bare ? lights.All(r => r) : lights.All(r => r && r.transform.IsChildOf(o.transform) && r.GetComponent<MeshFilter>().sharedMesh && r.sharedMaterial && !r.gameObject.activeSelf), p.name + ": two circles to light up, dark for now " + string.Join(" | ", o.GetComponentsInChildren<Alta.Crafting.JointSlot>(true).Select(j => { var r = j.Glow ? j.Glow.GetComponentInChildren<Renderer>(true) : null; return !j.Glow ? "no glow" : !r ? "no renderer under " + j.Glow.name + " " + string.Join(",", j.Glow.GetComponentsInChildren<Component>(true).Select(c => c ? c.GetType().Name : "missing")) : r.name + " under " + r.transform.parent.name + " mesh " + (r.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "none") + " mat " + (r.sharedMaterial ? r.sharedMaterial.name : "none") + " on " + r.gameObject.activeSelf + " inside " + r.transform.IsChildOf(o.transform); }))); var result = o.GetComponent<GenericCraftingResult>();
        Check(s.enabled && dock && dock.OverridePositioning != null && dock.SnapPoint.name == "Rest" && (dock.SnapPoint.position - o.transform.position).magnitude < .0001f, p.name + ": wakes up, and a weapon rests with its mouth where the sheath's is");
        Check(parts.Length == it.pieces.Length && parts.All(x => x.PhysicalMaterial) && skins.All(r => Bare ? !r.enabled : r.sharedMaterial && r.enabled && r.GetComponent<MeshFilter>().sharedMesh) && result.Parts.Count == parts.Length && result.Parts.Values.All(x => x && x.transform.IsChildOf(o.transform)), p.name + ": " + parts.Length + " parts: " + string.Join(", ", parts.Select(x => x.name + "=" + x.PhysicalMaterial.name)));
        Check(pick.Colliders.Count == it.solids.Length && pick.Colliders.All(c => c) && ((GrabPoint[])F(pick, "grabPoints")).Length == 2 && o.Embedded.Count == parts.Length + 3 && o.Embedded.Select(e => e.EmbeddedId).SequenceEqual(Enumerable.Range(0, parts.Length + 3)), p.name + ": " + pick.Colliders.Count + " colliders, 2 grips, " + o.Embedded.Count + " numbered parts; lod " + string.Join("/", o.GetComponent<LODGroup>().GetLODs().Select(l => l.renderers.Length)));
        Check(o.Embedded.Select(e => (int)F(e, "hash")).Distinct().Count() == o.Embedded.Count, p.name + ": part numbers differ"); Object.DestroyImmediate(o.gameObject);
    }

    // ---------------------------------------------------------------- one player, a server, and somebody who watches

    class Side
    {
        public string name; public bool server; public PlayerController me, other; public PlayerController[] all; public Interactor sword, hold, thief; public Pickup blade, sheath; public Sheath s; public bool docked;
        public void Do(Action a) { var was = PlayerController.Current; now = this; NetworkSceneManager.IsServer = server; Cur.SetValue(null, me); try { a(); } finally { } }
    }
    static readonly FieldInfo Cur = AccessTools.Field(typeof(PlayerController), "current"); static Side now; static Side[] sides; static readonly List<(float at, Side to, Action what)> wires = new List<(float, Side, Action)>(); const float Lag = .06f; static int told; static bool cut;
    static bool Find(uint id, ref NetworkEntity __result) { __result = id == 7 ? now.sheath.Entity : id == 8 ? now.blade.Entity : null; return false; }
    static readonly MethodInfo ReadIt = AccessTools.Method(typeof(SheathServer), "Read");
    static bool Hear(byte[] b, PlayerController from) { var a = new object[] { new BinaryReader(new MemoryStream(b)), from, null }; return (bool)ReadIt.Invoke(null, a); }
    static bool ToServer(Township.Sheaths.Say what, byte[] body) { if (cut) return false; told++; var sv = sides[1]; wires.Add((Time.time + Lag, sv, () => { if (Hear(body, sv.other)) Pass(body, sides[2]); })); return false; }
    static void Pass(byte[] body, params Side[] to) { foreach (var t in to) wires.Add((Time.time + Lag, t, () => Hear(body, null))); }
    static bool ToAll(byte[] body) { Pass(body, sides[0], sides[2]); return false; }

    static PlayerController Person(string n, bool local) { var g = new GameObject(n); g.SetActive(false); var p = g.AddComponent<DummyPlayerController>(); AccessTools.Property(typeof(PlayerController), "IsLocalPlayer").SetValue(p, local, null); var e = g.GetComponent<NetworkEntity>(); if (!e) e = g.AddComponent<NetworkEntity>(); AccessTools.Field(typeof(NetworkEntityBehaviour), "entity").SetValue(p, e); return p; }
    static Interactor Hand(PlayerController of, string n) { var g = new GameObject(n); g.transform.SetParent(of.transform, false); var c = g.AddComponent<Controller>(); AccessTools.Property(typeof(Controller), "PlayerController").SetValue(c, of, null); S(c, "gripPoint", g.transform); var i = g.AddComponent<Interactor>(); i.Controller = c; S(c, "interactor", i); var e = of.GetComponent<NetworkEntity>(); AccessTools.Field(typeof(ControllerExtension), "entity").SetValue(i, e); for (var y = c.GetType(); y != null; y = y.BaseType) { var f = y.GetField("entity", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); if (f != null) f.SetValue(c, e); } return i; }
    static void Take(Interactor i, Pickup p) { p.Interactors.Add(i); AccessTools.Property(typeof(Interactable), "IsInteractedWith").SetValue(p, true, null); S(p, "lastPlayerInteractor", i.Controller.PlayerController); S(i, "interactingWith", p); }
    static void Drop(Interactor i, Pickup p) { p.Interactors.Remove(i); AccessTools.Property(typeof(Interactable), "IsInteractedWith").SetValue(p, p.Interactors.Count > 0, null); S(i, "interactingWith", null); }
    static readonly Vector3 Grip = new Vector3(0, .05f, 0);
    static Side Make(string name, bool server, uint sheath, uint sword)
    {
        var d = new Side { name = name, server = server }; d.me = server ? null : Person(name + " me", true); d.other = name == "player" ? d.me : Person(name + " sees player", false); var o = Person(name + " third", false);
        d.sword = Hand(d.other, "sword hand"); d.hold = Hand(d.other, "sheath hand"); d.thief = Hand(o, "thief"); if (d.me) { S(d.me, "rightController", d.sword.Controller); S(d.me, "leftController", d.hold.Controller); }
        if (name == "watcher") { var mine = Hand(d.me, "own"); S(d.me, "rightController", mine.Controller); S(d.me, "leftController", mine.Controller); }
        d.Do(() =>
        {
            d.sheath = Instantiate(PrefabManager.GetPrefab(sheath)).GetComponent<Pickup>(); d.blade = Instantiate(PrefabManager.GetPrefab(sword)).GetComponent<Pickup>(); d.s = d.sheath.GetComponent<Sheath>(); d.s.enabled = false;
            d.sheath.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); d.sheath.Rigidbody.isKinematic = true; foreach (var x in new[] { d.sheath, d.blade }) { Wire(x); AccessTools.Property(typeof(NetworkEntity), "Identifier").SetValue(x.Entity, x == d.sheath ? 7u : 8u, null); x.Rigidbody.useGravity = false; }
            var v = d.sword.gameObject.AddComponent<VelocityJoint>(); var j = d.sword.gameObject.AddComponent<ConfigurableJoint>(); d.sword.GetComponent<Rigidbody>().isKinematic = true; j.autoConfigureConnectedAnchor = false; j.connectedAnchor = Grip; S(v, "joint", j); d.blade.JointManager.Joints[d.sword] = v;
        }); return d;
    }
    static readonly MethodInfo Fixed = AccessTools.Method(typeof(Sheath), "FixedUpdate"), Late = AccessTools.Method(typeof(Sheath), "LateUpdate");
    static Pose hand; static bool holding, follows = true; static float worst;
    IEnumerator Steps(float time, Action<float> each)
    {
        float t0 = Time.time; bool last = false; while (!last)
        {
            last = Time.time >= t0 + time; each?.Invoke(Mathf.Clamp01((Time.time - t0) / time));
            foreach (var d in sides) d.Do(() =>
            {
                for (int i = 0; i < wires.Count; i++) if (wires[i].to == d && wires[i].at <= Time.time) { var w = wires[i]; wires.RemoveAt(i--); w.what(); now = d; }
                d.sword.transform.SetPositionAndRotation(hand.position + hand.rotation * Grip, hand.rotation);
                if (d.blade.Interactors.Count > 0 && !d.s.IsSliding && !d.blade.Dock) d.blade.transform.SetPositionAndRotation(hand.position, hand.rotation);
                Fixed.Invoke(d.s, null); if (d.s.IsSliding && !d.server) Late.Invoke(d.s, null);
                bool rests = d.blade.Dock; if (d.server && rests != d.docked) { d.docked = rests; if (rests) foreach (var c in new[] { sides[0], sides[2] }) wires.Add((Time.time + Lag, c, () => { if (!c.blade.Dock) c.blade.DockInto(null, c.s.Dock, 1, true); c.docked = true; })); }
            });
            yield return new WaitForFixedUpdate();
        }
    }
    static void Grab() { foreach (var d in sides) { var e = d; Action a = () => { if (e.blade.Dock) { AccessTools.Method(typeof(PickupDocker), "Undock").Invoke(F(e.blade, "docker"), new object[] { e.sword, true, 1 }); e.docked = false; } Take(e.sword, e.blade); }; if (e == sides[0]) e.Do(a); else wires.Add((Time.time + (e.server ? Lag : Lag * 2), e, a)); } }
    static void Let(bool sword, bool sheath) { foreach (var d in sides) { var e = d; Action a = () => { if (sword) Drop(e.sword, e.blade); if (sheath) Drop(e.hold, e.sheath); }; if (e == sides[0]) e.Do(a); else wires.Add((Time.time + (e.server ? Lag : Lag * 2), e, a)); } }
    static string Now => string.Join("; ", sides.Select(d => d.name + (d.blade.Dock ? " rests" : d.s.IsSliding ? " slides " + d.s.Slide.Depth.ToString("F3") + (d.s.Slide.Locked ? " locked" : "") : " free")));
    static Pose At(Side d) => new Pose(d.sheath.transform.InverseTransformPoint(d.blade.transform.position), Quaternion.Inverse(d.sheath.transform.rotation) * d.blade.transform.rotation);
    static bool Same(float near = .002f) { var a = At(sides[0]); return sides.All(d => { var b = At(d); return (a.position - b.position).magnitude < near && Quaternion.Angle(a.rotation, b.rotation) < .5f; }); }
    static int Sharp(Side d) => d.blade.Colliders.Count(c => c && c.enabled && !c.isTrigger); static bool Synced(Side d) => d.blade.Entity.Prefab.IsSyncingPosition && d.sheath.Entity.Prefab.IsSyncingPosition;

    // somebody whose game has no such rule grabs a weapon that is in the player's sheath: only the server can say no
    static readonly List<string> sent = new List<string>(); static int passed; static bool guarded;
    static bool Note(MethodBase __originalMethod, object __instance) { sent.Add(__originalMethod.Name + " " + __instance.GetType().GetGenericArguments()[0].Name); return false; }
    static bool NoChunk(ref object __result) { __result = null; return false; } static void Warned(string __0) => Say("   warned: " + __0);
    static bool Went() { passed++; return false; } static bool Named(uint id, ref Interactable __result) { __result = id == 7 ? now.sheath : id == 8 ? now.blade : null; return false; }
    static void Grabs(Side sv, Interactor hand, Pickup what)
    {
        var ps = typeof(GrabPointArguments).Assembly; object args = default(GrabPointArguments); AccessTools.Field(typeof(GrabPointArguments), "target").SetValue(args, what.Entity.Identifier); AccessTools.Field(typeof(GrabPointArguments), "lastRotation").SetValue(args, Quaternion.identity);
        var wc = typeof(Alta.Serialization.StreamWriter).GetConstructors().First(c => c.GetParameters().Length == 1 && c.GetParameters()[0].ParameterType.IsArray); var buf = Array.CreateInstance(wc.GetParameters()[0].ParameterType.GetElementType(), 256); var w = (Alta.Serialization.StreamWriter)wc.Invoke(new object[] { buf });
        ((GrabPointArguments)args).Serialize(w); w.AlignAndFlush(); var rc = typeof(Alta.Serialization.StreamReader).GetConstructors().First(c => c.GetParameters().Length == 2 && c.GetParameters()[0].ParameterType.IsArray); var r = (Alta.Serialization.Stream)rc.Invoke(new object[] { buf, Convert.ChangeType(128, rc.GetParameters()[1].ParameterType) });
        AccessTools.Method(typeof(Interactor), "SyncStartGrabPoint").Invoke(hand, new object[] { hand.Controller.PlayerController.NetworkPlayer, r, default(GrabPointArguments) });
    }
    static void Thief(string who, bool rests)
    {
        var sv = sides[1]; sv.Do(() =>
        {
            foreach (var i in new[] { sv.sword, sv.hold, sv.thief })
            {
                foreach (var n in new[] { "syncStart", "syncEnd", "syncStartGrabPoint" })
                {
                    var f = AccessTools.Field(typeof(Interactor), n); f.SetValue(i, System.Runtime.Serialization.FormatterServices.GetUninitializedObject(f.FieldType)); if (guarded) continue;
                    if (n != "syncStart") foreach (var q in f.FieldType.GetMethods().Where(q => q.Name.StartsWith("SendTo") && q.GetParameters().Any(z => z.ParameterType == f.FieldType.GetGenericArguments()[0]))) h.Patch(AccessTools.Method(q.DeclaringType, q.Name, q.GetParameters().Select(z => z.ParameterType).ToArray()), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Note)));
                }
                if (!guarded) { h.Patch(AccessTools.Method(typeof(Interactor), "ReadStartArguments"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Went))); h.Patch(AccessTools.Method(typeof(Guard), "Named"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Named))); var dk = AccessTools.Field(typeof(PickupDocker), "requestDock").FieldType; foreach (var q in dk.GetMethods().Where(q => q.Name == "SendToPlayer" && q.GetParameters().Length == 2)) h.Patch(AccessTools.Method(q.DeclaringType, q.Name, q.GetParameters().Select(z => z.ParameterType).ToArray()), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Note))); }
                if (!guarded) { h.Patch(AccessTools.PropertyGetter(typeof(NetworkEntity), "Chunk"), prefix: new HarmonyMethod(typeof(SheathTry), nameof(NoChunk))); h.Patch(AccessTools.Method(typeof(MelonLoader.MelonLogger), "Warning", new[] { typeof(string) }), prefix: new HarmonyMethod(typeof(SheathTry), nameof(Warned))); }
                guarded = true; var p = i.Controller.PlayerController; p.IsAlive = true; if (p.NetworkPlayer == null) AccessTools.Property(typeof(PlayerController), "NetworkPlayer").SetValue(p, System.Runtime.Serialization.FormatterServices.GetUninitializedObject(AccessTools.Property(typeof(PlayerController), "NetworkPlayer").PropertyType), null);
                if (!i.Controller.Hand) { var hf = AccessTools.Field(typeof(Controller), "hand"); var g = new GameObject("hand"); g.SetActive(false); hf.SetValue(i.Controller, g.AddComponent(hf.FieldType)); }
            }
            string state = rests ? "resting" : "part of the way in"; Check(sides.All(d => Sheath.Refused(d.thief, d.blade)) && sides.All(d => !Sheath.Refused(d.sword, d.blade) && !Sheath.Refused(d.thief, d.sheath)), who + state + ", it is the player's own for everybody");
            sent.Clear(); passed = 0; if (rests) { AccessTools.Method(typeof(PickupDocker), "Undock").Invoke(F(sv.blade, "docker"), new object[] { sv.thief, true, 1 }); Check(sv.blade.Dock == sv.s.Dock && !sv.s.IsSliding, who + "the server leaves it in the sheath when another's game says it took it; told: " + string.Join(", ", sent)); }
            sent.Clear(); Grabs(sv, sv.thief, sv.blade); Check(passed == 0 && !sent.Contains("SendToChunks GrabPointArguments") && sent.Contains("SendToPlayer InteractArguments") && sent.Contains("SendToPlayer RequestDockArguments") == rests, who + "nor does it pass the grab on, but puts it right with the one who tried: " + string.Join(", ", sent));
            sent.Clear(); Grabs(sv, sv.sword, sv.blade); Check(passed == 1 && sent.Count == 1 && sent[0] == "SendToChunks GrabPointArguments", who + "the player's own hand may: " + string.Join(", ", sent));
            Drop(sv.hold, sv.sheath); sent.Clear(); passed = 0; Grabs(sv, sv.thief, sv.blade); Check(passed == 1 && sent.Contains("SendToChunks GrabPointArguments"), who + "and anybody may when nobody has the sheath"); Take(sv.hold, sv.sheath);
        });
    }

    // the help a sheath gives while it is in a slot, and only then
    static bool ownHand; static bool OwnHand(ref bool __result) { __result = ownHand; return false; }
    static readonly bool Heft = Environment.GetEnvironmentVariable("ATT_HEFT") == "1"; static readonly bool HandOnly = Environment.GetEnvironmentVariable("ATT_HAND") == "1"; // only the weight, or only the help, in the hand
    static readonly bool Rapier = Environment.GetEnvironmentVariable("ATT_RAPIER") == "1"; /* only the rapier */ static bool inSlot, hooked; static void Slot(ref bool __result) { if (inSlot) __result = true; }
    IEnumerator InSlot()
    {
        if (!hooked) { hooked = true; new HarmonyLib.Harmony("sheath-slot").Patch(AccessTools.PropertyGetter(typeof(Sheath), "Worn"), postfix: new HarmonyMethod(typeof(SheathTry), nameof(Slot))); }
        foreach (var (sheath, sword) in Heft ? new (uint, uint)[0] : HandOnly ? new[] { (SheathSlot.Long, 56124u) } : Rapier ? new[] { (41810u, 11332u) } : new[] { (54946u, 38566u), (25405u, 34994u), (SheathSlot.Long, 56124u) })
        {
            inSlot = false; wires.Clear(); cut = false; sides = null; sides = new[] { Make("player", false, sheath, sword), Make("server", true, sheath, sword), Make("watcher", false, sheath, sword) }; var a = sides[0]; bool byHand = sheath == SheathSlot.Long; string who = (byHand ? "sheath in the hand, " : "in a slot, ") + PrefabManager.GetPrefab(sword).name + ": ";
            foreach (var d in sides) { Take(d.hold, d.sheath); Take(d.sword, d.blade); } var fit = a.s.FitOf(a.blade, out var seat); float full = fit.depth; var tipIn = SheathPath.Mul(SheathPath.Inverse(seat), a.s.Path.At(full));
            Pose Deep(float depth) => a.s.Path.Weapon(seat, full, depth);
            Pose Rough(float depth, float off, float lean, float roll) => SheathPath.Mul(SheathPath.Mul(new Pose(new Vector3(off, -depth, 0), Quaternion.Euler(lean, 0, 0) * Quaternion.Euler(0, roll, 0)), new Pose(Vector3.zero, Quaternion.identity)), SheathPath.Inverse(tipIn));
            // held in a hand: a rough push must not go in, but for the long sword
            if (!byHand) {
            hand = Rough(-.3f, .09f, 35, 60); yield return Steps(.1f, null); yield return Steps(.4f, k => hand = Rough(Mathf.Lerp(-.3f, .15f, k), .09f, 35, 60)); yield return Steps(.2f, null); Check(sides.All(d => !d.s.IsSliding), who + "held in the hand instead, a rough push does not go in: " + Now); }
            // in a slot it does
            inSlot = !byHand; hand = Rough(-.4f, .09f, 35, 60); yield return Steps(.1f, null); Check(sides.All(d => !d.s.IsSliding), who + "nothing is caught from 40 cm away"); yield return Steps(.5f, k => hand = Rough(Mathf.Lerp(-.4f, .02f, k), .09f, 35, 60)); yield return Steps(.3f, null); Check(sides.All(d => d.s.IsSliding && !d.s.Slide.Locked) && Same(.01f), who + "a rough push goes in for everybody: " + Now);
            float stop = full - .28f; var a0 = hand; yield return Steps(.5f, k => { var to = Deep(stop); hand = new Pose(Vector3.Lerp(a0.position, to.position, k), Quaternion.Slerp(a0.rotation, to.rotation, k)); }); yield return Steps(.5f, null); Check(sides.All(d => d.s.IsSliding && d.s.Slide.Locked) && Same(), who + "the hand stops 28 cm short and it is drawn home: " + Now);
            yield return Steps(.8f, null); Check(a.s.IsSliding && a.s.Slide.Locked, who + "and stays home with the hand still there");
            yield return Steps(.15f, k => hand = Deep(stop - .03f * k)); yield return Steps(.2f, null); Check(a.s.Slide.Locked, who + "a 3 cm tug does not free it");
            yield return Steps(.4f, k => hand = Deep(Mathf.Lerp(stop - .03f, -.05f, k))); yield return Steps(.3f, null); Check(sides.All(d => !d.s.IsSliding && !d.blade.Dock), who + "it draws from there: " + Now);
            yield return Steps(1, k => hand = Deep(-.05f + .04f * Mathf.Sin(k * 12))); Check(sides.All(d => !d.s.IsSliding), who + "just drawn and held at the mouth, it is not taken back: " + Now);
            yield return Steps(.3f, k => hand = Deep(Mathf.Lerp(-.05f, -.45f, k))); yield return Steps(.4f, k => hand = Rough(Mathf.Lerp(-.45f, .02f, k), .06f, 20, 10)); yield return Steps(.3f, null); Check(sides.All(d => d.s.IsSliding), who + "brought back from further away, it goes in again: " + Now);
            yield return Steps(.3f, k => hand = Rough(Mathf.Lerp(.02f, -.2f, k), .06f, 20, 10)); yield return Steps(.4f, null); Check(sides.All(d => !d.s.IsSliding), who + "pulled back early, it lets go: " + Now);
            yield return Steps(.3f, k => hand = Deep(Mathf.Lerp(-.2f, -.5f, k))); yield return Steps(.1f, null); yield return Steps(.14f, k => hand = Rough(.02f, Mathf.Lerp(-.6f, .6f, k), 20, 10)); yield return Steps(.2f, null); Check(sides.All(d => !d.s.IsSliding), who + "a swing past the mouth is not caught: " + Now);
            if (byHand)
            {
                // the sheath is dropped just after the help took hold: the blade must not keep it hanging at the mouth
                hand = Rough(-.45f, .05f, 15, 0); yield return Steps(.2f, null); yield return Steps(.4f, k => hand = Rough(Mathf.Lerp(-.45f, .02f, k), .05f, 15, 0)); yield return Steps(.1f, null); bool had = sides.All(d => d.s.IsSliding); Let(false, true); yield return Steps(1, null);
                bool help = (bool)F(a.s, "helping"); Check(had && !help, who + "the sheath let go of, the help stops: " + Now); foreach (var d in sides) d.Do(() => Take(d.hold, d.sheath)); yield return Steps(.3f, k => hand = Deep(Mathf.Lerp(0, -.5f, k))); yield return Steps(.5f, null); Check(sides.All(d => !d.s.IsSliding), who + "and it comes away: " + Now);
            }
            // in, home and let go of
            hand = Rough(-.45f, .05f, 15, 0); yield return Steps(.2f, null); yield return Steps(.4f, k => hand = Rough(Mathf.Lerp(-.45f, .02f, k), .05f, 15, 0)); yield return Steps(.2f, null); a0 = hand; yield return Steps(.5f, k => { var to = Deep(stop); hand = new Pose(Vector3.Lerp(a0.position, to.position, k), Quaternion.Slerp(a0.rotation, to.rotation, k)); }); yield return Steps(.4f, null); Let(true, false); yield return Steps(.6f, null); Check(sides.All(d => d.blade.Dock == d.s.Dock) && Same(), who + "let go of, it rests for everybody: " + Now);
            foreach (var d in sides) d.Do(() => { Object.DestroyImmediate(d.blade.gameObject); Object.DestroyImmediate(d.sheath.gameObject); });
        }
        inSlot = false; hand = Pose.identity;
        // the weight in the hand
        float dag = SheathHeft.Follow(.3f, 0, 1), sho = SheathHeft.Follow(.6f, 0, 1), lon = SheathHeft.Follow(.8f, 0, 1), full1 = SheathHeft.Follow(.6f, 5, 1), two = SheathHeft.Follow(.6f, 5, 2);
        Check(dag < .7f && dag > sho && sho > lon && lon > SheathHeft.Least && full1 < sho && two > full1, $"heavier ones follow more slowly: dagger {dag:F2}, short sword {sho:F2}, longsword {lon:F2}; with a sword in it {full1:F2}, in two hands {two:F2}");
        foreach (var number in new[] { 40329u, 54946u, 53630u, 25405u, 41810u })
        {
            var side = Make("player", false, number, 38566u); side.Do(() =>
            {
                Take(side.hold, side.sheath); var vj = side.hold.gameObject.AddComponent<VelocityJoint>(); vj.PositionMultiplier = 25; vj.RotationMultiplier = 180; side.sheath.JointManager.Joints[side.hold] = vj; var heft = new SheathHeft();
                ownHand = false; heft.Feel(side.sheath, null); Check(vj.PositionMultiplier == 25, side.sheath.name + ": another player's hand is left alone"); ownHand = true; bool local = side.hold.IsLocal; heft.Feel(side.sheath, null); heft.Feel(side.sheath, null); float want = SheathHeft.Follow(side.sheath.RawWeight, 0, 1), alone = vj.PositionMultiplier; heft.Feel(side.sheath, side.blade); float with = vj.PositionMultiplier; heft.Feel(side.sheath, null);
                Check(local && Mathf.Abs(alone - 25 * want) < .01f && Mathf.Abs(vj.RotationMultiplier - 180 * want) < .1f && with < alone && Mathf.Abs(vj.PositionMultiplier - alone) < .01f, $"{side.sheath.name}: weighs {side.sheath.RawWeight}, knocks as {side.sheath.Rigidbody.mass:F2}, follows at {alone:F1} of 25, with a sword in it {with:F1}, and is as before without it; own hand {local}");
                // a real hand's move, step by step, as the game works it out
                var curve = new AnimationCurve(new Keyframe(0, 0, 2, 2), new Keyframe(.3f, 1, 0, 0)); float at = 0, last = 0, worst = 0, dt = 1 / 90f, late = 0; bool past = false;
                for (int i = 0; i < 90; i++) { float to = .5f * Mathf.SmoothStep(0, 1, i * dt / .35f); at += curve.Evaluate(Mathf.Abs(to - at)) * 25 * SheathHeft.Follow(side.sheath.RawWeight, 5, 1) * Mathf.Sign(to - at) * dt; worst = Mathf.Max(worst, to - at); past |= at > .5f + .002f; if (at < .49f) late = i * dt; last = at; }
                Check(!past && worst > .02f && worst < .2f && last > .495f, $"   with a sword in it, a half-metre move in 0.35 s: trails {worst * 100:F0} cm at most, there after {late:F2} s, never past the hand"); Object.DestroyImmediate(vj);
            });
            side.Do(() => { Object.DestroyImmediate(side.blade.gameObject); Object.DestroyImmediate(side.sheath.gameObject); });
        }
        // the lean mirrors, and the handle comes to the same place on both sides
        var l = SheathSlot.Leaning(1, 0, .8f, Quaternion.identity); var q = SheathSlot.Leaning(-1, 0, .8f, Quaternion.identity); Vector3 lu = l.rotation * Vector3.up, qu = q.rotation * Vector3.up; Check(Mathf.Abs(lu.x + qu.x) < .001f && Mathf.Abs(lu.y - qu.y) < .001f && lu.x > .5f && Mathf.Abs(l.position.x + q.position.x) < .001f, "beside a bag it leans forward on both sides");
    }

    IEnumerator Slides()
    {
        Physics.autoSimulation = false; Check(sides == null, "getting ready"); Exception bad = null;
        foreach (var (sheath, sword, turned) in OnlySkills || Heft || HandOnly ? new (uint, uint, bool)[0] : Rapier ? new[] { (41810u, 11332u, false), (41810u, 11332u, true) } : Tales ? tales.Where(x => TalesOf.Split(',').Any(n => x.name.StartsWith(n))).SelectMany(x => x.name.StartsWith("Falchion") ? new[] { (x.sheath, x.hash, false), (x.sheath, x.hash, true) } : new[] { (x.sheath, x.hash, false) }).Concat(TalesOf.Contains("Own") ? new[] { (40329u, 54482u, false), (SheathSlot.Long, 56124u, false) } : new (uint, uint, bool)[0]).ToArray() : new[] { (54946u, 38566u, false), (54946u, 38566u, true), (25405u, 34994u, false) })
        {
            try { sides = null; var three = new[] { Make("player", false, sheath, sword), Make("server", true, sheath, sword), Make("watcher", false, sheath, sword) }; sides = three; wires.Clear(); told = 0; cut = false; } catch (Exception e) { bad = e; } if (bad != null) { Check(false, "sides " + bad); yield break; }
            var a = sides[0]; string who = PrefabManager.GetPrefab(sword).name + (turned ? " turned round" : "") + ": "; Debug.Log("== " + who); Take(a.hold, a.sheath); Take(sides[1].hold, sides[1].sheath); Take(sides[2].hold, sides[2].sheath); foreach (var d in sides) Take(d.sword, d.blade);
            Pickup.Destroy(null); var fit = a.s.FitOf(a.blade, out var seat); Check(fit != null, who + "it fits, " + fit?.depth.ToString("F3") + " m deep"); if (fit == null) continue; int sharp = Sharp(a); float full = fit.depth;
            if (turned) { var tip = SheathPath.Mul(SheathPath.Inverse(seat), a.s.Path.At(full)); seat = SheathPath.Mul(seat, SheathPath.Mul(SheathPath.Mul(tip, new Pose(Vector3.zero, Quaternion.Euler(0, 180, 0))), SheathPath.Inverse(tip))); }
            Pose Deep(float depth) => a.s.Path.Weapon(seat, full, depth);
            hand = Deep(-.12f); yield return Steps(.15f, null); Check(sides.All(d => !d.s.IsSliding), who + "nothing happens above the mouth");
            yield return Steps(.2f, k => hand = Deep(Mathf.Lerp(-.12f, .1f, k))); yield return Steps(.3f, null); Check(sides.All(d => d.s.IsSliding && (!d.s.Slide.Locked || sheath == SheathSlot.Long)) && Same(.004f), who + "goes in for everybody: " + Now); if (!a.s.IsSliding) { a.s.FitOf(a.blade, out var q); a.s.Aim(a.blade, fit, q, out float x1, out float x2, out float x3, out float x4); Say($"   depth {x1:F3} miss {x2:F3} angle {x3:F0} roll {x4:F0}; held {a.sheath.IsInteractedWith} {a.blade.IsInteractedWith}; right hand holds {(a.me.RightController.Interactor ? "" + a.me.RightController.Interactor.InteractingWith : "no interactor")}; dock {a.blade.Dock}; child {a.blade.IsCraftedChild}; sheath at {a.sheath.transform.position}"); }
            yield return Steps(.35f, k => hand = Deep(Mathf.Lerp(.1f, full + .02f, k))); yield return Steps(.3f, null); Check(sides.All(d => d.s.IsSliding && d.s.Slide.Locked) && Same(), who + "clicks home for everybody: " + Now); Check(sides[1].blade.transform.parent != sides[1].sheath.transform && sides.All(d => Sharp(d) < sharp), who + "the edge does not cut inside, and the server hangs nothing under the sheath: " + sharp + " solid before, now " + string.Join(",", sides.Select(Sharp)) + "; server's blade is under " + (sides[1].blade.transform.parent ? sides[1].blade.transform.parent.name : "nothing"));
            a.Do(() => Check(!Hear((byte[])AccessTools.Method(typeof(Sheath), "News").Invoke(a.s, new object[] { Sheath.Act.Out }), null) && a.s.IsSliding, who + "nobody can pull it out of the player's own hands"));
            sides[1].Do(() => Check(!Hear((byte[])AccessTools.Method(typeof(Sheath), "News").Invoke(sides[1].s, new object[] { Sheath.Act.Out }), sides[1].thief.Controller.PlayerController) && sides[1].s.IsSliding, who + "the server does not believe a player who holds neither"));
            Let(true, false); yield return Steps(.5f, null); Check(sides.All(d => d.blade.Dock == d.s.Dock && !d.s.IsSliding && !d.blade.IsDockingBlocked) && Same(), who + "let go of, it rests for everybody: " + Now); Check(sides.All(d => Sharp(d) == 0), who + "and is all switched off by the dock: " + string.Join(",", sides.Select(Sharp)));
            var rest = At(a); Check((rest.position - seat.position).magnitude < .002f && Quaternion.Angle(rest.rotation, seat.rotation) < .5f, who + "in the right place"); try { Thief(who, true); } catch (Exception e) { bad = e; } if (bad != null) { Check(false, "thief " + bad); yield break; }
            hand = Deep(full); Grab(); yield return Steps(.3f, null); Check(sides.All(d => d.s.IsSliding && d.s.Slide.Locked && !d.blade.Dock) && Same(), who + "taken hold of again: " + Now);
            yield return Steps(.4f, k => hand = Deep(Mathf.Lerp(full, -.25f, k))); yield return Steps(.45f, null); Check(sides.All(d => !d.s.IsSliding && !d.blade.Dock && !d.blade.Rigidbody.isKinematic && !d.blade.IsDockingBlocked && Sharp(d) == sharp), who + "drawn, sharp and free for everybody: " + Now); Check(Synced(sides[1]), who + "the server speaks of its place again");
            Check(sides.All(d => d.blade.transform.parent == d.sword.Folder || d.server) && sides.All(d => d.blade.JointManager.Joints.Values.OfType<VelocityJoint>().All(v => v.enabled)), who + "and is moved by the hand again"); int before = told;
            // both dropped, half in
            yield return Steps(.2f, k => hand = Deep(Mathf.Lerp(-.12f, .1f, k))); yield return Steps(.25f, k => hand = Deep(Mathf.Lerp(.1f, full * .5f, k))); yield return Steps(.2f, null); Check(sides.All(d => d.s.IsSliding), who + "half in: " + Now); try { Thief(who, false); } catch (Exception e) { bad = e; } if (bad != null) { Check(false, "thief " + bad); yield break; } Let(true, true); yield return Steps(1.1f, null); Check(sides.All(d => d.blade.Dock == d.s.Dock) && Same(), who + "both dropped, it slides home by itself: " + Now);
            // taken out and dropped when barely in
            foreach (var d in sides) d.Do(() => Take(d.hold, d.sheath)); hand = Deep(full); Grab(); yield return Steps(.25f, null); yield return Steps(.4f, k => hand = Deep(Mathf.Lerp(full, full > .5f ? .12f : .06f, k))); yield return Steps(.15f, null); Let(true, true); yield return Steps(.8f, null); Check(sides.All(d => !d.blade.Dock && !d.s.IsSliding && !d.blade.Rigidbody.isKinematic) && Synced(sides[1]), who + "both dropped when barely in, it falls out: " + Now);
            // the player's game goes quiet
            foreach (var d in sides) d.Do(() => { Take(d.hold, d.sheath); Take(d.sword, d.blade); }); yield return Steps(.4f, null); yield return Steps(.2f, k => hand = Deep(Mathf.Lerp(-.12f, .1f, k))); yield return Steps(.2f, null); bool was = sides.All(d => d.s.IsSliding); cut = true; yield return Steps(3.4f, null); Check(was && !sides[1].s.IsSliding && Synced(sides[1]) && !sides[2].s.IsSliding, who + "if the player's game goes quiet the others let the blade go: " + Now); cut = false; Say("   messages sent: " + before + " to go in, home and out again");
            foreach (var d in sides) { d.Do(() => { Object.DestroyImmediate(d.blade.gameObject); Object.DestroyImmediate(d.sheath.gameObject); }); }
        }
        if (Environment.GetEnvironmentVariable("ATT_SKILLS") != "0") yield return Skills(); if (!Tales) yield return InSlot();
        NetworkSceneManager.IsServer = false; Cur.SetValue(null, null);
    }

    // ---------------------------------------------------------------- pictures

    IEnumerator Pictures()
    {
        var sun = new GameObject("sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(40, -25, 0); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .55f, .6f); int n = 0;
        foreach (var p in Register.Prefabs)
        {
            var o = Instantiate(p, new Vector3(n * .42f, 0, 0), Quaternion.Euler(0, 180, 0)); o.GetComponent<Sheath>().enabled = false; o.GetComponent<Rigidbody>().isKinematic = true; o.GetComponent<LODGroup>().ForceLOD(0); var s = o.GetComponent<Sheath>(); var f = s.Fits.FirstOrDefault(x => PrefabManager.GetPrefab(x.prefab)); var w = Instantiate(PrefabManager.GetPrefab(f.prefab)); w.gameObject.SetActive(true); Say("   " + w.name + ": " + string.Join(", ", w.GetComponentsInChildren<Renderer>(true).Take(5).Select(x => x.name + (x.enabled && x.gameObject.activeInHierarchy ? "" : " off") + " " + (x.GetComponent<MeshFilter>() && x.GetComponent<MeshFilter>().sharedMesh ? "mesh" : "no mesh") + " " + (x.sharedMaterial ? x.sharedMaterial.name : "no material")))); var pk = w.GetComponent<Pickup>();
            if (pk && s.FitOf(pk, out var at) != null) { w.transform.SetPositionAndRotation(o.transform.TransformPoint(at.position), o.transform.rotation * at.rotation); w.GetComponent<Rigidbody>().isKinematic = true; var l = w.GetComponent<LODGroup>(); if (l) l.ForceLOD(0); } n++;
        }
        var g = 0; foreach (var r in Register.Recipes) { foreach (var p in r.Pieces) { var m = new GameObject("piece"); m.transform.position = new Vector3(g * .55f, -2.6f, 0) + Quaternion.Euler(-90, 0, 0) * p.position.position; m.transform.rotation = Quaternion.Euler(-90, 0, 0) * p.position.rotation; m.AddComponent<MeshFilter>().sharedMesh = p.mesh; m.AddComponent<MeshRenderer>().sharedMaterial = PrefabManager.GetPrefab(r.ResultHash).GetComponent<GenericCraftingResult>().Parts[(int)p.resultHash].PhysicalMaterial.GetNonAtlasedNonDeformingMaterial(0); }
            var k = new GameObject("glyph").AddComponent<SpriteRenderer>(); k.sprite = PrefabManager.GetPrefab(r.ResultHash).GetComponent<Pickup>().Item.Glyph.Sprite; k.transform.position = new Vector3(g * .45f, -4.4f, 0); k.transform.localScale = Vector3.one * (.4f / k.sprite.bounds.size.y); k.color = Color.black; g++; }
        yield return SkillPictures(); yield return null; yield return null; Shot("worn", new Vector3((n - 1) * .21f, -.2f, -2.9f), new Vector3((n - 1) * .21f, -.2f, 0)); Shot("deck", new Vector3((n - 1) * .27f, -2.6f, -2.6f), new Vector3((n - 1) * .27f, -2.6f, 0)); Shot("glyphs", new Vector3((n - 1) * .22f, -4.4f, -2.4f), new Vector3((n - 1) * .22f, -4.4f, 0)); Say("pictures made");
    }
    static void Shot(string name, Vector3 from, Vector3 to) { var c = new GameObject("cam").AddComponent<Camera>(); c.transform.position = from; c.transform.LookAt(to); c.fieldOfView = 38; c.nearClipPlane = .05f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.62f, .68f, .72f); var rt = new RenderTexture(1500, 900, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render(); RenderTexture.active = rt; var t = new Texture2D(1500, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1500, 900), 0, 0); t.Apply(); File.WriteAllBytes("Out/" + name + (All ? "_all" : "") + ".png", t.EncodeToPNG()); RenderTexture.active = null; Object.DestroyImmediate(c.gameObject); }
}
