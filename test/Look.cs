using System.Linq; using UnityEngine; using Alta.Networking; using Township.Sheaths;
public partial class SheathTry
{
    static void Meshes(string when)
    {
        foreach (var n in new[] { 7u, Medal, 55310u, 38566u }) { var p = n == 7u ? Register.Map.Values.FirstOrDefault(x => x && x.name == "Bag") : Register.Map.TryGetValue(n, out var q) ? q : null; if (!p) { Say("   look " + when + ": no " + n); continue; }
            var f = p.GetComponentsInChildren<MeshFilter>(true); var r = p.GetComponentsInChildren<MeshRenderer>(true); Say($"   look {when}: {p.name} {f.Count(x => x.sharedMesh)}/{f.Length} meshes, {r.Count(x => x.sharedMaterial)}/{r.Length} materials; first {f.FirstOrDefault()?.name} null {(object)f.FirstOrDefault()?.sharedMesh == null} active {p.gameObject.activeSelf}"); }
        foreach (var path in new[] { "network prefabs/props/inventory/Hebios Bag Medallion" }) { var g = Resources.Load<GameObject>(path); Say("   straight from the files " + when + ": " + (g ? g.GetComponentsInChildren<MeshFilter>(true).Count(x => x.sharedMesh) + " meshes" : "not found")); }
    }
}
