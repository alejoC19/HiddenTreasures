using System;
using System.Collections.Generic;

namespace HuesoOxido.SaveSystem
{
    /// <summary>DTOs serializables. Solo ids y valores simples; nunca referencias a ScriptableObjects.</summary>
    [Serializable]
    public sealed class ItemDto
    {
        public string Uid;
        public string DefinitionId;
        public float Condition;
    }

    [Serializable]
    public sealed class UpgradeLevelDto { public string Id; public int Level; }

    [Serializable]
    public sealed class CollectionEntryDto { public string Id; public int TimesFound; public bool Displayed; }

    [Serializable]
    public sealed class NeedsDto { public bool Has; public float Hydration = 1f, Satiety = 1f, BodyC = 37f; }

    [Serializable]
    public sealed class LoadoutDto { public bool Has; public List<string> Owned = new List<string>(), Equipped = new List<string>(); public float Water; public int Rations; }

    [Serializable]
    public sealed class FindStateDto { public string Uid, ItemId; public float Dirt; public bool Identified, Authentic; }

    [Serializable]
    public sealed class ActiveContractDto { public string Id; public int Delivered, Day; public string DeliveredIds; }

    [Serializable]
    public sealed class ContractsDto { public bool Has; public int Reputation; public List<string> Completed = new List<string>(); public List<ActiveContractDto> Active = new List<ActiveContractDto>(); }

    [Serializable]
    public sealed class Vec3Dto { public float X, Y, Z; public float Yaw; }

