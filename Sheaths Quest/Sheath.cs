using System.Collections.Generic;
using Il2CppAlta.Inventory;
using Il2CppAlta.Networking;
using Il2CppAlta.Utilities;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>
    /// A sheath you slide a blade into by hand. The tip has to find the mouth; from there the blade only goes in and out, drags a little,
    /// and clicks home at the bottom. While it slides, the sheath leads and the hand on the weapon only decides how deep it is.
    /// Clicked home and let go of, it rests in an ordinary dock, which is what saves it and lets it be worn with the sheath.
    /// The game of whoever holds the weapon leads, as it has the real hands; it tells the server, and the server tells everybody else.
    /// Only the server puts a weapon to rest, so all agree on where it is.
    /// </summary>
    public class Sheath
    {
        readonly SheathHost host; readonly Transform transform; readonly GameObject gameObject;
        /// <summary>The game only knows the host; everything that happens is here.</summary>
        public Sheath(SheathHost on) { host = on; transform = on.transform; gameObject = on.gameObject; }
        string name => gameObject.name;

        PickupDock dock; Pack.One it; float wornFree, open; SheathPath path; SheathFeel feel;

        /// <summary>The weapon that is sliding or resting in it.</summary>
        public Pickup Blade => blade ? blade : dock ? dock.DockedPickup : null;
        /// <summary>Whether a weapon is part of the way in, or in but still in someone's hand.</summary>
        public bool IsSliding => blade;
        /// <summary>How deep the weapon is, and whether it is locked.</summary>
        public SheathSlide Slide { get; } = new SheathSlide();
        /// <summary>How far in the hand last was from where it holds the weapon, in metres.</summary>
        public float LastHand { get; private set; }
        /// <summary>The dock a weapon rests in.</summary>
        public PickupDock Dock => dock;
        /// <summary>The blades it takes.</summary>
        public Pack.Fit[] Fits => it.fits;
        /// <summary>The way in.</summary>
        public SheathPath Path => path;
        /// <summary>How it feels.</summary>
        public SheathFeel Feel => feel;
        /// <summary>The sheath's own pickup.</summary>
        public Pickup Pickup => pickup ? pickup : pickup = host.GetComponent<Pickup>();

        const float BlendTime = 0.09f, Tick = 0.009f;
        Pickup pickup, blade, coming, leaving; Pose seat, blend; Pack.Fit fit; float blendLeft, fastest, ticked, comingDepth, leftAt; bool docking, wasHeld, flipped, passing; Pose turned = Pose.identity;
        Pickup spent; Vector3 cameFrom; PickupDock hung; bool helping, homing, byHand; float furthest, blendTime = BlendTime; // the help it gives in a slot
        readonly List<Collider> edges = new List<Collider>(); readonly SheathSound sound = new SheathSound(); readonly SheathHeft heft = new SheathHeft();
        static readonly List<Interactor> hands = new List<Interactor>();

        Pickup follower; PlayerController boss; float bossAt, toldAt, sentAt, askedAt, toldDepth, saidDepth; bool toldLocked, home; float askedFrom;
        // a server without a player only keeps the places right: nothing is hung under anything else, so nothing is lost if one of them goes
        static bool Apart => NetworkSceneManager.IsServer && !PlayerController.Current;

        /// <summary>Gets ready.</summary>
        public void Awake()
        {
            var net = host.GetComponent<NetworkPrefab>(); if (!net || !Register.Known.TryGetValue(net.Hash, out it)) { host.enabled = false; return; } byHand = net.Hash == SheathSlot.Long;
            dock = host.GetComponentInChildren<PickupDock>(true); path = it.path; feel = it.feel; wornFree = it.wornFree; open = it.open; if (!dock) return;
            dock.add_ItemUndocked(taken = (System.Action<Interactor, Pickup, PickupDock>)TakenHold); dock.add_ItemDocked(landed = (System.Action<Interactor, Pickup, PickupDock>)Landed); all.Add(this);
        }

        /// <summary>Lets go.</summary>
        public void OnDestroy() { all.Remove(this); sound.Hush(); if (dock && taken != null) dock.remove_ItemUndocked(taken); if (dock && landed != null) dock.remove_ItemDocked(landed); }

        /// <summary>Whose sheath this is just now: whoever wears it, also in a bag they wear, or else holds it. Null if it lies about or hangs on a rack.</summary>
        public PlayerController Owner
        {
            get
            {
                var it = Pickup;
                for (int i = 0; it && i < 6; i++) // a sheath in a bag in a slot
                {
                    var d = it.Dock; if (!d) return Holder(it); if (d.IsOwnedByPlayer) return d.PlayerController; it = d.GetComponentInParent<Pickup>();
                }
                return null;
            }
        }

        static readonly List<Sheath> all = new List<Sheath>();

        /// <summary>Listens to the game asking whether a hand may take something.</summary>
        public static void Guard(HarmonyLib.Harmony h) => h.Patch(HarmonyLib.AccessTools.Method(typeof(Interactable), nameof(Interactable.AssessInteraction)), postfix: new HarmonyLib.HarmonyMethod(typeof(Sheath), nameof(Assessed)));
        static void Assessed(Interactable __instance, Interactor __0, ref bool __result)
        {
            if (!__result) return; try { foreach (var s in all) if (s.Refuses(__0, __instance)) { __result = false; return; } } catch (System.Exception) { } // one that is just going away
        }

        /// <summary>Whether this hand may not take this: a weapon in a sheath that somebody else wears or holds.</summary>
        public bool Refuses(Interactor hand, Interactable what)
        {
            if (!dock || !hand || !(what.Pointer == dock.Pointer || blade && what.Pointer == blade.Pointer)) return false;
            foreach (var i in what.Interactors) if (i && i.Pointer == hand.Pointer) return false; // one who is still putting a blade in may take it back
            var owner = Owner; var who = hand.Controller ? hand.Controller.PlayerController : null; return owner && who && who.Pointer != owner.Pointer;
        }

        PickupDockInteractionHandler taken, landed; Pickup resting; Pose restAt; bool restKnown; float nextLook;

        // the game has just put a weapon to rest at its own angle, which is sideways here: turned right at once, before anybody sees it
        void Landed(Interactor _, Pickup what, PickupDock __)
        {
            if (!what || what.transform.parent != dock.SnapPoint) return; Pose at; if (what == blade) at = seat; else { if (FitOf(what, out at) == null) return; if (flipped) at = SheathPath.Mul(at, turned); }
            what.transform.localPosition = at.position; what.transform.localRotation = at.rotation;
        }

        // the game puts a docked weapon where its own list says, which knows nothing of sheaths: this puts it where it belongs.
        // Somebody who joins gets the handle before the blade that is on it, so it looks again until the blade is there
        void Rest()
        {
            var what = dock.DockedPickup; if (!what || what == blade) { resting = null; return; }
            if (what != resting) { resting = what; restKnown = false; nextLook = 0; }
            if (!restKnown) { if (Time.time < nextLook) return; nextLook = Time.time + 0.25f; if (FitOf(what, out restAt) == null) return; restKnown = true; }
            var at = flipped ? SheathPath.Mul(restAt, turned) : restAt; var t = what.transform; if (t.parent != dock.SnapPoint) return;
            if ((t.localPosition - at.position).sqrMagnitude > 1e-8f || Quaternion.Angle(t.localRotation, at.rotation) > 0.05f) { t.localPosition = at.position; t.localRotation = at.rotation; }
        }

        /// <summary>How this weapon fits, and where it sits all the way in, or null if it does not go in at all.</summary>
        public Pack.Fit FitOf(Pickup weapon, out Pose seated)
        {
            seated = Pose.identity; if (!weapon) return null;
            foreach (var part in weapon.GetComponentsInChildren<NetworkPrefab>(true))
                foreach (var f in it.fits)
                {
                    if (f.prefab != part.Hash) continue;
                    var root = weapon.transform; var local = new Pose(root.InverseTransformPoint(part.transform.position), Quaternion.Inverse(root.rotation) * part.transform.rotation);
                    seated = SheathPath.Mul(new Pose(f.position, f.rotation), SheathPath.Inverse(local)); return f;
                }
            return null;
        }

        // ---------------------------------------------------------------- going in and coming out

        void TakenHold(Interactor interactor, Pickup what, PickupDock _)
        {
            bool over = flipped; flipped = false;
            if (docking || blade || !what || !interactor) return; // taken out by something other than a hand: just let it go
            var f = FitOf(what, out var at); if (f == null) return;
            if (over) { at = SheathPath.Mul(at, turned); flipped = true; }
            Begin(what, f, at, f.depth, true, false); boss = interactor.Controller ? interactor.Controller.PlayerController : null; bossAt = toldAt = Time.time; toldDepth = f.depth; toldLocked = true; Send(Act.Slide, true);
        }

        void Begin(Pickup what, Pack.Fit how, Pose seated, float depth, bool locked, bool held)
        {
            blade = what; fit = how; seat = seated; home = false; follower = null; askedAt = askedFrom = 0; saidDepth = depth; wasHeld = held; coming = null; blendLeft = 0; helping = homing = false; blendTime = BlendTime; Slide.Begin(depth, how.depth, locked); ticked = Slide.Depth;
            blade.IsDockingBlocked = true;
            edges.Clear();
            foreach (var c in blade.Colliders)
            {
                if (!c || !c.enabled || c.isTrigger) continue;
                // what lies inside the sheath must not cut or knock; the handle stays, to be held by
                var inside = seat.position + seat.rotation * blade.transform.InverseTransformPoint(Middle(c));
                if (inside.y < open - 0.03f) { edges.Add(c); c.enabled = false; } // the open half of a sheath counts as inside too
            }
            Ignore(blade, true);
        }

        // from the shape itself: its bounds are only as fresh as the last physics step
        static Vector3 Middle(Collider c)
        {
            var at = c.TryCast<BoxCollider>() is BoxCollider b ? b.center : c.TryCast<SphereCollider>() is SphereCollider s ? s.center : c.TryCast<CapsuleCollider>() is CapsuleCollider u ? u.center : c.TryCast<MeshCollider>() is MeshCollider m && m.sharedMesh ? m.sharedMesh.bounds.center : c.transform.InverseTransformPoint(c.bounds.center);
            return c.transform.TransformPoint(at);
        }

        void Ignore(Pickup what, bool ignore)
        {
            if (!what) return;
            foreach (var a in Pickup.Colliders) { if (!a || !a.enabled || !a.gameObject.activeInHierarchy) continue; foreach (var b in what.Colliders) if (b && b.enabled && b.gameObject.activeInHierarchy) Physics.IgnoreCollision(a, b, ignore); }
        }

        void Release()
        {
            var b = blade; blade = null; fit = null; flipped = false; follower = null; home = false;
            Lead(Pickup); Free(Pickup); if (!b) { edges.Clear(); return; }
            foreach (var c in edges) if (c) c.enabled = true; edges.Clear();
            Lead(b); Free(b); b.IsDockingBlocked = false; leaving = spent = b; leftAt = Time.time; Ignore(b, true);
            if (!b.IsInteractedWith) b.Rigidbody.velocity = Body.velocity + transform.TransformDirection(Vector3.up) * Mathf.Abs(Slide.Speed);
        }

        Rigidbody Body => Pickup.Rigidbody;

        // while one follows the other the server must not send its place to anybody, nor should anybody look for it
        const PositionSyncBlocker Mine = (PositionSyncBlocker)2;
        static void Hold(Pickup what) { if (NetworkSceneManager.IsServer && what.Entity && what.Entity.Prefab) what.Entity.Prefab.LockPositionSync(Mine); if (what.NetworkRigidbody) what.NetworkRigidbody.SetActive(false); }
        static void Free(Pickup what) { if (!what) return; if (NetworkSceneManager.IsServer && what.Entity && what.Entity.Prefab) what.Entity.Prefab.UnlockPositionSync(Mine); if (!what.Dock && !what.IsInteractedWith && what.NetworkRigidbody) what.NetworkRigidbody.SetActive(true); }

        // back to being moved by the game: in its hand's folder if it is held, free if not
        static void Lead(Pickup what)
        {
            if (!what || what.Dock) return;
            Transform home = what.OverrideParent; foreach (var i in what.Interactors) if (i) home = i.Folder;
            if (!Apart && what.transform.parent != home) what.transform.SetParent(home, true);
            if (what.Rigidbody.isKinematic) what.Rigidbody.isKinematic = false;
            foreach (var j in what.JointManager.Joints) if (j.Value && j.Value.TryCast<VelocityJoint>() is VelocityJoint v && !v.enabled) v.enabled = true;
        }

        // carried along by the other one: its hand no longer moves it
        static void Follow(Pickup what, Transform leader)
        {
            foreach (var j in what.JointManager.Joints) if (j.Value && j.Value.TryCast<VelocityJoint>() is VelocityJoint v && v.enabled) v.enabled = false;
            if (!what.Rigidbody.isKinematic) { what.Rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete; what.Rigidbody.isKinematic = true; }
            if (!Apart && what.transform.parent != leader) what.transform.SetParent(leader, true); Hold(what);
        }

        // ---------------------------------------------------------------- each step

        bool Worn => Pickup.Dock;
        // in a slot, or in a hand for the long sword; not while it is shrunk away inside a bag
        bool Helps => (Worn || InHand) && transform.lossyScale.y > 0.8f;
        // the long sword is hard to aim at arm's length, so its sheath helps in a hand too
        bool InHand => byHand && Pickup.IsInteractedWith;

        // beside a bag it leans, once the game has put it there
        void Hang()
        {
            var d = Pickup.Dock; if (!d) { hung = null; return; } if (!SheathSlot.Leans(d, Pickup.Item, open, Fits[0].depth, out var at)) return;
            if (transform.parent != d.SnapPoint) return; bool fresh = hung != d; hung = d;
            var t = transform; if ((t.localPosition - at.position).sqrMagnitude < 1e-8f && Quaternion.Angle(t.localRotation, at.rotation) < 0.05f) return;
            float k = fresh ? 0 : 1 - Mathf.Exp(-14 * Time.deltaTime); if ((t.localPosition - at.position).sqrMagnitude < 1e-6f && Quaternion.Angle(t.localRotation, at.rotation) < 0.3f) k = 1;
            t.localPosition = Vector3.Lerp(t.localPosition, at.position, k); t.localRotation = Quaternion.Slerp(t.localRotation, at.rotation, k);
        }

        /// <summary>One step.</summary>
        public void FixedUpdate()
        {
            if (!dock || !Pickup) return; heft.Feel(Pickup, Blade);
            if (!blade)
            {
                if (!Apart) sound.Slide(gameObject, 0, 1, Time.fixedDeltaTime);
                if (blade is object) { blade = null; Release(); } // it was destroyed while inside
                Part(); if (!dock.HasDockedPickup) Watch(); return;
            }
            if (blade.Dock) { Settled(); return; }
            bool held = blade.IsInteractedWith, sheathHeld = Pickup.IsInteractedWith || Worn; float dt = Time.fixedDeltaTime;
            var who = Holder(blade); if (!who) who = Holder(Pickup); if (!who) who = Wearer; if (who) { if (who != boss && who.IsLocalPlayer) wasHeld = false; boss = who; bossAt = Time.time; }
            float depth = Slide.Depth; SheathSlide.Change change;
            if (!who || !who.IsLocalPlayer) { Followed(who, held, dt); return; }
            if (helping && !Worn && !InHand) helping = homing = false; // the sheath was let go of
            if (held && sheathHeld)
            {
                float hand = LastHand = Hand(); if (!wasHeld) Slide.Grabbed(hand);
                bool back = false;
                if (helping)
                {
                    float reach = Slide.Depth + hand; furthest = Mathf.Max(furthest, reach); back = reach < furthest - SheathSlot.Back;
                    if (back || Slide.Locked) helping = homing = false; else if (Slide.Full - Slide.Depth < SheathSlot.Rest && Slide.Speed > 0.02f) homing = true;
                }
                change = homing ? Slide.Home(hand, dt, feel) : Slide.Hand(hand, dt, feel); wasHeld = true;
            }
            else
            {
                // only the one that is not in a hand slides under its own weight
                var into = transform.TransformDirection(path.At(Slide.Depth).rotation * Vector3.down);
                change = Slide.Loose(Vector3.Dot(Physics.gravity, into) * (held ? -1 : 1), dt, feel); wasHeld = false;
            }
            if (Worn && held && Slide.Speed < 0 && Slide.Depth < wornFree) change = SheathSlide.Change.Out;
            if (helping && held && change == SheathSlide.Change.Out) change = SheathSlide.Change.None; // an unsteady hand is not a pull
            Feelings(change, Slide.Depth - depth);
            if (change == SheathSlide.Change.Out) { Send(Act.Out, true); Place(); Release(); return; }
            toldAt = Time.time; toldDepth = Slide.Depth; toldLocked = Slide.Locked; Send(Act.Slide, change != SheathSlide.Change.None);
            if (Slide.Locked && !held) { Seat(); return; } askedFrom = 0;
            if (blendLeft > 0) blendLeft -= dt;
            Place(); Ignore(blade, true);
        }

        /// <summary>After everything has moved.</summary>
        public void LateUpdate() { if (!dock || !Pickup) return; Hang(); if (blade && blade.Dock) Settled(); if (dock.HasDockedPickup) Rest(); else resting = null; if (blade && !blade.Dock && !Apart) Place(); }

        static PlayerController Holder(Pickup of) { foreach (var i in of.Interactors) if (i && i.Controller && i.Controller.PlayerController) return i.Controller.PlayerController; return null; }
        PlayerController Wearer => Pickup.Dock && Pickup.Dock.IsOwnedByPlayer ? Pickup.Dock.PlayerController : null;

        // somebody else leads, or nobody does
        void Followed(PlayerController who, bool held, float dt)
        {
            bool judge = NetworkSceneManager.IsServer; float quiet = Time.time - toldAt; var was = Slide.Locked; float before = Slide.Depth;
            if (judge && !who && Time.time - bossAt > .25f && !home)
            {
                // both were let go of: it slides home, or drops out if it was barely in
                if (toldLocked || Slide.Depth > Slide.Full * .3f) { home = true; toldDepth = Slide.Full; toldLocked = true; toldAt = Time.time; Tell(Act.Home); } else { Tell(Act.Out); Place(); Release(); return; }
            }
            if (quiet > (judge && home ? 6 : 3)) { if (judge) Tell(Act.Out); Place(); Release(); return; }
            Slide.Told(toldDepth, toldLocked, dt); if (blendLeft > 0) blendLeft -= dt;
            Feelings(Slide.Locked && !was ? SheathSlide.Change.Locked : was && !Slide.Locked ? SheathSlide.Change.Unlocked : SheathSlide.Change.None, Slide.Depth - before);
            if (judge && home && !held && Slide.Locked) { Seat(); return; }
            Place(); Ignore(blade, true);
        }

        // ---------------------------------------------------------------- what is told to the others

        /// <summary>What a message about a blade says: how deep it is, that it is out, or that it was let go of all the way in.</summary>
        public enum Act : byte { Slide = 1, Out, Home }

        byte[] News(Act what) => Net.Pack(w => { w.Write((byte)what); w.Write(Pickup.Entity.Identifier); w.Write(blade.Entity.Identifier); w.Write((byte)((flipped ? 1 : 0) | (Slide.Locked ? 2 : 0))); w.Write(Slide.Depth); });

        // from the one who leads: often while it moves, now and then while it does not
        void Send(Act what, bool now)
        {
            if (!boss || !boss.IsLocalPlayer || !blade) return; float since = Time.time - sentAt; if (!now && since < (Mathf.Abs(Slide.Depth - saidDepth) > .003f ? .06f : .5f)) return;
            sentAt = Time.time; saidDepth = Slide.Depth; if (!NetworkSceneManager.IsServer) Net.Tell(Sheaths.Say.Blade, News(what));
        }

        void Tell(Act what) { } // only a server has others to tell

        /// <summary>Somebody else's game, or the server, says how deep a blade is. On the server <paramref name="from"/> is who says so. Returns whether that is so.</summary>
        public bool Told(Act what, Pickup weapon, bool over, bool locked, float depth, PlayerController from)
        {
            if (!dock || !weapon || weapon == Pickup) return false; bool judge = NetworkSceneManager.IsServer;
            if (blade && blade != weapon) return false; if (blade && !judge && boss && boss.IsLocalPlayer && Time.time - bossAt < .1f) { if (what == Act.Out && Time.time - sentAt > 1) Release(); return false; }
            if (weapon.Dock) return false; var f = FitOf(weapon, out var at); if (f == null) return false; var holds = Holder(weapon);
            if (judge)
            {
                // only whoever has hold of the weapon or the sheath may say so, or had until just now
                bool may = blade ? holds ? holds == from : boss == from && Time.time - bossAt < 3 || Holder(Pickup) == from || Wearer == from : holds == from || !holds && what == Act.Home && weapon.LastPlayerInteractor == from && (Holder(Pickup) == from || Wearer == from); if (!may || (weapon.transform.position - transform.position).sqrMagnitude > 9) return false;
            }
            if (what == Act.Out) { if (!blade) return true; Slide.Told(0, false, .02f); Place(); Release(); return true; }
            if (dock.HasDockedPickup) return false;
            if (!blade)
            {
                if (leaving == weapon && Time.time - leftAt < .15f) return false; Half(f, at); bool wasOver = flipped = over; if (over) at = SheathPath.Mul(at, turned);
                var now = Now(weapon); leaving = null; Begin(weapon, f, at, depth, locked, true); flipped = wasOver; boss = from ? from : holds; bossAt = Time.time; Ease(now); if (depth < .1f) Say("Tip", .35f);
            }
            else if (over != flipped) { Half(f, at); flipped = over; seat = over ? SheathPath.Mul(at, turned) : at; }
            toldAt = Time.time; toldDepth = Mathf.Clamp(depth, 0, f.depth); toldLocked = locked; if (what == Act.Home) { home = true; toldLocked = true; toldDepth = f.depth; } else if (holds) home = false; return true;
        }

        // the same place, turned half round the blade's own length
        void Half(Pack.Fit f, Pose at) { var tip = SheathPath.Mul(SheathPath.Inverse(at), path.At(f.depth)); turned = SheathPath.Mul(SheathPath.Mul(tip, new Pose(Vector3.zero, Quaternion.Euler(0, 180, 0))), SheathPath.Inverse(tip)); }
        Pose Now(Pickup what) => new Pose(transform.InverseTransformPoint(what.transform.position), Quaternion.Inverse(transform.rotation) * what.transform.rotation);
        void Ease(Pose now) { var want = path.Weapon(seat, Slide.Full, Slide.Depth); blend = new Pose(now.position - want.position, now.rotation); blendLeft = blendTime; }

        // how far in the hands are from where they hold the weapon, measured along the way it travels
        float Hand()
        {
            float sum = 0; int n = 0; const float step = 0.002f;
            foreach (var j in blade.JointManager.Joints)
            {
                if (!j.Key || !j.Key.InteractionPoint || !j.Value || !(j.Value.TryCast<VelocityJoint>() is VelocityJoint v) || !v.Joint) continue;
                Vector3 grip = v.Joint.connectedAnchor, hand = transform.InverseTransformPoint(j.Key.InteractionPoint.position);
                Pose here = path.Weapon(seat, Slide.Full, Slide.Depth), next = path.Weapon(seat, Slide.Full, Slide.Depth + step);
                Vector3 at = here.position + here.rotation * grip, way = (next.position + next.rotation * grip - at) / step;
                sum += Vector3.Dot(hand - at, way) / Mathf.Max(way.sqrMagnitude, 0.01f); n++;
            }
            return n == 0 ? 0 : sum / n;
        }

        void Place()
        {
            var at = path.Weapon(seat, Slide.Full, Slide.Depth);
            if (blendLeft > 0) { float k = Mathf.SmoothStep(0, 1, blendLeft / blendTime); at = new Pose(at.position + blend.position * k, Quaternion.Slerp(at.rotation, blend.rotation, k)); }
            bool weaponLeads = blade.IsInteractedWith && !Pickup.IsInteractedWith && !Worn; var goes = weaponLeads ? Pickup : blade; var leads = weaponLeads ? blade : Pickup;
            if (follower != goes) { Lead(leads); if (follower) Free(leads); follower = goes; } else if (leads.Rigidbody.isKinematic && !leads.Dock) Lead(leads);
            Follow(goes, leads.transform); if (weaponLeads) at = SheathPath.Inverse(at);
            if (Apart) goes.transform.SetPositionAndRotation(leads.transform.TransformPoint(at.position), leads.transform.rotation * at.rotation); else { goes.transform.localPosition = at.position; goes.transform.localRotation = at.rotation; }
        }

        void Seat()
        {
            var b = blade;
            if (!NetworkSceneManager.IsServer) { if (askedFrom == 0) askedFrom = Time.time; if (Time.time - askedFrom > 4) { Send(Act.Out, true); Release(); return; } if (Time.time - askedAt > .4f) { askedAt = Time.time; Send(Act.Home, true); } toldAt = Time.time; Place(); return; } // the server puts it to rest, for everybody
            if (follower == Pickup) Lead(Pickup);
            foreach (var c in edges) if (c) c.enabled = true; edges.Clear(); // the dock switches off what is on, and only that comes back on
            b.IsDockingBlocked = false; docking = true;
            try { if (b.DockInto(null, dock, 1, true) != PickupDock.AllowedResult.Ok) MelonLoader.MelonLogger.Warning($"Sheaths: {b.name} would not rest in {name}"); }
            finally { docking = false; }
            if (b.Dock == dock) Settled(); else { b.IsDockingBlocked = true; Place(); }
        }

        // resting in the dock: the game looks after it now
        void Settled()
        {
            var b = blade; blade = null; follower = null; home = false; b.IsDockingBlocked = false; Free(b); Free(Pickup);
            foreach (var c in edges) if (c) c.enabled = true; edges.Clear(); if (b.Dock) Docker(b).UpdateColliders(); // the dock switches off what is on, and only that comes back on
        }

        static PickupDocker Docker(Pickup of) => of.docker;

        // after it leaves, let it knock against the sheath again once it is clear of it
        void Part()
        {
            if (!leaving) return;
            if (Time.time - leftAt < 0.3f || (Time.time - leftAt < 2 && Vector3.Distance(leaving.transform.position, transform.position) < 0.15f)) return;
            Ignore(leaving, false); leaving = null;
        }

        // ---------------------------------------------------------------- finding the mouth

        static Pickup Held(Interactor h) { var what = h.InteractingWith; return what ? what.TryCast<Pickup>() : null; }

        void Watch()
        {
            if (!Pickup.IsInteractedWith && !Worn) { coming = null; return; }
            var player = PlayerController.Current; if (!player) return;
            hands.Clear(); if (player.LeftController) hands.Add(player.LeftController.Interactor); if (player.RightController) hands.Add(player.RightController.Interactor);
            Pickup near = null;
            foreach (var h in hands)
            {
                var what = h ? Held(h) : null; if (!what || what == Pickup || what.Dock || what.IsCraftedChild) continue;
                if ((what.transform.position - transform.position).sqrMagnitude > 9) continue;
                var f = FitOf(what, out var at); if (f == null) continue;
                near = what; if (TryEnter(what, f, at)) return;
            }
            if (!near) coming = null;
        }

        /// <summary>Where the tip of a blade is, as seen from the mouth: how deep, how far off the middle, and how far it is turned away.</summary>
        public void Aim(Pickup weapon, Pack.Fit how, Pose seated, out float depth, out float miss, out float angle, out float roll)
        {
            var now = new Pose(transform.InverseTransformPoint(weapon.transform.position), Quaternion.Inverse(transform.rotation) * weapon.transform.rotation);
            var tipIn = SheathPath.Mul(SheathPath.Inverse(seated), path.At(how.depth)); var tip = SheathPath.Mul(now, tipIn);
            depth = -tip.position.y; var there = path.At(Mathf.Max(0, depth)); var off = Quaternion.Inverse(there.rotation) * (tip.position - there.position); off.y = 0; miss = off.magnitude;
            if (how.tip != 0) { off = Quaternion.Inverse(there.rotation) * (tip.position + tip.rotation * new Vector3(how.tip, 0, 0) - there.position); off.y = 0; miss = Mathf.Min(miss, off.magnitude); } // the point itself in the middle of the mouth will do
            angle = Vector3.Angle(tip.rotation * Vector3.down, there.rotation * Vector3.down);
            roll = Vector3.SignedAngle(there.rotation * Vector3.right, Vector3.ProjectOnPlane(tip.rotation * Vector3.right, there.rotation * Vector3.down), there.rotation * Vector3.down);
        }

        bool TryEnter(Pickup what, Pack.Fit f, Pose at)
        {
            Aim(what, f, at, out float depth, out float miss, out float angle, out float roll);
            bool over = feel.eitherWay && Mathf.Abs(roll) > 90; if (over) roll = Mathf.DeltaAngle(180, roll);
            bool help = Helps; var tipAt = new Vector3(miss, depth, 0); float quick = coming == what ? (tipAt - cameFrom).magnitude / Time.fixedDeltaTime : float.MaxValue; cameFrom = tipAt;
            if (spent == what) { if (Time.time - leftAt > 0.4f && (depth < -0.3f || miss > 0.3f)) spent = null; else help = false; } // just drawn: do not take it back
            help = help && angle < SheathSlot.Angle && miss < SheathSlot.Miss && depth > -SheathSlot.Above && depth < SheathSlot.Below && quick < SheathSlot.Quick;
            bool lined = angle < feel.entryAngle && Mathf.Abs(roll) < feel.entryRoll;
            float was = coming == what ? comingDepth : float.MaxValue; coming = what; comingDepth = depth;
            if (what == leaving && Time.time - leftAt < 0.15f) return false;
            // a blade that is lined up may pass the rim; any other knocks against the sheath
            bool pass = what != leaving && lined && depth > -0.2f - open && depth < feel.entryDepth && miss < feel.entryMiss * 1.6f;
            if (pass != passing || pass) { Ignore(what, pass); passing = pass; }
            if (!help && (!lined || miss > feel.entryMiss || depth < 0 || depth > feel.entryDepth || was > 0.01f)) return false;
            Half(f, at); flipped = over; if (over) at = SheathPath.Mul(at, turned); var now = Now(what);
            leaving = null; Begin(what, f, at, help ? Mathf.Max(depth, 0.02f) : depth, false, !help); if (help) { helping = true; furthest = float.MinValue; blendTime = 0.2f; } boss = PlayerController.Current; bossAt = Time.time; Ease(now); Send(Act.Slide, true);
            Buzz(0.35f, 0.03f); Say("Tip", 0.35f); Place(); return true;
        }

        // ---------------------------------------------------------------- what it feels and sounds like

        void Feelings(SheathSlide.Change change, float moved)
        {
            float speed = Mathf.Abs(Slide.Speed); fastest = Mathf.Max(speed, Mathf.MoveTowards(fastest, 0, Time.fixedDeltaTime * 12)); // the click home comes a moment after the push
            if (change == SheathSlide.Change.Out) Say("Draw", Mathf.Lerp(0.4f, 1, fastest / 2));
            if (change == SheathSlide.Change.Locked) { Buzz(0.9f, 0.06f); Say("Home", Mathf.Lerp(0.45f, 0.85f, fastest / 2.2f)); }
            else if (change == SheathSlide.Change.Unlocked) { Buzz(0.7f, 0.04f); Say("Free", 0.5f); }
            else if (Mathf.Abs(Slide.Depth - ticked) > Tick) { ticked = Slide.Depth; Buzz(Mathf.Lerp(0.12f, 0.3f, speed / 2), 0.012f); }
            if (!Apart) sound.Slide(gameObject, speed, Slide.Full, Time.fixedDeltaTime);
        }

        void Say(string what, float loud) { if (!Apart) SheathSound.Play(what, transform.position, loud, SheathSound.Size(Slide.Full)); }

        void Buzz(float strength, float time)
        {
            foreach (var p in new[] { Pickup, blade }) if (p) foreach (var i in p.Interactors) if (i && i.IsLocal && i.Controller) i.Controller.TriggerHaptic(strength, time);
        }
    }

    /// <summary>What the game sees on a sheath: it passes the game's calls on.</summary>
    public class SheathHost : MonoBehaviour
    {
        /// <summary>For the game.</summary>
        public SheathHost(System.IntPtr at) : base(at) { }
        Sheath it; SheathCharms charms;
        /// <summary>The sheath itself.</summary>
        [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] public Sheath It => it;
        void Awake() { it = new Sheath(this); it.Awake(); charms = SheathCharms.On(this, it); }
        void OnDestroy() { it?.OnDestroy(); it = null; charms?.Off(); charms = null; }
        void FixedUpdate() { it?.FixedUpdate(); charms?.Step(); }
        void LateUpdate() { it?.LateUpdate(); charms?.Tick(); }
    }
}
