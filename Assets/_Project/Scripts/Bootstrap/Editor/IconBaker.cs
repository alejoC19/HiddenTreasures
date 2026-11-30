using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HuesoOxido.Core.EditorTools
{
    /// <summary>
    /// "Fotografia" cada modelo 3D real del juego (pala, pico, linterna...) con fondo transparente y luz de estudio, y guarda el resultado como PNG
    /// para usarlo de icono en los menus: asi el icono de la pala ES la pala del juego, no un dibujo generico.
    /// Batch: -executeMethod HuesoOxido.Core.EditorTools.IconBaker.RunBatch (HT_ICON_OUT = carpeta de salida, HT_ICON_ONLY = lista separada por ;)
    /// </summary>
    public static class IconBaker
    {
        sealed class Part { public string Asset; public Vector3 Pos; public Vector3 Euler; public Part(string a, Vector3? p = null, Vector3? e = null) { Asset = a; Pos = p ?? Vector3.zero; Euler = e ?? Vector3.zero; } }
        sealed class Spec { public string Name; public Part[] Parts; public Vector3 Tilt; public Spec(string n, Vector3 tilt, params Part[] parts) { Name = n; Tilt = tilt; Parts = parts; } }

        static readonly Spec[] Specs =
        {
            new Spec("spade",       new Vector3(8f, 30f, 34f),    new Part("rusted_spade_01")),
            new Spec("pick",        new Vector3(8f, 25f, 38f),    new Part("picke_dirty_01")),
            new Spec("trowel",      new Vector3(-38f, -50f, 0f),  new Part("trowel_01")),
            new Spec("flashlight",  new Vector3(-30f, -55f, 0f),  new Part("small_plastic_torch")),
            new Spec("detector",    new Vector3(8f, 35f, 28f),    new Part("detector")),
            new Spec("brush",       new Vector3(-35f, -55f, 0f),  new Part("tool_brush")),
            new Spec("camera",      new Vector3(-32f, -35f, 0f),  new Part("Camera_01")),
            new Spec("worklight",   new Vector3(-12f, -38f, 0f),  new Part("portable_searchlight")),
            new Spec("home_caravan",    new Vector3(-14f, -38f, 0f), new Part("home_caravan")),
            new Spec("home_cabin_wood", new Vector3(-14f, -38f, 0f), new Part("home_cabin_wood")),
            new Spec("home_cabin_log",  new Vector3(-14f, -38f, 0f), new Part("home_cabin_log")),
            new Spec("compass",     new Vector3(-52f, 0f, 0f),    new Part("instr_compass_base"), new Part("instr_compass_lid"), new Part("instr_compass_needle", null, new Vector3(0f, 20f, 0f))),
        };

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError("[ICON] " + e); EditorApplication.Exit(1); }
        }

        static void Run()
        {
            string outDir = System.Environment.GetEnvironmentVariable("HT_ICON_OUT") ?? Path.Combine(Directory.GetCurrentDirectory(), "Icons3D");
            string only = System.Environment.GetEnvironmentVariable("HT_ICON_ONLY");
            Directory.CreateDirectory(outDir);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.62f, 0.62f);
            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.5f; key.color = new Color(1f, 0.96f, 0.9f); key.shadows = LightShadows.None;
            key.transform.rotation = Quaternion.Euler(40f, 30f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.55f; fill.color = new Color(0.85f, 0.92f, 1f); fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(20f, -140f, 0f);

            var camGo = new GameObject("IconCam");
            var cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true; cam.allowHDR = false; cam.allowMSAA = true; cam.nearClipPlane = 0.01f; cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f); cam.transform.rotation = Quaternion.identity;

            const int size = 512;
            foreach (var spec in Specs)
            {
                if (!string.IsNullOrEmpty(only) && !(";" + only + ";").Contains(";" + spec.Name + ";")) continue;
                var root = new GameObject("Icon_" + spec.Name).transform;
                bool ok = true;
                foreach (var part in spec.Parts)
                {
                    bool caravan = part.Asset == "home_caravan";       // la casilla vieja: mismo envejecido que en el campamento; el baker no tiene reflejos, asi que el metal se ve mate
                    var model = caravan ? ArtLibrary.Get(part.Asset, new Color(0.60f, 0.55f, 0.47f), 0.45f) : ArtLibrary.Get(part.Asset);
                    if (caravan && model != null)
                        foreach (var mt in model.Materials) { mt.DisableKeyword("_METALLICSPECGLOSSMAP"); if (mt.HasProperty("_MetallicGlossMap")) mt.SetTexture("_MetallicGlossMap", null); if (mt.HasProperty("_Smoothness")) mt.SetFloat("_Smoothness", 0.25f); if (mt.HasProperty("_Metallic")) mt.SetFloat("_Metallic", 0.1f);
                            // la chapa metalica sin reflejos del cielo sale casi negra: se aclara (solo para el icono)
                            if (!mt.name.ToLowerInvariant().Contains("glass") && mt.HasProperty("_BaseColor")) { var bc = mt.GetColor("_BaseColor"); mt.SetColor("_BaseColor", mt.mainTexture == null ? new Color(0.95f, 0.92f, 0.86f) : new Color(bc.r * 5f, bc.g * 5f, bc.b * 5f, bc.a)); } }
                    if (model == null) { Debug.LogWarning("[ICON] sin modelo " + part.Asset); ok = false; continue; }
                    var holder = new GameObject(part.Asset).transform;
                    holder.SetParent(root, false);
                    holder.localPosition = part.Pos; holder.localRotation = Quaternion.Euler(part.Euler);
                    for (int i = 0; i < model.Materials.Length; i++)
                    {
                        if (model.Meshes[0][i] == null) continue;
                        var g = new GameObject("m" + i); g.transform.SetParent(holder, false);
                        g.AddComponent<MeshFilter>().sharedMesh = model.Meshes[0][i];
                        g.AddComponent<MeshRenderer>().sharedMaterial = model.Materials[i];
                    }
                }
                if (!ok && root.childCount == 0) { Object.DestroyImmediate(root.gameObject); continue; }
                root.rotation = Quaternion.Euler(spec.Tilt);
                var rs = root.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                root.position -= b.center;                                   // centrado en el origen
                b.center = Vector3.zero;
                cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * 1.12f;

                var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, spec.Name + ".png"), tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
                Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                Object.DestroyImmediate(root.gameObject);
                Debug.Log("[ICON] " + spec.Name + " ok");
            }
            Debug.Log("[ICON] listo");
        }
    }
}
