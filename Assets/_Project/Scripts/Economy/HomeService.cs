using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Economy
{
    public sealed class HomeStageDef
    {
        public int Index;
        public string Name, Description;
        public int Cost, MinLevel;
        /// <summary>Modelo 3D (Resources/Art/World) con el que se ve la casa en este estado.</summary>
        public string Asset;
    }

    public sealed class HomeFeatureDef
    {
        public string Id, Name, Description;
        public int Cost, MinLevel, MinStage;
    }

    /// <summary>Pago en materiales para la casa (lo implementa el modulo de materiales; la economia no depende de el).</summary>
    public interface IHomeMaterials
    {
        bool HasRecipe(string id);
        bool CanAfford(string id);
        string Describe(string id);
        bool Pay(string id);
    }

    public enum HomeState { Owned, Available, NeedsLevel, NeedsStage, NeedsMoney, Later }

    public sealed class HomeRow
    {
        public string Id, Name, Description;
        public int Cost, MinLevel, MinStage;
        public HomeState State;
    }

    public static class HomeCatalog
    {
        /// <summary>La casa del jugador: arranca como una casilla rodante vieja y se mejora con nivel y dinero.</summary>
        public static IReadOnlyList<HomeStageDef> Stages { get; } = new[]
        {
            new HomeStageDef { Index = 0, Name = "Casilla rodante", Description = "Una casilla vieja de los años 50, oxidada pero con cama y techo.", Cost = 0, MinLevel = 1, Asset = "home_caravan" },
            new HomeStageDef { Index = 1, Name = "Cabaña de madera", Description = "Cuatro paredes de verdad: lugar para la vitrina y más comodidades.", Cost = 900, MinLevel = 4, Asset = "home_cabin_wood" },
            new HomeStageDef { Index = 2, Name = "Cabaña de troncos", Description = "Amplia, con galería y chimenea. Tu base de expediciones.", Cost = 2800, MinLevel = 8, Asset = "home_cabin_log" },
        };

        /// <summary>Mejoras de la casa que habilitan cosas: la mesa de restauración y la vitrina del museo.</summary>
        public static IReadOnlyList<HomeFeatureDef> Features { get; } = new[]
        {
            new HomeFeatureDef { Id = "restauracion", Name = "Mesa de restauración", Description = "Permite restaurar tus hallazgos (sube su valor de venta).", Cost = 180, MinLevel = 2, MinStage = 0 },
            new HomeFeatureDef { Id = "vitrina", Name = "Vitrina del museo", Description = "Habilita el museo: exhibí tus piezas y mirá tu colección.", Cost = 300, MinLevel = 3, MinStage = 1 },
        };

        public const string Restoration = "restauracion", Showcase = "vitrina";
    }

    /// <summary>La casa del jugador (sede principal): su estado (casilla, cabaña...) y las mejoras compradas. Logica pura.</summary>
    public sealed class HomeService
    {
        readonly PlayerProgress _progress;
        readonly Wallet _wallet;
        readonly HashSet<string> _features = new HashSet<string>();

        public HomeService(PlayerProgress progress, Wallet wallet) { _progress = progress; _wallet = wallet; }

        public event Action Changed;
        public int Stage { get; private set; }
        public HomeStageDef CurrentStage => HomeCatalog.Stages[Stage];
        public HomeStageDef NextStage => Stage >= HomeCatalog.Stages.Count - 1 ? null : HomeCatalog.Stages[Stage + 1];
        public bool Has(string featureId) => _features.Contains(featureId);

        public HomeState StageState(int index)
        {
            if (index <= Stage) return HomeState.Owned;
            if (index > Stage + 1) return HomeState.Later;
            var d = HomeCatalog.Stages[index];
            if (_progress.Level < d.MinLevel) return HomeState.NeedsLevel;
            if (_wallet.Money < d.Cost) return HomeState.NeedsMoney;
            return HomeState.Available;
        }

        public HomeState FeatureState(string id)
        {
            var d = Find(id);
            if (d == null) return HomeState.Later;
            if (_features.Contains(id)) return HomeState.Owned;
            if (Stage < d.MinStage) return HomeState.NeedsStage;
            if (_progress.Level < d.MinLevel) return HomeState.NeedsLevel;
            if (_wallet.Money < d.Cost) return HomeState.NeedsMoney;
            return HomeState.Available;
        }

        static HomeFeatureDef Find(string id) { foreach (var f in HomeCatalog.Features) if (f.Id == id) return f; return null; }

        public List<HomeRow> StageRows()
        {
            var rows = new List<HomeRow>();
            foreach (var d in HomeCatalog.Stages) rows.Add(new HomeRow { Id = d.Index.ToString(), Name = d.Name, Description = d.Description, Cost = d.Cost, MinLevel = d.MinLevel, State = StageState(d.Index) });
            return rows;
        }

        public List<HomeRow> FeatureRows()
        {
            var rows = new List<HomeRow>();
            foreach (var d in HomeCatalog.Features) rows.Add(new HomeRow { Id = d.Id, Name = d.Name, Description = d.Description, Cost = d.Cost, MinLevel = d.MinLevel, MinStage = d.MinStage, State = FeatureState(d.Id) });
            return rows;
        }

        public const float MaterialDiscount = 0.5f;
        public static int DiscountedCost(int cost) => (int)Math.Round(cost * (1f - MaterialDiscount));

        bool StageReadyIgnoringMoney(int index) => index == Stage + 1 && _progress.Level >= HomeCatalog.Stages[index].MinLevel;
        bool FeatureReadyIgnoringMoney(string id) { var d = Find(id); return d != null && !_features.Contains(id) && Stage >= d.MinStage && _progress.Level >= d.MinLevel; }

        public bool CanBuyNextStageWithMaterials(IHomeMaterials m)
        {
            var next = NextStage; if (next == null || m == null || !StageReadyIgnoringMoney(next.Index)) return false;
            return _wallet.Money >= DiscountedCost(next.Cost) && m.CanAfford("stage" + next.Index);
        }

        public bool CanBuyFeatureWithMaterials(string id, IHomeMaterials m)
            => m != null && FeatureReadyIgnoringMoney(id) && _wallet.Money >= DiscountedCost(Find(id).Cost) && m.CanAfford(id);

        /// <summary>Compra la siguiente etapa pagando los materiales y la mitad del dinero. Si algo falla, no se cobra nada.</summary>
        public bool BuyNextStageWithMaterials(IHomeMaterials m)
        {
            if (!CanBuyNextStageWithMaterials(m)) return false;
            var next = NextStage;
            if (!m.Pay("stage" + next.Index)) return false;
            if (!_wallet.TrySpend(DiscountedCost(next.Cost))) return false;
            Stage = next.Index; Changed?.Invoke(); return true;
        }

        public bool BuyFeatureWithMaterials(string id, IHomeMaterials m)
        {
            if (!CanBuyFeatureWithMaterials(id, m)) return false;
            if (!m.Pay(id)) return false;
            if (!_wallet.TrySpend(DiscountedCost(Find(id).Cost))) return false;
            _features.Add(id); Changed?.Invoke(); return true;
        }

        public bool BuyNextStage()
        {
            var next = NextStage;
            if (next == null || StageState(next.Index) != HomeState.Available) return false;
            if (!_wallet.TrySpend(next.Cost)) return false;
            Stage = next.Index;
            Changed?.Invoke();
            return true;
        }

        public bool BuyFeature(string id)
        {
            if (FeatureState(id) != HomeState.Available) return false;
            if (!_wallet.TrySpend(Find(id).Cost)) return false;
            _features.Add(id);
            Changed?.Invoke();
            return true;
        }

        public List<string> FeaturesSnapshot() => new List<string>(_features);

        public void Restore(int stage, IEnumerable<string> features)
        {
            Stage = Math.Max(0, Math.Min(HomeCatalog.Stages.Count - 1, stage));
            _features.Clear();
            if (features != null) foreach (var f in features) if (Find(f) != null) _features.Add(f);
            Changed?.Invoke();
        }
    }
}

namespace HuesoOxido.Economy
{
    /// <summary>Que se habilita al reclamar cada nivel (mochilas, etapas de la casa y mejoras). Para mostrar "que viene" en la mesa. Logica pura.</summary>
    public static class LevelUnlocks
    {
        public static List<string> At(int level)
        {
            var list = new List<string>();
            foreach (var b in Backpacks.All) if (b.MinLevel == level && b.Index > 0) list.Add(b.Name);
            foreach (var s in HomeCatalog.Stages) if (s.MinLevel == level && s.Index > 0) list.Add(s.Name);
            foreach (var f in HomeCatalog.Features) if (f.MinLevel == level) list.Add(f.Name);
            return list;
        }

        /// <summary>El proximo nivel (mayor al dado) que habilita algo, o 0 si no queda ninguno.</summary>
        public static int NextWithUnlocks(int level)
        {
            for (int l = level + 1; l <= PlayerProgress.MaxLevel; l++) if (At(l).Count > 0) return l;
            return 0;
        }
    }
}
