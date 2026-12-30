using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace Township.Sheaths
{
    /// <summary>Everything about the sheaths that the mod carries inside itself: models, pictures, numbers and sounds.</summary>
    public class Pack
    {
        /// <summary>A kind of material that only sheaths have.</summary>
        public class Stuff { public string name, like; public int hash; public KeyValuePair<string, Vector4>[] colours; public byte[] picture; public float metallic, gloss; }
        /// <summary>How a worn sheath hangs from one kind of dock.</summary>
        public struct Hang { public string dock; public Vector3 position, euler; }
        /// <summary>One renderer of a piece.</summary>
        public struct Look { public string name; public int mesh; }
        /// <summary>One piece, made of one ingredient.</summary>
        public class Piece { public string name, stuff; public int hash, id; public Look[] looks; }
        /// <summary>Something it bumps into things with.</summary>
        public class Solid { public string name; public bool onDock, enabled, box, flag; public int layer, mesh; public Pose at; public Vector3 center, size; }
        /// <summary>A place to hold it by.</summary>
        public struct Grip { public Vector3 position, euler, linear; public int mode; }
        /// <summary>A step on the crafting deck.</summary>
        public class Step { public Pose at; public int mesh, level, hash; public string source; public float health, chisel; public Pose[] nails; }
        /// <summary>A blade that goes in: which, where it sits all the way in, and how deep that is.</summary>
        public class Fit { public uint prefab; public Vector3 position; public Quaternion rotation; public float depth; /* how far to the side of the middle the point is, where that matters */ public float tip; }
        /// <summary>One sheath.</summary>
        public class One
        {
            public string name, description, glyphName, recipeName; public uint prefab; public int item, glyph, recipe, far; public float weight, glyphScale, wornFree, open;
            public Hang worn; public Hang[] hangs; public byte[] glyphPicture; public Mesh[] meshes; public Piece[] pieces; public Solid[] solids; public Pose dock, snap, spawn; public Grip[] grips; public float[] lods;
            public SheathPath path; public SheathFeel feel; public Fit[] fits; public Step[] steps;
        }

        // the game's finished katana, and the blade that a katana is built from
        const uint Katana = 34994, ForgedKatana = 17174;

        /// <summary>The materials of its own.</summary>
        public Stuff[] stuffs;
        /// <summary>The sheaths.</summary>
        public One[] sheaths;
        /// <summary>The sounds; empty where nobody listens.</summary>
        public Clip[] sounds;

        /// <summary>Opens the file inside the mod.</summary>
        public static Pack Open(Stream file, bool heard)
        {
            var all = new MemoryStream(); using (var z = new GZipStream(file, CompressionMode.Decompress)) z.CopyTo(all); all.Position = 0; var p = new Pack();
            using (var r = new BinaryReader(all))
            {
                p.stuffs = Many(r, () =>
                {
                    var s = new Stuff { name = Text(r), hash = r.ReadInt32(), like = Text(r) }; s.colours = Many(r, () => { string k = Text(r); return new KeyValuePair<string, Vector4>(k, new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle())); });
                    s.picture = Bytes(r); s.metallic = r.ReadSingle(); s.gloss = r.ReadSingle(); return s;
                });
                p.sheaths = Many(r, () => Read(r));
                p.sounds = Many(r, () =>
                {
                    string n = Text(r); int channels = r.ReadInt32(), rate = r.ReadInt32(); var b = Bytes(r); if (!heard) return null; int n1 = b.Length / 2 / channels; var f = new float[n1]; for (int i = 0; i < n1; i++) { float x = 0; for (int c = 0; c < channels; c++) { int q = (i * channels + c) * 2; x += (short)(b[q] | b[q + 1] << 8) / 32768f; } f[i] = x / channels; }
                    return new Clip { name = n, data = f, rate = rate };
                });
                if (all.Position != all.Length) throw new InvalidDataException("the sheaths do not end where they should");
            }
            foreach (var s in p.sheaths)
            {
                // a katana from the forge is the same blade as the finished one, but its model lies a quarter turn round
                var whole = System.Array.Find(s.fits, f => f.prefab == Katana); if (whole == null || System.Array.Exists(s.fits, f => f.prefab == ForgedKatana)) continue;
                var all2 = new List<Fit>(s.fits) { new Fit { prefab = ForgedKatana, position = whole.position, rotation = whole.rotation * Quaternion.Euler(-90, 0, 0), depth = whole.depth } }; s.fits = all2.ToArray();
            }
            foreach (var s in p.sheaths) s.fits = TalesUntoldBlades.With(s.prefab, s.fits);
            if (!heard) p.sounds = new Clip[0]; return p;
        }

        static One Read(BinaryReader r)
        {
            var s = new One { name = Text(r), prefab = r.ReadUInt32(), description = Text(r), item = r.ReadInt32() }; r.ReadUInt32(); s.weight = r.ReadSingle();
            s.worn = new Hang { position = V(r), euler = V(r) }; s.hangs = Many(r, () => new Hang { dock = Text(r), position = V(r), euler = V(r) });
            s.glyphName = Text(r); s.glyph = r.ReadInt32(); s.glyphPicture = Bytes(r); s.glyphScale = r.ReadSingle();
            s.meshes = Many(r, () => Shape(r)); s.far = r.ReadInt32();
            s.pieces = Many(r, () => { var p = new Piece { name = Text(r), hash = r.ReadInt32(), id = r.ReadInt32(), stuff = Text(r) }; p.looks = Many(r, () => { var l = new Look { name = Text(r) }; Text(r); l.mesh = r.ReadInt32(); return l; }); return p; });
            s.solids = Many(r, () =>
            {
                var c = new Solid { name = Text(r), onDock = r.ReadByte() == 1, layer = r.ReadInt32(), at = P(r), enabled = r.ReadBoolean() }; c.box = r.ReadByte() == 0; c.flag = r.ReadBoolean();
                if (c.box) { c.center = V(r); c.size = V(r); } else c.mesh = r.ReadInt32(); return c;
            });
            s.dock = P(r); s.snap = P(r); s.grips = Many(r, () => new Grip { position = V(r), euler = V(r), linear = V(r), mode = r.ReadInt32() }); s.lods = new[] { r.ReadSingle(), r.ReadSingle() };
            s.path = new SheathPath { bend = r.ReadSingle() }; s.wornFree = r.ReadSingle(); s.open = r.ReadSingle();
            s.feel = new SheathFeel { entryAngle = r.ReadSingle(), entryRoll = r.ReadSingle(), entryMiss = r.ReadSingle(), entryDepth = r.ReadSingle(), lockPull = r.ReadSingle(), lockDepth = r.ReadSingle(), drag = r.ReadSingle(), follow = r.ReadSingle(), handSpeed = r.ReadSingle(), grip = r.ReadSingle(), rub = r.ReadSingle(), fallSpeed = r.ReadSingle(), eitherWay = r.ReadBoolean(), holdWhenLetGo = r.ReadBoolean() };
            s.fits = Many(r, () => new Fit { prefab = r.ReadUInt32(), position = V(r), rotation = Q(r), depth = r.ReadSingle() });
            s.recipeName = Text(r); s.recipe = r.ReadInt32(); s.spawn = P(r);
            s.steps = Many(r, () => { var t = new Step { at = P(r), mesh = r.ReadInt32(), level = r.ReadInt32(), hash = r.ReadInt32(), source = Text(r), health = r.ReadSingle(), chisel = r.ReadSingle() }; t.nails = Many(r, () => P(r)); return t; });
            return s;
        }

        static T[] Many<T>(BinaryReader r, System.Func<T> one) { var a = new T[r.ReadInt32()]; for (int i = 0; i < a.Length; i++) a[i] = one(); return a; }
        static string Text(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
        static byte[] Bytes(BinaryReader r) => r.ReadBytes(r.ReadInt32());
        static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static Quaternion Q(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static Pose P(BinaryReader r) { var v = V(r); return new Pose(v, Q(r)); }

        static Mesh Shape(BinaryReader r)
        {
            var m = new Mesh { name = Text(r), hideFlags = HideFlags.HideAndDontSave }; int n = r.ReadInt32(); bool tangents = r.ReadBoolean(), colours = r.ReadBoolean(); Vector4 Four() => new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var v = new Vector3[n]; for (int i = 0; i < n; i++) v[i] = V(r); m.vertices = v; var o = new Vector3[n]; for (int i = 0; i < n; i++) o[i] = V(r); m.normals = o;
            if (tangents) { var t = new Vector4[n]; for (int i = 0; i < n; i++) t[i] = Four(); m.tangents = t; }
            if (colours) { var c = new Color[n]; for (int i = 0; i < n; i++) c[i] = Four(); m.colors = c; }
            var u = new Vector2[n]; for (int i = 0; i < n; i++) u[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); m.uv = u; var x = new int[r.ReadInt32()]; for (int i = 0; i < x.Length; i++) x[i] = r.ReadUInt16(); m.triangles = x; m.RecalculateBounds(); return m;
        }
    }
}
