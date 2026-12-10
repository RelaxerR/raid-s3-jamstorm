using SecondCatch.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Отображает текущий режим и предмет управления игрока.</summary>
    public sealed class ControlModeView : MonoBehaviour
    {
        [SerializeField] private Text _label;

        [SerializeField] private Image _icon;
        [SerializeField] private Sprite _helm;
        [SerializeField] private Sprite _harpoon;
        [SerializeField] private Sprite _net;

        [SerializeField] private Sprite _sail;
        [SerializeField] private Sprite _walking;

        public void Render(PlayerControlMode mode, bool available)
        {
            if (_icon != null)
            {
                Sprite sprite = mode switch
                {
                    PlayerControlMode.Helm => _helm,
                    PlayerControlMode.Harpoon => _harpoon,
                    PlayerControlMode.Net => _net,
                    PlayerControlMode.Sail => _sail,
                    PlayerControlMode.Walking => _walking,
                    _ => null
                };
                _icon.sprite = sprite;
                _icon.enabled = available && sprite != null;
            }
            if (_label == null) return;
            if (!available) { _label.text = "Управление недоступно"; return; }
            switch (mode)
            {
                case PlayerControlMode.Helm: _label.text = "Режим: Руль · Управление лодкой"; break;
                case PlayerControlMode.Sail: _label.text = "Режим: Парус · Управление парусом"; break;
                case PlayerControlMode.Harpoon: _label.text = "Режим: Гарпун"; break;
                case PlayerControlMode.Net: _label.text = "Режим: Сети"; break;
                default: _label.text = "Режим: Ходьба · На палубе"; break;
            }
        }
    }
}
