using System.Collections.Generic;
using System.IO;
using SecondCatch.Boat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SecondCatch.EditorTools
{
    // Снимок для дневника разработки: открывает HomeShallows и рендерит кадр порта в PNG на рабочем столе.
    public static class DevDiaryCapture
    {
        private const string ScenePath = "Assets/_Project/Scenes/HomeShallows.unity";

        [MenuItem("Second Catch/Capture Dev Diary Shot")]
        public static void Capture()
        {
            // Открытие в Single закрывает все загруженные сцены — запоминаем весь набор и возвращаем его после снимка.
            var originalScenes = new List<string>();
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var sc = EditorSceneManager.GetSceneAt(i);
                if (sc.isDirty || string.IsNullOrEmpty(sc.path))
                {
                    Debug.LogWarning("Capture Dev Diary Shot: есть несохранённые сцены — сохраните их перед снимком, чтобы не потерять правки.");
                    return;
                }
                originalScenes.Add(sc.path);
            }
            string activePath = EditorSceneManager.GetActiveScene().path;

            var labelRotations = new List<(Transform transform, Quaternion rotation)>();
            var canvasStates = new List<(Canvas canvas, bool enabled)>();
            RenderTexture previousActive = RenderTexture.active;
            GameObject camGO = null;
            UnityEngine.Camera cam = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                // OceanSystem строит сетку и материал в Awake, который в edit-mode не вызывается — без этого кадр остаётся без воды.
                foreach (var wave in Object.FindObjectsByType<WaveController>(FindObjectsSortMode.None))
                {
                    if (wave.Ocean == null) continue;
                    var so = new SerializedObject(wave);
                    wave.Ocean.ConfigureAmplitudeField(wave.Center,
                        so.FindProperty("_calmRadius").floatValue,
                        so.FindProperty("_maximumForceRadius").floatValue,
                        so.FindProperty("_centerAmplitude").floatValue,
                        so.FindProperty("_outerAmplitude").floatValue);
                }
                foreach (var ocean in Object.FindObjectsByType<OceanSystem>(FindObjectsSortMode.None))
                    ocean.BuildOcean();

                var port = GameObject.Find("PortBuildings");
                Bounds bounds = port != null ? RendererBounds(port) : new Bounds(Vector3.zero, new Vector3(24f, 6f, 24f));
                Vector3 center = bounds.center;

                camGO = new GameObject("DiaryCam");
                cam = camGO.AddComponent<UnityEngine.Camera>();
                cam.fieldOfView = 55f;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 2000f;
                cam.clearFlags = CameraClearFlags.Skybox;
                // Шейдер воды берёт глубину камеры для пены у берега и градиента глубины.
                cam.depthTextureMode |= DepthTextureMode.Depth;
                cam.transform.position = center + new Vector3(-6f, bounds.size.y * 0.5f + 13f, bounds.size.z * 0.5f + 18f);
                cam.transform.LookAt(center + Vector3.up * 1.5f);

                // Подписи зданий — legacy TextMesh: читаемая сторона противоположна +Z, поэтому разворачиваем +Z от камеры кадра.
                foreach (var comp in Object.FindObjectsByType<Component>(FindObjectsSortMode.None))
                {
                    string tn = comp.GetType().Name;
                    if (tn == "TextMesh")
                    {
                        labelRotations.Add((comp.transform, comp.transform.rotation));
                        comp.transform.rotation = Quaternion.LookRotation(comp.transform.position - cam.transform.position);
                    }
                    else if (tn == "TextMeshPro")
                    {
                        labelRotations.Add((comp.transform, comp.transform.rotation));
                        comp.transform.rotation = Quaternion.LookRotation(cam.transform.position - comp.transform.position);
                    }
                }
                // Runtime-UI (панель порта, HUD) в пейзажный кадр не входит: иначе над лодкой висит зеркальная кнопка «В рейс».
                foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    canvasStates.Add((canvas, canvas.enabled));
                    canvas.enabled = false;
                }

                const int w = 1920, h = 1080;
                rt = new RenderTexture(w, h, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();

                string path = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop),
                    "Второй_улов_кадр_v0.3.1.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Debug.Log("Diary shot saved: " + path);
            }
            finally
            {
                // Сцена после снимка остаётся неотличимой от исходной, иначе правки попадут в ассет при следующем сохранении.
                foreach (var (transform, rotation) in labelRotations) transform.rotation = rotation;
                foreach (var (canvas, enabled) in canvasStates) canvas.enabled = enabled;
                if (cam != null) cam.targetTexture = null;
                RenderTexture.active = previousActive;
                if (camGO != null) Object.DestroyImmediate(camGO);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (tex != null) Object.DestroyImmediate(tex);

                // Возвращаем исходный набор сцен и активную сцену; сцена снимка не сохраняется.
                EditorSceneManager.OpenScene(originalScenes[0], OpenSceneMode.Single);
                for (int i = 1; i < originalScenes.Count; i++)
                    EditorSceneManager.OpenScene(originalScenes[i], OpenSceneMode.Additive);
                var active = EditorSceneManager.GetSceneByPath(activePath);
                if (active.IsValid()) EditorSceneManager.SetActiveScene(active);
            }
        }

        private static Bounds RendererBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(root.transform.position, new Vector3(24f, 6f, 24f));
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
