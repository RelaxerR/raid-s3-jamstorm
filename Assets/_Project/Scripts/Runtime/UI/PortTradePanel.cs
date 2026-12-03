using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    [DisallowMultipleComponent]
    public sealed class PortTradePanel : MonoBehaviour
    {
        [SerializeField] private HomePortController _port;
        [SerializeField] private GameObject _tradeBody;
        [SerializeField] private PortContractPanel _contract;
        [SerializeField] private Text _cargo;
        [SerializeField] private Text _coins;
        [SerializeField] private Text _wood;
        [SerializeField] private Text _buyWoodLabel;
        [SerializeField] private Text _buyUpgradeLabel;
        [SerializeField] private Text _speedUpgrade;
        [SerializeField] private Button _open;
        [SerializeField] private Button _close;
        [SerializeField] private Button _sellFish;
        [SerializeField] private Button _sellAmber;
        [SerializeField] private Button _sellUnique;
        [SerializeField] private Button _sellAll;
        [SerializeField] private Button _buyUpgrade;
        [SerializeField] private Button _buyWood;
        [SerializeField] private Button _depart;
        [SerializeField] private Button _menu;

        private SoloGameSession _renderedSession;
        private long _renderedRevision = long.MinValue;
        public bool IsBodyOpen => _tradeBody != null && _tradeBody.activeSelf;
        public bool IsContractOpen => _contract != null && _contract.gameObject.activeSelf;
        public bool IsAnyServiceOpen => IsBodyOpen || IsContractOpen;
        private Button _buyBarrel;
        private Button _buyHarpoonLine;
        private Text _buyBarrelLabel;
        private Text _buyHarpoonLineLabel;

        private void Awake()
        {
            _open.onClick.AddListener(Open);
            _close.onClick.AddListener(Close);
            _sellFish.onClick.AddListener(() => SellFish(FishCargo.AzureFish));
            _sellAmber.onClick.AddListener(() => SellFish(FishCargo.AmberFish));
            _sellUnique.onClick.AddListener(() => SellFish(SoloGameSession.UNIQUE_FISH_ID));
            _sellAll.onClick.AddListener(SellAll);
            _buyUpgrade.onClick.AddListener(BuyUpgrade);
            _buyWood.onClick.AddListener(BuyWood);
            _depart.onClick.AddListener(Depart);
            _menu.onClick.AddListener(OpenMenu);
            EnsureExtraPurchaseRow();
            Close();
        }

        // Ряд покупок бочки и лески достраивается из шаблона BuyWood, чтобы не пересобирать префаб вручную.
        private void EnsureExtraPurchaseRow()
        {
            var body = (RectTransform)_tradeBody.transform;
            body.sizeDelta += new Vector2(0f, 45f);
            body.anchoredPosition -= new Vector2(0f, 22.5f);
            ((RectTransform)_close.transform).anchoredPosition -= new Vector2(0f, 45f);

            (_buyBarrel, _buyBarrelLabel) = ClonePurchaseButton("BuyBarrel", new Vector2(-118f, -167f), 232f);
            (_buyHarpoonLine, _buyHarpoonLineLabel) = ClonePurchaseButton("BuyHarpoonLine", new Vector2(118f, -167f), 224f);
            _buyBarrel.onClick.AddListener(() => { _port?.BuyBarrel(); Refresh(); });
            _buyHarpoonLine.onClick.AddListener(() => { _port?.BuyHarpoonLine(); Refresh(); });
        }

        private (Button button, Text label) ClonePurchaseButton(string name, Vector2 position, float width)
        {
            var copy = Instantiate(_buyWood.gameObject, _buyWood.transform.parent);
            copy.name = name;
            var rect = (RectTransform)copy.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            var button = copy.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            return (button, copy.GetComponentInChildren<Text>());
        }

        private void OnEnable() => Refresh();
        private void LateUpdate() => Refresh();

        public void Open()
        {
            if (_port == null || _port.Session == null) return;
            _contract.gameObject.SetActive(false);
            _tradeBody.SetActive(true);
            _open.gameObject.SetActive(false);
            Refresh();
        }

        public void Close()
        {
            _tradeBody.SetActive(false);
            _contract.gameObject.SetActive(!_hubMode);
            _open.gameObject.SetActive(!_hubMode);
        }

        private bool _hubMode;

        /// <summary>Режим 3D-хаба: навигацию задают здания острова, 2D-кнопки скрыты, тело лавки центрируется.</summary>
        public void SetHubMode(bool hub)
        {
            if (hub && !_hubMode) _contract.AddCloseButton(_close, Close);
            _hubMode = hub;
            _open.gameObject.SetActive(!hub);
            _depart.gameObject.SetActive(!hub);
            _menu.gameObject.SetActive(!hub);
            if (hub)
            {
                _contract.gameObject.SetActive(false);
                var body = (RectTransform)_tradeBody.transform;
                body.anchoredPosition = new Vector2(0f, 10f);
            }
        }

        public void ShowContract() => _contract.gameObject.SetActive(true);

        private void SellFish(string fishId)
        {
            _port?.SellFish(fishId);
            Refresh();
        }

        private void SellAll()
        {
            _port?.Sell();
            Refresh();
        }

        private void BuyUpgrade()
        {
            _port?.BuyUpgrade();
            Refresh();
        }

        private void BuyWood()
        {
            _port?.BuyWood();
            Refresh();
        }

        private void Depart()
        {
            _port?.Depart();
            Refresh();
        }

        private void OpenMenu()
        {
            _port?.OpenMenu();
            Refresh();
        }

        private static void SetAvailable(Button button, bool available)
        {
            button.interactable = available;
            button.image.color = available ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.7f);
        }

        private void Refresh()
        {
            var session = _port != null ? _port.Session : null;
            long revision = session?.Revision ?? -1;
            if (ReferenceEquals(session, _renderedSession) && revision == _renderedRevision) return;
            _renderedSession = session;
            _renderedRevision = revision;

            _contract.Refresh(_port);
            bool ready = session?.InPort == true;
            SetAvailable(_open, ready);
            SetAvailable(_depart, ready);
            SetAvailable(_menu, ready);
            SetAvailable(_sellAll, session?.CanSell == true);
            SetAvailable(_sellFish, session?.CanSellFish(FishCargo.AzureFish) == true);
            SetAvailable(_sellAmber, session?.CanSellFish(FishCargo.AmberFish) == true);
            SetAvailable(_sellUnique, session?.CanSellFish(SoloGameSession.UNIQUE_FISH_ID) == true);
            SetAvailable(_buyUpgrade, session?.CanBuySpeedUpgrade == true);
            SetAvailable(_buyWood, session?.CanBuyWood == true);
            SetAvailable(_buyBarrel, session?.CanBuyExtraBarrel == true);
            SetAvailable(_buyHarpoonLine, session?.CanBuyHarpoonLineUpgrade == true);
            if (!ready) return;

            string barrels = $"1: {FutureGameplayIndicators.DescribeBarrel(session.Cargo.First)}     2: {FutureGameplayIndicators.DescribeBarrel(session.Cargo.Second)}";
            if (session.Cargo.HasExtraBarrel) barrels += $"     3: {FutureGameplayIndicators.DescribeBarrel(session.Cargo.Extra)}";
            _cargo.text = $"Улов {session.Cargo.Count}/{session.Cargo.Capacity} · лазурная {SoloGameSession.AZURE_FISH_PRICE} · янтарная {SoloGameSession.AMBER_FISH_PRICE} монет\n"
                + barrels + "\n"
                + $"Багряная рыба {session.UniqueFishCount}/{session.UniqueFishCapacity} · {SoloGameSession.UNIQUE_FISH_PRICE} монет + плавник";
            _coins.text = $"Монеты: {session.Coins}";
            _wood.text = $"Древесина: {session.Wood} · Плавники: {session.CrimsonFins}";
            _buyWoodLabel.text = $"Купить древесину · {session.WoodPrice} монет";
            _speedUpgrade.text = $"Скорость {session.Boat.SpeedLevel}/{BoatState.MaxSpeedLevel} · тяга ×{session.Boat.SpeedMultiplier:0.00}";
            _buyUpgradeLabel.text = session.Boat.SpeedLevel < BoatState.MaxSpeedLevel
                ? $"Купить · {SoloGameSession.SpeedUpgradePrices[session.Boat.SpeedLevel]} монет"
                : "Куплено";
            _buyBarrelLabel.text = session.Cargo.HasExtraBarrel
                ? "Бочка куплена"
                : $"Купить бочку · {SoloGameSession.EXTRA_BARREL_PRICE} монет";
            _buyHarpoonLineLabel.text = session.HarpoonLineUpgraded
                ? "Леска удлинена"
                : $"Леска +5 м · {SoloGameSession.HARPOON_LINE_FIN_COST} плавник";
        }
    }
}
