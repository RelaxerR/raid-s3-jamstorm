using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Портовая карточка первого матроса, доступная также для хаба.</summary>
    public sealed class PortCrewPanel : MonoBehaviour
    {
        [SerializeField] private Button _action;
        [SerializeField] private Text _label;
        private HomePortController _port;
        private SoloGameSession _renderedSession;
        private long _renderedRevision = long.MinValue;

        private void Awake()
        {
            _port = GetComponentInParent<HomePortController>();
            _action.onClick.AddListener(Select);
        }

        private void OnEnable() => Refresh();
        private void LateUpdate() => Refresh();

        private void Select()
        {
            _port?.SelectHelmsman();
            Refresh();
        }

        private void Refresh()
        {
            var session = _port != null ? _port.Session : null;
            long revision = session?.Revision ?? -1;
            if (_renderedSession == session && revision == _renderedRevision) return;
            _renderedSession = session;
            _renderedRevision = revision;
            _action.interactable = session != null && (session.CanHireHelmsman || session.CanAssignHelmsman);
            _action.image.color = _action.interactable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.7f);
            if (session?.HasHelmsman == true)
                _label.text = session.HelmsmanAssigned ? "Иван на руле" : "Назначить на руль";
            else if (session != null && !session.IsUnlocked(CrewRoster.Member(SoloGameSession.HELMSMAN_ID)))
                _label.text = $"Нужен контракт {CrewRoster.Member(SoloGameSession.HELMSMAN_ID).UnlockContracts} · {SoloGameSession.HELMSMAN_PRICE} монет";
            else
                _label.text = $"Нанять · {SoloGameSession.HELMSMAN_PRICE} монет";
        }
    }
}
