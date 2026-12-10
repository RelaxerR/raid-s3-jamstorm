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
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) Apply(SceneManager.GetSceneAt(i));
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode _) => Apply(scene);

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
            var font = UiFactory.DefaultFont;
            // Runtime widgets already use the shared font and choose sizes for their own bounds.
            if (text.font == font) return;
            text.font = font;
            text.resizeTextForBestFit = false;
            var custom = text.GetComponent<UiFontSize>();
            text.fontSize = custom != null ? custom.size
                : UiFactory.IsHeader(text.name) ? 40 : 30;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }
    }
}
