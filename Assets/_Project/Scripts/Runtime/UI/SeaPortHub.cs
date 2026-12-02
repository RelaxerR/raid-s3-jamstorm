using System.Collections.Generic;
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
        private sealed class Building
        {
            public Transform Root;
            public Vector3 FocusPosition;
            public Vector3 FocusTarget;
            public System.Action Action;
        }

        private BoatController _boat;
        private UnityEngine.Camera _camera;
        private BoatCameraController _boatCamera;
        private HomePortController _port;
        private PortTradePanel _trade;
        private ShipyardPanel _shipyard;
        private Transform _buildingsRoot;
        private readonly List<Building> _buildings = new();
        private Vector3 _overviewPosition;
        private Vector3 _overviewTarget;
        private Vector3 _desiredPosition;
        private Vector3 _desiredTarget;
        private Vector3 _currentTarget;
        private Vector3 _voyageCameraPosition;
        private Quaternion _voyageCameraRotation;
        private bool _portMode;
        private bool _panelOpen;

        public bool PortMode => _portMode;

        private void Awake()
        {
            _port = GetComponent<HomePortController>();
            _boat = GetComponentInChildren<BoatController>(true);
            _camera = GetComponentInChildren<UnityEngine.Camera>(true);
            if (_camera == null) _camera = UnityEngine.Camera.main;
            if (_camera == null) _camera = Object.FindAnyObjectByType<UnityEngine.Camera>();
            _boatCamera = GetComponentInChildren<BoatCameraController>(true);
            _trade = GetComponentInChildren<PortTradePanel>(true);
            _buildingsRoot = transform.Find("PortBuildings");
            CreateShipyard();
            MapBuildings();
            ComputeOverview();
            if (_buildingsRoot != null) _buildingsRoot.gameObject.SetActive(false);
            if (GameApplication.Instance != null && GameApplication.Instance.PortMode) EnterPort();
            else SetTradeVisible(false);
        }

        private void SetTradeVisible(bool visible)
        {
            if (_trade == null) return;
            var canvas = _trade.GetComponent<Canvas>();
            if (canvas != null) canvas.enabled = visible;
        }

        private void MapBuildings()
        {
            if (_buildingsRoot == null) return;
            foreach (Transform child in _buildingsRoot)
            {
                System.Action action = child.name switch
                {
                    "Скупщик" => () => { if (_trade != null) _trade.Open(); },
                    "Верфь" => () => { if (_shipyard != null) _shipyard.Open(); },
                    "Найм" => () => InvokeButton("CrewAction"),
                    "Контракты" => () => InvokeButton("ContractAction"),
                    "Причал" => Depart,
                    _ => null
                };
                if (action == null) continue;
                Vector3 pos = child.position;
                Vector3 outward = (pos - new Vector3(0f, pos.y, 0f));
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
                _buildings.Add(new Building
                {
                    Root = child,
                    FocusPosition = pos - outward * 4f + Vector3.up * 3f,
                    FocusTarget = pos + Vector3.up * 1f,
                    Action = action
                });
            }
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
            }
            if (_boatCamera != null) _boatCamera.enabled = false;
            if (_buildingsRoot != null) _buildingsRoot.gameObject.SetActive(true);
            _desiredPosition = _overviewPosition;
            _desiredTarget = _overviewTarget;
            _currentTarget = _overviewTarget;
            SetTradeVisible(true);
            if (_trade != null) _trade.Close();
            if (_shipyard != null) _shipyard.Close();
            var ambience = _port != null ? _port.GetComponent<AudioSource>() : null;
            if (ambience != null && ambience.clip != null) ambience.Play();
        }

        public void ExitPort()
        {
            _portMode = false;
            if (_boatCamera != null) _boatCamera.enabled = true;
            if (_buildingsRoot != null) _buildingsRoot.gameObject.SetActive(false);
            SetTradeVisible(false);
            if (_shipyard != null) _shipyard.Close();
            var ambience = _port != null ? _port.GetComponent<AudioSource>() : null;
            if (ambience != null) ambience.Stop();
            if (_camera != null)
            {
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

            bool anyPanel = (_trade != null && _trade.IsBodyOpen) || (_shipyard != null && _shipyard.IsOpen);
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
            if (!Physics.Raycast(ray, out RaycastHit hit, 300f)) return;
            foreach (Building building in _buildings)
            {
                if (hit.collider.transform.IsChildOf(building.Root))
                {
                    _desiredPosition = building.FocusPosition;
                    _desiredTarget = building.FocusTarget;
                    building.Action?.Invoke();
                    _panelOpen = true;
                    return;
                }
            }
        }

        private void CreateShipyard()
        {
            var canvas = GetComponentInChildren<Canvas>(true);
            if (canvas == null) return;
            var go = new GameObject("ShipyardPanel", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(canvas.transform, false);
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
