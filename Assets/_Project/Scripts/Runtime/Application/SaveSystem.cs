using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

[assembly: InternalsVisibleTo("PlayModeTests")]
[assembly: InternalsVisibleTo("Tests")]

namespace SecondCatch.Solo
{
    [Serializable]
    public sealed class CrewReservation
    {
        public string id;
        public bool assigned;
        public long expiresAtUtc;
    }

    [Serializable]
    public sealed class SessionSave
    {
        public const int CurrentVersion = 3;

        // v1 added the ten-stage contract chain. v2 stored port reservations. v3 stores paid crew with absolute UTC expiry.
        public int saveVersion;
        public int voyageLayoutSeed;
        public CrewReservation[] portCrew;
        public long coins;
        public int wood, netFish, speedLevel, hullLevel, shipTier, uniqueFish, crimsonFins;
        public bool extraBarrel, lineUpgraded, harpoonOwned, secondBarrel;
        public int lineLevel, scales;
        public string b0id, b1id, bxid;
        public int b0, b1, bx;
        public int contractStage, contractProgress, contractState, contractsDelivered;
        public bool hasHelmsman, helmsmanAssigned, hasSailor, sailorAssigned;
    }
}

namespace SecondCatch.Application
{
    public enum SaveStatus { Missing, Ready, Corrupt, Unsupported, Unreadable }

    /// <summary>Персистентность сессии (Продолжить между запусками) и флаг обучения.</summary>
    public static class SaveSystem
    {
        // PlayMode tests supply their own profile so New Game and tutorial flags cannot touch a player's data.
        private static string _testProfileDirectory;

