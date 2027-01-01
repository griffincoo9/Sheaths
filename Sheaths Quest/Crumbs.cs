using System;
using System.IO;
using MelonLoader;

namespace Township.Sheaths
{
    /// <summary>
    /// Writes down each step of making the sheaths before it is taken. When something goes wrong deep inside the game it stops at once,
    /// and nothing in a mod can catch that; so the next start finds the last step here, says so, and leaves the sheaths out.
    /// </summary>
    public static class Crumbs
    {
        const string Version = "1.1.14"; static string path;
        /// <summary>The file it is written in. It is only there while the sheaths are being made, or after that went wrong.</summary>
        public static string Path => path ??= System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "Sheaths.step.txt");

        /// <summary>The next step.</summary>
        public static void At(string step) { try { File.WriteAllText(Path, Version + "\n" + step); } catch (Exception) { } MelonLogger.Msg("Sheaths: making " + step); }

        /// <summary>All went well.</summary>
        public static void Done() { try { File.Delete(Path); } catch (Exception) { } }

        /// <summary>Whether this same version stopped half way the last time, and where. Another version may try again.</summary>
        public static bool Died(out string where)
        {
            where = null; try { if (!File.Exists(Path)) return false; var l = File.ReadAllLines(Path); if (l.Length < 2 || l[0] != Version) { File.Delete(Path); return false; } where = l[1]; return true; } catch (Exception) { return false; }
        }
    }
}
