using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.UI;

namespace HuesoOxido.Core.EditorTools
{
    /// <summary>
    /// Fotografia la interfaz con el MISMO codigo del juego sobre un fondo de bosque: barra de herramientas, menu radial (rueda y cambio de tecla)
    /// y el menu de pausa con el kit. No es gameplay. Batch: -executeMethod HuesoOxido.Core.EditorTools.HudCheck.RunBatch (HT_HUD_OUT = carpeta de salida)
    /// </summary>
    public static class HudCheck
    {
        sealed class FakeMenu : IMenuActions
        {
            public bool HasSave => true;
            public HuesoOxido.Economy.GarageService Garage => null;
            public float Sensitivity { get; set; } = 1f;
            public string QualityLabel => "Alta";
            public void CycleQuality() { }
            public void StartNewGame() { }
            public void ContinueGame() { }
            public void ContinueFromPause() { }
            public void SaveGame() { }
            public void LoadGame() { }
            public void ReturnToMainMenu() { }
            public void QuitGame() { }
        }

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

            // Equipo: pala gastada en la mano, minipala, pico y lampara comprados, linterna encendida con bateria a medias, ranura 6 vacia, cepillo sin tener
            var loadout = Loadout.ExplorerStart();
            loadout.Grant("eq_trowel"); loadout.Equip("eq_trowel");
            loadout.Grant("eq_pick"); loadout.Grant("eq_worklight");
            var belt = new ToolBelt(loadout);
            belt.Assign(8, EquipmentKind.WorkLight); belt.Assign(5, null);
            belt.TrySelect(3);
            for (int i = 0; i < 8; i++) belt.WearFromDig(EquipmentKind.Shovel, SoilKind.Rocky);
            belt.ToggleLight(); belt.Tick(240f);

            var bar = new GameObject("Hotbar").AddComponent<HotbarView>();
            bar.Initialize(canvas.transform, new HotbarView.Deps { Belt = belt, CompassOn = () => true, WorkLightOn = () => false, Visible = () => true });
            bar.Refresh();
            Shot(cam, outDir, "00_warmup");
            Shot(cam, outDir, "01_barra");

            var radial = new GameObject("Radial").AddComponent<RadialMenuView>();
            radial.Initialize(canvas.transform, new RadialMenuView.Deps { Belt = belt, Input = null, CompassOn = () => true, WorkLightOn = () => false });
            radial.PreviewState(false, -1, 3);
            Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "02_radial_rueda");
            radial.PreviewState(true, 5, 5);
            Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "03_radial_cambiar");
            radial.gameObject.SetActive(false);

            var menuGo = new GameObject("Menu");
            var menu = menuGo.AddComponent<MenuView>();
            menu.Initialize(canvas.transform, new FakeMenu());
            menu.OpenPause();
            Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "04_pausa");
            Debug.Log("[HUD] listo");
        }

        static void Shot(UnityEngine.Camera cam, string dir, string name) => PreviewRenderer.Capture(cam, Path.Combine(dir, name + ".png"));
    }
}
