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
        private Image _fishIcon;

        private void Awake() => _action.onClick.AddListener(UseContract);

        internal void AddCloseButton(Button template, UnityEngine.Events.UnityAction closePanel)
        {
            var close = Instantiate(template, transform);
            close.name = "CloseContract";
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(closePanel);
            var actionRect = (RectTransform)_action.transform;
            actionRect.anchoredPosition = new Vector2(-114f, actionRect.anchoredPosition.y);
            ((RectTransform)close.transform).anchoredPosition = new Vector2(114f, actionRect.anchoredPosition.y);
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
            if (_fishIcon == null)
                _fishIcon = UiSprites.CreateFishIcon((RectTransform)transform, new Vector2(0.5f, 0.5f), new Vector2(-89f, 57f), 34f);
            _fishIcon.sprite = UiSprites.FishIcon(contract.FishId);
            _fishIcon.enabled = contract.State != FishContractState.Closed;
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
