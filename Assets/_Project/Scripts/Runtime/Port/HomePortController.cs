using SecondCatch.Solo;
using SecondCatch.UI;
using UnityEngine;

namespace SecondCatch.Application
{
    /// <summary>Port commands used by the scene UI and interactable objects.</summary>
    public sealed class HomePortController : MonoBehaviour
    {
        [SerializeField] private AudioSource _tradeAudio;
        [SerializeField] private AudioClip _sellSound;
        [SerializeField] private AudioClip _purchaseSound;
        [SerializeField] private AudioClip _musicPort;
        [SerializeField] private UnityEngine.Audio.AudioMixerGroup _musicGroup;
        private AudioSource _musicSource;

        private void Awake()
        {
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.clip = _musicPort;
            _musicSource.loop = true;
            _musicSource.playOnAwake = false;
            _musicSource.volume = 0f;
            if (_musicGroup != null) _musicSource.outputAudioMixerGroup = _musicGroup;
        }

        private void Update()
        {
            if (_musicSource == null) return;
            bool port = GameApplication.Instance != null && GameApplication.Instance.PortMode;
            _musicSource.volume = Mathf.MoveTowards(_musicSource.volume, port ? 0.22f : 0f, Time.unscaledDeltaTime * 0.2f);
            if (_musicSource.volume > 0f && !_musicSource.isPlaying && _musicSource.clip != null) _musicSource.Play();
            if (_musicSource.volume <= 0f && _musicSource.isPlaying) _musicSource.Stop();
        }

        public SoloGameSession Session
        {
            get
            {
                var app = GameApplication.Instance;
                return app != null && !app.IsLoading ? app.Session : null;
            }
        }

        public bool AcceptContract() => ConfirmTrade(Session?.AcceptContract() == true);
        public bool DeliverContract()
        {
            var session = Session;
            if (session?.DeliverContract() != true) return false;
            if (session.Contract.State != FishContractState.Closed) return ConfirmTrade(true, _sellSound);
            GameApplication.Instance.PlayVictoryMusic();
            return ConfirmTrade(true);
        }
        public void Depart() => GameApplication.Instance?.Depart();
        public void OpenMenu() => GameApplication.Instance?.OpenMenu();
        public bool Sell() => ConfirmTrade(Session?.Sell() == true, _sellSound);
        public bool SellFish(string fishId) => ConfirmTrade(Session?.SellFish(fishId) == true, _sellSound);
        public bool BuyUpgrade() => ConfirmUpgrade(Session?.BuySpeedUpgrade() == true);
        public bool BuyHullUpgrade() => ConfirmUpgrade(Session?.BuyHullUpgrade() == true);
        public bool BuyBarrel() => ConfirmUpgrade(Session?.BuyExtraBarrel() == true);
        public bool BuyShipTier() => ConfirmUpgrade(Session?.BuyShipTier() == true);
        public bool BuyHarpoonLine() => ConfirmUpgrade(Session?.BuyHarpoonLineUpgrade() == true);
        public bool BuyHarpoon() => ConfirmUpgrade(Session?.BuyHarpoon() == true);
        public bool BuySecondBarrel() => ConfirmUpgrade(Session?.BuySecondBarrel() == true);
        public void SelectHelmsman()
        {
            if (Session?.HasHelmsman == true) AssignHelmsman();
            else HireHelmsman();
        }

        public bool HireHelmsman() => ConfirmTrade(Session?.HireHelmsman() == true, _purchaseSound);
        public bool AssignHelmsman() => AssignCrew(SoloGameSession.HELMSMAN_ID, SoloGameSession.HELM_ID);
        public void SelectSailor()
        {
            if (Session?.HasSailor == true) AssignSailor();
            else HireSailor();
        }
        public bool HireSailor() => ConfirmTrade(Session?.HireSailor() == true, _purchaseSound);
        public bool AssignSailor() => AssignCrew(SoloGameSession.SAILOR_ID, SoloGameSession.BARREL_ID);
        public void SelectCrew(string crewId)
        {
            var member = CrewRoster.Member(crewId);
            if (Session == null || member == null) return;
            if (Session.IsHired(crewId)) AssignCrew(crewId, member.StationId);
            else HireCrew(crewId);
        }
        public bool HireCrew(string crewId) => ConfirmTrade(Session?.HireCrew(crewId) == true, _purchaseSound);
        public bool AssignCrew(string crewId, string stationId) => ConfirmTrade(Session?.AssignCrew(crewId, stationId) == true);
        public bool BuyWood() => ConfirmTrade(Session?.BuyWood() == true, _purchaseSound);

        private bool ConfirmUpgrade(bool completed)
        {
            if (!ConfirmTrade(completed)) return false;
            GameApplication.Instance.PlayUpgradeMusic();
            return true;
        }

        private bool ConfirmTrade(bool completed, AudioClip sound = null)
        {
            if (!completed) return false;
            GameApplication.Instance.SavePortState();
            if (_tradeAudio != null && sound != null) _tradeAudio.PlayOneShot(sound);
            return true;
        }
    }
}
