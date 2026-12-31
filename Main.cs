// Sheaths: slide your blades into sheaths by hand, after the Blade & Sorcery mod "Sheath Framework".
// Sheaths are crafted on the crafting deck. This one file is for both the game and the server: put it in Mods of each.
// A server with it needs it in the game of everybody who joins, or they cannot see the sheaths.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Alta.Networking;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(Township.Sheaths.SheathMod), "Sheaths", "1.1.13", "ATT modder")]
[assembly: MelonGame("Alta", "A Township Tale")]
[assembly: AssemblyVersion("1.1.13.0")]

namespace Township.Sheaths
{
    /// <summary>Starts everything.</summary>
    public class SheathMod : MelonMod
    {
        /// <summary>A server without a screen.</summary>
        public static bool Server = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || Environment.GetCommandLineArgs().Any(a => a.Equals("/start_server", StringComparison.OrdinalIgnoreCase));

        /// <inheritdoc/>
        public override void OnInitializeMelon() => Start(HarmonyInstance);

        /// <summary>Reads what is inside this file and waits for the game to load.</summary>
        public static void Start(HarmonyLib.Harmony h)
        {
            Pack pack; using (var s = typeof(SheathMod).Assembly.GetManifestResourceStream("sheaths")) pack = Pack.Open(s, !Server); SheathSound.Files = pack.sounds;
            Sheaths.Register.Hook(h, pack); SheathDeck.Hook(h); Guard.Hook(h); if (!Server) Net.Listen(h);
        }

        static SheathServer half;

        /// <summary>The game throws away what is made before its first scene, so this waits for a scene, and starts again if it is ever gone.</summary>
        public override void OnSceneWasInitialized(int buildIndex, string sceneName) => Serve();

        /// <summary>Starts what listens to players and servers.</summary>
        public static void Serve()
        {
            if (half) return; var go = new GameObject("[Sheaths]") { hideFlags = HideFlags.HideInHierarchy }; UnityEngine.Object.DontDestroyOnLoad(go); half = go.AddComponent<SheathServer>();
        }
    }

    /// <summary>Passes on what the players' games say about blades: the server checks it and tells the rest.</summary>
    public class SheathServer : MonoBehaviour
    {
        static readonly List<Connection> guests = new List<Connection>(); float nextPages;

        void Awake() { Net.FromPlayer = Heard; Net.FromServer = (what, r) => { if (what == Say.Blade) Read(r, null, out _); }; }

        void Update()
        {
            if (!SheathMod.Server) Net.ClientTick();
            if (!SheathMod.Server && !NetworkSceneManager.IsServer) return; if (SheathMod.Server) Net.ServerTick();
            guests.RemoveAll(g => g == null || g.IsDisposed || !g.IsApproved); if (Time.unscaledTime > nextPages) { nextPages = Time.unscaledTime + 2; Register.Pages(); }
        }

        /// <summary>Tells every player but one.</summary>
        public static void All(byte[] body, Connection but) { foreach (var g in guests) if (g != but) Net.Send(g, Say.Blade, body); }

        static void Heard(Connection from, Say what, BinaryReader r)
        {
            if (what == Say.Hello) { if (!guests.Contains(from)) guests.Add(from); Net.Send(from, Say.Welcome, new byte[0]); return; }
            if (what != Say.Blade || from.Player == null) return; var who = from.Player.PlayerController; if (!who) return; if (Read(r, who, out var body)) All(body, from);
        }

        static bool Read(BinaryReader r, PlayerController from, out byte[] body)
        {
            body = ((MemoryStream)r.BaseStream).ToArray(); var act = (Sheath.Act)r.ReadByte(); uint a = r.ReadUInt32(), b = r.ReadUInt32(); byte how = r.ReadByte(); float depth = r.Number(0, 3); if (act < Sheath.Act.Slide || act > Sheath.Act.Home || a == b) return false;
            var s = Entity(a); var w = Entity(b); var sheath = s ? s.GetComponent<Sheath>() : null; var blade = w ? w.GetComponent<Pickup>() : null; return sheath && blade && sheath.Told(act, blade, (how & 1) != 0, (how & 2) != 0, depth, from);
        }

        static NetworkEntity Entity(uint id) => id == 0 || NetworkSceneManager.Current == null ? null : NetworkSceneManager.Current.GetEntity(id) as NetworkEntity;
    }
}
