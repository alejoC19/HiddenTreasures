using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Survival;
using HuesoOxido.UI;

namespace HuesoOxido.Core.EditorTools
{
    /// <summary>
    /// Fotografia el reloj de pulsera y la brujula del HUD sobre un fondo neutro con el MISMO codigo del juego. No es gameplay.
    /// Batch: -executeMethod HuesoOxido.Core.EditorTools.HudCheck.RunBatch (HT_HUD_OUT = carpeta de salida)
    /// </summary>
    public static class HudCheck
    {
        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError("[HUD] " + e); EditorApplication.Exit(1); }
        }

        static void Run()
        {
            string outDir = System.Environment.GetEnvironmentVariable("HT_HUD_OUT") ?? Path.Combine(Directory.GetCurrentDirectory(), "HudCheck");
            Directory.CreateDirectory(outDir);
            var cam = new GameObject("Cam").AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.30f, 0.42f, 0.28f);
            cam.orthographic = true; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f;
            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 10f;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;

            var view = new GameObject("WatchCompass").AddComponent<WatchCompassView>();
            float hour = 17.7f; float heading = 47f;
            var clock = new GameClock(hour, 3);
            view.Initialize(canvas.transform, new WatchCompassView.Deps { Clock = clock, Heading = () => heading, Visible = () => true });
            string[] names = { "tardecita_ne", "manana_n", "noche_so" };
            float[] hours = { 17.7f, 9.2f, 22.4f }; float[] heads = { 47f, 358f, 228f };
            for (int i = 0; i < names.Length; i++)
            {
                clock.Set(hours[i], 3 + i); heading = heads[i];
                view.SetState(true, true); view.Refresh();
                Canvas.ForceUpdateCanvases();
                PreviewRenderer.Capture(cam, Path.Combine(outDir, "hud_" + names[i] + ".png"));
            }
            Debug.Log("[HUD] listo");
        }
    }
}
