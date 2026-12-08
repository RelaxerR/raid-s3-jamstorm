using UnityEngine;

namespace SecondCatch.World
{
    /// <summary>Синхронизирует солнце и дневную/ночную панорамы текущей морской сцены.</summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        private static readonly int Blend = Shader.PropertyToID("_Blend");

        [SerializeField, Min(1)] private float dayLengthInSeconds = 1200f;
        [SerializeField, Range(0, 1)] private float timeOfDay = 0.4f;
        [SerializeField] private Light directionalLight;
        [SerializeField] private AnimationCurve skyboxBlendCurve = AnimationCurve.Linear(0, 0, 1, 1);
        [SerializeField] private Gradient lightColor = new();
        [SerializeField] private AnimationCurve lightIntensity = AnimationCurve.Linear(0, 0.2f, 1, 1);

        private Material _originalSky;
        private Material _visibleSky;

        private void OnEnable()
        {
            _originalSky = RenderSettings.skybox;
            if (directionalLight == null || _originalSky == null || !_originalSky.HasProperty(Blend))
            {
                Debug.LogError("DayNightCycle requires a sun and a scene skybox with a _Blend property.", this);
                enabled = false;
                return;
            }

            _visibleSky = new Material(_originalSky);
            RenderSettings.skybox = _visibleSky;
            ApplyPhase();
        }

        private void Update()
        {
            timeOfDay = Mathf.Repeat(timeOfDay + Time.deltaTime / Mathf.Max(1f, dayLengthInSeconds), 1f);
            ApplyPhase();
        }

        private void ApplyPhase()
        {
            // Полдень в 0.5, полночь в 0 и 1. На границе цикла освещение непрерывно.
            float night = (1f + Mathf.Cos(timeOfDay * 2f * Mathf.PI)) * 0.5f;
            directionalLight.transform.rotation = Quaternion.Euler(timeOfDay * 360f - 90f, 170f, 0f);
            directionalLight.color = lightColor.Evaluate(night);
            directionalLight.intensity = lightIntensity.Evaluate(1f - night);
            _visibleSky.SetFloat(Blend, skyboxBlendCurve.Evaluate(night));
        }

        private void OnDisable()
        {
            if (_visibleSky == null) return;
            if (RenderSettings.skybox == _visibleSky) RenderSettings.skybox = _originalSky;
            Destroy(_visibleSky);
        }
    }
}
