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

            Sample(sb, "CURRENT_RENAMED_HUMANOID", "Assets/_Project/Art/Models/Fisherman/Animations/Dwarf Walk.fbx");

            const string tmpDir = "Assets/_Project/Art/TempDiag";
            Directory.CreateDirectory(tmpDir);
            File.Copy(@"C:\Users\Пользователь\Downloads\Walking (1).fbx", tmpDir + "/walk1_native.fbx", true);
            AssetDatabase.ImportAsset(tmpDir + "/walk1_native.fbx");
            var imp = (ModelImporter)AssetImporter.GetAtPath(tmpDir + "/walk1_native.fbx");
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.SaveAndReimport();
            Sample(sb, "NATIVE_GENERIC", tmpDir + "/walk1_native.fbx");
            imp.animationType = ModelImporterAnimationType.Human;
            imp.SaveAndReimport();
            Sample(sb, "NATIVE_HUMANOID", tmpDir + "/walk1_native.fbx");
            File.Copy(@"C:\Users\Пользователь\Desktop\Raid3\raid-s3-jamstorm\.qwen\tmp\dwarfwalk_old_good.fbx", tmpDir + "/old_good.fbx", true);
            AssetDatabase.ImportAsset(tmpDir + "/old_good.fbx");
            Sample(sb, "OLD_GOOD_HUMANOID", tmpDir + "/old_good.fbx");

            Debug.Log("ANIMDIAG_BEGIN\n" + sb + "ANIMDIAG_END");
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
