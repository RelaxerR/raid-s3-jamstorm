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

        public SoloGameSession Session
        {
            get
            {
                var app = GameApplication.Instance;
                return app != null && !app.IsLoading ? app.Session : null;
            }
        }

        public bool AcceptContract() => Session?.AcceptContract() == true;
        public bool DeliverContract() => ConfirmTrade(Session?.DeliverContract() == true, _sellSound);
        public void Depart() => GameApplication.Instance?.Depart();
        public void OpenMenu() => GameApplication.Instance?.OpenMenu();
        public bool Sell() => ConfirmTrade(Session?.Sell() == true, _sellSound);
        public bool SellFish(string fishId) => ConfirmTrade(Session?.SellFish(fishId) == true, _sellSound);
        public bool BuyUpgrade() => ConfirmTrade(Session?.BuySpeedUpgrade() == true, _purchaseSound);
        public bool BuyHullUpgrade() => ConfirmTrade(Session?.BuyHullUpgrade() == true, _purchaseSound);
        public bool BuyBarrel() => ConfirmTrade(Session?.BuyExtraBarrel() == true, _purchaseSound);
        public bool BuyShipTier() => ConfirmTrade(Session?.BuyShipTier() == true, _purchaseSound);
        public bool BuyHarpoonLine() => ConfirmTrade(Session?.BuyHarpoonLineUpgrade() == true, _purchaseSound);
        public bool BuyHarpoon() => ConfirmTrade(Session?.BuyHarpoon() == true, _purchaseSound);
        public bool BuySecondBarrel() => ConfirmTrade(Session?.BuySecondBarrel() == true, _purchaseSound);
        public void SelectHelmsman()
        {
            if (Session?.HasHelmsman == true) AssignHelmsman();
            else HireHelmsman();
        }

        public bool HireHelmsman() => ConfirmTrade(Session?.HireHelmsman() == true, _purchaseSound);
        public bool AssignHelmsman() => Session?.AssignHelmsman() == true;
        public void SelectSailor()
        {
            if (Session?.HasSailor == true) AssignSailor();
            else HireSailor();
        }
        public bool HireSailor() => ConfirmTrade(Session?.HireSailor() == true, _purchaseSound);
        public bool AssignSailor() => Session?.AssignSailor() == true;
        public void SelectCrew(string crewId)
        {
            var member = CrewRoster.Member(crewId);
            if (Session == null || member == null) return;
            if (Session.IsHired(crewId)) AssignCrew(crewId, member.StationId);
            else HireCrew(crewId);
        }
        public bool HireCrew(string crewId) => ConfirmTrade(Session?.HireCrew(crewId) == true, _purchaseSound);
        public bool AssignCrew(string crewId, string stationId) => Session?.AssignCrew(crewId, stationId) == true;
        public bool BuyWood() => ConfirmTrade(Session?.BuyWood() == true, _purchaseSound);

        private bool ConfirmTrade(bool completed, AudioClip sound)
        {
            if (completed && _tradeAudio != null && sound != null) _tradeAudio.PlayOneShot(sound);
            return completed;
        }
    }
}
