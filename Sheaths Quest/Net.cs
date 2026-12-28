using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Il2CppAlta.Networking;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using AltaStream = Il2CppAlta.Serialization.Stream;

namespace Township.Sheaths
{
    /// <summary>What the player's half and the server's half say to each other.</summary>
    public enum Say : byte { Hello = 1, Blade, Welcome = 20 }

    /// <summary>Messages between a player's game and the server, over the connection they already have.</summary>
    public static class Net
    {
        /// <summary>The number of these messages. Taken by other mods: 18, 67, 73, 88, 91, 112, 119.</summary>
        public const int WireType = 121;
        const uint Version = 1; const int Longest = 400, Waiting = 512;

        struct In { public Connection from; public Say what; public byte[] body; }
        static readonly Queue<In> inbox = new Queue<In>();

        /// <summary>For a player: what, and the rest.</summary>
        public static Action<Say, BinaryReader> FromServer;
        /// <summary>The server has this mod too, so there are sheaths there.</summary>
        public static bool Ready { get; private set; }

        /// <summary>One message, ready to be sent.</summary>
        public static byte[] Pack(Action<BinaryWriter> write) { using (var m = new MemoryStream()) using (var w = new BinaryWriter(m)) { write?.Invoke(w); w.Flush(); return m.ToArray(); } }

        /// <summary>Sends it to one side of a connection.</summary>
        public static bool Send(Connection to, Say what, byte[] body)
        {
            var on = Channel(); if (to == null || on == null || body.Length > Longest) return false;
            outgoing = body; about = what; return to.Send(on, (MessageType)WireType, writer ??= (Action<Connection, AltaStream>)Write);
        }

        // the game writes a message before Send returns, so one of these will do for all
        static byte[] outgoing; static Say about; static SerializeConnectionMethod writer, reader;
        static void Write(Connection x, AltaStream s) { uint v = Version, k = (uint)about, n = (uint)outgoing.Length; s.SerializeBits(ref v, 8); s.SerializeBits(ref k, 8); s.SerializeBits(ref n, 16); foreach (byte one in outgoing) { uint b = one; s.SerializeBits(ref b, 8); } }

        /// <summary>Tells the server something that is packed already.</summary>
        public static void Tell(Say what, byte[] body) { if (server != null && server.IsApproved && Ready) Send(server, what, body); }

        static void Receive(Connection from, AltaStream s)
        {
            uint v = 0, k = 0, n = 0; s.SerializeBits(ref v, 8); s.SerializeBits(ref k, 8); s.SerializeBits(ref n, 16); if (v != Version || n > Longest) return;
            var body = new byte[n]; for (int i = 0; i < n; i++) { uint b = 0; s.SerializeBits(ref b, 8); body[i] = (byte)b; }
            lock (inbox) if (inbox.Count < Waiting) inbox.Enqueue(new In { from = from, what = (Say)k, body = body });
        }

        static bool Next(out In m) { lock (inbox) { if (inbox.Count == 0) { m = default; return false; } m = inbox.Dequeue(); return true; } }

        // ---- a player's side

        static Connection server; static int tries; static float nextTry;

        /// <summary>Listens to every server that is joined.</summary>
        public static void Listen(HarmonyLib.Harmony h)
        {
            var m = AccessTools.Method(typeof(Il2CppAlta.Networking.Servers.ConnectToServerUtility), "SetupConnectionToServer"); if (m == null) { MelonLogger.Error("Sheaths: this version of the game connects in another way, so blades cannot be sheathed on servers."); return; }
            h.Patch(m, postfix: new HarmonyMethod(typeof(Net), nameof(Joined)));
        }
        static void Joined(Connection __0) { server = __0; Ready = false; tries = 0; nextTry = 0; lock (inbox) inbox.Clear(); __0.SetHandler((MessageType)WireType, reader ??= (Action<Connection, AltaStream>)Receive); MelonLogger.Msg("Sheaths: joining a server."); }

        /// <summary>Tells the server something.</summary>
        public static void Tell(Say what, Action<BinaryWriter> write = null) { if (server != null && server.IsApproved && (Ready || what == Say.Hello)) Send(server, what, Pack(write)); }

        /// <summary>Once a frame, for a player.</summary>
        public static void ClientTick()
        {
            if (server == null) return; if (!server.IsApproved) { if (Ready) Ready = false; return; }
            if (!Ready && Time.unscaledTime >= nextTry && PlayerController.Current) { tries++; nextTry = Time.unscaledTime + (tries < 6 ? 4 : 20); Tell(Say.Hello); if (tries == 6) MelonLogger.Msg("This server does not have the Sheaths mod, so there are no sheaths here."); }
            for (int i = 0; i < 128 && Next(out var m); i++)
            {
                if (!Same(m.from, server)) continue; if (m.what == Say.Welcome && !Ready) { Ready = true; MelonLogger.Msg("This server has the Sheaths mod too."); }
                try { using (var r = new BinaryReader(new MemoryStream(m.body))) FromServer?.Invoke(m.what, r); } catch (Exception e) { MelonLogger.Warning("Sheaths: " + e); }
            }
        }

        // ---- small things

        static ConnectionChannel channel;
        static ConnectionChannel Channel()
        {
            if (channel) return channel; var set = NetworkingSettings.Instance; if (!set || set.Channels == null) return null;
            float best = float.MaxValue; foreach (var c in set.Channels) if (c && c.IsReliable && c.MaximumSendInterval < best) { best = c.MaximumSendInterval; channel = c; } return channel;
        }

        // two wrappers can stand for the same thing in the game, so this looks at the thing itself
        static bool Same(Connection a, Connection b) => a != null && b != null && a.Pointer == b.Pointer;

        /// <summary>Writes a place.</summary>
        public static void Put(this BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        /// <summary>Reads a place; nonsense becomes nothing.</summary>
        public static Vector3 Place(this BinaryReader r) { var v = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return float.IsNaN(v.sqrMagnitude) || float.IsInfinity(v.sqrMagnitude) ? Vector3.zero : v; }
        /// <summary>Writes a turn, in 8 bytes.</summary>
        public static void Put(this BinaryWriter w, Quaternion q) { for (int i = 0; i < 4; i++) w.Write((short)Mathf.Clamp(q[i] * 32000, -32000, 32000)); }
        /// <summary>Reads a turn.</summary>
        public static Quaternion Turn(this BinaryReader r) { var q = new Quaternion(r.ReadInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadInt16()); return q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w < 1 ? Quaternion.identity : Quaternion.Normalize(q); }
        /// <summary>A number between two others.</summary>
        public static float Number(this BinaryReader r, float least, float most) { float f = r.ReadSingle(); return float.IsNaN(f) ? least : Mathf.Clamp(f, least, most); }
    }
}
