using System.IO;
using UnityEditor;
using UnityEngine;
using HuesoOxido.Vehicle;

namespace HuesoOxido.Core.EditorTools
{
    /// <summary>
    /// Arma el vehiculo con el MISMO codigo del juego (PlaceholderVehicle.Build) y lo fotografia desde 4 angulos para comprobar
    /// orientacion, ruedas y escala. No es gameplay. Batch: -executeMethod HuesoOxido.Core.EditorTools.VehicleCheck.RunBatch -htvehicle old
    /// (HT_VEHICLE_OUT = carpeta de salida).
    /// </summary>
    public static class VehicleCheck
    {
        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError("[VEHICLE] " + e); EditorApplication.Exit(1); }
        }

        static void Run()
        {
            string outDir = System.Environment.GetEnvironmentVariable("HT_VEHICLE_OUT") ?? Path.Combine(Directory.GetCurrentDirectory(), "VehicleCheck");
            Directory.CreateDirectory(outDir);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.6f; sun.color = new Color(1f, 0.95f, 0.86f); sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var cam = new GameObject("Cam").AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.7f, 0.78f);
            cam.allowHDR = true; cam.fieldOfView = 35f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
            PostProcessSetup.Apply(cam);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 3f;
            ground.GetComponent<MeshRenderer>().sharedMaterial = MaterialUtil.Lit(new Color(0.35f, 0.33f, 0.28f), 0.05f);

            // El suelo de reposo queda 0,402 m bajo el origen del vehiculo: se levanta el vehiculo para que las llantas toquen el plano.
            var root = new GameObject("Vehicle").transform;
            root.position = new Vector3(0f, 0.402f, 0f);
            var mounts = new Vector3[4];
            var pivots = PlaceholderVehicle.Build(root, mounts);
            Debug.Log("[VEHICLE] modo=" + VehicleChoice.Current + " pivotes=" + (pivots == null ? "null" : pivots.Length.ToString()) + " radio=" + PlaceholderVehicle.WheelRadius.ToString("F3"));
            if (pivots != null) for (int i = 0; i < pivots.Length; i++) Debug.Log("[VEHICLE] rueda" + i + " local=" + pivots[i].localPosition.ToString("F3") + " mundo=" + pivots[i].position.ToString("F3"));
            var rs = root.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Debug.Log("[VEHICLE] caja=" + b.size.ToString("F2") + " base=" + b.min.y.ToString("F3"));
            // Vista del conductor (primera persona): la camara en PlaceholderVehicle.DriverEye mirando hacia delante, y un poco a la izquierda y a la derecha
            var drv = root.TransformPoint(PlaceholderVehicle.DriverEye);
            cam.fieldOfView = 72f; cam.nearClipPlane = 0.05f;
            foreach (var (yaw, nm) in new[] { (0f, "driver_0"), (-55f, "driver_izq"), (55f, "driver_der"), (180f, "driver_atras") })
            {
                cam.transform.position = drv; cam.transform.rotation = Quaternion.Euler(4f, yaw, 0f);
                PreviewRenderer.Capture(cam, Path.Combine(outDir, nm + ".png"));
            }
            cam.fieldOfView = 35f;
            Debug.Log("[VEHICLE] ojos del conductor local=" + PlaceholderVehicle.DriverEye.ToString("F3"));
            Vector3[] dirs = { new Vector3(0.8f, 0.3f, 1f), new Vector3(-0.9f, 0.25f, -0.8f), new Vector3(1f, 0.05f, 0f), new Vector3(0f, 0.08f, 1f) };
            float dist = b.size.magnitude / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 1.15f;
            for (int v = 0; v < dirs.Length; v++)
            {
                cam.transform.position = b.center + dirs[v].normalized * dist; cam.transform.LookAt(b.center);
                PreviewRenderer.Capture(cam, Path.Combine(outDir, "vehicle_" + v + ".png"));
            }
        }
    }
}
