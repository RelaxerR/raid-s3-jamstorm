using SecondCatch.Application;
using UnityEngine;

namespace SecondCatch.Fishing
{
    /// <summary>Автоматизация бочки: нанятый матрос собирает рыбу с палубы раз в 0.5 с.</summary>
    public sealed class BarrelAutomation : MonoBehaviour
    {
        private HomeShallowsController _voyage;
        private DeckCatch _deck;
        private float _interval = 0.5f;
        private float _timer;

        public bool Active { get; private set; }
        public bool Available => _voyage != null && _voyage.Session != null && _voyage.Session.SailorAssigned;

        public void Init(HomeShallowsController voyage, DeckCatch deck)
        {
            _voyage = voyage;
            _deck = deck;
        }

        public void Toggle()
        {
            if (!Available) { Active = false; return; }
            Active = !Active;
            _timer = 0f;
        }

        private bool _wasAvailable;

        private void Update()
        {
            // Нанятая Мира приступает к сбору сама; кнопка 2 приостанавливает работу.
            if (Available && !_wasAvailable) { Active = true; _timer = 0f; }
            _wasAvailable = Available;
            if (!Active) return;
            if (!Available || _voyage == null || !_voyage.Voyaging) { Active = false; return; }
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = _interval;
            if (_deck != null) _deck.TryAutoStoreOne();
        }
    }
}
