using UnityEngine;
using UnityEngine.Rendering;
using HuesoOxido.Core;

namespace HuesoOxido.Survival
{
    /// <summary>Sol, luna, ambiente, niebla y cielo segun la hora y el clima. Arranca en hora dorada.</summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        /// <summary>Se avisa cada cuadro con (noche, calidez del atardecer, cielo cubierto), 0..1, para la correccion de color. Lo conecta el arranque.</summary>
        public static event System.Action<float, float, float> GradeChanged;
        Light _sun, _moon;
        GameClock _clock;
        WeatherModel _weather;
        Material _sky;
        UnityEngine.Camera _cam;
        BiomeProfile _biome = Biomes.Forest;

        static Color C(Rgb c) => new Color(c.R, c.G, c.B);

        static readonly Color SunLow = new Color(1.00f, 0.50f, 0.20f);
        static readonly Color SunHigh = new Color(1.00f, 0.96f, 0.88f);
        static readonly Color Moon = new Color(0.45f, 0.55f, 0.85f);

        public void Initialize(Light sun, Light moon, GameClock clock, WeatherModel weather, Material skybox, UnityEngine.Camera cam, BiomeProfile biome = null)
        {
            _biome = biome ?? Biomes.Forest;
            _cam = cam;
            _sun = sun; _moon = moon; _clock = clock; _weather = weather; _sky = skybox;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (_sky != null) RenderSettings.skybox = _sky;
            Apply();
        }

        void Update() { if (_clock != null) Apply(); }

        /// <summary>Aplica el estado actual de hora y clima sin esperar a Update (herramientas de Editor).</summary>
        public void ApplyNow() { if (_clock != null) Apply(); }

        void Apply()
        {
            float pitch = (_clock.Hour - 6f) / 24f * 360f;  // 6h: horizonte, 12h: cenit, 18h: horizonte
            float elev = Mathf.Sin(pitch * Mathf.Deg2Rad);
            float light = _weather != null ? _weather.LightMultiplier : 1f;

            float dayAmt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.06f, 0.3f, elev));
            float warm = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.5f, elev));

            _sun.transform.rotation = Quaternion.Euler(Mathf.Max(3f, pitch > 180f ? 3f : pitch), 250f, 0f);
            _sun.color = Color.Lerp(SunHigh, SunLow, warm);
            _sun.intensity = Mathf.Lerp(1.35f, 2.1f, warm) * dayAmt * light * _biome.SunIntensity;
            _sun.enabled = _sun.intensity > 0.01f;

            _moon.transform.rotation = Quaternion.Euler(48f, 140f, 0f);
            _moon.color = Moon;
            _moon.intensity = 0.55f * (1f - dayAmt) * Mathf.Lerp(0.6f, 1f, light);
            _moon.enabled = _moon.intensity > 0.005f;

            var daySky = C(_biome.SkyDay);
            var duskSky = new Color(0.80f, 0.58f, 0.48f);
            var nightSky = new Color(0.10f, 0.13f, 0.24f);          // noche azulada pero con luz suficiente para ver el terreno
            Color sky = Color.Lerp(nightSky, Color.Lerp(daySky, duskSky, warm * 0.8f), dayAmt);
            RenderSettings.ambientSkyColor = sky * light * Mathf.Lerp(1f, 0.8f, warm);
            RenderSettings.ambientEquatorColor = Color.Lerp(sky, new Color(0.55f, 0.50f, 0.42f), 0.35f) * 0.85f * light;
            RenderSettings.ambientGroundColor = C(_biome.AmbientGround) * Mathf.Lerp(0.55f, 1f, dayAmt);

            Color fogDay = Color.Lerp(C(_biome.FogDay), C(_biome.FogDusk), warm * 0.8f);
            RenderSettings.fogColor = Color.Lerp(new Color(0.055f, 0.07f, 0.12f), fogDay, dayAmt) * Mathf.Lerp(0.55f, 1f, light);
            float night = 1f - dayAmt;
            GradeChanged?.Invoke(night, warm, 1f - Mathf.Clamp01(light));
            RenderSettings.fogDensity = (_weather != null ? _weather.FogDensity : 0.006f) * (1f + night * 0.6f) * _biome.FogMultiplier;

            if (_sky == null && _cam != null)
            {
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = RenderSettings.fogColor;
            }
            if (_sky != null)
            {
                if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", Mathf.Lerp(0.08f, 1.15f, dayAmt) * Mathf.Lerp(0.6f, 1f, light));
                if (_sky.HasProperty("_AtmosphereThickness")) _sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(0.7f, 1.1f, warm));
            }
        }
    }
}
