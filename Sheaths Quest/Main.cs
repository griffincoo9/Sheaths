// Sheaths for the Quest game: slide your blades into sheaths by hand. The same mod as Sheaths.dll for the PC game, on LemonLoader.
// A Quest is never a server, so only the player's half is here. The server needs the PC mod.
using System;
using System.IO;
using System.Reflection;
using Il2CppAlta.Networking;
using Il2CppInterop.Runtime.Injection;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(Township.Sheaths.SheathMod), "Sheaths", "1.1.13", "ATT modder")]
[assembly: MelonGame("Alta", "Att_Quest")]
[assembly: AssemblyVersion("1.1.13.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETCoreApp,Version=v8.0")]

namespace Township.Sheaths
{
    /// <summary>Starts everything.</summary>
    public class SheathMod : MelonMod
    {
        /// <summary>A server without a screen: never, on a Quest.</summary>
        public static readonly bool Server = false;
        int looks;

        /// <inheritdoc/>
        public override void OnInitializeMelon()
        {
            ClassInjector.RegisterTypeInIl2Cpp<SheathHost>(); Pack pack;
            using (var s = typeof(SheathMod).Assembly.GetManifestResourceStream("sheaths")) pack = Pack.Open(s, true); SheathSound.Files = pack.sounds;
            Sheaths.Register.Hook(HarmonyInstance, pack); Try("the crafting deck", () => SheathDeck.Hook(HarmonyInstance)); Try("servers", () => Net.Listen(HarmonyInstance)); Try("whose sheath it is", () => Sheath.Guard(HarmonyInstance));
            Net.FromServer = (what, r) => { if (what == Say.Blade) Read(r); }; MelonLogger.Msg("Sheaths: " + pack.sheaths.Length + " read, waiting for the game to load.");
        }

        /// <summary>One part that fails must not take the rest with it.</summary>
        public static void Try(string what, Action act) { try { act(); } catch (Exception e) { MelonLogger.Error("Sheaths: trouble with " + what + ": " + e); } }

        /// <inheritdoc/>
        public override void OnUpdate()
        {
            if (!Sheaths.Register.Done && ++looks > 300 && looks % 30 == 0) Sheaths.Register.Add(); // in case the game was built so that its loading cannot be listened to
            Net.ClientTick(); var news = Speaker.News; if (news != null) MelonLogger.Msg("Sheaths: " + news);
        }

        static void Read(BinaryReader r)
        {
            var act = (Sheath.Act)r.ReadByte(); uint a = r.ReadUInt32(), b = r.ReadUInt32(); byte how = r.ReadByte(); float depth = r.Number(0, 3); if (act < Sheath.Act.Slide || act > Sheath.Act.Home || a == b) return;
            var s = Entity(a); var w = Entity(b); var host = s ? s.GetComponent<SheathHost>() : null; var blade = w ? w.GetComponent<Pickup>() : null; if (host && blade) host.It?.Told(act, blade, (how & 1) != 0, (how & 2) != 0, depth, null);
        }

        static NetworkEntity Entity(uint id) { var scene = NetworkSceneManager.Current; return id == 0 || scene == null ? null : scene.GetEntity(id); }
    }
}
