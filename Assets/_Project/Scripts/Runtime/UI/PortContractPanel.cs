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
            // Окно контрактов — в центр экрана и общий масштаб порта −33% (ГД 2026-12-10).
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = new Vector3(0.67f, 0.67f, 1f);
        }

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
