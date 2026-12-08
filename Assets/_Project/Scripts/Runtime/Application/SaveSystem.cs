using System;
using System.IO;
using UnityEngine;

namespace SecondCatch.Solo
{
    [Serializable]
    public sealed class SessionSave
    {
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
    /// <summary>Персистентность сессии (Продолжить между запусками) и флаг обучения.</summary>
    public static class SaveSystem
    {
        private static string SavePath => Path.Combine(UnityEngine.Application.persistentDataPath, "session.json");
        public static bool HasSave => File.Exists(SavePath);

        public static bool TutorialDone
        {
            get => PlayerPrefs.GetInt("tutorial.done", 0) == 1;
            set { PlayerPrefs.SetInt("tutorial.done", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void Save(Solo.SoloGameSession session)
        {
            if (session == null) return;
            try { File.WriteAllText(SavePath, JsonUtility.ToJson(session.ToSave())); }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static Solo.SessionSave Load()
        {
            try { return HasSave ? JsonUtility.FromJson<Solo.SessionSave>(File.ReadAllText(SavePath)) : null; }
            catch (Exception e) { Debug.LogException(e); return null; }
        }

        public static void Delete()
        {
            try { if (HasSave) File.Delete(SavePath); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
