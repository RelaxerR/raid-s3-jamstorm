using System.Collections.Generic;
using System.Linq;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SecondCatch.EditorTools
{
    /// <summary>Собирает обучающую сцену из копии моря: чекпоинты, рифы-змейка, моряк на досках и серый островок.</summary>
    public static class TutorialSceneBuilder
    {
        private const string Source = "Assets/_Project/Scenes/HomeShallows.unity";
        private const string Target = "Assets/_Project/Scenes/Tutorial.unity";

        [MenuItem("Second Catch/Open Tutorial Scene")]
        public static void OpenTutorial() => EditorSceneManager.OpenScene(Target, OpenSceneMode.Single);

        [MenuItem("Second Catch/Build Tutorial Scene")]
        public static void Build()
        {
            var source = EditorSceneManager.OpenScene(Source, OpenSceneMode.Single);
            // Overwrite the scene asset in place so the build settings still point to its existing GUID.
            if (!EditorSceneManager.SaveScene(source, Target, saveAsCopy: true))
                throw new System.InvalidOperationException("Could not create Tutorial from HomeShallows.");
            var scene = EditorSceneManager.OpenScene(Target, OpenSceneMode.Single);

            var voyage = Object.FindFirstObjectByType<HomeShallowsController>();
            var boat = Object.FindFirstObjectByType<BoatController>();
            var schools = Object.FindObjectsByType<FishSchool>(FindObjectsInactive.Include)
                .OrderBy(school => school.SchoolId).ToArray();
            if (voyage == null || boat == null || schools.Length == 0)
                throw new System.InvalidOperationException("Tutorial source scene lacks voyage/boat/schools.");

            Vector3 spawn = boat.transform.position;
            Vector3 school = schools[0].transform.position;
            Vector3 route = school - spawn;
            route.y = 0f;
            float length = Mathf.Max(60f, route.magnitude);
            Vector3 dir = route.sqrMagnitude > 0.01f ? route.normalized : boat.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float y = spawn.y;

            Material grey = MakeMaterial("TutorialGrey", new Color(0.45f, 0.47f, 0.5f));
            Material buoy = MakeMaterial("TutorialBuoy", new Color(0.95f, 0.55f, 0.15f));
            Material wood = MakeMaterial("TutorialWood", new Color(0.55f, 0.4f, 0.25f));

            var root = new GameObject("Tutorial");
            var rowing = new[] { spawn + dir * 10f, spawn + dir * 18f, spawn + dir * 26f };
            var sail = new[]
            {
                spawn + dir * (length * 0.35f) + side * 6f,
                spawn + dir * (length * 0.5f) - side * 6f,
                spawn + dir * (length * 0.65f) + side * 6f,
            };
            var snake = new[]
            {
                spawn + dir * (length * 0.72f) - side * 4f,
                spawn + dir * (length * 0.8f) + side * 4f,
                spawn + dir * (length * 0.88f) - side * 4f,
            };
            Vector3 sailorSpot = spawn + dir * (length * 0.94f) + side * 9f;

            var rowingBuoys = rowing.Select(point => Buoy(root.transform, point, y, buoy)).ToArray();
            var sailBuoys = sail.Select(point => Buoy(root.transform, point, y, buoy)).ToArray();
            var snakeBuoys = snake.Select(point => Buoy(root.transform, point, y, buoy)).ToArray();

            foreach (Vector3 point in sail)
            {
                Reef(root.transform, point + side * 9f, y, grey);
                Reef(root.transform, point - side * 9f, y, grey);
            }
            foreach (Vector3 point in snake)
            {
                Reef(root.transform, point + side * 9f + dir * 2f, y, grey);
                Reef(root.transform, point - side * 9f - dir * 2f, y, grey);
                Reef(root.transform, point + dir * 6f, y, grey);
            }

            Transform sailor = Sailor(root.transform, sailorSpot, y, wood);
            Island(root.transform, sailorSpot + side * 16f, y, grey, wood);
            var fishing = new GameObject("FishingAnchor").transform;
            fishing.SetParent(root.transform);
            fishing.position = school;

            var controller = root.AddComponent<TutorialController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_voyage").objectReferenceValue = voyage;
            so.FindProperty("_boat").objectReferenceValue = boat;
            SetArray(so, "_rowing", rowingBuoys);
            SetArray(so, "_sail", sailBuoys);
            SetArray(so, "_snake", snakeBuoys);
            so.FindProperty("_sailor").objectReferenceValue = sailor;
            so.FindProperty("_fishing").objectReferenceValue = fishing;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(entry => entry.path == Target)) scenes.Add(new EditorBuildSettingsScene(Target, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Tutorial scene built: {Target}, checkpoints {rowingBuoys.Length + sailBuoys.Length + snakeBuoys.Length}.");
        }

        private static void SetArray(SerializedObject so, string name, Transform[] values)
        {
            var property = so.FindProperty(name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static Material MakeMaterial(string name, Color color)
        {
            string path = $"Assets/_Project/Art/Materials/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Transform Buoy(Transform parent, Vector3 position, float y, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "TutorialBuoy";
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(position.x, y + 1f, position.z);
            go.transform.localScale = new Vector3(1.2f, 2.5f, 1.2f);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        private static void Reef(Transform parent, Vector3 position, float y, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "TutorialReef";
            // Слой штатных рифов: матрица коллизий корпуса настроена на VoyageCoast.
            go.layer = LayerMask.NameToLayer("VoyageCoast");
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(position.x, y, position.z);
            go.transform.localScale = new Vector3(4f, 3f, 4f);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 90f), 0f);
            var collider = go.GetComponent<BoxCollider>();
            collider.isTrigger = true;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            var damage = go.AddComponent<BoatDamageSource>();
            using var so = new SerializedObject(damage);
            so.FindProperty("_type").enumValueIndex = (int)BoatObstacleType.Reef;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Sailor(Transform parent, Vector3 position, float y, Material wood)
        {
            var poi = new GameObject("SailorPOI");
            poi.transform.SetParent(parent);
            poi.transform.position = new Vector3(position.x, y, position.z);
            for (int i = 0; i < 2; i++)
            {
                var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plank.name = "Plank";
                plank.transform.SetParent(poi.transform);
                plank.transform.localPosition = new Vector3(i * 1.4f - 0.7f, 0.2f, 0f);
                plank.transform.localScale = new Vector3(1.2f, 0.25f, 3f);
                Object.DestroyImmediate(plank.GetComponent<Collider>());
                plank.GetComponent<MeshRenderer>().sharedMaterial = wood;
            }
            var sailor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            sailor.name = "Sailor";
            sailor.transform.SetParent(poi.transform);
            sailor.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            sailor.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            Object.DestroyImmediate(sailor.GetComponent<Collider>());
            sailor.GetComponent<MeshRenderer>().sharedMaterial = wood;
            return poi.transform;
        }

        private static void Island(Transform parent, Vector3 position, float y, Material grey, Material wood)
        {
            var island = new GameObject("TutorialIsland");
            island.transform.SetParent(parent);
            island.transform.position = new Vector3(position.x, y, position.z);
            Block(island.transform, "Ground", Vector3.zero, new Vector3(14f, 1.5f, 14f), grey);
            Block(island.transform, "House", new Vector3(0f, 2.5f, 0f), new Vector3(5f, 3.5f, 5f), grey);
            Block(island.transform, "Roof", new Vector3(0f, 4.6f, 0f), new Vector3(6f, 0.6f, 6f), wood);
            Block(island.transform, "Pier", new Vector3(0f, 0.6f, -9f), new Vector3(2.5f, 0.4f, 8f), wood);
        }

        private static void Block(Transform parent, string name, Vector3 local, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = LayerMask.NameToLayer("VoyageCoast");
            go.transform.SetParent(parent);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
