using System; using System.IO; using System.Reflection; using UnityEditor; using UnityEngine;
public static class TryMod
{
    public static void Import() { Directory.CreateDirectory("Out"); File.WriteAllText("Out/import.txt", "imported " + AssetDatabase.FindAssets("t:Prefab").Length); }
    public static void Run() { UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene); SessionState.SetBool("try", true); EditorApplication.isPlaying = true; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Play()
    {
        if (!SessionState.GetBool("try", false)) return; SessionState.SetBool("try", false); string game = Environment.GetEnvironmentVariable("ATT_GAME"), mod = Environment.GetEnvironmentVariable("ATT_MOD");
        AppDomain.CurrentDomain.AssemblyResolve += (o, a) => { string n = new AssemblyName(a.Name).Name; foreach (var d in new[] { mod + "/src", mod + "/try", game + "/A Township Tale_Data/Managed", game + "/MelonLoader/net35" }) if (File.Exists(d + "/" + n + ".dll")) return Assembly.LoadFrom(d + "/" + n + ".dll"); return null; };
        try { Assembly.LoadFrom(mod + "/try/SheathTry.dll").GetType("SheathTry").GetMethod("Go").Invoke(null, null); } catch (Exception e) { File.WriteAllText("Out/try.txt", "FAIL " + e); EditorApplication.Exit(1); }
    }
}