        internal static void BeginTestProfile()
        {
            string profile = Path.Combine(Path.GetTempPath(), "second-catch-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            _testProfileDirectory = profile;
        }

        internal static void EndTestProfile()
        {
            string profile = _testProfileDirectory;
            _testProfileDirectory = null;
            if (profile != null) Directory.Delete(profile, recursive: true);
        }

        internal static string SavePath => Path.Combine(
            _testProfileDirectory ?? UnityEngine.Application.persistentDataPath, "session.json");
        private static string TestTutorialFlagPath => Path.Combine(_testProfileDirectory, "tutorial.done");
        public static bool HasSave => TryLoad(out _) != SaveStatus.Missing;

        public static bool TutorialDone
        {
            get => _testProfileDirectory != null
                ? File.Exists(TestTutorialFlagPath)
                : PlayerPrefs.GetInt("tutorial.done", 0) == 1;
            set
            {
                if (_testProfileDirectory != null)
                {
                    if (value) File.WriteAllText(TestTutorialFlagPath, "");
                    else File.Delete(TestTutorialFlagPath);
                    return;
                }

                PlayerPrefs.SetInt("tutorial.done", value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static void Save(Solo.SoloGameSession session)
        {
            if (session == null) return;
            try
            {
                string path = SavePath;
                SaveStatus status = TryLoad(out _);
                if (status != SaveStatus.Missing && status != SaveStatus.Ready) return;
                string pending = path + ".tmp";
                File.WriteAllText(pending, JsonUtility.ToJson(session.ToSave()));
                if (status == SaveStatus.Ready) File.Replace(pending, path, path + ".bak");
                else File.Move(pending, path);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static Solo.SessionSave Load() => TryLoad(out var save) == SaveStatus.Ready ? save : null;
        public static SaveStatus TryLoad(out Solo.SessionSave save) => Read(SavePath, out save);
        public static bool HasRecoveryCopy => Read(SavePath + ".bak", out _) == SaveStatus.Ready;

        private static SaveStatus Read(string path, out Solo.SessionSave save)
        {
            save = null;
            try
            {
                string json = File.ReadAllText(path);
                JObject fields = JObject.Parse(json, new JsonLoadSettings
                    { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                JToken version = fields["saveVersion"];
                if (version != null)
                {
                    if (version.Type != JTokenType.Integer) return SaveStatus.Corrupt;
                    if ((decimal)version < 0 || (decimal)version > Solo.SessionSave.CurrentVersion)
                        return SaveStatus.Unsupported;
                }

                // Version zero did not have a header. Require at least one actual campaign field.
                bool recognized = false;
                foreach (var field in typeof(Solo.SessionSave).GetFields(System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.Instance))
                {
                    if (!fields.TryGetValue(field.Name, out var value) || field.Name == "saveVersion") continue;
                    recognized = true;
                    if (!ValidField(field.FieldType, value)) return SaveStatus.Corrupt;
                }
                if (!recognized) return SaveStatus.Corrupt;
                save = Deserialize(json);
                return save != null ? SaveStatus.Ready : SaveStatus.Corrupt;
            }
            catch (FileNotFoundException) { return SaveStatus.Missing; }
            catch (DirectoryNotFoundException) { return SaveStatus.Missing; }
            catch (IOException) { return SaveStatus.Unreadable; }
            catch (UnauthorizedAccessException) { return SaveStatus.Unreadable; }
            catch (JsonException) { return SaveStatus.Corrupt; }
            catch (ArgumentException) { return SaveStatus.Corrupt; }
            catch (OverflowException) { return SaveStatus.Corrupt; }
        }

        private static bool ValidField(Type type, JToken value)
        {
            if (type == typeof(string)) return value.Type == JTokenType.String || value.Type == JTokenType.Null;
            if (type == typeof(bool)) return value.Type == JTokenType.Boolean;
            if (type == typeof(int) || type == typeof(long))
            {
                if (value.Type != JTokenType.Integer) return false;
                decimal number = (decimal)value;
                return type == typeof(int) ? number >= int.MinValue && number <= int.MaxValue
                    : number >= long.MinValue && number <= long.MaxValue;
            }
            if (value.Type == JTokenType.Null) return true;
            if (!(value is JArray crew)) return false;
            foreach (var entry in crew)
            {
                if (entry.Type == JTokenType.Null) continue; // Older crew arrays can contain empty slots.
                if (!(entry is JObject reservation)) return false;
                foreach (var field in typeof(Solo.CrewReservation).GetFields())
                    if (reservation.TryGetValue(field.Name, out var token) && !ValidField(field.FieldType, token))
                        return false;
            }
            return true;
        }

        // Move the damaged bytes aside atomically; keep a different archive on every attempt.
        private static string ArchivePath() => SavePath + "." + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")
            + "-" + Guid.NewGuid().ToString("N") + ".original";

        public static bool TryRecover()
        {
            if (TryLoad(out _) != SaveStatus.Corrupt || !HasRecoveryCopy) return false;
            try
            {
                File.Replace(SavePath + ".bak", SavePath, ArchivePath());
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static bool PrepareNewGame()
        {
            SaveStatus status = TryLoad(out _);
            if (status == SaveStatus.Unreadable) return false;
            string backup = SavePath + ".bak";
            string archivedBackup = null;
            try
            {
                // Detach the old campaign's recovery point without destroying its only good copy.
                if (File.Exists(backup))
                {
                    archivedBackup = ArchivePath() + ".bak";
                    File.Move(backup, archivedBackup);
                }
                if (status == SaveStatus.Corrupt || status == SaveStatus.Unsupported)
                    File.Move(SavePath, ArchivePath());
                else if (status == SaveStatus.Ready) File.Delete(SavePath);
                archivedBackup = null;
                return true;
            }
            catch (DirectoryNotFoundException) { return status == SaveStatus.Missing; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            finally
            {
                if (archivedBackup != null && File.Exists(archivedBackup))
                {
                    try { File.Move(archivedBackup, backup); }
                    catch (IOException) { /* The recovery bytes remain in archivedBackup. */ }
                    catch (UnauthorizedAccessException) { /* The recovery bytes remain in archivedBackup. */ }
                }
            }
        }

        internal static Solo.SessionSave Deserialize(string json)
        {
            var save = JsonUtility.FromJson<Solo.SessionSave>(json);
            if (save != null && save.lineUpgraded && !save.harpoonOwned)
            {
                // Old saves recorded the purchased line only. An explicit ownership flag takes precedence.
                save.harpoonOwned = true;
                JsonUtility.FromJsonOverwrite(json, save);
            }
            return save;
        }

    }
}
