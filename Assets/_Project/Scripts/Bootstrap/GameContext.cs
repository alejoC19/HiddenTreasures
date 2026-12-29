using UnityEngine;
using HuesoOxido.Camera;
using HuesoOxido.Collection;
using HuesoOxido.Detection;
using HuesoOxido.Digging;
using HuesoOxido.Economy;
using HuesoOxido.Interaction;
using HuesoOxido.Inventory;
using HuesoOxido.Player;
using HuesoOxido.SaveSystem;
using HuesoOxido.Survival;
using HuesoOxido.UI;
using HuesoOxido.Vehicle;

namespace HuesoOxido.Core
{
    /// <summary>Modelos y servicios de la partida (logica pura, sin MonoBehaviours).</summary>
    public sealed class GameServices
    {
        public const float BaseBackpackKg = 8f, BaseTrunkKg = Economy.GameServicesConstants.BaseTrunkKg, BaseEnergy = 100f, BaseFuel = Economy.GameServicesConstants.BaseFuel;
        public const int StartMoney = 60;       // se arranca pobre: alcanza para el permiso ($40) y poco mas

        public readonly Notifier Notifier = new Notifier();
        public readonly ItemCatalog Catalog = DefaultItems.CreateCatalog();
        public readonly Wallet Wallet = new Wallet(StartMoney);
        public readonly UpgradeService Upgrades = new UpgradeService(DefaultUpgrades.Create());
        public readonly PermitService Permits = new PermitService(PermitService.ForBiomes());
        public readonly CollectionLog Collection = new CollectionLog();
        public readonly QuestManager Quests = new QuestManager();
        public readonly InventoryModel Backpack;
        public readonly InventoryModel Trunk;
        public readonly EnergyModel Energy = new EnergyModel(BaseEnergy);
        public readonly GameClock Clock = new GameClock(17f, 1);
        public readonly WeatherModel Weather;
        public readonly FuelTank Fuel = new FuelTank(BaseFuel);
        public readonly VehicleCondition VehicleState = new VehicleCondition();
        public HuesoOxido.Materials.VehicleMaterialRepair VehicleRepair;
        /// <summary>Cuanto esta empapado el suelo (lluvia reciente): empeora el manejo del vehiculo.</summary>
        public readonly GroundWetness Wetness = new GroundWetness();
        public readonly Economy.GarageService Garage;
        /// <summary>Nivel del jugador (XP por hallazgos y ventas) y mochilas (se compran con nivel y dinero).</summary>
        public readonly PlayerProgress Progress = new PlayerProgress();
        public readonly Economy.BackpackService Pack;
        /// <summary>La casa (sede principal): casilla rodante que se mejora con nivel y dinero.</summary>
        public readonly Economy.HomeService Home;
        /// <summary>Tutorial de la primera partida.</summary>
        public readonly TutorialModel Tutorial = new TutorialModel();
        /// <summary>Equipo del explorador y su barra de herramientas (teclas 1 a 9).</summary>
        public readonly Loadout Loadout = Loadout.GameStart();
        public readonly ToolBelt Belt;
        public readonly Economy.ToolShop Tools;
        /// <summary>Materiales apilables: reserva personal (con tope de peso) y compartida del campamento. Solo persistencia por ahora (D2).</summary>
        public readonly HuesoOxido.Materials.MaterialCatalog MaterialCatalog = HuesoOxido.Materials.MaterialCatalog.Default();
        public readonly HuesoOxido.Materials.CampStore Materials;
        public readonly HuesoOxido.Materials.WoodSupply Wood = new HuesoOxido.Materials.WoodSupply();
        public HuesoOxido.Materials.HomeMaterials HomeMats;
        public readonly HuesoOxido.Discovery.FragmentLedger Fragments = new HuesoOxido.Discovery.FragmentLedger();
        public readonly HuesoOxido.Discovery.ClueStore Clues = new HuesoOxido.Discovery.ClueStore();
        public HuesoOxido.Materials.MaterialRepair MatRepair;
        /// <summary>Codice de expedicion y registro de investigacion (D6): solo persistencia por ahora.</summary>
        public readonly HuesoOxido.Discovery.HistoricalCatalog Historical = HuesoOxido.Discovery.HistoricalCatalog.Default();
        public readonly FindWorkbook Workbook;
        public readonly HuesoOxido.Discovery.CleaningBench Bench;
        public readonly HuesoOxido.Discovery.Codex Codex;
        public readonly HuesoOxido.Discovery.ResearchLog Research;
        public readonly HuesoOxido.Discovery.LeadBook Leads = new HuesoOxido.Discovery.LeadBook(HuesoOxido.Discovery.LeadCatalog.Default());
        public readonly TradingService Trade;

