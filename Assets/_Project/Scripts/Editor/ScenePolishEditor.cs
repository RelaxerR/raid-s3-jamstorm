using SecondCatch.Boat;
using SecondCatch.Camera;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SecondCatch.EditorTools
{
    /// <summary>Полировка моря: рифы от старта, pivot камеры по центру корпуса, плавное торможение вместо 24 с.</summary>
    public static class ScenePolishEditor
    {
        private const string SeaScene = "Assets/_Project/Scenes/HomeShallows.unity";
        private const string HullPrefab = "Assets/_Project/Prefabs/VoyageHull.prefab";

        [MenuItem("Second Catch/Polish Sea Scene")]
        public static void Polish()
        {
            var hull = AssetDatabase.LoadAssetAtPath<GameObject>(HullPrefab);
            if (hull != null)
            {
                var prefabBoat = hull.GetComponent<BoatController>();
                if (prefabBoat != null) SetDeceleration(prefabBoat, 10f);
                EditorUtility.SetDirty(hull);
            }

            var scene = EditorSceneManager.OpenScene(SeaScene, OpenSceneMode.Single);
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat == null) throw new System.InvalidOperationException("Sea scene lacks BoatController.");
            Vector3 spawn = boat.transform.position;

            int moved = 0;
            foreach (var source in Object.FindObjectsByType<BoatDamageSource>())
            {
                Vector3 delta = source.transform.position - spawn;
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance >= 12f || distance < 0.01f) continue;
                Vector3 target = spawn + delta.normalized * 22f;
                source.transform.position = new Vector3(target.x, source.transform.position.y, target.z);
                moved++;
            }

            Vector3 cameraShift = Vector3.zero;
            var camera = Object.FindFirstObjectByType<BoatCameraController>();
            var renderers = boat.GetComponentsInChildren<Renderer>();
            if (camera != null && renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                Vector3 localCenter = boat.transform.InverseTransformPoint(bounds.center);
                using var so = new SerializedObject(camera);
                var offset = so.FindProperty("_offset");
                Vector3 current = offset.vector3Value;
                Vector3 desired = new Vector3(localCenter.x, current.y, localCenter.z);
                cameraShift = desired - current;
                // Сдвигаем pivot только при заметном смещении центра корпуса, иначе не трогаем настроенный вид.
                if (cameraShift.magnitude > 0.5f)
                {
                    offset.vector3Value = desired;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                else cameraShift = Vector3.zero;
            }

            SetDeceleration(boat, 10f);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Sea polish: reefs moved={moved}, cameraShift={cameraShift}, deceleration=10s.");
        }

        [MenuItem("Second Catch/Open Sea Scene")]
        public static void OpenSea() => EditorSceneManager.OpenScene(SeaScene, OpenSceneMode.Single);

        [MenuItem("Second Catch/Tune Wave Return Current")]
        public static void TuneWaveReturn()
        {
            var scene = EditorSceneManager.OpenScene(SeaScene, OpenSceneMode.Single);
            var waves = Object.FindFirstObjectByType<WaveController>();
            if (waves == null) throw new System.InvalidOperationException("Sea scene lacks WaveController.");
            using var so = new SerializedObject(waves);
            var property = so.FindProperty("_maximumDriftSpeed");
            float old = property.floatValue;
            property.floatValue = 2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Wave return current: _maximumDriftSpeed {old} -> 2 (drift at edge beats full rowing).");
        }

        private static void SetDeceleration(BoatController boat, float seconds)
        {
            using var so = new SerializedObject(boat);
            var property = so.FindProperty("_decelerationTime");
            if (property == null || property.floatValue <= seconds) return;
            property.floatValue = seconds;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(boat);
        }
    }
}
