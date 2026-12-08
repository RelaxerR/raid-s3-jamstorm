using System.Text;
using SecondCatch.Stations;
using UnityEditor;
using UnityEngine;

namespace SecondCatch.EditorTools
{
    /// <summary>Пишет иерархию BoatV1 и ссылки визуала станций в файл, не перезагружая открытую сцену.</summary>
    public static class BoatVisualInspector
    {
        private const string Model = "Assets/_Project/Art/Models/Boat/BoatV1.fbx";
        private const string Report = ".qwen/tmp/boatv1-report.txt";

        [MenuItem("Second Catch/Inspect Boat Visuals")]
        public static void Inspect()
        {
            var builder = new StringBuilder();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            builder.AppendLine("=== BoatV1 model hierarchy (name | localPos | localRot | localScale) ===");
            if (model != null) Log(builder, model.transform, "");
            else builder.AppendLine("MODEL NOT FOUND: " + Model);

            builder.AppendLine();
            builder.AppendLine("=== BoatV1 instances in open scene ===");
            foreach (var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (transform.name.Contains("BoatV1") || transform.name.Contains("BoatPaddle") || transform.name.Contains("BoatTower"))
                    builder.AppendLine(Path(transform));

            builder.AppendLine();
            builder.AppendLine("=== Station visual refs (open scene) ===");
            AppendStation<HelmStation>(builder, "_rudderVisual");
            AppendStation<SailStation>(builder, "_sailVisual");

            var boat = Object.FindFirstObjectByType<SecondCatch.Boat.BoatController>();
            builder.AppendLine();
            builder.AppendLine("=== Boat root hierarchy (open scene) ===");
            if (boat != null) Log(builder, boat.transform, "");
            else builder.AppendLine("BoatController not found in open scene.");

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Report));
            System.IO.File.WriteAllText(Report, builder.ToString());
            Debug.Log("BoatV1 report written to " + Report);
        }

        private static void AppendStation<T>(StringBuilder builder, string field) where T : Component
        {
            var station = Object.FindFirstObjectByType<T>();
            if (station == null) { builder.AppendLine(typeof(T).Name + ": not found"); return; }
            using var so = new SerializedObject(station);
            var reference = so.FindProperty(field)?.objectReferenceValue as Transform;
            builder.AppendLine($"{typeof(T).Name}.{field} = {(reference != null ? Path(reference) : "NULL")}");
        }

        private static void Log(StringBuilder builder, Transform transform, string indent)
        {
            builder.AppendLine($"{indent}{transform.name} | {transform.localPosition} | {transform.localEulerAngles} | {transform.localScale}");
            foreach (Transform child in transform) Log(builder, child, indent + "  ");
        }

        private static string Path(Transform transform)
        {
            string path = transform.name;
            while (transform.parent != null) { transform = transform.parent; path = transform.name + "/" + path; }
            return path;
        }
    }
}
