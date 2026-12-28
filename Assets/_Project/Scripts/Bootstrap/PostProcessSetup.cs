using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Post-procesado moderado (bloom suave, color grading, vineta y profundidad de campo leve) con un Volume global de URP.
    /// Usa reflexion para no romper la compilacion si el paquete URP cambia; si algo falla, el juego sigue sin post-proceso.
    /// </summary>
    public static class PostProcessSetup
    {
        static readonly System.Collections.Generic.Dictionary<string, object> Effects = new System.Collections.Generic.Dictionary<string, object>();

        const string Urp = "Unity.RenderPipelines.Universal.Runtime";
        const string CoreRp = "Unity.RenderPipelines.Core.Runtime";

        public static void Apply(UnityEngine.Camera cam)
        {
            if (GraphicsSettings.currentRenderPipeline == null) return; // pipeline integrado: sin Volume
            try
            {
                var volumeType = Type.GetType("UnityEngine.Rendering.Volume, " + CoreRp);
                var profileType = Type.GetType("UnityEngine.Rendering.VolumeProfile, " + CoreRp);
                var camDataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, " + Urp);
                if (volumeType == null || profileType == null || camDataType == null) return;

                var camData = cam.GetComponent(camDataType) ?? cam.gameObject.AddComponent(camDataType);
                camDataType.GetProperty("renderPostProcessing")?.SetValue(camData, true);
                var aaProp = camDataType.GetProperty("antialiasing");
                if (aaProp != null)
                {
                    var aaType = aaProp.PropertyType;
                    aaProp.SetValue(camData, Enum.Parse(aaType, "SubpixelMorphologicalAntiAliasing"));
                }

                var go = new GameObject("PostProcessVolume");
                var volume = go.AddComponent(volumeType);
                volumeType.GetProperty("isGlobal").SetValue(volume, true);
                var profile = ScriptableObject.CreateInstance(profileType);
                var add = profileType.GetMethod("Add", new[] { typeof(Type), typeof(bool) });

                object Add(string typeName) { var c = add.Invoke(profile, new object[] { Type.GetType("UnityEngine.Rendering.Universal." + typeName + ", " + Urp), true }); Effects[typeName] = c; return c; }

                var bloom = Add("Bloom");
                Set(bloom, "intensity", 0.45f); Set(bloom, "threshold", 0.9f); Set(bloom, "scatter", 0.7f);
                Set(bloom, "tint", new Color(1f, 0.92f, 0.8f));

                var color = Add("ColorAdjustments");
                Set(color, "postExposure", 0.3f); Set(color, "contrast", 22f); Set(color, "saturation", 6f);
                Set(color, "colorFilter", new Color(1f, 0.96f, 0.9f));

                var split = Add("SplitToning");          // sombras frias y luces calidas: la base del "look" de pelicula
                Set(split, "shadows", new Color(0.30f, 0.38f, 0.55f)); Set(split, "highlights", new Color(1f, 0.86f, 0.66f)); Set(split, "balance", 0f);

                var vignette = Add("Vignette");
                Set(vignette, "intensity", 0.32f); Set(vignette, "smoothness", 0.5f);

                var tone = Add("Tonemapping");
                SetEnum(tone, "mode", "ACES");

                var dof = Add("DepthOfField");
                SetEnum(dof, "mode", "Gaussian");
                Set(dof, "gaussianStart", 45f); Set(dof, "gaussianEnd", 160f); Set(dof, "gaussianMaxRadius", 0.8f);

                volumeType.GetProperty("sharedProfile").SetValue(volume, profile);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PostProcess] No se pudo configurar el post-procesado: " + e.Message);
            }
        }

        /// <summary>
        /// Correccion de color segun el momento: de noche mas azul, apagada y un poco mas clara; al atardecer calida y con mas contraste;
        /// con lluvia o niebla (cielo cubierto) mas gris. Se llama cada cuadro desde DayNightCycle.
        /// </summary>
        public static void Grade(float night, float warm, float overcast)
        {
            night = Mathf.Clamp01(night); warm = Mathf.Clamp01(warm); overcast = Mathf.Clamp01(overcast);
            if (!Effects.TryGetValue("ColorAdjustments", out var color) || color == null) return;
            Set(color, "postExposure", 0.3f + night * 0.55f - overcast * 0.1f);
            Set(color, "contrast", 22f + warm * 8f - overcast * 10f - night * 6f);
            Set(color, "saturation", 6f + warm * 8f - night * 16f - overcast * 22f);
            Color day = Color.Lerp(new Color(1f, 0.96f, 0.9f), new Color(1f, 0.86f, 0.72f), warm);
            Color moon = new Color(0.78f, 0.88f, 1.12f);
            Set(color, "colorFilter", Color.Lerp(day, moon, night));
            if (Effects.TryGetValue("SplitToning", out var split) && split != null)
            {
                Set(split, "shadows", Color.Lerp(new Color(0.30f, 0.38f, 0.55f), new Color(0.22f, 0.30f, 0.62f), night));
                Set(split, "highlights", Color.Lerp(new Color(1f, 0.90f, 0.78f), new Color(1f, 0.78f, 0.55f), warm));
            }
            if (Effects.TryGetValue("Bloom", out var bloom) && bloom != null) Set(bloom, "intensity", 0.45f + night * 0.25f);   // las luces de noche brillan mas
        }

        /// <summary>Enciende o apaga un efecto del Volume global ("DepthOfField", "Bloom", "Vignette"...). Si no existe, no hace nada.</summary>
        public static void SetEffect(string typeName, bool on)
        {
            if (!Effects.TryGetValue(typeName, out var c) || c == null) return;
            var t = c.GetType();
            var f = t.GetField("active");
            if (f != null) { f.SetValue(c, on); return; }
            t.GetProperty("active")?.SetValue(c, on);
        }

        static void Set(object component, string field, object value)
        {
            if (component == null) return;
            var f = component.GetType().GetField(field);
            var param = f?.GetValue(component);
            var m = param?.GetType().GetMethod("Override", new[] { value.GetType() });
            m?.Invoke(param, new[] { value });
        }

        static void SetEnum(object component, string field, string enumName)
        {
            if (component == null) return;
            var f = component.GetType().GetField(field);
            var param = f?.GetValue(component);
            if (param == null) return;
            var valueType = param.GetType().BaseType.GetGenericArguments()[0];
            var m = param.GetType().GetMethod("Override", new[] { valueType });
            m?.Invoke(param, new[] { Enum.Parse(valueType, enumName) });
        }
    }
}
