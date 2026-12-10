using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Camera;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SecondCatch.UI
{
    /// <summary>
    /// Порт на острове спавна HomeShallows. Использует здания сцены (PortBuildings), камеру лодки и панели порта.
    /// Причаливание включает port-режим (общий план острова), клик по зданию подъезжает камерой и открывает панель,
    /// закрытие возвращает общий план, причал отправляет в рейс.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class SeaPortHub : MonoBehaviour
    {
        [SerializeField] private BoatController _boat;
        [SerializeField] private BoatCameraController _boatCamera;
        [SerializeField] private RectTransform _hud;
        [SerializeField] private Transform _buildingsRoot;
        private UnityEngine.Camera _camera;
        private HomePortController _port;
        private PortTradePanel _trade;
        private ShipyardPanel _shipyard;
        private Vector3 _overviewPosition;
        private Vector3 _overviewTarget;
        private Vector3 _desiredPosition;
        private Vector3 _desiredTarget;
        private Vector3 _currentTarget;
        private bool _panelOpen;
        private TextMesh[] _labels;
        private PortDepartureLabel _departureLabel;

        private void Awake()
        {
            _port = GetComponent<HomePortController>();
            _camera = _boatCamera.GetComponent<UnityEngine.Camera>();
            _trade = GetComponentInChildren<PortTradePanel>(true);
            SetTradeVisible(false);
            CreateShipyard();
            _labels = _buildingsRoot != null
                ? _buildingsRoot.GetComponentsInChildren<TextMesh>(true)
                : System.Array.Empty<TextMesh>();
            _departureLabel = _buildingsRoot != null ? _buildingsRoot.GetComponentInChildren<PortDepartureLabel>(true) : null;
            ComputeOverview();
        }

        private void SetTradeVisible(bool visible)
        {
            if (_trade == null) return;
            var canvas = _trade.GetComponent<Canvas>();
            if (canvas != null) canvas.enabled = visible;
        }

        private void ComputeOverview()
        {
            var bounds = new Bounds(new Vector3(0f, 1.5f, 2f), new Vector3(12f, 4f, 14f));
            if (_buildingsRoot != null)
                foreach (var renderer in _buildingsRoot.GetComponentsInChildren<Renderer>(true))
                    bounds.Encapsulate(renderer.bounds);
            if (_boat != null)
                foreach (var renderer in _boat.GetComponentsInChildren<Renderer>(true))
                    bounds.Encapsulate(renderer.bounds);
            _overviewTarget = bounds.center;
            _overviewPosition = bounds.center + new Vector3(0f, bounds.size.y * 0.5f + 8f, bounds.size.z * 0.5f + 9f);
        }

        internal void SetPortVisible(bool visible)
        {
            _panelOpen = false;
            if (_departureLabel != null) _departureLabel.gameObject.SetActive(visible);
            _boatCamera.enabled = !visible;
            SetTradeVisible(visible);
            _trade.SetHubMode(true);
            _trade.Close();
            _hud.gameObject.SetActive(!visible);
            _shipyard.Close();
            var ambience = _port.GetComponent<AudioSource>();
            if (visible)
            {
                _desiredPosition = _overviewPosition;
                _desiredTarget = _currentTarget = _overviewTarget;
                _camera.transform.position = _overviewPosition;
                _camera.transform.LookAt(_overviewTarget);
                if (ambience != null && ambience.clip != null) ambience.Play();
            }
            else if (ambience != null) ambience.Stop();
        }

        private void Update()
        {
            if (GameApplication.Instance == null || !GameApplication.Instance.PortMode) return;
            var ambience = _port != null ? _port.GetComponent<AudioSource>() : null;
            if (ambience != null && ambience.clip != null && !ambience.isPlaying) ambience.Play();
            float t = 1f - Mathf.Exp(-6f * Time.deltaTime);
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, _desiredPosition, t);
            _currentTarget = Vector3.Lerp(_currentTarget, _desiredTarget, t);
            _camera.transform.LookAt(_currentTarget);

            bool anyPanel = (_trade != null && _trade.IsAnyServiceOpen) || (_shipyard != null && _shipyard.IsOpen);
            if (_panelOpen && !anyPanel)
            {
                _desiredPosition = _overviewPosition;
                _desiredTarget = _overviewTarget;
            }
            _panelOpen = anyPanel;

            if (!anyPanel && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                HandleClick();
        }

        private void LateUpdate()
        {
            // Только в порту: в рейсе billboard к палубной камере разворачивал вывеску «В рейс» на весь экран (#85).
            if (GameApplication.Instance == null || !GameApplication.Instance.PortMode) return;
            foreach (var label in _labels) label.transform.rotation = _camera.transform.rotation;
        }

        private void HandleClick()
        {
            Ray ray = _camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            // Барьеры деков (VoyageCoast) не перехватывают клики: подпись «В рейс» стоит внутри их объёма.
            int coast = LayerMask.NameToLayer("VoyageCoast");
            int clickMask = coast >= 0 ? Physics.DefaultRaycastLayers & ~(1 << coast) : Physics.DefaultRaycastLayers;
            if (!Physics.Raycast(ray, out RaycastHit hit, 300f, clickMask, QueryTriggerInteraction.Ignore))
                return;
            // Отплытие только по клику в подпись «В рейс» над главным пирсом (ГД 2026-12-09).
            if (hit.collider.GetComponentInParent<PortDepartureLabel>() != null)
            {
                _port.Depart();
                return;
            }
            var building = hit.collider.GetComponentInParent<PortBuilding>();
            if (building == null) return;
            switch (building.Service)
            {
                case PortService.Trader: _trade.Open(); break;
                case PortService.Shipyard: _shipyard.Open(); break;
                case PortService.Crew: _trade.ShowCrew(); break;
                case PortService.Contracts: _trade.ShowContract(); break;
            }
            _desiredTarget = hit.collider.bounds.center;
            _desiredPosition = _desiredTarget + new Vector3(0f, 4f, 6f);
            _panelOpen = true;
        }

        private void CreateShipyard()
        {
            var parent = _trade != null ? _trade.transform : transform;
            var go = new GameObject("ShipyardPanel", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);
            _shipyard = go.AddComponent<ShipyardPanel>();
            _shipyard.Build(_port);
        }
    }
}
