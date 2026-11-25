using System.IO;
using UnityEngine;

namespace Redline.Game
{
    /// <summary>
    /// The game's name, and the one-time move of saves from the folder of its old name ("Redline"). Unity keeps saves
    /// in <c>%USERPROFILE%/AppData/LocalLow/&lt;company&gt;/&lt;product name&gt;</c>, so renaming the product would
    /// otherwise start every player from an empty save (settings, upgrades, story unlocks).
    /// </summary>
    public static class GameTitle
    {
        /// <summary>Name as shown in menus and credits.</summary>
        public const string Display = "X: REQUIEM FOR AN ANGEL";

        /// <summary>Product folder name the game used before it was renamed.</summary>
        public const string OldProductFolder = "Redline";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void MigrateSaves()
        {
            try
            {
                string now = Application.persistentDataPath;
                string parent = Path.GetDirectoryName(now);
                if (string.IsNullOrEmpty(parent)) return;
                CopyMissingFiles(Path.Combine(parent, OldProductFolder), now);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameTitle] Could not carry over old saves: {e.Message}");
            }
        }

        /// <summary>
        /// Copies every top-level file of <paramref name="from"/> into <paramref name="to"/> that is not there yet. The old
        /// folder is left as it is (a backup). Returns how many files were copied.
        /// </summary>
        public static int CopyMissingFiles(string from, string to)
        {
            if (!Directory.Exists(from) || Path.GetFullPath(from) == Path.GetFullPath(to)) return 0;
            Directory.CreateDirectory(to);
            int copied = 0;
            foreach (var file in Directory.GetFiles(from))
            {
                string dest = Path.Combine(to, Path.GetFileName(file));
                if (File.Exists(dest)) continue;
                File.Copy(file, dest);
                copied++;
            }
            return copied;
        }
    }
}
