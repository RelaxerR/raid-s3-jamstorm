using SecondCatch.Application;
using UnityEngine;
namespace SecondCatch.UI
{
    /// <summary>Главное меню, запуск Boot и подсказка возврата из рейса.</summary>
    public sealed class SceneFlowPanel : MonoBehaviour
    {
        private void OnGUI()
        {
            var app = GameApplication.Instance;
            var sea = GetComponent<HomeShallowsController>();
            if (app != null && sea == null && GetComponent<HomePortController>() != null) return;
            if (app == null)
            {
                GUILayout.BeginArea(new Rect(30, 120, 600, 600));
                GUILayout.Label("Start from Boot to initialize the application.");
                if (GUILayout.Button("Open Boot")) UnityEngine.SceneManagement.SceneManager.LoadScene(GameScenes.Path(GameScenes.BOOT));
                GUILayout.EndArea();
            }
            // Кнопка «Главное меню» на HUD убрана вместе с обработкой клика (ГД 2026-12-10).
        }
    }
}
