using System;
using Alta.Inventory;
using Alta.Networking;
using Alta.Networking.Scripts.Player;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Stream = Alta.Serialization.Stream;

namespace Township.Sheaths
{
    /// <summary>
    /// The server's own say in who may take a weapon out of a sheath. A player's game grabs first and tells the server afterwards, so a game
    /// without this version would just take it. The server does not pass such a grab on to anybody, and puts it right in the game it came from.
    /// </summary>
    public static class Guard
    {
        static readonly AccessTools.FieldRef<Interactor, MethodSyncStruct<InteractArguments>> start = AccessTools.FieldRefAccess<Interactor, MethodSyncStruct<InteractArguments>>("syncStart"), end = AccessTools.FieldRefAccess<Interactor, MethodSyncStruct<InteractArguments>>("syncEnd");
        static readonly AccessTools.FieldRef<Interactor, MethodSyncStruct<GrabPointArguments>> startAt = AccessTools.FieldRefAccess<Interactor, MethodSyncStruct<GrabPointArguments>>("syncStartGrabPoint");
        static readonly AccessTools.FieldRef<Pickup, PickupDocker> docker = AccessTools.FieldRefAccess<Pickup, PickupDocker>("docker");
        static readonly AccessTools.FieldRef<PickupDocker, Pickup> docked = AccessTools.FieldRefAccess<PickupDocker, Pickup>("pickup");
        static readonly AccessTools.FieldRef<PickupDocker, MethodSyncStruct<RequestDockArguments>> dockIt = AccessTools.FieldRefAccess<PickupDocker, MethodSyncStruct<RequestDockArguments>>("requestDock");
        static readonly Action<Interactor, INetworkInteractArgument> go = AccessTools.MethodDelegate<Action<Interactor, INetworkInteractArgument>>(AccessTools.Method(typeof(Interactor), "ReadStartArguments"));

        /// <summary>Listens to grabs. It only ever acts on a server.</summary>
        public static void Hook(HarmonyLib.Harmony h)
        {
            HarmonyMethod Mine(string n) => new HarmonyMethod(typeof(Guard), n);
            h.Patch(AccessTools.Method(typeof(Interactor), "SyncStart"), prefix: Mine(nameof(Start))); h.Patch(AccessTools.Method(typeof(Interactor), "SyncStartGrabPoint"), prefix: Mine(nameof(StartAt)));
            h.Patch(AccessTools.Method(typeof(PickupDocker), "Undock"), prefix: Mine(nameof(Undock))); h.Patch(AccessTools.Method(typeof(PickupDocker), "DockInto"), prefix: Mine(nameof(DockInto)));
        }

        static bool Judge => NetworkSceneManager.IsServer && !NetworkSceneManager.IsLocalTest;
        static bool Watching(Stream stream) => Judge && Sheath.Any && stream.IsReading;

        // these two do what the game's own do on a server, but ask before anybody else is told
        static bool Start(Interactor __instance, IPlayer __0, Stream __1, InteractArguments __2)
        {
            if (!Watching(__1)) return true; __2.Serialize(__0, __1);
            if (May(__instance, __0, __2.Target)) { start(__instance).SendToChunks(__2, new[] { __0 }); go(__instance, __2); } return false;
        }

        static bool StartAt(Interactor __instance, IPlayer __0, Stream __1, GrabPointArguments __2)
        {
            if (!Watching(__1)) return true; __2.Serialize(__1);
            if (May(__instance, __0, __2.Target)) { startAt(__instance).SendToChunks(__2, new[] { __0 }); go(__instance, __2); } return false;
        }

        static bool May(Interactor hand, IPlayer player, uint target)
        {
            var who = hand.Controller ? hand.Controller.PlayerController : null; if (who && !who.IsAlive) return false;
            if (!who || who.NetworkPlayer != player) { StreamAuthorityHelper.LogUnauthorizedMessage(player); return false; }
            var what = Named(target);
            if (!what || !Sheath.Refused(hand, what)) return true; Right(hand, what as Pickup); return false;
        }

        static Interactable Named(uint id) { var scene = NetworkSceneManager.Current; var entity = id == 0 || scene == null ? null : scene.GetEntity(id) as NetworkEntity; return entity ? entity.CommonInteractable : null; }

        // a game that took it says two things: that it left the sheath, and that a hand has it
        static bool Undock(PickupDocker __instance, Interactor __0) { if (!Judge || !__0) return true; var what = docked(__instance); if (!Sheath.Refused(__0, what)) return true; Right(__0, what); return false; }
        static bool DockInto(PickupDocker __instance, Interactor __0, ref PickupDock.AllowedResult __result) { if (!Judge || !__0 || !Sheath.Refused(__0, docked(__instance))) return true; __result = PickupDock.AllowedResult.FilterFail; return false; }

        /// <summary>Tells one player's game how it really is: the hand is empty, the weapon rests where it was, and whoever held it still does.</summary>
        static void Right(Interactor hand, Pickup what)
        {
            try
            {
                var who = hand.Controller.PlayerController; var player = who.NetworkPlayer; if (!what || player is null) return;
                end(hand)?.SendToPlayer(player, hand.Controller.Hand.MasterHand == null ? new InteractArguments(hand.Entity, what.Entity, Vector3.zero, Vector3.zero, true) : new InteractArguments(hand, what.Entity, true));
                var dock = what.Dock; if (dock) dockIt(docker(what))?.SendToPlayer(player, new RequestDockArguments(null, dock, true, dock.DockedPickup == what, true));
                else if (what.BestGrab != null) foreach (var i in what.Interactors) if (i && i != hand) startAt(i)?.SendToPlayer(player, new GrabPointArguments(what));
            }
            catch (Exception e) { MelonLogger.Warning("Sheaths: could not tell a player that a weapon is not theirs to take: " + e.Message); }
        }
    }
}
