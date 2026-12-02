using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Camera;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>
    /// Порт на острове спавна HomeShallows. Использует здания сцены (PortBuildings), камеру лодки и панели порта.
    /// Причаливание включает port-режим (общий план острова), клик по зданию подъезжает камерой и открывает панель,
    /// закрытие возвращает общий план, причал отправляет в рейс.
    /// </summary>
    public sealed class SeaPortHub : MonoBehaviour
    {
        private BoatController _boat;
        private UnityEngine.Camera _camera;
        private BoatCameraController _boatCamera;
        private HomePortController _port;
        private PortTradePanel _trade;
        private GameplayHud _hud;
        private ShipyardPanel _shipyard;
        private Transform _buildingsRoot;
        private Vector3 _overviewPosition;
        private Vector3 _overviewTarget;
        private Vector3 _desiredPosition;
        private Vector3 _desiredTarget;
        private Vector3 _currentTarget;
        private Vector3 _voyageCameraPosition;
        private Quaternion _voyageCameraRotation;
        private Rigidbody _boatBody;
        private RigidbodyConstraints _boatConstraints;
        private bool _portMode;
        private bool _panelOpen;

        public bool PortMode => _portMode;

        private void Awake()
        {
            _port = GetComponent<HomePortController>();
            _boat = GetComponentInChildren<BoatController>(true);
            if (_boat == null) _boat = Object.FindAnyObjectByType<BoatController>();
            if (_boat != null) _boatBody = _boat.GetComponent<Rigidbody>();
            _camera = GetComponentInChildren<UnityEngine.Camera>(true);
            if (_camera == null) _camera = UnityEngine.Camera.main;
            if (_camera == null) _camera = Object.FindAnyObjectByType<UnityEngine.Camera>();
            _boatCamera = GetComponentInChildren<BoatCameraController>(true);
            if (_boatCamera == null) _boatCamera = Object.FindAnyObjectByType<BoatCameraController>();
            _trade = GetComponentInChildren<PortTradePanel>(true);
            if (_trade == null) _trade = Object.FindAnyObjectByType<PortTradePanel>();
            _hud = GetComponentInChildren<GameplayHud>(true);
            if (_hud == null) _hud = Object.FindAnyObjectByType<GameplayHud>();
            _buildingsRoot = transform.Find("PortBuildings");
            if (_buildingsRoot == null)
            {
                // Здания стоят корневым объектом сцены, а не дочерним у корня рейса.
                var buildings = GameObject.Find("PortBuildings");
                if (buildings != null) _buildingsRoot = buildings.transform;
            }
            CreateShipyard();
            ComputeOverview();
            if (GameApplication.Instance != null && GameApplication.Instance.PortMode) EnterPort();
            else SetTradeVisible(false);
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

        public void EnterPort()
        {
            _portMode = true;
            if (_camera != null)
            {
                _voyageCameraPosition = _camera.transform.position;
                _voyageCameraRotation = _camera.transform.rotation;
                _camera.transform.SetParent(null, true);
            }
            if (_boatCamera != null) _boatCamera.enabled = false;
            if (_boatBody != null)
            {
                _boatConstraints = _boatBody.constraints;
                _boatBody.linearVelocity = Vector3.zero;
                _boatBody.angularVelocity = Vector3.zero;
                _boatBody.constraints = RigidbodyConstraints.FreezeAll;
            }
            _desiredPosition = _overviewPosition;
            _desiredTarget = _overviewTarget;
            _currentTarget = _overviewTarget;
            SetTradeVisible(true);
            if (_trade != null) { _trade.SetHubMode(true); _trade.Close(); }
            if (_hud != null) _hud.gameObject.SetActive(false);
            if (_shipyard != null) _shipyard.Close();
            var ambience = _port != null ? _port.GetComponent<AudioSource>() : null;
            if (ambience != null && ambience.clip != null) ambience.Play();
        }

        public void ExitPort()
        {
            _portMode = false;
            if (_boatCamera != null) _boatCamera.enabled = true;
            if (_boatBody != null) _boatBody.constraints = _boatConstraints;
            SetTradeVisible(false);
            if (_hud != null) _hud.gameObject.SetActive(true);
            if (_shipyard != null) _shipyard.Close();
            var ambience = _port != null ? _port.GetComponent<AudioSource>() : null;
            if (ambience != null) ambience.Stop();
            if (_camera != null)
            {
                // BoatCameraController сам отцепляет камеру от лодки и ведёт её в мировых координатах.
                _camera.transform.position = _voyageCameraPosition;
                _camera.transform.rotation = _voyageCameraRotation;
            }
        }

        private void Depart()
        {
            var app = GameApplication.Instance;
            if (app != null) app.Depart();
        }

        private void Update()
        {
            if (!_portMode || _camera == null) return;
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

        private void HandleClick()
        {
            Ray ray = _camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!Physics.Raycast(ray, out RaycastHit hit, 300f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                return;
            for (Transform t = hit.collider.transform; t != null; t = t.parent)
            {
                System.Action action = ResolveAction(t.name);
                if (action == null) continue;
                Vector3 center = hit.collider.bounds.center;
                _desiredTarget = center;
                _desiredPosition = center + new Vector3(0f, 4f, 6f);
                action();
                _panelOpen = true;
                return;
            }
        }

        private System.Action ResolveAction(string name) => name switch
        {
            "Скупщик" => () => { if (_trade != null) _trade.Open(); },
            "Верфь" => () => { if (_shipyard != null) _shipyard.Open(); },
            "Найм" => () => InvokeButton("CrewAction"),
            "Контракты" => () => { if (_trade != null) _trade.ShowContract(); },
            "Причал" or "Пирс_главный" or "Пирс_западный" or "Пирс_главный_deck" or "Пирс_западный_deck" => Depart,
            _ => null
        };

        private void CreateShipyard()
        {
            var parent = _trade != null ? _trade.transform : transform;
            var go = new GameObject("ShipyardPanel", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);
            _shipyard = go.AddComponent<ShipyardPanel>();
            _shipyard.Build(_port);
        }

        private void InvokeButton(string buttonName)
        {
            if (_trade == null) return;
            foreach (var b in _trade.GetComponentsInChildren<Button>(true))
                if (b.name == buttonName) { b.onClick.Invoke(); return; }
        }
    }
}
