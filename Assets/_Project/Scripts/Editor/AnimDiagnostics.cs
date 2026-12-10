using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SecondCatch.EditorTools
{
    /// <summary>Диагностика походки: поза Walk при разных конфигурациях импорта клипа (ГД 2026-12-11).</summary>
    public static class AnimDiagnostics
    {
        private const string ModelPath = "Assets/_Project/Art/Models/Fisherman/Ded_Skined.fbx";
        private const string ControllerPath = "Assets/_Project/Art/Models/Fisherman/Animations/FishermanAnimator.controller";

        public static void Run()
        {
            var sb = new StringBuilder();
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var modelAvatar = modelPrefab.GetComponent<Animator>().avatar;
            sb.AppendLine("MODEL avatar isHuman=" + modelAvatar.isHuman + " valid=" + modelAvatar.isValid);
            var hd = modelAvatar.humanDescription;
            sb.AppendLine("MODEL mapped human bones=" + hd.human.Length);
            foreach (var h in hd.human) sb.AppendLine("  " + h.humanName + " -> " + h.boneName);

            try
            {
                Sample(sb, "CURRENT_DWARF_WALK", "Assets/_Project/Art/Models/Fisherman/Animations/Dwarf Walk.fbx");
                SampleExternal(sb, "-diagnosticNativeWalk", compareRigTypes: true);
                SampleExternal(sb, "-diagnosticReferenceWalk", compareRigTypes: false);
            }
            finally
            {
                Debug.Log("ANIMDIAG_BEGIN\n" + sb + "ANIMDIAG_END");
            }
        }

        private static void SampleExternal(StringBuilder report, string option, bool compareRigTypes)
        {
            var args = System.Environment.GetCommandLineArgs();
            int index = System.Array.IndexOf(args, option);
            if (index < 0) return;
            if (index + 1 >= args.Length || !File.Exists(args[index + 1]))
            {
                report.AppendLine(option + ": sample file not found");
                return;
            }

            string folder = "AnimationDiagnostic-" + System.Guid.NewGuid().ToString("N");
            string path = "Assets/" + folder;
            AssetDatabase.CreateFolder("Assets", folder);
            try
            {
                string sample = path + "/Sample.fbx";
                File.Copy(args[index + 1], sample);
                AssetDatabase.ImportAsset(sample, ImportAssetOptions.ForceSynchronousImport);
                if (!compareRigTypes)
                {
                    Sample(report, "REFERENCE_WALK", sample);
                    return;
                }
                if (AssetImporter.GetAtPath(sample) is not ModelImporter importer)
                {
                    report.AppendLine(option + ": no model importer");
                    return;
                }
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.SaveAndReimport();
                Sample(report, "NATIVE_GENERIC", sample);
                importer.animationType = ModelImporterAnimationType.Human;
                importer.SaveAndReimport();
                Sample(report, "NATIVE_HUMANOID", sample);
            }
            catch (IOException exception)
            {
                report.AppendLine(option + ": " + exception.Message);
            }
            catch (System.UnauthorizedAccessException exception)
            {
                report.AppendLine(option + ": " + exception.Message);
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);
            }
        }

        private static void Sample(StringBuilder sb, string label, string clipPath)
        {
            AnimationClip clip = null;
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(clipPath))
                if (a is AnimationClip c && !c.name.StartsWith("__preview")) { clip = c; break; }
            if (clip == null) { sb.AppendLine("== " + label + " NO CLIP"); return; }
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var inst = Object.Instantiate(modelPrefab);
            var anim = inst.GetComponent<Animator>();
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            var ov = new AnimatorOverrideController(controller);
            ov["Walk"] = clip;
            anim.runtimeAnimatorController = ov;
            anim.Play("Walk", 0, 0.5f);
            anim.Update(0.02f);
            anim.Update(0.02f);
            sb.AppendLine("== " + label + " clipHuman=" + clip.humanMotion + " legacy=" + clip.legacy);
            foreach (var n in new[] { "root", "spine_02.x", "shoulder.l", "arm_stretch.l", "forearm_stretch.l", "hand.l" })
            {
                var t = Find(inst.transform, n);
                if (t == null) { sb.AppendLine("  " + n + " MISSING"); continue; }
                sb.AppendLine("  " + n + " euler=" + t.localEulerAngles.ToString("F1")
                    + " offset=" + (t.position - inst.transform.position).ToString("F3"));
            }
            Object.DestroyImmediate(inst);
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (var c in root.GetComponentsInChildren<Transform>(true))
                if (c.name == name) return c;
            return null;
        }
    }
}
