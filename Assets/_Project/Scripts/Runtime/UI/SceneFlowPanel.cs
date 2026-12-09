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
                ? new Rect(12, Screen.height - 82, Mathf.Min(300f, Screen.width * 0.30f), 80)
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
                // Внутри зоны швартовки команда «вернитесь» противоречила подсказке удержания E (#84).
                if (sea.Voyaging) GUILayout.Label(sea.InBerth
                    ? "Швартовка доступна: удерживайте E у пирса."
                    : sea.DockArmed
                        ? "Вернитесь между тумбами причала."
                        : "Для возврата сначала выведите лодку целиком за тумбы.");
                if (GUILayout.Button("Главное меню", GUILayout.Width(150))) app.OpenMenu();
            }
            GUI.enabled = true;
            GUILayout.EndArea();
        }
    }
}
