using System.Collections.Generic;
using UnityEngine;
using HuesoOxido.Camera;
using HuesoOxido.Collection;
using HuesoOxido.Detection;
using HuesoOxido.Digging;
using HuesoOxido.Interaction;
using HuesoOxido.Inventory;
using HuesoOxido.Player;
using HuesoOxido.SaveSystem;
using HuesoOxido.Survival;
using HuesoOxido.UI;
using HuesoOxido.Vehicle;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Raiz de composicion. Al dar Play en cualquier escena crea el mundo, el jugador, los sistemas y la UI.
    /// Es el unico lugar que conoce todas las piezas; el resto de los sistemas solo recibe dependencias explicitas.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] int worldSeed = 1337;

        /// <summary>Contexto ya construido (null hasta que termina Awake). Lo usan los tests de PlayMode.</summary>
        public GameContext Context { get; private set; }
        FieldToolsController _fieldTools;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (FindFirstObjectByType<GameBootstrap>() != null) return;
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
        }

        void Awake()
        {
            QualitySettings.shadowDistance = 110f;
            var ctx = new GameContext { Services = new GameServices(worldSeed) };
            var s = ctx.Services;

            // Input y guardado
            var systems = new GameObject("Systems");
            ctx.Input = systems.AddComponent<GameInput>();
            ctx.Save = systems.AddComponent<SaveManager>();
            systems.AddComponent<InputDiagnostics>();

            // Mundo
            var worldRoot = new GameObject("World").transform;
            var allItems = new List<IItemInfo>();
            foreach (var d in s.Catalog.Items) allItems.Add(d);
            var biome = BiomeSelection.Current;
            ctx.World = new WorldBuilder(worldSeed + biome.SeedOffset, biome) { SiteSeed = BiomeSelection.SiteSeed }.Build(allItems, worldRoot, s.Clock);

            // Jugador
            ctx.Player = new GameObject("Player");
            ctx.Motor = ctx.Player.AddComponent<PlayerMotor>();
            ctx.Character = ctx.Player.AddComponent<PlaceholderCharacter>();
            ctx.Character.Build();
            var animator = ctx.Player.AddComponent<PlaceholderCharacterAnimator>();
            ctx.Motor.Teleport(ctx.World.PlayerSpawn, 200f);

            // Camara
            ctx.Cam = PrepareCamera();
            PostProcessSetup.Apply(ctx.Cam);
            DayNightCycle.GradeChanged -= PostProcessSetup.Grade; DayNightCycle.GradeChanged += PostProcessSetup.Grade;
            ctx.Look = ctx.Cam.gameObject.AddComponent<LookController>();
            ctx.Rig = ctx.Cam.gameObject.AddComponent<CameraRig>();
            ctx.Look.Initialize(ctx.Input);
            ctx.Look.SetRotation(200f, 10f);
            ctx.Rig.Initialize(ctx.Cam, ctx.Input, ctx.Look, ctx.Player.transform, () => ctx.Motor.EyeHeight, ctx.Character);

            // Supervivencia
            var load = new HuesoOxido.Materials.LoadWithMaterials(s.Backpack, s.Materials.Personal);
            ctx.EnergyComp = systems.AddComponent<EnergyComponent>();
            ctx.Motor.Initialize(ctx.Input, ctx.Look, ctx.EnergyComp, load);
            ctx.Motor.Landed += ctx.Rig.OnLanded;
            var clockComp = systems.AddComponent<WorldClockComponent>();
            clockComp.Initialize(s.Clock, s.Weather, () => ctx.Input.UiMode);
            clockComp.Wetness = s.Wetness;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;   // texturas del suelo nitidas de lejos
            systems.AddComponent<AmbientMotes>().Initialize(ctx.Cam.transform, s.Clock, s.Weather);
            var rain = new GameObject("Rain").AddComponent<RainEffect>();
            rain.Initialize(ctx.Cam.transform, s.Weather);
            systems.AddComponent<AtmosphereFx>().Initialize(ctx.Cam.transform, ctx.World.Sun, s.Clock, s.Weather, ctx.World.HeightAt);
            systems.AddComponent<DayNightCycle>().Initialize(ctx.World.Sun, ctx.World.Moon, s.Clock, s.Weather, ctx.World.Skybox, ctx.Cam, ctx.World.Biome);

            // Vehiculo
            var vehicleGo = new GameObject("Vehicle");
            vehicleGo.transform.position = ctx.World.VehicleSpawn;
            vehicleGo.transform.rotation = Quaternion.Euler(0f, 140f, 0f);
            ctx.Vehicle = vehicleGo.AddComponent<VehicleController>();
            ctx.Vehicle.Initialize(ctx.Input, s.Fuel, ctx.Rig);
            ctx.Vehicle.Condition = s.VehicleState;
            ctx.Vehicle.Darkness = () => NightLight.NightFactor(s.Clock.Hour);
            // Terreno + clima + neumaticos -> manejo. La tabla se recalcula solo cuando cambia la humedad (en pasos de 2 %) o los neumaticos.
            var tractionCache = new Traction[System.Enum.GetValues(typeof(TerrainSurface)).Length];
            float cachedWet = -1f; int cachedTires = -1;
            ctx.Vehicle.TractionAt = p =>
            {
                int tires = Economy.GarageService.TireLevel(s.Upgrades);
                float wet = Mathf.Round(s.Wetness.Value * 50f) / 50f;
                if (wet != cachedWet || tires != cachedTires) { System.Array.Clear(tractionCache, 0, tractionCache.Length); cachedWet = wet; cachedTires = tires; }
                var surface = TractionModel.Map(biome.Id, ctx.World.SurfaceAt(p.x, p.z));
                int i = (int)surface;
                return tractionCache[i] ?? (tractionCache[i] = TractionModel.Evaluate(surface, wet, tires));
            };
            ctx.Vehicle.PowerMultiplier = () => Economy.GarageService.EnginePower(s.Upgrades);
            ctx.Vehicle.LightBoost = () => Economy.GarageService.LightBoost(s.Upgrades);

            // Deteccion y excavacion
            ctx.Detector = systems.AddComponent<MetalDetector>();
            ctx.Detector.Initialize(ctx.World.Sites, ctx.Player.transform);
            systems.AddComponent<DetectorAudio>().Initialize(ctx.Detector, s.Catalog);
            ctx.Dig = systems.AddComponent<DigController>();
            ctx.Dig.Initialize(ctx.Input, ctx.Detector, s.Permits, ctx.EnergyComp,
                () => !ctx.Vehicle.HasDriver && ctx.Motor.IsGrounded && !ctx.Motor.IsSprinting,
                () => 1f + s.Upgrades.Bonus(Economy.UpgradeKind.DigSpeed), worldSeed + 99);
            systems.AddComponent<FootprintSystem>().Initialize(ctx.Motor, ctx.Player.transform, ctx.World);
            systems.AddComponent<GroundMarks>().Initialize(ctx.World, ctx.Dig, ctx.Vehicle);
            systems.AddComponent<WaterFx>().Initialize(ctx.World, ctx.Player.transform, ctx.Motor, ctx.Vehicle);
            systems.AddComponent<WildlifeSystem>().Initialize(ctx.World, ctx.Player.transform, s.Clock, 4242, () =>
            {
                var pp = ctx.Player.transform.position;
                return HearingModel.Level(new NoiseContext
                {
                    Moving = ctx.Motor.Speed01 > 0.05f, Sprinting = ctx.Motor.IsSprinting, Crouched = ctx.Motor.IsCrouched, Digging = ctx.Dig.IsDigging,
                    InVehicle = ctx.Vehicle != null && ctx.Vehicle.HasDriver, Wading = ctx.World.WaterDepthAt(pp.x, pp.z) > 0.12f,
                    Raining = s.Weather.Current == WeatherKind.Rain, Surface = ctx.World.FootstepSurfaceAt(pp.x, pp.z, s.Wetness.Value),
                });
            });
            ctx.PlayerState = ctx.Player.AddComponent<PlayerStateDriver>();
var gameAudio = systems.AddComponent<GameAudio>();
            gameAudio.Wetness = s.Wetness;
            gameAudio.Initialize(ctx.Player.transform, ctx.Motor, ctx.World, s.Clock, s.Weather, ctx.Dig, ctx.PlayerState.Machine, s.Trade);
            systems.AddComponent<GroundFeel>().Initialize(ctx.World, ctx.Player.transform, ctx.Motor, s.Wetness);
            ctx.PlayerState.Initialize(ctx.Motor, ctx.Dig, ctx.Character);
            animator.Initialize(ctx.Character, ctx.Motor, ctx.Dig);
            animator.Machine = ctx.PlayerState.Machine;
            var detectorVisual = systems.AddComponent<DetectorVisual>();
            detectorVisual.Initialize(ctx.Rig, ctx.Cam.transform, ctx.Player.transform, ctx.Detector, ctx.PlayerState, ctx.Character.IsModel ? ctx.Character.RightHand : null);
            detectorVisual.Held = () => s.Belt.Active == EquipmentKind.Detector;   // el detector solo se ve cuando esta en la mano
            // Herramientas de excavar en la mano (primera persona): la pala, el pico o la minipala elegidas, o la que se usa al excavar
            System.Func<DigTool?> shownTool = () => ctx.Dig.IsDigging ? (ctx.Dig.ActivePlan != null ? ctx.Dig.ActivePlan.Tool : DigTool.Shovel) : DigTechnique.ToolFor(s.Belt.Active);
            systems.AddComponent<ToolVisual>().Initialize(ctx.Rig, ctx.Cam.transform, ctx.Dig, shownTool);
            ctx.Dig.DigStarted += site => { var t = shownTool(); if (t.HasValue && ctx.Character.IsModel) ctx.Character.SetDigTool(t.Value); };

            // Interaccion
            ctx.Sensor = systems.AddComponent<InteractionSensor>();
            ctx.Sensor.Initialize(ctx.Input, ctx.Cam.transform, ctx.Player.transform);

            var campPos = ctx.World.CampPosition;

            // Herramientas: teclas 2..9 y rueda, linterna con bateria, y como se excava segun lo que hay en la mano
            var toolCtl = systems.AddComponent<ToolBeltController>();
            toolCtl.Character = ctx.Character;
            toolCtl.Initialize(ctx.Input, s.Belt, s.Loadout, ctx.Cam.transform, s.Notifier.Post, () => !ctx.Vehicle.HasDriver,
                () => (ctx.Player.transform.position - campPos).sqrMagnitude < 14f * 14f);
            var fieldTools = systems.AddComponent<FieldToolsController>();
            _fieldTools = fieldTools;
            fieldTools.Initialize(s.Belt, ctx.World.Sites, ctx.Detector, ctx.Player.transform, ctx.World.HeightAt, () => NightLight.NightFactor(s.Clock.Hour), s.Notifier.Post);
            toolCtl.OnWorkLight = fieldTools.ToggleWorkLight;
            SoilKind SoilAt(Detection.BuriedSite site) => SoilMap.From(biome.Id, ctx.World.SurfaceAt(site.transform.position.x, site.transform.position.z));
            ctx.Dig.Planner = site =>
            {
                Rarity rarity = Rarity.Common;
                if (s.Catalog.TryGet(site.ItemId, out var info)) rarity = info.Rarity;
                var dc = new DigContext
                {
                    Soil = SoilAt(site), DepthMeters = site.DepthMeters, Rarity = rarity,
                    Dark = NightLight.NightFactor(s.Clock.Hour) > 0.6f, FlashlightOff = !s.Belt.LightOn,
                    Pinpointed = site.Pinpointed,
                    WorkLightPlaced = fieldTools.WorkLight.Covers(site.transform.position.x, site.transform.position.z),
                };
                var plan = DigTechnique.Plan(s.Loadout, dc, s.Belt.PreferredDigTool());
                if (plan.Possible && plan.RequiresCrouch && !ctx.Motor.IsCrouched)
                    return new DigPlan { Possible = false, Reason = "Agachate (C) para excavar con " + (plan.Tool == DigTool.Trowel ? "la minipala" : "las manos") };
                return plan;
            };
            ctx.Dig.FindUnearthed += (site, item) =>
            {
                var used = ctx.Dig.ActivePlan != null ? DigTechnique.KindOf(ctx.Dig.ActivePlan.Tool) : null;
                if (used.HasValue) s.Belt.WearFromDig(used.Value, SoilAt(site));   // la herramienta se gasta con cada excavacion
            };
            ctx.EnergyComp.Initialize(s.Energy, ctx.Motor, load, s.Weather, s.Clock,
                () => (ctx.Player.transform.position - campPos).sqrMagnitude < 14f * 14f, () => !ctx.Vehicle.HasDriver);

            // UI
            var uiGo = new GameObject("UI");
            ctx.Ui = uiGo.AddComponent<UiRoot>();
            ctx.Ui.Initialize(ctx.Input);
            var director = uiGo.AddComponent<GameDirector>();
            director.Prepare(ctx);
            director.SetWorldSeed(worldSeed);
            BuildUi(ctx, uiGo, director, allItems);
            var reflections = systems.AddComponent<ReflectionBaker>();
            reflections.Initialize(ctx.Player.transform, s.Clock, s.Weather);
            reflections.BakeAll(ctx.World.CampPosition + Vector3.up * 2f);
            ctx.Quality = systems.AddComponent<GraphicsQuality>();
            ctx.Quality.Initialize(ctx.World.Vegetation, () => !ctx.Input.UiMode, s.Notifier.Post);
            var cinematic = systems.AddComponent<MenuCinematic>();
            cinematic.Initialize(ctx.Cam, ctx.Ui, ctx.World.CampPosition + new Vector3(0f, 0f, -1.5f), ctx.World.HeightAt);
            systems.AddComponent<DebugTools>().Initialize(ctx);
            systems.AddComponent<PerfRecorder>().Initialize(ctx);
            director.Begin();
            Context = ctx;
        }

        UnityEngine.Camera PrepareCamera()
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<UnityEngine.Camera>();
            }
            cam.transform.SetParent(null);
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cam.farClipPlane = 700f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            return cam;
        }

        static IEnumerable<JournalSite> JournalSites(GameContext ctx)
        {
            foreach (var site in ctx.World.Sites.Sites)
                yield return new JournalSite { SiteId = site.SiteId, ItemId = site.ItemId, Excavated = site.Excavated };
        }

        void BuildUi(GameContext ctx, GameObject uiGo, GameDirector director, List<IItemInfo> allItems)
        {
            var s = ctx.Services;
            var canvas = ctx.Ui.CanvasTransform;

            var hud = uiGo.AddComponent<HudView>();
            hud.Initialize(canvas, new HudContext
            {
                Progress = s.Progress, Energy = s.Energy, Backpack = s.Backpack, Wallet = s.Wallet, Clock = s.Clock, Weather = s.Weather,
                Detector = ctx.Detector, Dig = ctx.Dig, Sensor = ctx.Sensor, Vehicle = ctx.Vehicle, Notifier = s.Notifier, Input = ctx.Input, Quests = s.Quests, PlayerFsm = ctx.PlayerState.Machine, Hidden = () => ctx.Ui.MenuMode == MenuView.Mode.Main,
                VehicleNote = () => ctx.Vehicle.TerrainLabel.Length == 0 ? "" : ctx.Vehicle.TerrainLabel + " · agarre " + Mathf.RoundToInt(ctx.Vehicle.TerrainGrip * 100f) + "%" + (ctx.Vehicle.TerrainIsHard ? " (!)" : ""),
            });

            ctx.FindCard = uiGo.AddComponent<FindCardView>();
            ctx.FindCard.Initialize(canvas);

            var inventory = uiGo.AddComponent<InventoryView>();
            inventory.Initialize(canvas, s.Backpack, director.InventoryActions, s.Catalog, s.Collection, s.Trade);

            var shop = uiGo.AddComponent<ShopView>();
            shop.Initialize(canvas, new ShopView.Deps
            {
                Tools = s.Tools, MatRepair = s.MatRepair, VehicleState = s.VehicleState, VehicleRepair = s.VehicleRepair, MatCatalog = s.MaterialCatalog, Trade = s.Trade, Upgrades = s.Upgrades, Permits = s.Permits, Collection = s.Collection, Wallet = s.Wallet,
                Lookup = s.Catalog, AllItems = allItems, Backpack = s.Backpack, Trunk = s.Trunk, Session = director.Session,
                CurrentBiome = () => ctx.World.Biome.Id, Travel = director.Session.TravelTo,
                GetSensitivity = () => ctx.Look.Sensitivity,
                SetSensitivity = v => { ctx.Look.Sensitivity = v; ctx.Look.SaveSensitivity(); },
            });

            ctx.Map = uiGo.AddComponent<MapView>();
            var camp = ctx.World.CampPosition;
            var ruins = ctx.World.RuinsCenter;
            ctx.Map.Initialize(canvas, ctx.World.MapTexture, ctx.World.MapBounds, ctx.Player.transform, new[]
            {
                new MapMarker { Label = "Campamento", Color = new Color(0.4f, 0.7f, 1f), Position = () => camp },
                new MapMarker { Label = "Ruinas", Color = new Color(0.8f, 0.8f, 0.75f), Position = () => ruins },
                new MapMarker { Label = "Vehículo", Color = new Color(0.5f, 0.9f, 0.4f), Position = () => ctx.Vehicle.transform.position },
            });
            var menu = uiGo.AddComponent<MenuView>();
            menu.Initialize(canvas, director.Menu);
            var journal = uiGo.AddComponent<JournalView>();
            journal.Initialize(canvas, () => JournalSites(ctx), ctx.Services.Catalog, ctx.Services.Quests, ctx.Services.Codex, ctx.Services.Leads, ctx.Services.Leads.Catalog, ctx.Services.Materials, ctx.Services.MaterialCatalog);
            var watchCompass = uiGo.AddComponent<WatchCompassView>();
            watchCompass.Initialize(canvas, new WatchCompassView.Deps
            {
                Clock = s.Clock, Input = ctx.Input,
                Heading = () => ctx.Cam.transform.eulerAngles.y,
                Visible = () => !ctx.Input.UiMode && ctx.Ui.MenuMode != MenuView.Mode.Main,
            });
            uiGo.AddComponent<InstrumentVisual>().Initialize(ctx.Cam.transform, new InstrumentVisual.Deps
            {
                WatchOn = () => watchCompass.WatchOn, CompassOn = () => watchCompass.CompassOn,
                Visible = () => !ctx.Input.UiMode && ctx.Ui.MenuMode != MenuView.Mode.Main,
                Hour = () => s.Clock.Hour, Heading = () => ctx.Cam.transform.eulerAngles.y,
            });
            var toolController = Object.FindFirstObjectByType<ToolBeltController>();
            toolController.OnCompass = watchCompass.ToggleCompass;
            var radial = uiGo.AddComponent<RadialMenuView>();
            radial.Initialize(canvas, new RadialMenuView.Deps
            {
                Belt = s.Belt, Input = ctx.Input, UseSlot = toolController.Press,
                CanOpen = () => !ctx.Input.UiMode && !ctx.Vehicle.HasDriver && ctx.Ui.MenuMode == MenuView.Mode.None,
                CompassOn = () => watchCompass.CompassOn, WorkLightOn = () => _fieldTools != null && _fieldTools.WorkLight.Placed,
            });
            ctx.Ui.Blocked = () => radial.IsOpen;   // la ranura con la brujula la abre y la cierra
            var hotbar = uiGo.AddComponent<HotbarView>();
            hotbar.Initialize(canvas, new HotbarView.Deps
            {
                Belt = s.Belt, CompassOn = () => watchCompass.CompassOn, WorkLightOn = () => _fieldTools != null && _fieldTools.WorkLight.Placed,
                Visible = () => (radial.IsOpen || !ctx.Input.UiMode) && ctx.Ui.MenuMode != MenuView.Mode.Main,
            });
            var cleaning = uiGo.AddComponent<CleaningView>();
            cleaning.Initialize(canvas, new CleaningView.Deps
            {
                Bench = s.Bench, Backpack = s.Backpack, Trunk = s.Trunk, Lookup = s.Catalog, Research = s.Research, Workbook = s.Workbook, Clues = s.Clues,
                HasBrush = () => s.Loadout.Owns("eq_brush"), Notify = msg => s.Notifier.Post(msg),
            });
            var table = uiGo.AddComponent<TableView>();
            table.Initialize(canvas, new TableView.Deps
            {
                Model = new HuesoOxido.Economy.TableModel(s.Progress, s.Pack, s.Home, s.Upgrades, s.Wallet) { HomeMaterials = s.HomeMats },
                Progress = s.Progress, Pack = s.Pack, Home = s.Home, Upgrades = s.Upgrades, Wallet = s.Wallet, Belt = s.Belt, OpenCleaning = () => ctx.Ui.OpenCleaning(),
            });
            var tutorialView = uiGo.AddComponent<TutorialView>();
            tutorialView.Initialize(canvas, s.Tutorial, () => s.Belt.SlotOf(EquipmentKind.Detector) + 1);
            ctx.Ui.Bind(inventory, shop, ctx.Map, menu, journal, table, cleaning);
        }
    }
}
