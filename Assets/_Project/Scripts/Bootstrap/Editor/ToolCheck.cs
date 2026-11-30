using System.IO;
using UnityEditor;
using UnityEngine;
using HuesoOxido.Detection;

namespace HuesoOxido.Core.EditorTools
{
    /// <summary>
    /// Fotografia las herramientas en primera persona (ToolVisual) con una camara fija: parado y a mitad de un golpe de excavacion.
    /// Batch: -executeMethod HuesoOxido.Core.EditorTools.ToolCheck.RunBatch (HT_TOOLS_OUT = carpeta de salida)
    /// </summary>
    public static class ToolCheck
    {
        sealed class FakeView : IViewState { public ViewMode Mode => ViewMode.FirstPerson; public float FirstPersonWeight => 1f; }
        sealed class FakeDig : IDigActivity { public bool Digging; public bool IsDigging => Digging; public float Progress => 0f; }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError("[TOOLS] " + e); EditorApplication.Exit(1); }
        }

        static void Run()
        {
            string outDir = System.Environment.GetEnvironmentVariable("HT_TOOLS_OUT") ?? Path.Combine(Directory.GetCurrentDirectory(), "ToolCheck");
            Directory.CreateDirectory(outDir);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.5f; sun.color = new Color(1f, 0.95f, 0.86f);
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var cam = new GameObject("Cam").AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.7f, 0.78f);
            cam.fieldOfView = 62f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 100f; cam.allowHDR = true;
            PostProcessSetup.Apply(cam);
            cam.transform.position = new Vector3(0f, 1.7f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 3f;
            ground.GetComponent<MeshRenderer>().sharedMaterial = MaterialUtil.Lit(new Color(0.30f, 0.26f, 0.20f), 0.05f);

            var dig = new FakeDig();
            DigTool current = DigTool.Shovel;
            var vis = new GameObject("ToolVisual").AddComponent<ToolVisual>();
            vis.Initialize(new FakeView(), cam.transform, dig, () => current);
            PreviewRenderer.Capture(cam, Path.Combine(outDir, "warmup.png"));   // la primera imagen sale sin las texturas/sombras listas
            foreach (DigTool t in new[] { DigTool.Shovel, DigTool.Pick, DigTool.Trowel })
            {
                current = t;
                dig.Digging = false; vis.PreviewTime = 0.4f; vis.Refresh();
                PreviewRenderer.Capture(cam, Path.Combine(outDir, "fp_" + t + "_idle.png"));
                dig.Digging = true; vis.PreviewTime = 0.55f * 0.25f; vis.Refresh();     // golpe arriba
                PreviewRenderer.Capture(cam, Path.Combine(outDir, "fp_" + t + "_up.png"));
                vis.PreviewTime = 0.55f * 0.75f; vis.Refresh();                           // golpe abajo
                PreviewRenderer.Capture(cam, Path.Combine(outDir, "fp_" + t + "_down.png"));
            }
            Debug.Log("[TOOLS] listo");
        }
    }
}
