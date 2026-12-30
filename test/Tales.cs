using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alta.Chunks;
using Alta.Networking;
using HarmonyLib;
using Township.Sheaths;
using UnityEngine;

// blades of Tales Untold: stand-ins made the way that mod makes them, from the game's own blade with another shape and number
public partial class SheathTry
{
    class Tale { public uint hash, sheath; public string name; public Mesh mesh; }
    static readonly string TalesOf = Environment.GetEnvironmentVariable("ATT_TALES"); static bool Tales => !string.IsNullOrEmpty(TalesOf); static readonly List<Tale> tales = new List<Tale>();
    static Material metal; static Material Metal { get { if (!metal) metal = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name.StartsWith("IronNonForging")); return metal; } }
    static void StandIns(Dictionary<uint, NetworkPrefab> map)
    {
        var shelf = new GameObject("tales"); shelf.SetActive(false); DontDestroyOnLoad(shelf);
        using (var r = new BinaryReader(File.OpenRead(Path.Combine(Environment.GetEnvironmentVariable("ATT_MOD"), "blades.bin"))))
        {
            int n = r.ReadInt32(); for (int i = 0; i < n; i++)
            {
                var t = new Tale { hash = r.ReadUInt32(), sheath = r.ReadUInt32() }; int v = r.ReadInt32(), k = r.ReadInt32(); t.name = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                var p = new Vector3[v]; for (int j = 0; j < v; j++) p[j] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); var x = new int[k]; for (int j = 0; j < k; j++) x[j] = r.ReadUInt16();
                t.mesh = new Mesh { name = t.name, vertices = p, triangles = x }; t.mesh.RecalculateNormals(); t.mesh.RecalculateBounds(); tales.Add(t);
                var from = map[t.sheath == 40329 ? 54482u : 55310u]; var c = Instantiate(from, shelf.transform); c.name = t.name; S(c, "hash", (int)t.hash); map[t.hash] = c;
                if (i == 0 || t.sheath == 40329 && tales.Count(q => q.sheath == 40329) == 1) Say("   " + t.name + " stands in for a copy of " + from.name + ", which is " + from.GetComponentsInChildren<MeshFilter>(true).Max(f => f.sharedMesh ? c.transform.InverseTransformPoint(f.transform.TransformPoint(f.sharedMesh.bounds.max)).y : 0).ToString("F3") + " m");
                foreach (var f in c.GetComponentsInChildren<Renderer>(true)) f.enabled = false; var look = new GameObject("shape"); look.transform.SetParent(c.transform, false); look.AddComponent<MeshFilter>().sharedMesh = t.mesh; look.AddComponent<MeshRenderer>().sharedMaterial = Metal;
            }
        }
    }
    static void Fits()
    {
        Check(tales.Count == 18, "stand-ins: " + tales.Count);
        foreach (var t in tales)
        {
            var o = Instantiate(PrefabManager.GetPrefab(t.sheath)); o.transform.SetPositionAndRotation(new Vector3(0, 50, 0), Quaternion.identity); var s = o.GetComponent<Sheath>(); s.enabled = false; o.GetComponent<Rigidbody>().isKinematic = true; var w = Instantiate(PrefabManager.GetPrefab(t.hash)); var pk = w.GetComponent<Pickup>(); var f = s.FitOf(pk, out var at);
            Check(f != null && Register.Known.Values.Count(k => k.fits.Any(q => q.prefab == t.hash)) == 1, t.name + " goes into the " + PrefabManager.GetPrefab(t.sheath).name + (Bare ? "" : "") + ", " + f?.depth.ToString("F3") + " m deep"); if (f == null) continue;
            foreach (var c in o.GetComponentsInChildren<Collider>(true).Concat(w.GetComponentsInChildren<Collider>(true))) c.enabled = false;
            // its outside as something a ray can hit
            var skins = new List<MeshCollider>(); foreach (var m in Register.Known[t.sheath].meshes.Where(m => m && (m.name.Contains("Near") || m.name.EndsWith("Sheath Mesh")))) { var c = new GameObject("skin").AddComponent<MeshCollider>(); c.transform.SetPositionAndRotation(o.transform.position, Quaternion.identity); c.sharedMesh = m; skins.Add(c); }
            Physics.SyncTransforms(); var pts = t.mesh.vertices; var tip = SheathPath.Mul(SheathPath.Inverse(at), s.Path.At(f.depth)); var half = SheathPath.Mul(SheathPath.Mul(tip, new Pose(Vector3.zero, Quaternion.Euler(0, 180, 0))), SheathPath.Inverse(tip));
            foreach (bool round in Register.Known[t.sheath].feel.eitherWay ? new[] { false, true } : new[] { false })
            {
                var pose = round ? SheathPath.Mul(at, half) : at; int inside = 0, seen = 0; float low = 0; foreach (var p in pts)
                {
                    var q = pose.position + pose.rotation * p; low = Mathf.Min(low, q.y); if (q.y > -.006f) continue; inside++; var world = o.transform.position + q;
                    foreach (int z in new[] { -1, 1 }) { var ray = new Ray(world + new Vector3(0, 0, .3f * z), new Vector3(0, 0, -z)); if (!skins.Any(c => c.Raycast(ray, out _, .3f))) { seen++; break; } }
                }
                Check(seen == 0 && inside > 0, t.name + (round ? " turned round" : "") + ": none of the " + inside + " points past the mouth comes through (" + seen + "), lowest " + low.ToString("F3"));
            }
            foreach (var c in skins) DestroyImmediate(c.gameObject); DestroyImmediate(o.gameObject); DestroyImmediate(w.gameObject);
        }
        // a player holds the falchion's own point in the middle of the mouth
        var fa = tales.First(t => t.name.StartsWith("Falchion")); var so = Instantiate(PrefabManager.GetPrefab(fa.sheath)); so.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var sh = so.GetComponent<Sheath>(); var fw = Instantiate(PrefabManager.GetPrefab(fa.hash)).GetComponent<Pickup>(); var ff = sh.FitOf(fw, out var seat);
        var into = sh.Path.Weapon(seat, ff.depth, .02f); foreach (var (dx, what) in new[] { (0f, "in line"), (.041f, "its point in the middle") }) { fw.transform.SetPositionAndRotation(into.position + new Vector3(dx, 0, 0), into.rotation); sh.Aim(fw, ff, seat, out float d, out float miss, out _, out _); Check(miss < .006f && Mathf.Abs(d - .02f) < .002f, "falchion held " + what + ": off by " + miss.ToString("F3")); }
        DestroyImmediate(so.gameObject); DestroyImmediate(fw.gameObject);
    }
    System.Collections.IEnumerator TalePictures()
    {
        var sun = new GameObject("sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(40, -25, 0); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .55f, .6f);
        for (int row = 0; row < 2; row++) for (int i = 0; i < tales.Count; i++)
        {
            var t = tales[i]; var o = Instantiate(PrefabManager.GetPrefab(t.sheath), new Vector3(i % 9 * .3f, i / 9 * -2.4f - row * 6, 0), Quaternion.Euler(0, 180, 0)); var s = o.GetComponent<Sheath>(); s.enabled = false; o.GetComponent<Rigidbody>().isKinematic = true; o.GetComponent<LODGroup>().ForceLOD(0);
            var w = Instantiate(PrefabManager.GetPrefab(t.hash)); w.GetComponent<Rigidbody>().isKinematic = true; var f = s.FitOf(w.GetComponent<Pickup>(), out var at); if (row == 1) at = s.Path.Weapon(at, f.depth, f.depth * .3f); w.transform.SetPositionAndRotation(o.transform.TransformPoint(at.position), o.transform.rotation * at.rotation); var l = w.GetComponent<LODGroup>(); if (l) l.ForceLOD(0);
        }
        yield return null; yield return null; for (int row = 0; row < 2; row++) for (int k = 0; k < 2; k++) Shot("tales_" + row + k, new Vector3(1.2f, k * -2.4f - row * 6 - .1f, -2.75f), new Vector3(1.2f, k * -2.4f - row * 6 - .1f, 0)); Say("pictures made");
    }
}
