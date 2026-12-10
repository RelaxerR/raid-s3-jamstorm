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
            GUILayout.BeginArea(sea != null && app != null
                ? new Rect(50, 50, 200, 40)
                : new Rect(30, 120, 600, 600));
            if (app == null)
            {
                GUILayout.Label("Start from Boot to initialize the application.");
                if (GUILayout.Button("Open Boot")) UnityEngine.SceneManagement.SceneManager.LoadScene(GameScenes.Path(GameScenes.BOOT));
                GUILayout.EndArea(); return;
            }
            GUI.enabled = !app.IsLoading;
            if (sea != null && app.Session != null)
            {
                // Подсказки возврата/швартовки живут в rotating-панели HUD под мини-картой (ГД 2026-12-09).
                if (GUILayout.Button("Главное меню", GUILayout.Width(160))) app.OpenMenu();
            }
            GUI.enabled = true;
            GUILayout.EndArea();
        }
    }
}
