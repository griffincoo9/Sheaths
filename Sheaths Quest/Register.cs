using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Il2CppAlta;
using Il2CppAlta.Crafting;
using Il2CppAlta.Inventory;
using Il2CppAlta.Networking;
using Il2CppAlta.Pages;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Township.Sheaths
{
    /// <summary>
    /// Adds the sheaths to the game's own lists of things, before any world is loaded. Each is made from the game's quiver, so it is
    /// carried, worn, crafted, taken apart and saved the way the quiver is. The numbers are what saves go by: never change them.
    /// </summary>
    public static class Register
    {
        /// <summary>The sheaths this game has, by the number of their prefab.</summary>
        public static readonly Dictionary<uint, Pack.One> Known = new Dictionary<uint, Pack.One>();
        /// <summary>Their prefabs.</summary>
        public static readonly List<NetworkPrefab> Prefabs = new List<NetworkPrefab>();
        /// <summary>Their recipes.</summary>
        public static readonly List<GenericCraftingRecipe> Recipes = new List<GenericCraftingRecipe>();
        /// <summary>The ones left out, because the game has no blade for them.</summary>
        public static readonly List<string> Without = new List<string>();

        static Pack pack; static bool done; static GameObject shelf; static JointSlot charms; static PickupDockSettings rest;

        /// <summary>Waits for the game to gather its own prefabs, and adds these right after.</summary>
        public static void Hook(HarmonyLib.Harmony h, Pack with) { pack = with; SheathMod.Try("the game's loading", () => h.Patch(AccessTools.Method(typeof(PrefabManager), nameof(PrefabManager.PrepareSpawnSetups)), postfix: new HarmonyMethod(typeof(Register), nameof(Add)) { priority = Priority.First })); }

        /// <summary>The sheaths are in, or it was tried and went wrong.</summary>
        public static bool Done => done;

        /// <summary>Adds them, once the game has its own things ready.</summary>
        public static void Add()
        {
            if (done || busy) return; var map = Map; if (map == null || map.Count == 0) return; busy = true; // looking for a prefab brings the game back here
            try
            {
                var quiver = Prefab(QuiverNumber); if (!quiver) { Wait(map); if (!quiver && Time.realtimeSinceStartup - since > Patience) quiver = Resources.Load<NetworkPrefab>("Network Prefabs/Props/Combat/Quiver"); if (!quiver) return; }
                done = true; MelonLogger.Msg($"Sheaths: the quiver is there, among {map.Count} things.");
                if (Crumbs.Died(out var where)) { MelonLogger.Error("Sheaths: the last time, the game stopped while this was making the sheaths, at: " + where + ". They are left out, so that the game can be played. Delete " + Crumbs.Path + " to try again."); return; }
                shelf = new GameObject("[Sheaths] prefabs") { hideFlags = HideFlags.HideInHierarchy }; shelf.SetActive(false); Object.DontDestroyOnLoad(shelf);
                Crumbs.At("the bag's place for medallions"); charms = SheathCharms.Find(); if (!charms) MelonLogger.Warning("Sheaths: the game's bag has no place for medallions, so the sheaths have none either.");
                foreach (var s in pack.sheaths)
                {
                    if (!s.fits.Any(f => Prefab(f.prefab))) { Without.Add(s.name); continue; }
                    try { One(map, quiver, s); } catch (Exception e) { MelonLogger.Error("Sheaths: no " + s.name + ": " + e); if (!drawn) { drawn = true; MelonLogger.Msg("Sheaths: this is the game's quiver:" + Tree(quiver.transform, 1)); } }
                }
                Crumbs.At("the recipe list"); GenericCraftingRecipe.mappedResult = null; Crumbs.Done();
                MelonLogger.Msg("Sheaths: added " + string.Join(", ", Prefabs.Select(p => p.name).ToArray()) + (Without.Count > 0 ? ". Left out, as this game has no such blade: " + string.Join(", ", Without.ToArray()) : ""));
            }
            catch (Exception e) { done = true; Crumbs.Done(); MelonLogger.Error("Sheaths: " + e); }
            finally { busy = false; }
        }

        const uint QuiverNumber = 64640; const float Patience = 45; static bool busy, drawn; static float since; static int said;

        // the Quest game may not have everything in its list yet when another mod or the menu first asks for something
// on the Quest, PrefabManager.Exists and GetPrefab both throw for a number that is not there. Asking also makes the game fill its list
        internal static NetworkPrefab Prefab(uint number) { var map = Map; try { if (map != null && map.TryGetValue(number, out var p) && p) return p; p = PrefabManager.GetPrefab(number); return p ? p : null; } catch (Exception) { return null; } }

        static void Wait(Il2CppSystem.Collections.Generic.Dictionary<uint, NetworkPrefab> map)
        {
            float now = Time.realtimeSinceStartup; if (since == 0) since = now; if (said > 0 && now - since < Patience * said || said > 3) return; said++;
            var some = new List<string>(); int empty = 0; foreach (var p in map) { if (!p.Value) empty++; else if (some.Count < 12 || p.Value.name.IndexOf("quiver", StringComparison.OrdinalIgnoreCase) >= 0) some.Add(p.Key + " " + p.Value.name); }
            MelonLogger.Msg($"Sheaths: no quiver yet, so this looks again. The game's list has {map.Count} things, {empty} of them empty: {string.Join(", ", some)}");
        }

        // what something is made of, for the log
        static string Tree(Transform t, int deep)
        {
            var kinds = new List<string>(); foreach (var c in t.GetComponents<Component>()) if (c) kinds.Add(c.GetIl2CppType().Name); var s = "\n" + new string(' ', deep * 2) + t.name + ": " + string.Join(", ", kinds); for (int i = 0; i < t.childCount && deep < 6; i++) s += Tree(t.GetChild(i), deep + 1); return s;
        }

        /// <summary>The game's own prefabs by number.</summary>
        public static Il2CppSystem.Collections.Generic.Dictionary<uint, NetworkPrefab> Map => PrefabManager.prefabMap;

        static void One(Il2CppSystem.Collections.Generic.Dictionary<uint, NetworkPrefab> map, NetworkPrefab quiver, Pack.One s)
        {
            // look before anything is added: a number that is taken would mix up saves
            if (map.TryGetValue(s.prefab, out var other)) throw new Exception($"its number {s.prefab} is taken by {(other ? other.name : "something")}");
            Crumbs.At(s.name + ": numbers"); Free<Item>(s.item, s.name); Free<Glyph>(s.glyph, s.glyphName); Free<GenericCraftingRecipe>(s.recipe, s.recipeName);
            Crumbs.At(s.name + ": materials"); var stuffs = s.pieces.Select(p => p.stuff).Distinct().ToDictionary(n => n, n => Stuff(n));

            Crumbs.At(s.name + ": item"); var was = quiver.GetComponent<Pickup>().Item; var item = Object.Instantiate(was); item.name = s.name; Keep(item);
            item.hash = s.item; item.prefabHash = s.prefab; item.description = s.description; item.weight = s.weight; item.components = new Il2CppSystem.Collections.Generic.List<ItemComponent>(); Crumbs.At(s.name + ": picture"); item.glyph = Picture(s, was.Glyph); Crumbs.At(s.name + ": places");
            // Unity gave the copy places of its own along with everything else, so they are changed and not made anew: making these stops the Quest game
            var hang = item.normalPositioning; var old = was.normalPositioning; if (hang == null || old != null && hang.Pointer == old.Pointer) throw new Exception("the copy has no place of its own");
            hang.storePosition = s.worn.position; hang.storeEuler = s.worn.euler;
            Crumbs.At(s.name + ": places for each slot"); var mine = item.customPositions; var theirs = was.customPositions;
            if (mine != null && theirs != null && mine.Pointer != theirs.Pointer) for (int i = 0; i < mine.Length; i++)
            {
                var c = mine[i]; if (c == null || i < theirs.Length && theirs[i] != null && theirs[i].Pointer == c.Pointer) continue; var dock = c.dockType; if (!dock) continue; var kind = dock.name; Crumbs.At(s.name + ": place " + i + ", " + kind);
                foreach (var h in s.hangs) if (h.dock == kind) { c.storePosition = h.position; c.storeEuler = h.euler; break; }
            }

            Crumbs.At(s.name + ": copy of the quiver"); var made = Object.Instantiate(quiver, shelf.transform, false); try { Build(made.gameObject, s, item, stuffs); } catch { Object.DestroyImmediate(made.gameObject); throw; }
            Crumbs.At(s.name + ": recipe"); var recipe = Recipe(s); Crumbs.At(s.name + ": lists");
            map[s.prefab] = made; Known[s.prefab] = s; Prefabs.Add(made); List(item, s.item); List(item.Glyph, s.glyph); List(recipe, s.recipe); Recipes.Add(recipe);
            Crumbs.At(s.name + ": book"); var donor = Donor;
            foreach (var one in Items<PageCollection>())
            {
                var book = one.Value; var pages = book ? book.pageBases : null; if (pages == null) continue; bool has = false; foreach (var p in pages) if (p && p.Pointer == donor.Pointer) has = true; if (!has) continue;
                // (long): a plain number would be taken for the address of a list, and the game stops there
                var more = new Il2CppReferenceArray<Object>((long)(pages.Length + 1)); for (int i = 0; i < pages.Length; i++) more[i] = pages[i]; more[pages.Length] = recipe; book.pageBases = more; // at the end, so the pages in it keep their places
            }
        }

        // ---------------------------------------------------------------- the game's lists

        static Il2CppSystem.Collections.Generic.Dictionary<uint, T> Items<T>() where T : HashedGeneralValue<T> { HashedGeneralValue<T>.CheckItems(); return HashedGeneralValue<T>.items ?? throw new Exception("the game's list of " + typeof(T).Name + " is not there"); }
        static void Free<T>(int hash, string name) where T : HashedGeneralValue<T> { if (Items<T>().ContainsKey((uint)hash)) throw new Exception($"number {hash} for {name} is taken by {Items<T>()[(uint)hash]?.name}"); }
        static void List<T>(T what, int hash) where T : HashedGeneralValue<T> { Items<T>()[(uint)hash] = what; var names = HashedGeneralValue<T>.itemsByName; if (names != null) names[what.name] = what; }
        static T Named<T>(string name) where T : HashedGeneralValue<T> { foreach (var x in Items<T>()) if (x.Value && x.Value.name == name) return x.Value; throw new Exception("the game has no " + name); }
        static GenericCraftingRecipe donor; static GenericCraftingRecipe Donor => donor ? donor : donor = Named<GenericCraftingRecipe>("Standard Quiver Crafting Recipe");
        static void Keep(Object o) { o.hideFlags = HideFlags.HideAndDontSave; }

        // ---------------------------------------------------------------- what it is made of

        // the game's own kind of material, or one of the few that only sheaths have
        static PhysicalMaterial Stuff(string name)
        {
            var own = pack.stuffs.FirstOrDefault(x => x.name == name); if (own == null) return Named<PhysicalMaterial>(name);
            if (Items<PhysicalMaterial>().TryGetValue((uint)own.hash, out var had)) { if (had && had.name == name) return had; throw new Exception($"number {own.hash} for {name} is taken by {had?.name}"); }
            var like = Named<PhysicalMaterial>(own.like); var look = Skin(own, like.GetNonAtlasedNonDeformingMaterial((PhysicalMaterialChannel)0)); var made = Object.Instantiate(like); made.name = name; Keep(made); made.hash = own.hash; made.material = look; made.nonDeformingMaterial = look;
            var channels = made.androidMaterialChannels; var before = like.androidMaterialChannels; if (channels != null && before != null && channels.Pointer != before.Pointer) for (int i = 0; i < channels.Length; i++) { var c = channels[i]; if (c == null) continue; c.material = look; c.atlasedMaterial = look; c.nonDeformingMaterial = look; c.offsetScale = Vector4.zero; c.needsFixing = false; } // the Quest game has channels of its own
            List(made, own.hash); return made;
        }

        static Material Skin(Pack.Stuff own, Material like)
        {
            Material m; bool drawn = own.picture.Length > 0; var plain = drawn ? Shader.Find("Township Tale/Cheap/SimpleStandard") : null;
            if (plain) { m = new Material(plain); m.SetFloat("_Normal", 0); m.SetFloat("_ScaledNormal", 0); m.SetFloat("_Metallic", own.metallic); m.SetFloat("_Glossiness", own.gloss); } else if (like) m = new Material(like); else return null;
            if (drawn && !SheathMod.Server) { var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = own.name }; t.LoadImage(own.picture, true); Keep(t); m.mainTexture = t; }
            m.name = own.name; Keep(m); foreach (var c in own.colours) m.SetColor(c.Key, c.Value); return m;
        }

        // its picture for the page and the menus, the size the game's own are
        static Glyph Picture(Pack.One s, Glyph like)
        {
            var g = like ? Object.Instantiate(like) : ScriptableObject.CreateInstance<Glyph>(); g.name = s.glyphName; Keep(g); g.hash = s.glyph; if (SheathMod.Server) return g;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = s.glyphName, wrapMode = TextureWrapMode.Clamp }; t.LoadImage(s.glyphPicture, false); Keep(t);
            float scale = like && like.Sprite && like.Sprite.rect.width > 0 ? like.Sprite.pixelsPerUnit * t.width / like.Sprite.rect.width : s.glyphScale;
            var p = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), scale); p.name = s.glyphName; Keep(p); g.sprite = p; return g;
        }

        // ---------------------------------------------------------------- the thing itself

        static void Build(GameObject g, Pack.One s, Item item, Dictionary<string, PhysicalMaterial> stuffs)
        {
            g.name = s.name; g.hideFlags = HideFlags.None; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; var root = g.transform; var pick = g.GetComponent<Pickup>(); var dock = g.GetComponentInChildren<PickupDock>(true); 
            Crumbs.At(s.name + ": other mods' parts"); // whatever another mod hung on the quiver stays with the quiver
            foreach (var c in g.GetComponentsInChildren<MonoBehaviour>(true)) if (c && !Ours(c)) Object.DestroyImmediate(c);
            Crumbs.At(s.name + ": emptying"); var like = Object.Instantiate(Body(root), shelf.transform, false); foreach (var n in new[] { "Mesh", "Grip Point L", "Grip Point R", "Collision", "Tight Grip Windows" }) { var old = root.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            Crumbs.At(s.name + ": emptying the dock"); Empty(dock.transform);
            foreach (var c in dock.GetComponents<Collider>()) Object.DestroyImmediate(c);
            foreach (var c in dock.GetComponents<MonoBehaviour>()) if (c && c.Pointer != dock.Pointer && c.TryCast<NetworkEntity>() == null) Object.DestroyImmediate(c);

            // every piece is a part of its own, as on the quiver, so each keeps the material it was made of
            Crumbs.At(s.name + ": pieces"); Empty(like.transform);
            var model = Under("Mesh", root, Pose.identity, 0); var near = new List<Renderer>(); var away = new List<Renderer>(); var made = new List<PhysicalMaterialPart>();
            foreach (var p in s.pieces)
            {
                var o = Object.Instantiate(like, model, false); o.name = p.name; o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity; o.transform.localScale = Vector3.one; var own = new List<Renderer>();
                foreach (var l in p.looks)
                {
                    var d = Under(l.name, o.transform, Pose.identity, 0).gameObject; d.AddComponent<MeshFilter>().sharedMesh = SheathMod.Server ? null : s.meshes[l.mesh]; var r = d.AddComponent<MeshRenderer>(); r.sharedMaterial = SheathMod.Server ? null : stuffs[p.stuff].GetNonAtlasedNonDeformingMaterial((PhysicalMaterialChannel)0); r.enabled = !SheathMod.Server;
                    own.Add(r); (l.name.EndsWith("_LOD1") ? away : near).Add(r);
                }
                var part = o.GetComponent<PhysicalMaterialPart>(); made.Add(part); part.physicalMaterial = stuffs[p.stuff]; part.renderers = own.ToArray(); var e = o.GetComponent<NetworkEntity>(); e.hash = p.hash; e.embeddedId = p.id;
            }
            Object.DestroyImmediate(like);
            Crumbs.At(s.name + ": crafting result"); var result = g.GetComponent<GenericCraftingResult>(); result.hashes = s.pieces.Select(p => p.hash).ToArray(); result.parts = made.ToArray(); result.blockDecrafting = new MonoBehaviour[] { dock }; result.baker = null; result.UnityEngine_ISerializationCallbackReceiver_OnAfterDeserialize(); // this fills Parts afresh
            Crumbs.At(s.name + ": distances"); var lod = g.GetComponent<LODGroup>(); lod.SetLODs(new[] { Far(s.lods[0], near), Far(s.lods[1], away) }); if (!SheathMod.Server) lod.RecalculateBounds();

            // what it bumps into things with, and the dock at the handle: reaching for the handle takes the weapon, reaching for the sheath takes the sheath
            Crumbs.At(s.name + ": solids"); dock.transform.localPosition = s.dock.position; dock.transform.localRotation = s.dock.rotation; var snap = Under("Rest", dock.transform, s.snap, dock.gameObject.layer); var solid = new List<Collider>(); Transform hit = Under("Collision", root, Pose.identity, 0); Collider reach = null;
            foreach (var c in s.solids)
            {
                var o = c.onDock ? dock.transform : Under(c.name, c.box ? hit : root, c.at, c.layer); Collider made1;
                if (c.box) { var b = o.gameObject.AddComponent<BoxCollider>(); b.center = c.center; b.size = c.size; b.isTrigger = c.flag; made1 = b; }
                else { var b = o.gameObject.AddComponent<Rigidbody>(); b.isKinematic = true; b.useGravity = false; var m = o.gameObject.AddComponent<MeshCollider>(); m.convex = c.flag; m.sharedMesh = s.meshes[c.mesh]; made1 = m; }
                made1.enabled = c.enabled; solid.Add(made1); if (c.onDock) reach = made1;
            }
            Crumbs.At(s.name + ": dock"); dock.settings = Rest(dock.Settings); dock.snapPoint = snap; dock.pickupRange = null; dock.dockVisual = null; var range = new Il2CppSystem.Collections.Generic.List<Collider>(); range.Add(reach); dock.hasContentsRange = range;

            Crumbs.At(s.name + ": pickup"); pick.item = item; pick.interfereWithDockingObjects = new Il2CppReferenceArray<MonoBehaviour>((long)(0)); pick.childrenColliders = solid.ToArray();
            // held like a stick, thumb towards the mouth or away from it, anywhere on the upper part
            Crumbs.At(s.name + ": grips"); var grips = new Queue<GrabPoint>(); pick.grabPoints = s.grips.Select(x =>
            {
                var gp = Grip(grips); gp.transform = null; gp.isDisabled = gp.isSetupWithLeft = gp.isIgnoringAngle = gp.refuseMultipleHands = false; gp.offset = 0; gp.dockedRestriction = gp.nonDockedRestriction = (PickupFromDockRestriction)0; gp.thumbPosition = (ThumbPosition)0; gp.isUsingLocal = true; gp.position = x.position; gp.rotationEuler = x.euler; gp.linear = x.linear; gp.poleForward = Vector3.zero; gp.enabledFromDocks = new Il2CppSystem.Collections.Generic.List<PickupDockSettings>(); gp.rotationMode = (RotationMode)x.mode; return gp;
            }).ToArray();
            Crumbs.At(s.name + ": network"); g.GetComponent<Rigidbody>().mass = s.weight * SheathHeft.Solid;
            var net = g.GetComponent<NetworkPrefab>(); net.hash = (int)s.prefab; net.canBeSpawnedThroughCommand = true; var kept = net.Embedded; for (int i = kept.Count - 1; i >= 0; i--) if (!kept[i]) kept.RemoveAt(i); if (kept.Count != 1) throw new Exception("the quiver has other parts than it had: " + kept.Count); foreach (var p in made.Select(p => p.GetComponent<NetworkEntity>()).OrderBy(e => e.embeddedId)) { if (p.embeddedId != kept.Count) throw new Exception("its parts are out of order"); kept.Add(p); }
            Crumbs.At(s.name + ": places for medallions"); if (charms) SheathCharms.Add(g, s, charms, kept, dock, result);
            foreach (var c in g.GetComponentsInChildren<NetworkEntity>(true)) Tidy(c);
            Crumbs.At(s.name + ": behaviour"); g.AddComponent<SheathHost>();
        }

        static GameObject Body(Transform root) { var b = root.Find("Mesh/standard_quiver_body"); if (b) return b.gameObject; foreach (var p in root.GetComponentsInChildren<PhysicalMaterialPart>(true)) return p.gameObject; throw new Exception("the quiver has no part made of something"); }
        static Transform Under(string name, Transform parent, Pose at, int layer) { var t = new GameObject(name) { layer = layer }.transform; t.SetParent(parent, false); t.localPosition = at.position; t.localRotation = at.rotation; return t; }

        // like the quiver's dock for arrows, but it takes one of anything; the sheath itself decides what goes in
        static PickupDockSettings Rest(PickupDockSettings like)
        {
            if (rest) return rest; var d = Object.Instantiate(like); d.name = "Sheath Dock"; Keep(d); var all = Resources.Load<PickupTag>("Tags/All"); if (!all) all = Resources.FindObjectsOfTypeAll<PickupTag>().FirstOrDefault(t => t.name == "All"); if (!all) throw new Exception("the game has no tag for everything");
            d.includedTags = Tags(all); d.excludedTags = Tags(); d.scalingTags = Tags(); d.physicalTags = Tags();
            d.isStackingDisabled = d.isAllowingCraftedItems = d.isAllowingCumbersomeItems = true; d.isMultiStackingAllowed = d.isStackingEnforced = d.isDockingAutomatic = d.isAllowingSubDocking = d.isPlayingAddedToSound = d.isPlayingRemovedFromSound = d.isPlayingHoverOverSound = false;
            d.isHandDockingAllowed = false; // no hand puts a weapon in by itself, or it would snap in; the server is the one to put it to rest
            d.minimumCraftingSize = d.maximumCraftingSize = -1; return rest = d;
        }
        static Il2CppSystem.Collections.Generic.List<PickupTag> Tags(params PickupTag[] tags) { var l = new Il2CppSystem.Collections.Generic.List<PickupTag>(); foreach (var t in tags) l.Add(t); return l; }

        // the page for the crafting deck. It lies on the deck, flat side up, so every nail can be hit from above
        static GenericCraftingRecipe Recipe(Pack.One s)
        {
            var r = Object.Instantiate(Donor); r.name = s.recipeName; Keep(r); r.hash = s.recipe; r.resultHash = s.prefab; r.uniqueGlyphs = new Il2CppReferenceArray<Glyph.Positioning>((long)(0)); r.spawnOffset = At(s.spawn);
            r.pieces = s.steps.Select(t =>
            {
                var p = Another().pieces[1]; p.position = At(t.at); p.mesh = s.meshes[t.mesh]; p.collisionMesh = s.meshes[t.mesh]; p.level = t.level; p.hash = t.hash; p.resultHash = t.hash; p.source = Named<Item>(t.source); p.failureHealth = t.health; p.minChiselHitDamageToFall = t.chisel;
                var n = p.nailSettings; n.nailTime = 30; n.nails = t.nails.Select(At).ToArray(); return p;
            }).ToArray(); return r;
        }

        // one more copy of the quiver's page, with pieces, nails and places of its own to change
        static GenericCraftingRecipe Another() { var r = Object.Instantiate(Donor); Keep(r); if (r.pieces == null || r.pieces.Length < 2 || r.pieces.Pointer == Donor.pieces.Pointer || r.pieces[1].Pointer == Donor.pieces[1].Pointer) throw new Exception("the quiver's page is not as it was"); return r; }

        static readonly Queue<SerializedTransform> places = new Queue<SerializedTransform>();
        static SerializedTransform Place()
        {
            if (places.Count == 0) foreach (var p in Another().pieces) { if (p.position != null) places.Enqueue(p.position); var n = p.nailSettings?.nails; if (n != null) foreach (var x in n) if (x != null) places.Enqueue(x); }
            return places.Count > 0 ? places.Dequeue() : throw new Exception("the quiver's page has no places");
        }

        // a grip taken from one more copy of the quiver
        static GrabPoint Grip(Queue<GrabPoint> from)
        {
            if (from.Count == 0) { var q = Object.Instantiate(Prefab(QuiverNumber), shelf.transform, false); var points = q.GetComponent<Pickup>().grabPoints; if (points != null) foreach (var p in points) if (p != null) from.Enqueue(p); Object.DestroyImmediate(q.gameObject); }
            return from.Count > 0 ? from.Dequeue() : throw new Exception("the quiver has no grips");
        }

        static LOD Far(float height, List<Renderer> what) { var l = new LOD(); l.screenRelativeTransitionHeight = height; l.renderers = what.ToArray(); return l; }

        static SerializedTransform At(Pose at) { var t = Place(); t.position = at.position; t.rotation = at.rotation; t.scale = Vector3.one; return t; }

        // ---------------------------------------------------------------- small things

        static void Empty(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject); }

        // whether the game or Unity made this kind of component, and not a mod
        static bool Ours(MonoBehaviour c)
        {
            var from = System.Runtime.InteropServices.Marshal.PtrToStringAnsi(IL2CPP.il2cpp_image_get_name(IL2CPP.il2cpp_class_get_image(IL2CPP.il2cpp_object_get_class(c.Pointer)))) ?? "";
            return from.StartsWith("Root.Township") || from.StartsWith("Unity") || from.StartsWith("Alta") || from.StartsWith("Township");
        }

        // drops what points at things that were taken off. On the PC this is the only list that has any
        static void Tidy(NetworkEntity on)
        {
            var had = on.networkEntityBehaviours; if (had == null) return; var good = new List<MonoBehaviour>(); foreach (var b in had) if (b) good.Add(b); if (good.Count != had.Length) on.networkEntityBehaviours = good.ToArray();
        }
    }
}
