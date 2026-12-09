using System.Collections.Generic;
using System.Linq;
using System.Text;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Player;
using SecondCatch.Stations;
using UnityEditor;
using UnityEngine;

namespace SecondCatch.EditorTools
{
    /// <summary>
    /// Полная замена визуала лодки на модель BoatV1: показывает корпус/фонарь/мачту,
    /// подключает руль BoatPaddle и парус BoatCanvas к анимациям станций,
    /// скрывает серый greybox (палуба, мачта, старые руль/парус) и убирает тестовый VoyageHull.
    /// Коллайдеры greybox сохраняются (ходьба и столкновения с берегом не меняются).
    /// Запускать в открытой сцене HomeShallows и Tutorial; масштаб/позицию корпуса ГД подгоняет сам.
    /// </summary>
    public static class BoatVisualWiring
    {
        private const string Model = "Assets/_Project/Art/Models/Boat/BoatV1.fbx";
        private const string Report = ".qwen/tmp/boatv1-wiring.txt";

        [MenuItem("Second Catch/Wire Boat Visuals")]
        public static void Wire()
        {
            var log = new StringBuilder();
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat == null) { Debug.LogError("BoatController not found in open scene."); return; }
            var helm = Object.FindFirstObjectByType<HelmStation>();
            var sail = Object.FindFirstObjectByType<SailStation>();
            if (helm == null || sail == null) { Debug.LogError("HelmStation/SailStation not found in open scene."); return; }

            // Существующий BoatV1 под лодкой, иначе корневой, иначе новый из модели.
            Transform boatV1 = null;
            foreach (var transform in boat.GetComponentsInChildren<Transform>(true))
                if (transform.name == "BoatV1") { boatV1 = transform; break; }
            if (boatV1 == null)
                foreach (var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                    if (transform.name == "BoatV1" && transform.parent == null) { boatV1 = transform; break; }
            if (boatV1 == null)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
                if (model == null) { Debug.LogError("BoatV1 model not found: " + Model); return; }
                boatV1 = ((GameObject)PrefabUtility.InstantiatePrefab(model)).transform;
                boatV1.name = "BoatV1";
                log.AppendLine("BoatV1 instantiated from model.");
            }
            else log.AppendLine("BoatV1 instance found in scene.");

            // Выравниваем модель по корпусу лодки, сохраняя масштаб ГД.
            Vector3 scale = boatV1.localScale;
            boatV1.SetParent(boat.transform, false);
            boatV1.localPosition = Vector3.zero;
            boatV1.localRotation = Quaternion.identity;
            boatV1.localScale = scale;

            Transform paddle = Find(boatV1, "BoatPaddle");
            Transform tower = Find(boatV1, "BoatTower");
            Transform canvas = Find(boatV1, "BoatCanvas");
            Transform basePart = Find(boatV1, "BoatBase");
            Transform lamp = Find(boatV1, "BoatLamp");
            log.AppendLine($"Parts: paddle={(paddle ? "ok" : "NULL")}, tower={(tower ? "ok" : "NULL")}, canvas={(canvas ? "ok" : "NULL")}, base={(basePart ? "ok" : "NULL")}, lamp={(lamp ? "ok" : "NULL")}");

            // Показываем лодку в сборе, включая корпус и фонарь.
            ShowRenderers(basePart);
            ShowRenderers(lamp);

            // Руль и парус — к анимациям станций; старый greybox руля/паруса скрываем.
            using (var so = new SerializedObject(helm))
            {
                var old = so.FindProperty("_rudderVisual").objectReferenceValue as Transform;
                if (old != null && old != paddle) { HideRenderers(old); log.AppendLine("Old rudder visual hidden: " + old.name); }
                if (paddle != null) so.FindProperty("_rudderVisual").objectReferenceValue = paddle;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            using (var so = new SerializedObject(sail))
            {
                var old = so.FindProperty("_sailVisual").objectReferenceValue as Transform;
                if (old != null && old != canvas) { old.gameObject.SetActive(false); log.AppendLine("Old sail disabled: " + old.name); }
                if (canvas != null) so.FindProperty("_sailVisual").objectReferenceValue = canvas;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Greybox руля/паруса скрываем и по имени (ссылки станций могли быть обнулены).
            var oldRudder = Find(boat.transform, "RudderPivot");
            if (oldRudder != null) HideRenderers(oldRudder);
            var oldSail = Find(boat.transform, "SailCloth");
            if (oldSail != null) oldSail.gameObject.SetActive(false);

            // Серая палуба: скрываем только рендерер, коллайдер (_coastHull) остаётся.
            using (var so = new SerializedObject(boat))
            {
                var coastHull = so.FindProperty("_coastHull").objectReferenceValue as Collider;
                if (coastHull != null) { HideRenderers(coastHull.transform); log.AppendLine("Greybox deck hidden (collider kept): " + coastHull.name); }
            }
            // Серая мачта: скрываем рендерер, коллайдер остаётся.
            var mast = Find(boat.transform, "SailMast");
            if (mast != null) { HideRenderers(mast); log.AppendLine("Grey mast hidden (collider kept): SailMast"); }

            // Тестовый VoyageHull (смещённая копия BoatV1) убираем из сцены.
            var voyageHull = Find(boat.transform, "VoyageHull");
            if (voyageHull != null) { Object.DestroyImmediate(voyageHull.gameObject); log.AppendLine("Test VoyageHull removed."); }

            log.AppendLine("HelmStation._rudderVisual -> BoatPaddle (поворот при рулежке).");
            log.AppendLine("SailStation._sailVisual -> BoatCanvas (подъём/спуск + трим).");
            log.AppendLine("BoatTower — мачта, статична. BoatBase/BoatLamp показаны.");
            if (canvas != null) log.AppendLine($"BoatCanvas localPos={canvas.localPosition} localScale={canvas.localScale} (парус анимируется по Y).");

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(boat.gameObject.scene);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Report));
            System.IO.File.WriteAllText(Report, log.ToString());
            Debug.Log("Boat visuals wired. Report: " + Report + "\n" + log);
        }

