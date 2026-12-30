using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Alta;
using Alta.Crafting;
using Alta.Inventory;
using Alta.Networking;
using Alta.Pages;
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
        public static void Hook(HarmonyLib.Harmony h, Pack with) { pack = with; h.Patch(AccessTools.Method(typeof(PrefabManager), nameof(PrefabManager.PrepareSpawnSetups)), postfix: new HarmonyMethod(typeof(Register), nameof(Add)) { priority = Priority.First }); }

        static void Add()
        {
            if (done) return; var map = Map; if (map == null || map.Count == 0) return; done = true; // the game asks for its prefabs all the time, and so does this
            try
            {
                var quiver = map.Values.FirstOrDefault(p => p && p.name == "Quiver"); if (!quiver) { MelonLogger.Error("Sheaths: the game has no quiver to make them from."); return; }
                shelf = new GameObject("[Sheaths] prefabs") { hideFlags = HideFlags.HideInHierarchy }; shelf.SetActive(false); Object.DontDestroyOnLoad(shelf);
                charms = SheathCharms.Find(map.Values); if (!charms) MelonLogger.Warning("Sheaths: the game's bag has no place for medallions, so the sheaths have none either.");
                foreach (var s in pack.sheaths)
                {
                    if (!s.fits.Any(f => map.ContainsKey(f.prefab))) { Without.Add(s.name); continue; }
                    try { One(map, quiver, s); } catch (Exception e) { MelonLogger.Error("Sheaths: no " + s.name + ": " + e); }
                }
                AccessTools.Field(typeof(GenericCraftingRecipe), "mappedResult").SetValue(null, null);
                MelonLogger.Msg("Sheaths: added " + string.Join(", ", Prefabs.Select(p => p.name).ToArray()) + (Without.Count > 0 ? ". Left out, as this game has no such blade: " + string.Join(", ", Without.ToArray()) : ""));
            }
            catch (Exception e) { MelonLogger.Error("Sheaths: " + e); }
        }

        /// <summary>The game's own prefabs by number.</summary>
        public static Dictionary<uint, NetworkPrefab> Map => AccessTools.Field(typeof(PrefabManager), "prefabMap").GetValue(null) as Dictionary<uint, NetworkPrefab>;

        static void One(Dictionary<uint, NetworkPrefab> map, NetworkPrefab quiver, Pack.One s)
        {
            // look before anything is added: a number that is taken would mix up saves
            if (map.TryGetValue(s.prefab, out var other)) throw new Exception($"its number {s.prefab} is taken by {(other ? other.name : "something")}");
            Free<Item>(s.item, s.name); Free<Glyph>(s.glyph, s.glyphName); Free<GenericCraftingRecipe>(s.recipe, s.recipeName);
            var stuffs = s.pieces.Select(p => p.stuff).Distinct().ToDictionary(n => n, n => Stuff(n));

            var was = quiver.GetComponent<Pickup>().Item; var item = Object.Instantiate(was); item.name = s.name; Keep(item);
            Set(item, "hash", s.item); Set(item, "prefabHash", s.prefab); Set(item, "description", s.description); Set(item, "weight", s.weight); Set(item, "components", null); Set(item, "glyph", Picture(s, was.Glyph));
            Hang(Get(item, "normalPositioning"), s.worn); foreach (var c in (Get(item, "customPositions") as Array) ?? new object[0]) { var dock = Get(c, "dockType") as PickupDockSettings; var h = s.hangs.Where(x => dock && x.dock == dock.name).ToArray(); if (h.Length > 0) Hang(c, h[0]); }

            var made = Object.Instantiate(quiver, shelf.transform, false); try { Build(made.gameObject, s, item, stuffs); } catch { Object.DestroyImmediate(made.gameObject); throw; }
            var recipe = Recipe(s);
            map[s.prefab] = made; Known[s.prefab] = s; Prefabs.Add(made); List(item, s.item); List(item.Glyph, s.glyph); List(recipe, s.recipe); Recipes.Add(recipe);
            foreach (var book in HashedGeneralValue<PageCollection>.All)
            {
                var pages = Get(book, "pageBases") as Object[]; var donor = Donor; if (pages == null || !pages.Contains(donor)) continue; var more = pages.Concat(new Object[] { recipe }).ToArray(); Set(book, "pageBases", more); // at the end, so the pages in it keep their places
            }
        }

        static void Hang(object on, Pack.Hang how) { Set(on, "storePosition", how.position); Set(on, "storeEuler", how.euler); }

        // ---------------------------------------------------------------- the game's lists

        static IDictionary Items<T>(string list = "items") where T : HashedGeneralValue<T> { HashedGeneralValue<T>.CheckItems(); return AccessTools.Field(typeof(HashedGeneralValue<T>), list).GetValue(null) as IDictionary; }
        static void Free<T>(int hash, string name) where T : HashedGeneralValue<T> { var l = Items<T>() ?? throw new Exception("the game's list of " + typeof(T).Name + " is not there"); if (l.Contains((uint)hash)) throw new Exception($"number {hash} for {name} is taken by {(l[(uint)hash] as Object)?.name}"); }
        static void List<T>(T what, int hash) where T : HashedGeneralValue<T> { Items<T>()[(uint)hash] = what; var names = Items<T>("itemsByName"); if (names != null) names[what.name] = what; }
        static T Named<T>(string name) where T : HashedGeneralValue<T> => HashedGeneralValue<T>.All.FirstOrDefault(x => x && x.name == name) ?? throw new Exception("the game has no " + name);
        static GenericCraftingRecipe donor; static GenericCraftingRecipe Donor => donor ? donor : donor = Named<GenericCraftingRecipe>("Standard Quiver Crafting Recipe");
        static void Keep(Object o) { o.hideFlags = HideFlags.HideAndDontSave; }

        // ---------------------------------------------------------------- what it is made of

        // the game's own kind of material, or one of the few that only sheaths have
        static PhysicalMaterial Stuff(string name)
        {
            var own = pack.stuffs.FirstOrDefault(x => x.name == name); if (own == null) return Named<PhysicalMaterial>(name); var list = Items<PhysicalMaterial>(); if (list.Contains((uint)own.hash)) { var had = list[(uint)own.hash] as PhysicalMaterial; if (had && had.name == name) return had; throw new Exception($"number {own.hash} for {name} is taken by {had?.name}"); }
            var like = Named<PhysicalMaterial>(own.like); var look = Skin(own, like.GetNonAtlasedNonDeformingMaterial((PhysicalMaterialChannel)0)); var made = Object.Instantiate(like); made.name = name; Keep(made); Set(made, "hash", own.hash); Set(made, "material", look); Set(made, "nonDeformingMaterial", look);
            var channels = Get(made, "materialChannels") as Array; var one = Array.CreateInstance(channels.GetType().GetElementType(), 1); var c = Copy(channels.GetValue(0)); foreach (var f in new[] { "material", "atlasedMaterial", "nonDeformingMaterial" }) Set(c, f, look); Set(c, "offsetScale", Vector4.zero); Set(c, "needsFixing", false); one.SetValue(c, 0); Set(made, "materialChannels", one);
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
            var g = like ? Object.Instantiate(like) : ScriptableObject.CreateInstance<Glyph>(); g.name = s.glyphName; Keep(g); Set(g, "hash", s.glyph); if (SheathMod.Server) return g;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = s.glyphName, wrapMode = TextureWrapMode.Clamp }; t.LoadImage(s.glyphPicture, false); Keep(t);
            float scale = like && like.Sprite && like.Sprite.rect.width > 0 ? like.Sprite.pixelsPerUnit * t.width / like.Sprite.rect.width : s.glyphScale;
            var p = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), scale); p.name = s.glyphName; Keep(p); Set(g, "sprite", p); return g;
        }

        // ---------------------------------------------------------------- the thing itself

        static void Build(GameObject g, Pack.One s, Item item, Dictionary<string, PhysicalMaterial> stuffs)
        {
            g.name = s.name; g.hideFlags = HideFlags.None; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; var root = g.transform; var pick = g.GetComponent<Pickup>(); var dock = g.GetComponentInChildren<PickupDock>(true); var home = typeof(Pickup).Assembly;
            // whatever another mod hung on the quiver stays with the quiver
            foreach (var c in g.GetComponentsInChildren<MonoBehaviour>(true)) if (c && c.GetType().Assembly != home && !c.GetType().Assembly.GetName().Name.StartsWith("Unity")) Object.DestroyImmediate(c);
            var like = Object.Instantiate(root.Find("Mesh/standard_quiver_body").gameObject, shelf.transform, false); foreach (var n in new[] { "Mesh", "Grip Point L", "Grip Point R", "Collision", "Tight Grip Windows" }) { var old = root.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            foreach (var t in dock.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(t.gameObject);
            foreach (var c in dock.GetComponents<Collider>()) Object.DestroyImmediate(c);
            foreach (var c in dock.GetComponents<MonoBehaviour>()) if (c != dock && !(c is NetworkEntity)) Object.DestroyImmediate(c);

            // every piece is a part of its own, as on the quiver, so each keeps the material it was made of
            foreach (var t in like.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(t.gameObject);
            var model = Under("Mesh", root, Pose.identity, 0); var near = new List<Renderer>(); var away = new List<Renderer>(); var made = new List<PhysicalMaterialPart>();
            foreach (var p in s.pieces)
            {
                var o = Object.Instantiate(like, model, false); o.name = p.name; o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity; o.transform.localScale = Vector3.one; var own = new List<Renderer>();
                foreach (var l in p.looks)
                {
                    var d = Under(l.name, o.transform, Pose.identity, 0).gameObject; d.AddComponent<MeshFilter>().sharedMesh = SheathMod.Server ? null : s.meshes[l.mesh]; var r = d.AddComponent<MeshRenderer>(); r.sharedMaterial = SheathMod.Server ? null : stuffs[p.stuff].GetNonAtlasedNonDeformingMaterial((PhysicalMaterialChannel)0); r.enabled = !SheathMod.Server;
                    own.Add(r); (l.name.EndsWith("_LOD1") ? away : near).Add(r);
                }
                var part = o.GetComponent<PhysicalMaterialPart>(); made.Add(part); Set(part, "physicalMaterial", stuffs[p.stuff]); Set(part, "renderers", own.ToArray()); var e = o.GetComponent<NetworkEntity>(); Set(e, "hash", p.hash); Set(e, "embeddedId", p.id);
            }
            Object.DestroyImmediate(like);
            var result = g.GetComponent<GenericCraftingResult>(); Set(result, "hashes", s.pieces.Select(p => p.hash).ToArray()); Set(result, "parts", made.ToArray()); Set(result, "blockDecrafting", new Object[] { dock }); Set(result, "baker", null); result.Parts.Clear(); ((ISerializationCallbackReceiver)result).OnAfterDeserialize();
            var lod = g.GetComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(s.lods[0], near.ToArray()), new LOD(s.lods[1], away.ToArray()) }); if (!SheathMod.Server) lod.RecalculateBounds();

            // what it bumps into things with, and the dock at the handle: reaching for the handle takes the weapon, reaching for the sheath takes the sheath
            dock.transform.localPosition = s.dock.position; dock.transform.localRotation = s.dock.rotation; var snap = Under("Rest", dock.transform, s.snap, dock.gameObject.layer); var solid = new List<Collider>(); Transform hit = Under("Collision", root, Pose.identity, 0); Collider reach = null;
            foreach (var c in s.solids)
            {
                var o = c.onDock ? dock.transform : Under(c.name, c.box ? hit : root, c.at, c.layer); Collider made1;
                if (c.box) { var b = o.gameObject.AddComponent<BoxCollider>(); b.center = c.center; b.size = c.size; b.isTrigger = c.flag; made1 = b; }
                else { var b = o.gameObject.AddComponent<Rigidbody>(); b.isKinematic = true; b.useGravity = false; var m = o.gameObject.AddComponent<MeshCollider>(); m.convex = c.flag; m.sharedMesh = s.meshes[c.mesh]; made1 = m; }
                made1.enabled = c.enabled; solid.Add(made1); if (c.onDock) reach = made1;
            }
            Set(dock, "settings", Rest(dock.Settings)); Set(dock, "snapPoint", snap); Set(dock, "pickupRange", null); Set(dock, "dockVisual", null); Set(dock, "hasContentsRange", new List<Collider> { reach });

            Set(pick, "item", item); Set(pick, "interfereWithDockingObjects", null); Set(pick, "childrenColliders", solid.ToArray());
            // held like a stick, thumb towards the mouth or away from it, anywhere on the upper part
            Set(pick, "grabPoints", s.grips.Select(x =>
            {
                var gp = (GrabPoint)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(GrabPoint)); Set(gp, "isUsingLocal", true); Set(gp, "position", x.position); Set(gp, "rotationEuler", x.euler); Set(gp, "linear", x.linear); Set(gp, "poleForward", Vector3.zero); Set(gp, "enabledFromDocks", new List<PickupDockSettings>()); gp.rotationMode = (RotationMode)x.mode; return gp;
            }).ToArray());
            g.GetComponent<Rigidbody>().mass = s.weight * SheathHeft.Solid;
            var net = g.GetComponent<NetworkPrefab>(); Set(net, "hash", (int)s.prefab); Set(net, "canBeSpawnedThroughCommand", true); var kept = net.Embedded; kept.RemoveAll(e => !e); if (kept.Count != 1) throw new Exception("the quiver has other parts than it had: " + kept.Count); foreach (var p in made.Select(p => p.GetComponent<NetworkEntity>()).OrderBy(e => (int)Get(e, "embeddedId"))) { if ((int)Get(p, "embeddedId") != kept.Count) throw new Exception("its parts are out of order"); kept.Add(p); }
            foreach (var c in g.GetComponentsInChildren<MonoBehaviour>(true)) Tidy(c);
            if (charms) SheathCharms.Add(g, s, charms, kept); // where a bag's medallions go
            g.AddComponent<Sheath>();
        }

        static Transform Under(string name, Transform parent, Pose at, int layer) { var t = new GameObject(name) { layer = layer }.transform; t.SetParent(parent, false); t.localPosition = at.position; t.localRotation = at.rotation; return t; }

        // like the quiver's dock for arrows, but it takes one of anything; the sheath itself decides what goes in
        static PickupDockSettings Rest(PickupDockSettings like)
        {
            if (rest) return rest; var d = Object.Instantiate(like); d.name = "Sheath Dock"; Keep(d); var all = Resources.Load<PickupTag>("Tags/All"); if (!all) all = Resources.FindObjectsOfTypeAll<PickupTag>().FirstOrDefault(t => t.name == "All"); if (!all) throw new Exception("the game has no tag for everything");
            Set(d, "includedTags", new List<PickupTag> { all }); foreach (var n in new[] { "excludedTags", "scalingTags", "physicalTags" }) Set(d, n, null);
            foreach (var n in new[] { "isStackingDisabled", "isAllowingCraftedItems", "isAllowingCumbersomeItems" }) Set(d, n, true); foreach (var n in new[] { "isMultiStackingAllowed", "isStackingEnforced", "isDockingAutomatic", "isAllowingSubDocking", "isPlayingAddedToSound", "isPlayingRemovedFromSound", "isPlayingHoverOverSound" }) Set(d, n, false);
            foreach (var n in new[] { "minimumCraftingSize", "maximumCraftingSize" }) Set(d, n, -1); return rest = d;
        }

        // the page for the crafting deck. It lies on the deck, flat side up, so every nail can be hit from above
        static GenericCraftingRecipe Recipe(Pack.One s)
        {
            var r = Object.Instantiate(Donor); r.name = s.recipeName; Keep(r); Set(r, "hash", s.recipe); Set(r, "resultHash", s.prefab); Set(r, "uniqueGlyphs", new Glyph.Positioning[0]); Set(r, "spawnOffset", At(Donor.SpawnOffset, s.spawn)); var like = Donor.Pieces[1];
            Set(r, "pieces", s.steps.Select(t =>
            {
                var p = (GenericCraftingPieceDefinition)Copy(like); Set(p, "position", At(like.position, t.at)); Set(p, "mesh", s.meshes[t.mesh]); Set(p, "collisionMesh", s.meshes[t.mesh]); Set(p, "level", t.level); Set(p, "hash", t.hash); Set(p, "resultHash", t.hash); Set(p, "source", Named<Item>(t.source)); Set(p, "failureHealth", t.health); Set(p, "minChiselHitDamageToFall", t.chisel);
                var n = (NailSettings)Copy(like.nailSettings); Set(n, "nailTime", 30f); Set(n, "nails", t.nails.Select(x => At(like.position, x)).ToArray()); Set(p, "nailSettings", n); return p;
            }).ToArray()); return r;
        }

        static SerializedTransform At(SerializedTransform like, Pose at) { var t = (SerializedTransform)Copy(like); t.position = at.position; t.rotation = at.rotation; t.scale = Vector3.one; return t; }

        // ---------------------------------------------------------------- small things

        static object Copy(object o) => AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(o, null);
        internal static object Get(object on, string field) => (AccessTools.Field(on.GetType(), field) ?? throw new Exception($"{on.GetType().Name} has no {field}")).GetValue(on);

        // sets a field whatever kind of number or list it is; nothing becomes an empty list where there was one
        internal static void Set(object on, string field, object to)
        {
            var f = AccessTools.Field(on.GetType(), field) ?? throw new Exception($"{on.GetType().Name} has no {field}"); var t = f.FieldType;
            if (to == null && t.IsArray) to = Array.CreateInstance(t.GetElementType(), 0); else if (to == null && t.IsGenericType && typeof(IList).IsAssignableFrom(t)) to = Activator.CreateInstance(t);
            else if (to != null && !t.IsInstanceOfType(to))
            {
                if (t.IsArray && to is IEnumerable all) { var l = all.Cast<object>().ToArray(); var e = t.GetElementType(); var a = Array.CreateInstance(e, l.Length); for (int i = 0; i < l.Length; i++) a.SetValue(e.IsInstanceOfType(l[i]) ? l[i] : Number(l[i], e), i); to = a; }
                else if (t.IsGenericType && typeof(IList).IsAssignableFrom(t) && to is IEnumerable some) { var l = (IList)Activator.CreateInstance(t); foreach (var x in some) l.Add(x); to = l; }
                else to = Number(to, t);
            }
            f.SetValue(on, to);
        }
        static object Number(object n, Type to) => to == typeof(uint) && n is int i ? (uint)i : to == typeof(int) && n is uint u ? (int)u : Convert.ChangeType(n, to);

        // drops what points at things that were taken off
        static void Tidy(MonoBehaviour on)
        {
            for (var t = on.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType) foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
            {
                var k = f.FieldType; var e = k.IsArray ? k.GetElementType() : k.IsGenericType && k.GetGenericTypeDefinition() == typeof(List<>) ? k.GetGenericArguments()[0] : null; if (e == null || !typeof(Object).IsAssignableFrom(e) || !(f.GetValue(on) is IList l)) continue;
                var good = l.Cast<object>().Where(x => x as Object).ToArray(); if (good.Length == l.Count) continue; if (k.IsArray) { var a = Array.CreateInstance(e, good.Length); good.CopyTo(a, 0); f.SetValue(on, a); } else { l.Clear(); foreach (var x in good) l.Add(x); }
            }
        }

        /// <summary>On a server: the sheath pages are in the crafting book from the start, in old worlds too.</summary>
        public static void Pages()
        {
            var book = GlobalPagesManager.Instance; if (!book || book.AddedPages == null || !NetworkSceneManager.IsServer || NetworkSceneManager.Current is LocalNetworkScene) return; foreach (var r in Recipes) book.AddPage(GenericCraftingRecipePageProvider.Instance.Identifier, r.Hash);
        }
    }
}