    [Serializable]
    public sealed class GroundItemDto { public ItemDto Item; public float X, Y, Z; }

    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int Version = CurrentVersion;
        public string SavedAtUtc;
        public int Money;
        public List<ItemDto> Backpack = new List<ItemDto>();
        public List<ItemDto> Trunk = new List<ItemDto>();
        public List<UpgradeLevelDto> Upgrades = new List<UpgradeLevelDto>();
        public List<string> Permits = new List<string>();
        public List<CollectionEntryDto> Collection = new List<CollectionEntryDto>();
        // Estado de la partida
        public float Energy = -1f;
        public float Hour = 17f;
        public int Day = 1;
        public int Weather;
        public float Fuel = -1f;
        public float VehicleCondition = -1f;     // estado de la camioneta 0..1 (guardados viejos: -1 = como nueva)
        public List<string> ExcavatedSites = new List<string>();
        public Vec3Dto Player = new Vec3Dto();
        public Vec3Dto Vehicle = new Vec3Dto();
        public bool HasPositions;
        public List<GroundItemDto> GroundItems = new List<GroundItemDto>();
        // Mision actual
        // Sistemas de expedicion (opcionales: un guardado anterior no los trae y se usan los valores iniciales)
        public NeedsDto Needs = new NeedsDto();
        public LoadoutDto Loadout = new LoadoutDto();
        public CodexDto Codex = new CodexDto();               // v2; guardados v1 se migran desde Collection
        public List<FragmentDto> Fragments = new List<FragmentDto>();   // trozos recuperados por pieza rota; viejos: vacio
        public List<ClueDto> Clues = new List<ClueDto>();   // pistas de limpieza por pieza; viejos: vacio
        public List<MaterialEntryDto> WoodTaken = new List<MaterialEntryDto>();   // troncos ya juntados (Id) y dia (Amount); viejos: vacio
        public MaterialsDto Materials = new MaterialsDto();   // guardados viejos: vacio
        public List<FindStateDto> FindStates = new List<FindStateDto>();
        public ContractsDto Contracts = new ContractsDto();
        public string BiomeId;         // null/vacio = bosque (guardados viejos)
        public int WorldSeed;          // 0 = guardado viejo sin semilla
        public ToolsDto Tools = new ToolsDto();   // desgaste de herramientas y bateria (guardados viejos: nuevo)
        public int Xp;                 // experiencia del jugador (guardados viejos: 0 = se estima de la coleccion)
        public int BackpackTier;       // mochila actual (0 = la vieja)
        public int TutorialStage;      // 0 = guardado viejo (sin tutorial); 1 + paso actual; 99 = terminado o saltado
        public int ClaimedLevel;       // nivel reclamado en la mesa de la casilla (0 = guardado viejo: todo lo alcanzado)
        public HomeDto Home = new HomeDto();
        public float GroundWetness;    // 0..1: suelo mojado por lluvia reciente (guardados viejos: 0)
        public int SiteSeed;           // semilla de los sitios enterrados; 0 = disposicion fija anterior (guardados viejos)
        public string QuestId;
        public int QuestProgress;
        public bool QuestCompleted;
    }

    /// <summary>La casa del jugador: etapa (casilla, cabaña...) y mejoras compradas. Guardados viejos: sin bloque = casilla con todo lo que ya existia.</summary>
    [System.Serializable]
    public class HomeDto
    {
        public bool Has;
        public int Stage;
        public List<string> Features = new List<string>();
    }

    /// <summary>Estado de la barra de herramientas: desgaste por tipo (solo lo que no esta nuevo) y bateria de la linterna.</summary>
    [System.Serializable]
    public class ToolsDto
    {
        public bool Has;
        public List<string> Kinds = new List<string>();
        public List<float> Levels = new List<float>();
        public float Battery = -1f;
        /// <summary>Que puso el jugador en cada ranura de la barra (9 textos; vacio = ranura vacia). Vacia = distribucion inicial.</summary>
        public List<string> Layout = new List<string>();
    }

    public static class SaveMigrator
    {
        /// <summary>Lleva datos de versiones viejas a la actual. Hoy solo hay v1; aqui van las migraciones futuras.</summary>
        public static SaveData Migrate(SaveData data)
        {
            if (data == null) return null;
            if (data.Version > SaveData.CurrentVersion) return null; // guardado de una version futura
            if (data.Backpack == null) data.Backpack = new List<ItemDto>();
            if (data.Trunk == null) data.Trunk = new List<ItemDto>();
            if (data.Upgrades == null) data.Upgrades = new List<UpgradeLevelDto>();
            if (data.Permits == null) data.Permits = new List<string>();
            if (data.Collection == null) data.Collection = new List<CollectionEntryDto>();
            if (data.ExcavatedSites == null) data.ExcavatedSites = new List<string>();
            if (data.Player == null) data.Player = new Vec3Dto();
            if (data.Vehicle == null) data.Vehicle = new Vec3Dto();
            if (data.GroundItems == null) data.GroundItems = new List<GroundItemDto>();
            if (data.Needs == null) data.Needs = new NeedsDto();
            if (data.Loadout == null) data.Loadout = new LoadoutDto();
            if (data.FindStates == null) data.FindStates = new List<FindStateDto>();
            if (data.Contracts == null) data.Contracts = new ContractsDto();
            if (data.Tools == null) data.Tools = new ToolsDto();
            if (data.Codex == null) data.Codex = new CodexDto();
            if (data.Codex.Finds == null) data.Codex.Finds = new List<CodexFindDto>();
            if (data.Codex.Stages == null) data.Codex.Stages = new List<CodexStageDto>();
            if (data.Codex.Research == null) data.Codex.Research = new List<ResearchDto>();
            if (data.Codex.Leads == null) data.Codex.Leads = new List<LeadDto>();
            if (data.Codex.Zones == null) data.Codex.Zones = new List<string>();
            if (data.Codex.ZoneFinds == null) data.Codex.ZoneFinds = new List<ZoneFindDto>();
            if (data.Version < 2 && !data.Codex.Has)
            {
                // v1 -> v2: lo ya descubierto entra al codice con procedencia "anterior" (sin dia ni sitio conocidos)
                foreach (var c in data.Collection)
                    for (int i = 0; i < Math.Max(1, c.TimesFound); i++)
                        data.Codex.Finds.Add(new CodexFindDto { Uid = "legacy:" + c.Id + ":" + i, ItemId = c.Id, Territory = "legacy", Day = 0, Tier = 1 });
                data.Codex.Has = true;
            }
            if (data.Materials == null) data.Materials = new MaterialsDto();
            if (data.Fragments == null) data.Fragments = new List<FragmentDto>();
            if (data.Clues == null) data.Clues = new List<ClueDto>();
            if (data.WoodTaken == null) data.WoodTaken = new List<MaterialEntryDto>();
            if (data.Materials.Personal == null) data.Materials.Personal = new List<MaterialEntryDto>();
            if (data.Materials.Camp == null) data.Materials.Camp = new List<MaterialEntryDto>();
            if (data.Tools.Kinds == null) data.Tools.Kinds = new List<string>();
            if (data.Tools.Levels == null) data.Tools.Levels = new List<float>();
            if (data.Tools.Layout == null) data.Tools.Layout = new List<string>();
            data.Version = SaveData.CurrentVersion;
            return data;
        }
    }
}[System.Serializable]
    public sealed class CodexFindDto { public string Uid, ItemId, Territory, SiteId, Finder; public int Day, Tier; public float Depth; }

    [System.Serializable]
    public sealed class CodexStageDto { public string ItemId; public int Stage; }

    [System.Serializable]
    public sealed class LeadDto { public string Id; public int State, Start; }

    [System.Serializable]
    public sealed class ZoneFindDto { public string Zone, Uid; }

    [System.Serializable]
    public sealed class ResearchDto { public string Uid, ItemId; public int Stage; public bool Inscription, Compared; public float Restored = -1f; }

    /// <summary>Codice y estado de investigacion (v2). Un guardado v1 se migra desde su coleccion.</summary>
    [System.Serializable]
    public class CodexDto
    {
        public bool Has;
        public List<CodexFindDto> Finds = new List<CodexFindDto>();
        public List<CodexStageDto> Stages = new List<CodexStageDto>();
        public List<ResearchDto> Research = new List<ResearchDto>();
        public List<LeadDto> Leads = new List<LeadDto>();
        public List<string> Zones = new List<string>();
        public List<ZoneFindDto> ZoneFinds = new List<ZoneFindDto>();
    }

    [System.Serializable]
    public sealed class FragmentDto { public string Uid, Mask; }

    [System.Serializable]
    public sealed class ClueDto { public string Uid, Text; public int Kind, Tone; }

    [System.Serializable]
    public sealed class MaterialEntryDto { public string Id; public int Grade; public int Amount; }

    /// <summary>Materiales apilables: reserva personal y reserva compartida del campamento. Guardados viejos: sin bloque = vacio.</summary>
    [System.Serializable]
    public class MaterialsDto
    {
        public bool Has;
        public List<MaterialEntryDto> Personal = new List<MaterialEntryDto>();
        public List<MaterialEntryDto> Camp = new List<MaterialEntryDto>();
    }

    