        /// <summary>Los modelos que forman la partida, para el guardado.</summary>
        public SaveBundle SaveState => new SaveBundle
        {
            Wallet = Wallet, Backpack = Backpack, Trunk = Trunk, Upgrades = Upgrades, Permits = Permits, Collection = Collection,
            Energy = Energy, Clock = Clock, Weather = Weather, Fuel = Fuel, VehicleState = VehicleState, Quests = Quests, Loadout = Loadout, Materials = Materials, Wood = Wood, Clues = Clues, Fragments = Fragments, Codex = Codex, Research = Research, Leads = Leads, Workbook = Workbook,
        };

        public GameServices(int seed)
        {
            Backpack = new InventoryModel("Mochila", BaseBackpackKg, Catalog);
            Trunk = new InventoryModel("Baúl", BaseTrunkKg, Catalog);
            Weather = new WeatherModel(seed);
            Trade = new TradingService(Catalog, Wallet, Collection);
            Trade.Fragments = Fragments;
            Garage = new Economy.GarageService(Upgrades, Wallet);
            Pack = new Economy.BackpackService(Progress, Wallet);
            Home = new Economy.HomeService(Progress, Wallet);
            Backpack.SetMaxSlots(Pack.Slots);
            Trunk.SetMaxSlots(36);
            Belt = new ToolBelt(Loadout);
            Tools = new Economy.ToolShop(Loadout, Belt, Wallet);
            Materials = new HuesoOxido.Materials.CampStore(new HuesoOxido.Materials.MaterialStash("Materiales", MaterialCatalog, 6f), new HuesoOxido.Materials.MaterialStash("Campamento", MaterialCatalog));
            HomeMats = new HuesoOxido.Materials.HomeMaterials(Materials, MaterialCatalog);
            MatRepair = new HuesoOxido.Materials.MaterialRepair(Materials, Belt, MaterialCatalog);
            VehicleRepair = new HuesoOxido.Materials.VehicleMaterialRepair(Materials, VehicleState, MaterialCatalog);
            Workbook = new FindWorkbook(seed);
            Codex = new HuesoOxido.Discovery.Codex(Historical); Research = new HuesoOxido.Discovery.ResearchLog(Historical); Research.LeadUnlocked += id => Leads.Unlock(id); Bench = new HuesoOxido.Discovery.CleaningBench(Workbook, Research, Codex);
            Belt.TrySelect(Belt.SlotOf(EquipmentKind.Detector));   // empieza con el detector en la mano
        }
    }

    /// <summary>Referencias a los objetos de escena ya construidos.</summary>
    public sealed class GameContext
    {
        public GameServices Services;
        public WorldData World;
        public GameInput Input;
        public SaveManager Save;
        public GameObject Player;
        public PlayerMotor Motor;
        public PlaceholderCharacter Character;
        public PlayerStateDriver PlayerState;
        public LookController Look;
        public CameraRig Rig;
        public UnityEngine.Camera Cam;
        public MetalDetector Detector;
        public DigController Dig;
        public InteractionSensor Sensor;
        public VehicleController Vehicle;
        public EnergyComponent EnergyComp;
        public UiRoot Ui;
        public FindCardView FindCard;
        public GraphicsQuality Quality;
        public MapView Map;
    }
}
