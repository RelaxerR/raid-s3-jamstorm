using System.Collections.Generic;
using SecondCatch.Application;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>
    /// 3D-хаб порта из примитивов: общий план острова, клик по зданию подъезжает камерой и открывает панель,
    /// закрытие возвращает общий план, клик по причалу отправляет в рейс.
    /// </summary>
    public sealed class PortIslandHub : MonoBehaviour
    {
        private sealed class Building
        {
            public GameObject Root;
            public Vector3 FocusPosition;
            public Vector3 FocusTarget;
            public System.Action Action;
            public string Label;
        }

        private UnityEngine.Camera _camera;
        private HomePortController _port;
        private PortTradePanel _trade;
        private ShipyardPanel _shipyard;
        private readonly List<Building> _buildings = new();
        private Vector3 _overviewPosition = new(0f, 10f, 13f);
        private Vector3 _overviewTarget = new(0f, 0f, 0f);
        private Vector3 _desiredPosition;
        private Vector3 _desiredTarget;
        private Vector3 _currentTarget;
        private Building _focused;
        private bool _panelOpen;

        private void Awake()
        {
            _port = GetComponent<HomePortController>();
            _camera = GetComponentInChildren<UnityEngine.Camera>();
            _trade = GetComponentInChildren<PortTradePanel>(true);
            BuildIsland();
            CreateShipyard();
            if (_camera != null)
            {
                _camera.cullingMask = ~0;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = new Color(0.05f, 0.12f, 0.18f);
                _camera.transform.position = _overviewPosition;
                _currentTarget = _overviewTarget;
                _camera.transform.LookAt(_currentTarget);
            }
            _desiredPosition = _overviewPosition;
            _desiredTarget = _overviewTarget;
        }

        private void Update()
        {
            if (_camera == null) return;
            float t = 1f - Mathf.Exp(-6f * Time.deltaTime);
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, _desiredPosition, t);
            _currentTarget = Vector3.Lerp(_currentTarget, _desiredTarget, t);
            _camera.transform.LookAt(_currentTarget);

            bool tradeOpen = _trade != null && _trade.IsBodyOpen;
            bool shipyardOpen = _shipyard != null && _shipyard.IsOpen;
            bool anyPanel = tradeOpen || shipyardOpen;
            if (_panelOpen && !anyPanel) ReturnToOverview();
            _panelOpen = anyPanel;

            if (!anyPanel && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                HandleClick();
        }

        private void HandleClick()
        {
            Ray ray = _camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!Physics.Raycast(ray, out RaycastHit hit, 200f)) return;
            foreach (Building building in _buildings)
            {
                if (hit.collider.gameObject == building.Root || hit.collider.transform.IsChildOf(building.Root.transform))
                {
                    Focus(building);
                    return;
                }
            }
        }

        private void Focus(Building building)
        {
            _focused = building;
            _desiredPosition = building.FocusPosition;
            _desiredTarget = building.FocusTarget;
            building.Action?.Invoke();
            _panelOpen = true;
        }

        public void ReturnToOverview()
        {
            _focused = null;
            _desiredPosition = _overviewPosition;
            _desiredTarget = _overviewTarget;
            if (_shipyard != null) _shipyard.Close();
        }

        private void CreateShipyard()
        {
            var go = new GameObject("ShipyardPanel", typeof(RectTransform));
            go.layer = gameObject.layer;
            var canvas = GetComponentInChildren<Canvas>();
            go.transform.SetParent(canvas != null ? canvas.transform : transform, false);
            _shipyard = go.AddComponent<ShipyardPanel>();
            _shipyard.Build(_port);
        }

        private void BuildIsland()
        {
            var island = new GameObject("PortIsland");
            island.transform.SetParent(transform, false);

            var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            water.name = "Water";
            water.transform.SetParent(island.transform, false);
            water.transform.localScale = new Vector3(60f, 0.2f, 60f);
            water.transform.localPosition = new Vector3(0f, -0.6f, 0f);
            Paint(water, new Color(0.1f, 0.35f, 0.45f));
            Object.Destroy(water.GetComponent<Collider>());

            var land = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            land.name = "Land";
            land.transform.SetParent(island.transform, false);
            land.transform.localScale = new Vector3(13f, 0.6f, 13f);
            land.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            Paint(land, new Color(0.76f, 0.66f, 0.45f));
            Object.Destroy(land.GetComponent<Collider>());

            var grass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            grass.name = "Grass";
            grass.transform.SetParent(island.transform, false);
            grass.transform.localScale = new Vector3(11f, 0.62f, 11f);
            grass.transform.localPosition = new Vector3(0f, -0.28f, 0f);
            Paint(grass, new Color(0.35f, 0.5f, 0.3f));
            Object.Destroy(grass.GetComponent<Collider>());

            AddBuilding(island.transform, "Скупщик", new Vector3(-3.2f, 0f, -2.2f), new Color(0.6f, 0.4f, 0.22f),
                new Vector3(-3.2f, 3.2f, 2.5f), new Vector3(-3.2f, 1f, -2.2f),
                () => { if (_trade != null) _trade.Open(); });
            AddBuilding(island.transform, "Верфь", new Vector3(3.2f, 0f, -2.2f), new Color(0.5f, 0.32f, 0.18f),
                new Vector3(3.2f, 3.2f, 2.5f), new Vector3(3.2f, 1f, -2.2f),
                () => { if (_shipyard != null) _shipyard.Open(); });
            AddBuilding(island.transform, "Найм", new Vector3(-3.2f, 0f, 2.2f), new Color(0.55f, 0.45f, 0.3f),
                new Vector3(-3.2f, 3.2f, 6.5f), new Vector3(-3.2f, 1f, 2.2f),
                () => InvokeButton("CrewAction"));
            AddBuilding(island.transform, "Контракты", new Vector3(3.2f, 0f, 2.2f), new Color(0.45f, 0.38f, 0.28f),
                new Vector3(3.2f, 3.2f, 6.5f), new Vector3(3.2f, 1f, 2.2f),
                () => InvokeButton("ContractAction"));
            AddDock(island.transform);

            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI * 2f / 6f + 0.4f;
                AddTree(island.transform, new Vector3(Mathf.Cos(angle) * 5f, 0f, Mathf.Sin(angle) * 5f));
            }
        }

        private void AddBuilding(Transform parent, string label, Vector3 position, Color color,
            Vector3 focusPosition, Vector3 focusTarget, System.Action action)
        {
            var root = new GameObject(label);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(1.8f, 1.6f, 1.8f);
            body.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            Paint(body, color);

            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "Roof";
            roof.transform.SetParent(root.transform, false);
            roof.transform.localScale = new Vector3(2.1f, 0.5f, 2.1f);
            roof.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            roof.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Paint(roof, new Color(0.4f, 0.22f, 0.12f));

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(root.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            var text = textGo.AddComponent<TextMesh>();
            text.text = label;
            text.characterSize = 0.3f;
            text.fontSize = 48;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.white;

            _buildings.Add(new Building
            {
                Root = root,
                FocusPosition = focusPosition,
                FocusTarget = focusTarget,
                Action = action,
                Label = label
            });
        }

        private void AddDock(Transform parent)
        {
            var root = new GameObject("Причал");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, 0f, 5.5f);

            var pier = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pier.name = "Pier";
            pier.transform.SetParent(root.transform, false);
            pier.transform.localScale = new Vector3(1.6f, 0.3f, 4f);
            pier.transform.localPosition = new Vector3(0f, 0.1f, 1f);
            Paint(pier, new Color(0.45f, 0.3f, 0.18f));

            var boat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boat.name = "Boat";
            boat.transform.SetParent(root.transform, false);
            boat.transform.localScale = new Vector3(1f, 0.5f, 2.4f);
            boat.transform.localPosition = new Vector3(1.4f, 0.1f, 2f);
            Paint(boat, new Color(0.5f, 0.34f, 0.2f));

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(root.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 1.4f, 1f);
            var text = textGo.AddComponent<TextMesh>();
            text.text = "В рейс";
            text.characterSize = 0.3f;
            text.fontSize = 48;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = Color.white;

            _buildings.Add(new Building
            {
                Root = root,
                FocusPosition = new Vector3(0f, 4f, 11f),
                FocusTarget = new Vector3(0f, 0.5f, 6f),
                Action = () => InvokeButton("Depart"),
                Label = "Причал"
            });
        }

        private void AddTree(Transform parent, Vector3 position)
        {
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Tree";
            trunk.transform.SetParent(parent, false);
            trunk.transform.localPosition = position + new Vector3(0f, 0.5f, 0f);
            trunk.transform.localScale = new Vector3(0.25f, 0.5f, 0.25f);
            Paint(trunk, new Color(0.4f, 0.28f, 0.16f));
            Object.Destroy(trunk.GetComponent<Collider>());

            var crown = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            crown.transform.SetParent(parent, false);
            crown.transform.localPosition = position + new Vector3(0f, 1.4f, 0f);
            crown.transform.localScale = new Vector3(0.9f, 0.7f, 0.9f);
            Paint(crown, new Color(0.25f, 0.42f, 0.24f));
            Object.Destroy(crown.GetComponent<Collider>());
        }

        private void InvokeButton(string buttonName)
        {
            if (_trade == null) return;
            var button = _trade.transform.Find(buttonName);
            if (button == null)
            {
                foreach (var b in _trade.GetComponentsInChildren<Button>(true))
                    if (b.name == buttonName) { button = b.transform; break; }
            }
            if (button != null && button.TryGetComponent<Button>(out var btn)) btn.onClick.Invoke();
        }

        private static void Paint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer == null) return;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }
    }
}
