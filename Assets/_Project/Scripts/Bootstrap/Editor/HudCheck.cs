using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Collection;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using HuesoOxido.Inventory;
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

        sealed class FakeInv : IInventoryActions
        {
            public InventoryModel Back;
            public bool TrunkReachable => true;
            public InventoryModel Trunk => Back;
            public void Drop(string uid) { }
            public void MoveToTrunk(string uid) { }
            public void TakeFromTrunk(string uid) { }
            public void DepositAll() { }
            public string BackpackName => "Mochila de explorador";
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
            menu.OpenMain();
            Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "04b_menu_principal");
            menu.Close();

            // Mochila (cuadricula) y baul
            var catalog = DefaultItems.CreateCatalog();
            var wallet = new Wallet(520); var coll = new CollectionLog(); var trade = new TradingService(catalog, wallet, coll);
            var packModel = new InventoryModel("Mochila", 22f, catalog); packModel.SetMaxSlots(24);
            var trunkModel = new InventoryModel("Baul", 40f, catalog); trunkModel.SetMaxSlots(36);
            string[] ids = { "flint_arrowhead", "pottery_shard", "iron_nail", "shark_tooth", "bronze_fibula", "ammonite", "medieval_key", "roman_denarius", "bronze_axe", "expedition_journal", "trilobite_slab", "relic_gold_tunjo", "golden_torc" };
            var rnd = new System.Random(3);
            for (int i = 0; i < ids.Length; i++)
            {
                var it = new ItemInstance("p" + i, ids[i], 0.35f + (float)rnd.NextDouble() * 0.5f);
                if (!packModel.TryAdd(it)) trunkModel.TryAdd(it);
            }
            trunkModel.TryAdd(new ItemInstance("t0", "relic_jade_pendant", 0.7f));
            var inv = new GameObject("Inventory").AddComponent<InventoryView>();
            var fake = new FakeInv { Back = trunkModel };
            inv.Initialize(canvas.transform, packModel, fake, catalog, coll, trade);
            inv.Open(); inv.PreviewRefresh();
            Shot(cam, outDir, "05_mochila");
            inv.PreviewRefresh("p5");
            Shot(cam, outDir, "06_mochila_objeto_en_mano");
            inv.Close();

            // Mesa de trabajo (nivel 4 alcanzado, 2 reclamado): nivel, mochilas, mejoras y casa
            var progress = new PlayerProgress(); progress.Restore(PlayerProgress.XpForLevel(4), 2);
            var pack = new BackpackService(progress, wallet); pack.Restore(1);
            var home = new HomeService(progress, wallet);
            var matCat = HuesoOxido.Materials.MaterialCatalog.Default();
            var camp = new HuesoOxido.Materials.CampStore(new HuesoOxido.Materials.MaterialStash("Mochila", matCat, 6f), new HuesoOxido.Materials.MaterialStash("Campamento", matCat));
            var homeMats = new HuesoOxido.Materials.HomeMaterials(camp, matCat);
            var upgrades = new UpgradeService(DefaultUpgrades.Create());
            var table = new GameObject("Table").AddComponent<TableView>();
            table.Initialize(canvas.transform, new TableView.Deps
            {
                Model = new TableModel(progress, pack, home, upgrades, wallet) { HomeMaterials = homeMats }, Progress = progress, Pack = pack, Home = home, Upgrades = upgrades, Wallet = wallet, Belt = new ToolBelt(loadout),
            });
            table.Preview(TablePage.Character); Canvas.ForceUpdateCanvases(); table.RenderPortrait(); Shot(cam, outDir, "06b_mesa_personaje");
            table.Preview(TablePage.Level); Canvas.ForceUpdateCanvases(); Shot(cam, outDir, "07_mesa_nivel");
            table.Preview(TablePage.Backpacks); Canvas.ForceUpdateCanvases(); Shot(cam, outDir, "08_mesa_mochilas");
            table.Preview(TablePage.Upgrades); Canvas.ForceUpdateCanvases(); Shot(cam, outDir, "09_mesa_mejoras");
            progress.Restore(PlayerProgress.XpForLevel(4)); wallet.Add(600);
            table.Preview(TablePage.Home); Canvas.ForceUpdateCanvases(); Shot(cam, outDir, "10_mesa_casa");
            camp.Shared.Add("timber", HuesoOxido.Materials.Grade.Normal, 12); camp.Shared.Add("nails", HuesoOxido.Materials.Grade.Normal, 12); camp.Shared.Add("sheet_metal", HuesoOxido.Materials.Grade.Normal, 4);
            table.Preview(TablePage.Home); Canvas.ForceUpdateCanvases(); Shot(cam, outDir, "10b_mesa_casa_materiales");
            table.Close();

            // Mostrador
            foreach (var md in matCat.All) { if (camp.Personal.Total >= 5) break; camp.Personal.Add(md.Id, HuesoOxido.Materials.Grade.Normal, 2); }
            foreach (var md in matCat.All) { camp.Shared.Add(md.Id, HuesoOxido.Materials.Grade.Good, 3); if (camp.Shared.Total > 12) break; }
            var lo = Loadout.GameStart(); var tbelt = new ToolBelt(lo); var toolShop = new ToolShop(lo, tbelt, wallet);
            for (int w = 0; w < 40; w++) tbelt.WearFromDig(EquipmentKind.Shovel, SoilKind.Rocky);
                        camp.Shared.Add("sheet_metal", HuesoOxido.Materials.Grade.Normal, 2); camp.Shared.Add("steel", HuesoOxido.Materials.Grade.Normal, 1); camp.Shared.Add("screws", HuesoOxido.Materials.Grade.Normal, 6);
            var vcond = new VehicleCondition(); vcond.Set(0.45f);
            var vrepair = new HuesoOxido.Materials.VehicleMaterialRepair(camp, vcond, matCat);
            var matRepair = new HuesoOxido.Materials.MaterialRepair(camp, tbelt, matCat);
            var shop = new GameObject("Shop").AddComponent<ShopView>();
            shop.Initialize(canvas.transform, new ShopView.Deps
            {
                Trade = trade, Upgrades = upgrades, Permits = new PermitService(PermitService.ForBiomes()), Collection = coll, Wallet = wallet, Home = new HomeService(progress, wallet),
                Lookup = catalog, AllItems = new System.Collections.Generic.List<IItemInfo>(), Backpack = packModel, Trunk = trunkModel,
                CurrentBiome = () => Biomes.ForestId, Travel = _ => { }, GetSensitivity = () => 1f, SetSensitivity = _ => { },
                Tools = toolShop, MatRepair = matRepair, MatCatalog = matCat, VehicleState = vcond, VehicleRepair = vrepair,
            });
            shop.PreviewCounter(1); Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "11_mostrador_restaurar_bloqueado");
            shop.PreviewCounter(0); Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "12_mostrador_vender");
            shop.PreviewCounter(2); Canvas.ForceUpdateCanvases();
            Canvas.ForceUpdateCanvases(); foreach (var sr in canvas.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(false)) { UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content); sr.verticalNormalizedPosition = 0f; } Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "12b_mostrador_equipo_reparar");
            shop.Close();

            // Libreta de campo y tarjeta de hallazgo
            var journal = new GameObject("Journal").AddComponent<JournalView>();
            var hist = HuesoOxido.Discovery.HistoricalCatalog.Default();
            var cdx = new HuesoOxido.Discovery.Codex(hist); var leadBook = new HuesoOxido.Discovery.LeadBook(HuesoOxido.Discovery.LeadCatalog.Default());
            cdx.Register(new HuesoOxido.Discovery.CodexFind { Uid = "a", ItemId = "iron_nail", Day = 2, Tier = HuesoOxido.Discovery.DiscoveryTier.Common });
            cdx.Register(new HuesoOxido.Discovery.CodexFind { Uid = "b", ItemId = "bronze_axe", Day = 4, Tier = HuesoOxido.Discovery.DiscoveryTier.Exceptional });
            cdx.Register(new HuesoOxido.Discovery.CodexFind { Uid = "c", ItemId = "medieval_key", Day = 5, Tier = HuesoOxido.Discovery.DiscoveryTier.Rare });
            cdx.NoteStage("bronze_axe", HuesoOxido.Discovery.ResearchStage.Identified); cdx.NoteStage("iron_nail", HuesoOxido.Discovery.ResearchStage.Cleaned);
            leadBook.Unlock("lead_smith_av"); leadBook.Unlock("lead_roman_road");
            journal.Initialize(canvas.transform, () => new System.Collections.Generic.List<JournalSite>(), catalog, new QuestManager(), cdx, leadBook, leadBook.Catalog, camp, matCat);
            journal.Open(); Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "13_libreta");
            journal.OpenTab(1); Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "13b_codice");
            journal.OpenTab(2); Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "13c_pistas");
            journal.OpenTab(3); Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "13f_materiales");
            journal.Close();
            {
                var wbk = new FindWorkbook(5); var rs = new HuesoOxido.Discovery.ResearchLog(hist); var bench = new HuesoOxido.Discovery.CleaningBench(wbk, rs, cdx);
                var bp = new InventoryModel("Mochila", 30f, catalog); var tr = new InventoryModel("Baul", 30f, catalog);
                var keyItem = new ItemInstance("k1", "medieval_key", 0.6f); var axeItem = new ItemInstance("k2", "bronze_axe", 0.5f);
                bp.TryAdd(keyItem); bp.TryAdd(axeItem);
                var cv = new GameObject("Cleaning").AddComponent<CleaningView>();
                cv.Initialize(canvas.transform, new CleaningView.Deps { Bench = bench, Backpack = bp, Trunk = tr, Lookup = catalog, Research = rs, Workbook = wbk, Clues = new HuesoOxido.Discovery.ClueStore(), HasBrush = () => true, Notify = m => Debug.Log("[HUD] " + m) });
                cv.Open(); Canvas.ForceUpdateCanvases();
                Shot(cam, outDir, "13d_limpieza_vacia");
                var f = typeof(CleaningView).GetMethod("Select", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); f.Invoke(cv, new object[] { keyItem });
                var br = typeof(CleaningView).GetMethod("Brush", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                for (int i = 0; i < 6; i++) for (int k = 0; k < 4; k++) if (i < 4) br.Invoke(cv, new object[] { i });
                Canvas.ForceUpdateCanvases();
                Shot(cam, outDir, "13e_limpieza_cepillando");
                cv.Close();
            }
            var findCard = new GameObject("FindCard").AddComponent<FindCardView>();
            findCard.Initialize(canvas.transform);
            findCard.Show(new FindCardData { Title = "Punta de flecha de silex", RarityName = "Poco comun", CategoryName = "Prehistoria", Description = "Tallada a mano hace miles de años; la punta sigue filosa.", Rarity = Rarity.Uncommon, Value = 85, IsNew = true, Seconds = 30f });
            Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "14_tarjeta_hallazgo");
            findCard.Hide();
            var tut = new TutorialModel(); tut.Start(); tut.Report(TutorialStep.Move);
            new GameObject("Tutorial").AddComponent<TutorialView>().Initialize(canvas.transform, tut, () => 3);
            Canvas.ForceUpdateCanvases();
            Shot(cam, outDir, "15_tutorial");
            Debug.Log("[HUD] listo");
        }

        static void Shot(UnityEngine.Camera cam, string dir, string name) => PreviewRenderer.Capture(cam, Path.Combine(dir, name + ".png"));
    }
}
