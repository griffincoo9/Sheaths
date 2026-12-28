using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>
    /// The way a blade travels inside a sheath, in the sheath's own space: the mouth is at the origin, the way in is down (-Y),
    /// and a curved sheath bends towards +X.
    /// </summary>
        public struct SheathPath
    {
        /// <summary>How far the way in bends, in degrees for each metre. 0 is straight.</summary>
        public float bend;

        /// <summary>The place and turn of a point this deep, in metres from the mouth.</summary>
        public Pose At(float depth)
        {
            if (Mathf.Abs(bend) < 0.01f) return new Pose(new Vector3(0, -depth, 0), Quaternion.identity);
            float angle = bend * depth, r = Mathf.Rad2Deg / bend, a = angle * Mathf.Deg2Rad;
            return new Pose(new Vector3(r * (1 - Mathf.Cos(a)), -r * Mathf.Sin(a), 0), Quaternion.Euler(0, 0, angle));
        }

        /// <summary>Where a weapon is when its tip is this deep, given where it sits when it is all the way in.</summary>
        public Pose Weapon(Pose seated, float full, float depth) => Mul(Mul(At(depth), Inverse(At(full))), seated);

        /// <summary>One pose inside another.</summary>
        public static Pose Mul(Pose a, Pose b) => new Pose(a.position + a.rotation * b.position, a.rotation * b.rotation);

        /// <summary>The pose that undoes this one.</summary>
        public static Pose Inverse(Pose p) { var q = Quaternion.Inverse(p.rotation); return new Pose(q * -p.position, q); }
    }

    /// <summary>How a sheath feels. The same ideas as the mod this follows, plus the lock.</summary>
        public class SheathFeel
    {
        /// <summary>The most the blade may point away from the sheath to go in, in degrees.</summary>
        public float entryAngle = 25;
        /// <summary>The most the edge may be turned away from the sheath's own flat side, in degrees.</summary>
        public float entryRoll = 35;
        /// <summary>How far the tip may miss the middle of the mouth, in metres.</summary>
        public float entryMiss = 0.035f;
        /// <summary>The deepest the tip may be when it is first caught, in metres.</summary>
        public float entryDepth = 0.08f;
        /// <summary>The blade fits turned half round too.</summary>
        public bool eitherWay = true;
        /// <summary>How far you must pull to free a locked blade, in metres.</summary>
        public float lockPull = 0.06f;
        /// <summary>The last part, where the blade clicks home, in metres.</summary>
        public float lockDepth = 0.012f;
        /// <summary>How far the hand moves before the blade does, in metres.</summary>
        public float drag = 0.004f;
        /// <summary>How quickly the blade follows the hand. Higher is looser.</summary>
        public float follow = 28;
        /// <summary>The fastest the blade slides by hand, in metres a second.</summary>
        public float handSpeed = 7;
        /// <summary>The pull of gravity a half-drawn blade can stand before it slides, in metres a second squared.</summary>
        public float grip = 3.5f;
        /// <summary>How much of gravity's pull is lost while it slides by itself.</summary>
        public float rub = 2.5f;
        /// <summary>The fastest it slides by itself, in metres a second.</summary>
        public float fallSpeed = 2.5f;
        /// <summary>A blade that is let go of half-drawn stays put, however the sheath is held.</summary>
        public bool holdWhenLetGo;
    }

    /// <summary>How deep the blade is, and whether it is locked. Knows nothing of the scene, so it can be tested alone.</summary>
    public class SheathSlide
    {
        /// <summary>What happened in a step.</summary>
        public enum Change { None, Locked, Unlocked, Out }

        /// <summary>How deep the tip is, in metres.</summary>
        public float Depth { get; private set; }
        /// <summary>How fast it goes in, in metres a second. Coming out is negative.</summary>
        public float Speed { get; private set; }
        /// <summary>Whether it is clicked home.</summary>
        public bool Locked { get; private set; }
        /// <summary>How deep it can go.</summary>
        public float Full { get; private set; }
        /// <summary>Where the hand was along the blade when it took hold: a pull counts from there.</summary>
        public float Slack => slack;
        float slack; bool helped;

        /// <summary>Starts with the tip this deep.</summary>
        public void Begin(float depth, float full, bool locked) { Full = full; Depth = locked ? full : Mathf.Clamp(depth, 0, full); Locked = locked; Speed = 0; slack = 0; helped = false; }

        /// <summary>A hand took hold this far from where it would naturally hold: that much is not a pull.</summary>
        public void Grabbed(float hand) => slack = Mathf.Clamp(hand, -0.15f, 0.15f);

        /// <summary>A step with a hand on the weapon. <paramref name="hand"/> is how far in the hand is from where the weapon is held.</summary>
        public Change Hand(float hand, float dt, SheathFeel feel)
        {
            if (Locked)
            {
                // pushing on a locked blade does nothing, and easing off again is not a pull; a hand that took hold too far in settles back unnoticed
                if (slack > 0) slack = Mathf.MoveTowards(slack, Mathf.Clamp(hand, 0, slack), 0.5f * dt);
                if (helped && slack < 0) slack = Mathf.Min(0, hand > slack ? hand : Mathf.MoveTowards(slack, hand, 0.15f * dt)); // it ran ahead of the hand: a pull counts from where the hand settles
                if (slack - hand < feel.lockPull) { Speed = 0; return Change.None; }
                Locked = false; Move(hand - slack, dt, feel); return Depth <= 0 ? Change.Out : Change.Unlocked;
            }
            slack = Mathf.MoveTowards(slack, 0, 0.6f * dt); return Move(hand - slack, dt, feel);
        }

        /// <summary>A step in which the sheath draws the blade home by itself, whatever the hand on it does.</summary>
        public Change Home(float hand, float dt, SheathFeel feel) { helped = true; slack = hand; Speed = Mathf.MoveTowards(Speed, SheathSlot.Speed, 14 * dt); return Travel(dt, feel); }

        Change Move(float want, float dt, SheathFeel feel)
        {
            float past = Mathf.Max(0, Mathf.Abs(want) - feel.drag) * Mathf.Sign(want);
            Speed = Mathf.Clamp(past * Mathf.Min(feel.follow, 1 / dt), -feel.handSpeed, feel.handSpeed); return Travel(dt, feel);
        }

        /// <summary>A step with no hand on it. <paramref name="pull"/> is how hard gravity draws the blade in; negative draws it out.</summary>
        public Change Loose(float pull, float dt, SheathFeel feel)
        {
            if (Locked || feel.holdWhenLetGo) { Speed = 0; return Change.None; }
            if (Mathf.Abs(Speed) < 0.05f && Mathf.Abs(pull) <= feel.grip) { Speed = 0; return Change.None; }
            float way = Mathf.Abs(Speed) < 0.05f ? Mathf.Sign(pull) : Mathf.Sign(Speed), next = Speed + (pull - way * feel.rub) * dt;
            if (Mathf.Abs(Speed) >= 0.05f && next * Speed < 0) next = 0;
            Speed = Mathf.Clamp(next, -feel.fallSpeed, feel.fallSpeed); return Travel(dt, feel);
        }

        /// <summary>A step towards where somebody else's game says it is.</summary>
        public void Told(float depth, bool locked, float dt)
        {
            depth = locked ? Full : Mathf.Clamp(depth, 0, Full); float next = Mathf.MoveTowards(Depth, depth, Mathf.Max(1.2f, Mathf.Abs(depth - Depth) * 14) * dt);
            Speed = Mathf.Clamp((next - Depth) / dt, -7, 7); Depth = next; Locked = locked && next >= Full - .0005f; if (Locked) Speed = 0;
        }

        Change Travel(float dt, SheathFeel feel)
        {
            Depth += Speed * dt;
            if (Speed > 0 && Depth >= Full - feel.lockDepth) { Depth = Full; Speed = 0; Locked = true; return Change.Locked; }
            if (Speed < 0 && Depth <= 0) { Depth = 0; return Change.Out; }
            return Change.None;
        }
    }
}