        /// <summary>Применяет замену визуала лодки к HomeShallows и Tutorial и сохраняет обе сцены (для batchmode -executeMethod).</summary>
        public static void ApplyAll()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                Wire();
                AlignBoat();
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log("Boat visual applied and saved: " + path);
            }
        }

        /// <summary>Ставит геометрию BoatV1 на место лодки: модель смещена относительно своего корня, поэтому центрируем её, разворачиваем длинную ось вдоль корпуса (Z) и подгоняем длину под палубу (~4). Масштаб/высоту ГД докручивает сам.</summary>
        [MenuItem("Second Catch/Align Boat Visual")]
        public static void AlignBoat()
        {
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat == null) { Debug.LogError("BoatController not found in open scene."); return; }
            Transform boatV1 = null;
            foreach (var t in boat.GetComponentsInChildren<Transform>(true))
                if (t.name == "BoatV1") { boatV1 = t; break; }
            if (boatV1 == null) { Debug.LogError("BoatV1 not found under boat."); return; }

            // Замер в масштабе 1 без поворота.
            boatV1.localScale = Vector3.one;
            boatV1.localRotation = Quaternion.identity;
            boatV1.localPosition = Vector3.zero;
            Bounds raw = CombinedBounds(boatV1);
            Vector3 size = raw.size;
            float rotY = size.x > size.z ? -90f : 0f;
            float length = Mathf.Max(0.01f, Mathf.Max(size.x, size.z));
            float scale = 4f / length;

            boatV1.localRotation = Quaternion.Euler(0f, rotY, 0f);
            boatV1.localScale = Vector3.one * scale;
            Bounds placed = CombinedBounds(boatV1);
            Vector3 center = boat.transform.InverseTransformPoint(placed.center);
            // Ватерлиния в координатах лодки: точки плавучести на 0.6 ниже корня + осадка 0.1 ≈ -0.7.
            // Сажаем дно корпуса на ватерлинию, иначе лодка висит над водой.
            float minY = placed.center.y - placed.size.y * 0.5f;
            boatV1.localPosition = new Vector3(-center.x, -0.7f - minY, -center.z);

            Bounds final = CombinedBounds(boatV1);
            Vector3 fc = boat.transform.InverseTransformPoint(final.center);
            Debug.Log($"BoatV1 aligned: rawSize={size.ToString("F3")} rotY={rotY} scale={scale:F3} localPos={boatV1.localPosition.ToString("F3")} finalCenter={fc.ToString("F3")} finalSize={final.size.ToString("F3")}");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(boat.gameObject.scene);
        }

        /// <summary>Опускает рыбу/рифы/камни на 0.8 в плоскость воды. Коллайдеры едут вместе с объектами.</summary>
        public static void AlignLevel() => ShiftLevel(-0.8f);

        /// <summary>Откат сдвига уровня: поднимает те же сущности обратно на 0.8.</summary>
        public static void RevertLevel() => ShiftLevel(0.8f);

        /// <summary>Точечное выравнивание: опускает на 0.8 только косяки рыбы и greybox-рифы/камни (Reef …/Outer Rock …/Rock). Дизайнерский архипелаг (REEF_*/FISHREEF_*/DEB_*/GATE_*), террейны, порт и лодку не трогает.</summary>
        public static void AlignLevelTargeted()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var targets = new HashSet<Transform>();
                foreach (var fs in Object.FindObjectsByType<FishSchool>(FindObjectsInactive.Include)) targets.Add(fs.transform);
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    string n = t.name;
                    bool greybox = n == "Reef" || n == "Rock" || n.StartsWith("Reef ") || n.StartsWith("Outer Reef ") || n.StartsWith("Outer Rock ");
                    if (greybox && t.GetComponent<Renderer>() != null) targets.Add(t);
                }
                var log = new StringBuilder();
                int shifted = 0;
                foreach (var t in targets)
                {
                    bool ancestorInSet = false;
                    for (var p = t.parent; p != null; p = p.parent)
                        if (targets.Contains(p)) { ancestorInSet = true; break; }
                    if (ancestorInSet) continue;
                    t.position += Vector3.down * 0.8f;
                    shifted++;
                    log.AppendLine($"  -0.8 {t.name} -> Y={t.position.y:F2}");
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"AlignLevelTargeted {path}: shifted {shifted}/{targets.Count}\n{log}");
            }
        }

        private static void ShiftLevel(float delta)
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var targets = new HashSet<Transform>();
                foreach (var fs in Object.FindObjectsByType<FishSchool>(FindObjectsInactive.Include)) targets.Add(fs.transform);
                foreach (var ds in Object.FindObjectsByType<BoatDamageSource>(FindObjectsInactive.Include)) targets.Add(ds.transform);
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    string n = t.name;
                    bool named = n.StartsWith("Reef") || n.Contains("Rock") || n.StartsWith("Outer Reef") || n.StartsWith("Outer Rock");
                    if (named && t.GetComponent<Renderer>() != null) targets.Add(t);
                }
                var log = new StringBuilder();
                int shifted = 0;
                foreach (var t in targets)
                {
                    bool ancestorInSet = false;
                    for (var p = t.parent; p != null; p = p.parent)
                        if (targets.Contains(p)) { ancestorInSet = true; break; }
                    if (ancestorInSet) continue;
                    t.position += Vector3.up * delta;
                    shifted++;
                    log.AppendLine($"  {delta:+0.0;-0.0} {t.name} -> Y={t.position.y:F2}");
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"ShiftLevel {path}: delta={delta} shifted {shifted}/{targets.Count}\n{log}");
            }
        }

        /// <summary>Удаляет подтверждённо бесполезные объекты (декор без коллайдера/ссылок и неактивные leftover): Dock Marker 1/2, PortDock, IslandBase. Пропускает объект, если на него есть ссылка.</summary>
        public static void RemoveUnused()
        {
            var names = new HashSet<string> { "Dock Marker 1", "Dock Marker 2", "PortDock", "IslandBase" };
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var referenced = new HashSet<Object>();
                foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                {
                    if (mb == null) continue;
                    using var so = new SerializedObject(mb);
                    var prop = so.GetIterator();
                    bool enter = true;
                    while (prop.NextVisible(enter))
                    {
                        enter = false;
                        if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue != null)
                            referenced.Add(prop.objectReferenceValue);
                    }
                }
                var log = new StringBuilder();
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    if (!names.Contains(t.name)) continue;
                    var go = t.gameObject;
                    var comps = go.GetComponents<Component>();
                    bool isRef = referenced.Contains(go) || referenced.Contains(t) || comps.Any(c => c != null && referenced.Contains(c));
                    if (isRef) { log.AppendLine($"  SKIP {t.name} (referenced)"); continue; }
                    log.AppendLine($"  REMOVE {t.name} (active={go.activeSelf}, comps={comps.Length})");
                    Object.DestroyImmediate(go);
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"RemoveUnused {path}:\n{log}");
            }
        }

        /// <summary>Удаляет буйки BUOY_* и harbor-столбы HARBOR_POST_* (узлы префаба LVL_Blokingv1, декор с MeshCollider) из обеих сцен. Решение ГД 2026-12-07.</summary>
        public static void RemoveBuoysPosts()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var referenced = new HashSet<Object>();
                foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                {
                    if (mb == null) continue;
                    using var so = new SerializedObject(mb);
                    var prop = so.GetIterator();
                    bool enter = true;
                    while (prop.NextVisible(enter))
                    {
                        enter = false;
                        if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue != null)
                            referenced.Add(prop.objectReferenceValue);
                    }
                }
                var log = new StringBuilder();
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    if (!(t.name.StartsWith("BUOY_") || t.name.StartsWith("HARBOR_POST_"))) continue;
                    var go = t.gameObject;
                    var comps = go.GetComponents<Component>();
                    bool isRef = referenced.Contains(go) || referenced.Contains(t) || comps.Any(c => c != null && referenced.Contains(c));
                    if (isRef) { log.AppendLine($"  SKIP {t.name} (referenced)"); continue; }
                    log.AppendLine($"  REMOVE {t.name}");
                    Object.DestroyImmediate(go);
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"RemoveBuoysPosts {path}:\n{log}");
            }
        }

        /// <summary>Пересобирает Tutorial из актуального HomeShallows и чистит его (с сохранением UI).</summary>
        public static void RebuildCleanTutorial()
        {
            TutorialSceneBuilder.Build();
            CleanTutorial();
        }

        /// <summary>Чистит Tutorial: оставляет маршрут из кубов (TutorialReef/Buoy), моряка/островок, лодку, воду, волны/ветер, камеру/HUD, причал, косяк для рыбалки; удаляет архипелаг, здания порта, greybox-рифы, лишние косяки/террейны.</summary>
        public static void CleanTutorial()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Tutorial.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            var keep = new HashSet<Transform>();
            System.Action<Transform> markPath = t => { for (var x = t; x != null; x = x.parent) keep.Add(x); };
            System.Action<Transform> markSubtree = t => { markPath(t); foreach (var d in t.GetComponentsInChildren<Transform>(true)) keep.Add(d); };

            var keepComp = new HashSet<string> { "OceanSystem", "WaveController", "WindController", "HomeShallowsController", "PortZone", "BoatCameraController", "VoyageHud" };
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (mb == null) continue;
                var tn = mb.GetType().Name;
                if (tn == "TutorialController") markSubtree(mb.transform);
                else if (keepComp.Contains(tn)) markPath(mb.transform);

                if (mb is HarpoonStation)
                {
                    using var station = new SerializedObject(mb);
                    if (station.FindProperty("_target").objectReferenceValue is not Collider target)
                        throw new System.InvalidOperationException("Tutorial scene lacks the harpoon target.");
                    markSubtree(target.transform);
                }
            }
            var keepSubtreeNames = new HashSet<string> { "Boat", "Sea", "HomeIsland" };
            var keepPathNames = new HashSet<string> { "IslandCenter", "BoatRespawnPoint", "Directional Light", "Main Camera" };
            Transform fishing = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (keepSubtreeNames.Contains(t.name)) markSubtree(t);
                if (keepPathNames.Contains(t.name)) markPath(t);
                if (t.name == "FishingAnchor") fishing = t;
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c == null) continue;
                    var cn = c.GetType().Name;
                    if (cn == "Canvas") markSubtree(t);
                    else if (cn == "Light" || cn == "EventSystem") markPath(t);
                    else if (cn.Contains("Hud") || cn.Contains("HUD") || cn.Contains("Crosshair") || cn.Contains("Menu")) markSubtree(t);
                }
            }
            var schools = Object.FindObjectsByType<FishSchool>(FindObjectsInactive.Include);
            if (schools.Length > 0)
            {
                var best = fishing != null ? schools.OrderBy(s => (s.transform.position - fishing.position).sqrMagnitude).First() : schools[0];
                markPath(best.transform);
            }
            var log = new StringBuilder();
            var roots = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.parent == null).ToArray();
            foreach (var r in roots) Prune(r, keep, log);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"CleanTutorial: kept {keep.Count} transforms, removed roots:\n{log}");
        }

        private static void Prune(Transform t, HashSet<Transform> keep, StringBuilder log)
        {
            if (t == null) return;
            if (!keep.Contains(t)) { log.AppendLine($"  REMOVE {t.name}"); Object.DestroyImmediate(t.gameObject); return; }
            var children = new List<Transform>();
            foreach (Transform c in t) children.Add(c);
            foreach (var c in children) Prune(c, keep, log);
        }

        /// <summary>Корень «висят в воздухе» (ГД 2026-12-08): убрать масштаб корня Boat (ломал buoyancy), масштабировать только визуал BoatV1 (+20%), персонаж +30%, центрировать визуал и посадить сущности на палубу y=0.</summary>
        [MenuItem("Second Catch/Fix Boat Scale")]
        public static void FixBoatScale()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var boat = Object.FindFirstObjectByType<BoatController>();
                var log = new StringBuilder();
                if (boat)
                {
                    boat.transform.localScale = Vector3.one;
                    Transform boatV1 = null;
                    foreach (var t in boat.GetComponentsInChildren<Transform>(true)) if (t.name == "BoatV1") { boatV1 = t; break; }
                    if (boatV1 != null)
                    {
                        boatV1.localScale = Vector3.one * 0.432f;
                        var p = boatV1.localPosition; p.x *= 1.2f; p.z *= 1.2f; boatV1.localPosition = p;
                        var all = CombinedBounds(boatV1);
                        var c = boat.transform.InverseTransformPoint(all.center);
                        var lp = boatV1.localPosition; lp.x -= c.x; lp.z -= c.z; boatV1.localPosition = lp;
                        var basePart = Find(boatV1, "BoatBase");
                        if (basePart != null)
                        {
                            var hull = CombinedBounds(basePart);
                            float top = boat.transform.InverseTransformPoint(new Vector3(hull.center.x, hull.max.y, hull.center.z)).y;
                            var lp2 = boatV1.localPosition; lp2.y -= top; boatV1.localPosition = lp2;
                            log.AppendLine($"  BoatV1 scale 0.432, centered, hull top -> 0 (localY={lp2.y:F3})");
                        }
                    }
                    var player = boat.transform.Find("Player");
                    if (player != null)
                    {
                        player.localScale = Vector3.one * 1.3f;
                        var pp = player.localPosition; pp.y = 0.1f; player.localPosition = pp;
                        var pc = player.GetComponent<PlayerController>();
                        if (pc != null)
                        {
                            using var so = new SerializedObject(pc);
                            so.FindProperty("_deckHalfExtents").vector2Value = new Vector2(0.8f, 1.9f);
                            so.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }
                    foreach (var cargo in boat.GetComponentsInChildren<CargoHold>(true))
                    {
                        var cp = cargo.transform.localPosition; cp.y = 0.1f; cargo.transform.localPosition = cp;
                    }
                    log.AppendLine("  root scale 1, player 1.3/y0.1, barrels y0.1, deck 0.8/1.9");
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"FixBoatScale {path}:\n{log}");
            }
        }

        /// <summary>Станции на палубу (ГД 2026-12-08): все StationInteraction + ремонт сажаются на уровень пола лодки.</summary>
        [MenuItem("Second Catch/Align Stations")]
        public static void AlignStations()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var boat = Object.FindFirstObjectByType<BoatController>();
                int n = 0;
                if (boat)
                {
                    foreach (var st in boat.GetComponentsInChildren<StationInteraction>(true))
                    {
                        var p = st.transform.localPosition; p.y = 0.1f; st.transform.localPosition = p; n++;
                        using var so = new SerializedObject(st);
                        var ip = so.FindProperty("_interactionPoint").objectReferenceValue as Transform;
                        if (ip != null) { var ipP = ip.localPosition; ipP.y = 0f; ip.localPosition = ipP; }
                        so.FindProperty("_interactionRadius").floatValue = 1.0f;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    foreach (var t in boat.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.Contains("RepairStation") || t.name == "SteeringConsole")
                        {
                            var p = t.localPosition; p.y = 0.1f; t.localPosition = p;
                        }
                    }
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"AlignStations {path}: {n} stations -> deck y0.1");
            }
        }

        /// <summary>Диагностика высот: визуал корпуса vs геймплейные сущности vs вода — поиск причины «висят в воздухе».</summary>
        public static void DiagnoseHeights()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/HomeShallows.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            var sb = new StringBuilder();
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat == null) { Debug.Log("no boat"); return; }
            sb.AppendLine($"Boat root world={boat.transform.position} localScale={boat.transform.localScale}");
            var sea = GameObject.Find("SeaSurface");
            if (sea) sb.AppendLine($"Water SeaSurface worldY={sea.transform.position.y}");
            Transform boatV1 = null;
            foreach (var t in boat.GetComponentsInChildren<Transform>(true)) if (t.name == "BoatV1") { boatV1 = t; break; }
            if (boatV1 != null)
            {
                sb.AppendLine($"BoatV1 localPos={boatV1.localPosition} localScale={boatV1.localScale}");
                var basePart = Find(boatV1, "BoatBase");
                if (basePart != null) { var b = CombinedBounds(basePart); sb.AppendLine($"BoatBase hull worldY=[{b.min.y:F3},{b.max.y:F3}] center={b.center}"); }
                var all = CombinedBounds(boatV1); sb.AppendLine($"BoatV1 all worldY=[{all.min.y:F3},{all.max.y:F3}]");
            }
            foreach (var name in new[] { "Hull", "Player", "Barrel1", "Barrel2", "Barrel3" })
            {
                var t = boat.transform.Find(name);
                if (t != null) sb.AppendLine($"{name} world={t.position} local={t.localPosition}");
            }
            var helm = Object.FindFirstObjectByType<HelmStation>();
            var net = Object.FindFirstObjectByType<NetStation>();
            var harpoon = Object.FindFirstObjectByType<HarpoonStation>();
            if (helm) sb.AppendLine($"Helm world={helm.transform.position}");
            if (net) sb.AppendLine($"Net world={net.transform.position}");
            if (harpoon) sb.AppendLine($"Harpoon world={harpoon.transform.position} launcher={(harpoon.CameraAnchor ? harpoon.CameraAnchor.position.ToString() : "null")}");
            Debug.Log(sb.ToString());
        }

        /// <summary>Палуба персонажа (ГД 2026-12-08): Y на уровень пола (фикс сброса при снятии паузы), зона ходьбы уже под корпус.</summary>
        [MenuItem("Second Catch/Adjust Player Deck")]
        public static void AdjustPlayerDeck()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var boat = Object.FindFirstObjectByType<BoatController>();
                if (boat)
                {
                    var player = boat.transform.Find("Player");
                    if (player != null)
                    {
                        var pp = player.localPosition; pp.y = 0.1f; player.localPosition = pp;
                        var pc = player.GetComponent<PlayerController>();
                        if (pc != null)
                        {
                            using var so = new SerializedObject(pc);
                            so.FindProperty("_deckHalfExtents").vector2Value = new Vector2(0.8f, 1.9f);
                            var sections = so.FindProperty("_walkableSections");
                            for (int i = 0; i < sections.arraySize; i++)
                            {
                                var el = sections.GetArrayElementAtIndex(i);
                                el.FindPropertyRelative("Port").floatValue = Mathf.Max(el.FindPropertyRelative("Port").floatValue, -0.8f);
                                el.FindPropertyRelative("Starboard").floatValue = Mathf.Min(el.FindPropertyRelative("Starboard").floatValue, 0.8f);
                            }
                            so.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"AdjustPlayerDeck {path}: player Y=0.1, deck half extents 0.8/1.9");
            }
        }

        /// <summary>Выравнивание палубы (ГД 2026-12-08): визуал корпуса садится на геймплейную палубу (y=0), бочки/персонаж на пол, доски DEB_ получают FloatingPlank.</summary>
        [MenuItem("Second Catch/Align Deck")]
        public static void AlignDeck()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var boat = Object.FindFirstObjectByType<BoatController>();
                var log = new StringBuilder();
                if (boat)
                {
                    Transform boatV1 = null;
                    foreach (var t in boat.GetComponentsInChildren<Transform>(true)) if (t.name == "BoatV1") { boatV1 = t; break; }
                    if (boatV1 != null)
                    {
                        var basePart = Find(boatV1, "BoatBase");
                        if (basePart != null)
                        {
                            Bounds hull = CombinedBounds(basePart);
                            float hullTopLocal = boat.transform.InverseTransformPoint(new Vector3(hull.center.x, hull.max.y, hull.center.z)).y;
                            var p = boatV1.localPosition; p.y -= hullTopLocal; boatV1.localPosition = p;
                            log.AppendLine($"  BoatV1 hull top -> deck y=0 (localY={p.y:F3})");
                        }
                    }
                    var player = boat.transform.Find("Player");
                    if (player != null) { var pp = player.localPosition; pp.y = 0.1f; player.localPosition = pp; log.AppendLine("  Player -> deck"); }
                    foreach (var cargo in boat.GetComponentsInChildren<CargoHold>(true))
                    {
                        var cp = cargo.transform.localPosition; cp.y = 0.1f; cargo.transform.localPosition = cp;
                    }
                    log.AppendLine("  Barrels -> deck");
                }
                int planks = 0;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    string nl = t.name.ToLower();
                    if (!(nl.Contains("plank") || nl.StartsWith("deb_"))) continue;
                    if (t.GetComponent<FloatingPlank>() != null) continue;
                    if (t.GetComponent<Collider>() == null) t.gameObject.AddComponent<BoxCollider>();
                    t.gameObject.AddComponent<FloatingPlank>();
                    planks++;
                }
                log.AppendLine($"  Planks tagged: {planks}");
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"AlignDeck {path}:\n{log}");
            }
        }

        /// <summary>C2: назначает FloatingPlank всем плавающим доскам (имя содержит plank) + коллайдер для гарпуна.</summary>
        [MenuItem("Second Catch/Add Floating Planks")]
        public static void AddFloatingPlanks()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/HomeShallows.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            int count = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                string nl = t.name.ToLower();
                if (!(nl.Contains("plank") || nl.StartsWith("deb_"))) continue;
                var go = t.gameObject;
                if (go.GetComponent<FloatingPlank>() != null) continue;
                if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>();
                go.AddComponent<FloatingPlank>();
                count++;
            }
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"AddFloatingPlanks: {count} planks");
        }

        /// <summary>B4: тайминги респавна косяков — ближние 4 от порта 10 мин (600 с), прочие 20 мин (1200 с).</summary>
        [MenuItem("Second Catch/Set School Respawn")]
        public static void SetSchoolRespawn()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/HomeShallows.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            var port = GameObject.Find("PortZone");
            Vector3 portPos = port != null ? port.transform.position : Vector3.zero;
            var schools = Object.FindObjectsByType<FishSchool>(FindObjectsInactive.Include)
                .OrderBy(s => (s.transform.position - portPos).sqrMagnitude).ToArray();
            for (int i = 0; i < schools.Length; i++)
            {
                using var so = new SerializedObject(schools[i]);
                so.FindProperty("_respawnSeconds").floatValue = i < 4 ? 600f : 1200f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"SetSchoolRespawn: {schools.Length} schools, nearest 4 -> 600s, rest -> 1200s");
        }

        /// <summary>B4: длина суток 20 минут (1200 с) в сцене HomeShallows.</summary>
        public static void SetDayLength()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/HomeShallows.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            foreach (var day in Object.FindObjectsByType<SecondCatch.World.DayNightCycle>(FindObjectsInactive.Include))
            {
                using var so = new SerializedObject(day);
                so.FindProperty("dayLengthInSeconds").floatValue = 1200f;
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("DayNightCycle dayLengthInSeconds -> 1200");
            }
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Фаза A сцена: лодка +20% (корень Boat), персонаж +30%, проводка второй бочки (скрывается до покупки).</summary>
        public static void PhaseAScene()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var boat = Object.FindFirstObjectByType<BoatController>();
                var log = new StringBuilder();
                if (boat)
                {
                    boat.transform.localScale *= 1.2f;
                    log.AppendLine($"  Boat root scale x1.2 -> {boat.transform.localScale}");
                    var player = boat.transform.Find("Player");
                    if (player != null) { player.localScale *= 1.3f / 1.2f; log.AppendLine($"  Player +30% total -> {player.localScale}"); }
                    foreach (var cargo in boat.GetComponentsInChildren<CargoHold>(true))
                    {
                        if (cargo.BarrelIndex != 1) continue;
                        var body = cargo.transform.Find("BarrelBody");
                        if (body == null) continue;
                        using var so = new SerializedObject(cargo);
                        so.FindProperty("_purchasedModel").objectReferenceValue = body.gameObject;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        log.AppendLine("  Barrel2 visual wired to _purchasedModel (hidden until bought)");
                    }
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"PhaseAScene {path}:\n{log}");
            }
        }

        /// <summary>Сажает лодку в воду (BoatV1 localY=-0.99) и скрывает лишние greybox-кубы (консоль руля, маркеры ремонта) — только рендереры, коллайдеры сохраняются.</summary>
        public static void FixBoatAndCubes()
        {
            var hide = new HashSet<string> { "SteeringConsole", "RepairStationLeftMarker", "RepairStationRightMarker" };
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var boat = Object.FindFirstObjectByType<BoatController>();
                var log = new StringBuilder();
                if (boat)
                {
                    foreach (var t in boat.GetComponentsInChildren<Transform>(true))
                        if (t.name == "BoatV1")
                        {
                            var p = t.localPosition; p.y = -0.99f; t.localPosition = p;
                            log.AppendLine($"  BoatV1 localY -> -0.99");
                        }
                    foreach (var r in boat.GetComponentsInChildren<Renderer>(true))
                        if (hide.Contains(r.name)) { r.enabled = false; log.AppendLine($"  hide {r.name}"); }
                }
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"FixBoatAndCubes {path}:\n{log}");
            }
        }

        /// <summary>Проверка критических ссылок Tutorial после чистки.</summary>
        public static void VerifyTutorialRefs()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Tutorial.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            var critical = new HashSet<string> { "_coastHull", "_waves", "_wind", "_movementReference", "_player", "_cargoHold",
                "_cameraController", "_frontLeft", "_frontRight", "_rearLeft", "_rearRight", "_boat", "_rudderVisual",
                "_sailVisual", "_autoTrim", "_islandCenter", "_voyage", "_rowing", "_sail", "_snake", "_sailor", "_fishing" };
            var sb = new StringBuilder();
            sb.AppendLine("=== TUTORIAL BROKEN CRITICAL REFS ===");
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (mb == null) continue;
                using var so = new SerializedObject(mb);
                var prop = so.GetIterator();
                bool enter = true;
                while (prop.NextVisible(enter))
                {
                    enter = false;
                    if (prop.propertyType == SerializedPropertyType.ObjectReference && critical.Contains(prop.name) && prop.objectReferenceValue == null)
                        sb.AppendLine($"  NULL {mb.GetType().Name}.{prop.name} on '{mb.gameObject.name}'");
                }
            }
            sb.AppendLine("=== TUTORIAL ROOT OBJECTS ===");
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.parent == null))
                sb.AppendLine($"  {t.name}");
            Debug.Log(sb.ToString());
        }

        /// <summary>Аудит функционала: пустые критические ссылки скриптов, ватерлиния лодки, видимые greybox-кубы.</summary>
        public static void AuditRefs()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/HomeShallows.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            var critical = new HashSet<string> { "_coastHull", "_waves", "_wind", "_movementReference", "_player", "_cargoHold",
                "_cameraController", "_frontLeft", "_frontRight", "_rearLeft", "_rearRight", "_boat", "_rudderVisual",
                "_sailVisual", "_autoTrim", "_islandCenter", "_netVisual", "_cameraAnchor", "_visualRoot", "_target" };
            var sb = new StringBuilder();
            sb.AppendLine("=== BROKEN CRITICAL REFS ===");
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (mb == null) continue;
                using var so = new SerializedObject(mb);
                var prop = so.GetIterator();
                bool enter = true;
                while (prop.NextVisible(enter))
                {
                    enter = false;
                    if (prop.propertyType == SerializedPropertyType.ObjectReference && critical.Contains(prop.name) && prop.objectReferenceValue == null)
                        sb.AppendLine($"  NULL {mb.GetType().Name}.{prop.name} on '{mb.gameObject.name}'");
                }
            }
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat)
            {
                Transform boatV1 = null;
                foreach (var t in boat.GetComponentsInChildren<Transform>(true)) if (t.name == "BoatV1") { boatV1 = t; break; }
                sb.AppendLine("=== BOAT WATERLINE ===");
                sb.AppendLine($"  Boat root worldY={boat.transform.position.y:F3}");
                if (boatV1) { var b = CombinedBounds(boatV1); sb.AppendLine($"  BoatV1 boundsY=[{b.min.y:F3},{b.max.y:F3}] localY={boatV1.localPosition.y:F3}"); }
                var sea = GameObject.Find("SeaSurface");
                if (sea) sb.AppendLine($"  SeaSurface worldY={sea.transform.position.y:F3}");
                sb.AppendLine("=== VISIBLE GREYBOX UNDER BOAT ===");
                foreach (var r in boat.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name;
                    if (r.enabled && (n.Contains("Cube") || n.Contains("Console") || n.Contains("Marker") || n.Contains("Beam") || n.Contains("Cloth") || n.Contains("Mast")))
                        sb.AppendLine($"  VISIBLE {n} (parent={r.transform.parent?.name})");
                }
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>Аудит иерархии: помечает именованные кандидаты и чистый декор (без скрипта/коллайдера/ссылок). Ссылки собираются из всех MonoBehaviour сцен.</summary>
        public static void AuditObjects()
        {
            var scenes = new[]
            {
                "Assets/_Project/Scenes/HomeShallows.unity",
                "Assets/_Project/Scenes/Tutorial.unity",
            };
            foreach (var path in scenes)
            {
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var referenced = new HashSet<Object>();
                foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                {
                    if (mb == null) continue;
                    using var so = new SerializedObject(mb);
                    var prop = so.GetIterator();
                    bool enter = true;
                    while (prop.NextVisible(enter))
                    {
                        enter = false;
                        if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue != null)
                            referenced.Add(prop.objectReferenceValue);
                    }
                }
                var sb = new StringBuilder();
                sb.AppendLine($"=== AUDIT {path} (referenced objects: {referenced.Count}) ===");
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    var go = t.gameObject;
                    var comps = go.GetComponents<Component>();
                    bool hasScript = false, hasCollider = false, hasRenderer = false;
                    var typeNames = new List<string>();
                    foreach (var c in comps)
                    {
                        if (c == null) { typeNames.Add("MISSING"); continue; }
                        typeNames.Add(c.GetType().Name);
                        if (c is MonoBehaviour) hasScript = true;
                        if (c is Collider) hasCollider = true;
                        if (c is Renderer) hasRenderer = true;
                    }
                    bool isRef = referenced.Contains(go) || referenced.Contains(t) || comps.Any(c => c != null && referenced.Contains(c));
                    string n = t.name;
                    bool named = n.Contains("BUOY") || n.Contains("Harbor_post") || n.Contains("Dock Marker") || n == "PortDock"
                        || n == "IslandBase" || n == "IslandCenter" || n == "HomeIsland" || n.Contains("Marker") || n.Contains("Placeholder");
                    bool decor = !hasScript && !hasCollider && !isRef && hasRenderer;
                    if (named || decor)
                        sb.AppendLine($"{(decor ? "[DECOR]" : "[NAMED]")} {n} active={go.activeSelf} ref={isRef} comps=[{string.Join(",", typeNames)}] parent={(t.parent ? t.parent.name : "root")}");
                }
                Debug.Log(sb.ToString());
            }
        }

        /// <summary>Диагностика уровня: мировые высоты и коллайдеры воды, лодки, косяков, рифов, террейнов — для выравнивания плоскости.</summary>
        public static void DiagnoseLevel()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/HomeShallows.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            var sb = new StringBuilder();
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat)
            {
                sb.AppendLine($"Boat root world={boat.transform.position.ToString("F2")}");
                using var so = new SerializedObject(boat);
                var hull = so.FindProperty("_coastHull").objectReferenceValue as Collider;
                if (hull) sb.AppendLine($"Boat hull collider Y=[{hull.bounds.min.y:F2},{hull.bounds.max.y:F2}]");
                var buoy = boat.GetComponent<BoatBuoyancy>();
                if (buoy) sb.AppendLine($"BoatBuoyancy draft/support present");
            }
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                string n = t.name;
                bool match = n.Contains("Reef") || n.Contains("Rock") || n.Contains("School") || n.Contains("Spawn")
                    || n.Contains("TERR") || n.Contains("Obstacle") || n.Contains("SeaSurface") || n.Contains("Island")
                    || n.Contains("Port") || n == "Sea" || n.Contains("LVL");
                if (!match) continue;
                var r = t.GetComponent<Renderer>();
                var col = t.GetComponent<Collider>();
                string rb = r ? $" rendY=[{r.bounds.min.y:F2},{r.bounds.max.y:F2}]" : "";
                string cb = col ? $" colY=[{col.bounds.min.y:F2},{col.bounds.max.y:F2}]" : "";
                sb.AppendLine($"{n} worldY={t.position.y:F2}{rb}{cb} parent={(t.parent ? t.parent.name : "root")}");
            }
            Debug.Log(sb.ToString());
        }

        private static Bounds CombinedBounds(Transform root)
        {
            Bounds b = default;
            bool has = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>Диагностика: границы частей BoatV1 в начале координат (масштаб 1, поворот 0), чтобы вычислить смещение геометрии.</summary>
        public static void DiagnoseBoat()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            if (model == null) { Debug.LogError("Model not found: " + Model); return; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            var sb = new StringBuilder();
            sb.AppendLine("=== BoatV1 parts at origin (scale 1, rot 0) ===");
            Bounds combined = default;
            bool has = false;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                sb.AppendLine($"{r.name}: center={r.bounds.center.ToString("F3")} size={r.bounds.size.ToString("F3")} enabled={r.enabled}");
                if (!has) { combined = r.bounds; has = true; }
                else combined.Encapsulate(r.bounds);
            }
            if (has) sb.AppendLine($"COMBINED: center={combined.center.ToString("F3")} size={combined.size.ToString("F3")}");
            sb.AppendLine("=== hierarchy local transforms ===");
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                sb.AppendLine($"{t.name}: localPos={t.localPosition.ToString("F3")} localRot={t.localEulerAngles.ToString("F3")} localScale={t.localScale.ToString("F3")}");
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(inst);
        }

        private static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = Find(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static void HideRenderers(Transform transform)
        {
            if (transform == null) return;
            foreach (var renderer in transform.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        }

        private static void ShowRenderers(Transform transform)
        {
            if (transform == null) return;
            foreach (var renderer in transform.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
        }
    }
}
