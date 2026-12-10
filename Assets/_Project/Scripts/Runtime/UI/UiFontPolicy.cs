using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Единый шрифт и шкала UI на всех сценах (ГД 2026-12-10): Templegarten, заголовки 40, текст 30.
    /// Покрывает сериализованные Text префабов и сцен; код-UI нормализуется в UiFactory.</summary>
    public static class UiFontPolicy
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded += (scene, _) => Apply(scene);
            for (int i = 0; i < SceneManager.sceneCount; i++) Apply(SceneManager.GetSceneAt(i));
            var runner = new GameObject("UiFontPolicy");
            Object.DontDestroyOnLoad(runner);
            runner.AddComponent<Runner>();
        }

        // Добор Text, созданных в runtime после загрузки сцены (панели, HUD-виджеты).
        private sealed class Runner : MonoBehaviour
        {
            private float _next;
            private void Update()
            {
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 0.5f;
                foreach (var text in Resources.FindObjectsOfTypeAll<Text>())
                {
                    var scene = text.gameObject.scene;
                    if (!scene.IsValid() || !scene.isLoaded) continue;
                    Normalize(text);
                }
            }
        }

        public static void Apply(Scene scene)
        {
            if (!scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var text in root.GetComponentsInChildren<Text>(true))
                    Normalize(text);
        }

        public static void Normalize(Text text)
        {
            if (text == null) return;
            text.font = UiFactory.DefaultFont;
            text.resizeTextForBestFit = false;
            var custom = text.GetComponent<UiFontSize>();
            text.fontSize = custom != null ? custom.size
                : UiFactory.IsHeader(text.name) ? 40 : 30;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }
    }
}
