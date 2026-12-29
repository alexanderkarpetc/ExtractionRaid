using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Save
{
    /// <summary>
    /// Reads and writes the profile file. A save goes to a temporary file first and then
    /// takes the place of the current one, which is kept as the backup. An interrupted
    /// write therefore always leaves a complete save on disk. Unreadable files are set
    /// aside, never overwritten.
    /// </summary>
    public static class SaveManager
    {
        const string TempSuffix = ".tmp";
        const string BackupSuffix = ".bak";

        static string FilePath => GetProfilePath(Application.persistentDataPath, Application.isEditor);

        // Play Mode and the standalone game can share the same persistentDataPath.
        public static string GetProfilePath(string directory, bool isEditor) =>
            Path.Combine(directory, isEditor ? "save_editor.json" : "save.json");

        public static bool Save(SaveData data) => Save(data, FilePath);
        public static SaveData Load() => Load(FilePath);
        public static bool HasSave() => HasSave(FilePath);
        public static void Delete() => Delete(FilePath);

        /// <summary>Returns false if the save was not written; the previous one stays intact.</summary>
        public static bool Save(SaveData data, string path)
        {
            try
            {
                string temp = path + TempSuffix;
                WriteToDisk(temp, JsonUtility.ToJson(data, true));

                // A damaged current file must not replace a good backup.
                if (File.Exists(path) && !TryRead(path, out _))
                    SetAside(path);

                if (File.Exists(path))
                    File.Replace(temp, path, path + BackupSuffix, true);
                else
                    File.Move(temp, path);

                Debug.Log($"[SaveManager] Saved to {path}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] Save failed: {e.Message}");
                return false;
            }
        }

        /// <summary>Falls back to the backup. Null means there is no readable save.</summary>
        public static SaveData Load(string path)
        {
            if (TryLoad(path, out var data))
            {
                Debug.Log("[SaveManager] Save loaded.");
                return data;
            }

            if (TryLoad(path + BackupSuffix, out data))
            {
                Debug.LogWarning("[SaveManager] Current save is missing or damaged. Loaded the backup.");
                return data;
            }

            return null;
        }

        public static bool HasSave(string path) =>
            File.Exists(path) || File.Exists(path + BackupSuffix);

        public static void Delete(string path)
        {
            if (!HasSave(path)) return;

            // Backup first: if this stops halfway, the old profile must not come back from it.
            File.Delete(path + BackupSuffix);
            File.Delete(path + TempSuffix);
            File.Delete(path);
            Debug.Log("[SaveManager] Save deleted.");
        }

        static bool TryLoad(string path, out SaveData data)
        {
            data = null;
            if (!File.Exists(path)) return false;
            if (TryRead(path, out data)) return true;
            SetAside(path);
            return false;
        }

        static bool TryRead(string path, out SaveData data)
        {
            data = null;
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveManager] Cannot read {path}: {e.Message}");
            }
            return data != null;
        }

        static void SetAside(string path)
        {
            string target = $"{path}.damaged-{DateTime.Now:yyyyMMdd-HHmmss-fff}";
            try
            {
                File.Move(path, target);
                Debug.LogError($"[SaveManager] Save file is damaged. Kept as {target}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] Could not set aside {path}: {e.Message}");
            }
        }

        static void WriteToDisk(string path, string json)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(json);
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
    }
}
