using System.IO;
using UnityEditor;
using UnityEngine;
using HuesoOxido.Detection;

namespace HuesoOxido.Core.EditorTools
{
    /// <summary>
    /// Fotografia el reloj y la brujula 3D (InstrumentVisual) colgados de una camara, con distintas horas y rumbos. Mismo codigo del juego.
    /// Batch: -executeMethod HuesoOxido.Core.EditorTools.InstrumentCheck.RunBatch (HT_INSTR_OUT = carpeta de salida)
    /// </summary>
    public static class InstrumentCheck
    {
        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError("[INSTR] " + e); EditorApplication.Exit(1); }
        }

        static void Run()
        {
            string outDir = System.Environment.GetEnvironmentVariable("HT_INSTR_OUT") ?? Path.Combine(Directory.GetCurrentDirectory(), "InstrumentCheck");
            Directory.CreateDirectory(outDir);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.5f; sun.color = new Color(1f, 0.95f, 0.86f);
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var cam = new GameObject("Cam").AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.30f, 0.42f, 0.28f);
            cam.fieldOfView = 62f; cam.nearClipPlane = 0.02f; cam.farClipPlane = 100f; cam.allowHDR = true;
            PostProcessSetup.Apply(cam);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = new Vector3(0f, -1.7f, 0f); ground.transform.localScale = Vector3.one * 3f;
            ground.GetComponent<MeshRenderer>().sharedMaterial = MaterialUtil.Lit(new Color(0.30f, 0.26f, 0.20f), 0.05f);

            bool watch = true, compass = true; float hour = 17.7f;
            var vis = new GameObject("Instruments").AddComponent<InstrumentVisual>();
            vis.Instant = true; vis.PreviewTime = 0f;
            vis.Initialize(cam.transform, new InstrumentVisual.Deps { WatchOn = () => watch, CompassOn = () => compass, Visible = () => true, Hour = () => hour, Heading = () => cam.transform.eulerAngles.y });
            Capture(cam, Path.Combine(outDir, "warmup.png"));
            var cases = new[] { (17.7f, 47f, true, true, "tardecita_ne"), (9.2f, 0f, true, true, "manana_n"), (22.4f, 228f, true, true, "noche_so"), (12.0f, 90f, true, false, "solo_reloj"), (6.1f, 180f, false, true, "solo_brujula") };
            foreach (var c in cases)
            {
                hour = c.Item1; watch = c.Item3; compass = c.Item4;
                cam.transform.rotation = Quaternion.Euler(0f, c.Item2, 0f);
                vis.Refresh();
                Capture(cam, Path.Combine(outDir, "instr_" + c.Item5 + ".png"));
            }
            Debug.Log("[INSTR] listo");
        }

        static void Capture(UnityEngine.Camera cam, string path) => PreviewRenderer.Capture(cam, path);
    }
}
