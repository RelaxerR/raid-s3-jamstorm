using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    public sealed class PortContractPanel : MonoBehaviour
    {
        [SerializeField] private Text _terms;
        [SerializeField] private Button _action;
        [SerializeField] private Text _actionLabel;
        private HomePortController _port;

        private void Awake()
        {
            _action.onClick.AddListener(UseContract);
            var rect = (RectTransform)transform;
            PortTradePanel.UnifyWindow(rect);
            PortTradePanel.SetBox((RectTransform)rect.Find("ContractTitle"), 0f, 254f, 660f, 60f);
            PortTradePanel.SetBox((RectTransform)rect.Find("HarborMasterPortrait"), 0f, 139f, 120f, 120f);
            PortTradePanel.SetBox(_terms.rectTransform, 0f, -42f, 652f, 202f);
            PortTradePanel.SetLabel(_terms, 30);
            _terms.alignment = TextAnchor.MiddleCenter;
            PortTradePanel.PlaceButton(_action, -151f, -255f, 290f, 64f, 26);
        }

        internal void AddCloseButton(Button template, UnityEngine.Events.UnityAction closePanel)
        {
            var close = Instantiate(template, transform);
            close.name = "CloseContract";
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(closePanel);
            PortTradePanel.PlaceButton(close, 151f, -255f, 250f, 64f, 26);
            close.GetComponentInChildren<Text>(true).text = "Закрыть";
            close.gameObject.SetActive(true);
        }

        private void UseContract()
        {
            var session = _port != null ? _port.Session : null;
            if (session == null) return;
            if (session.Contract.State == FishContractState.Available)
                _port.AcceptContract();
            else
                _port.DeliverContract();
            Refresh(_port);
        }

        public void Refresh(HomePortController port)
        {
            _port = port;
            var session = port != null ? port.Session : null;
            _action.interactable = session != null && (session.CanAcceptContract || session.CanDeliverContract);
            _action.image.color = _action.interactable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.7f);
            if (session == null) return;

            var contract = session.Contract;
            _terms.text = $"{contract.DisplayName} рыба · {contract.TargetCount} шт. · награда {contract.Reward} монет";
            switch (session.Contract.State)
            {
                case FishContractState.Available:
                    _actionLabel.text = "Принять контракт";
                    break;
                case FishContractState.Active:
                    _terms.text += contract.Kind == ContractKind.Unique
                        ? $"\nТуша на палубе: {session.ContractProgress}/{contract.TargetCount}"
                        : $"\nДоставлено в бочках: {session.ContractProgress}/{contract.TargetCount}";
                    _actionLabel.text = "Сдать улов";
                    break;
                case FishContractState.Closed:
                    _actionLabel.text = "Контракт закрыт";
                    break;
            }
            _terms.text += "\nКонтракты открывают найм экипажа и покупки верфи.";
        }
    }
}
