using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Economy
{
    public enum TablePage { Character, Level, Backpacks, Upgrades, Home }
    public enum CardState { Owned, Current, Available, Locked }

    public sealed class CardReq { public string Text; public bool Met; }

    /// <summary>Una tarjeta de la mesa de trabajo (nivel, mochila, mejora o etapa de la casa): todo lo que la pantalla necesita mostrar. Logica pura.</summary>
    public sealed class TableCard
    {
        public string Id, Name, Subtitle, Icon, Price, Description;
        public CardState State;
        public List<CardReq> Reqs = new List<CardReq>();
        /// <summary>Lineas "Antes -> Despues" para ver que mejora la compra.</summary>
        public List<string> Preview = new List<string>();
        public string ButtonLabel;
        public bool CanAct;
        public Func<bool> Act;
        /// <summary>Segunda forma de pagar (materiales): texto del boton, detalle, si se puede y la accion. null = no hay.</summary>
        public string AltLabel, AltDetail; public bool AltCanAct; public Func<bool> AltAct;
    }

    /// <summary>Arma las tarjetas de cada pagina de la mesa a partir de los servicios (nivel, mochilas, mejoras, casa).</summary>
    public sealed class TableModel
    {
        readonly PlayerProgress _progress;
        readonly BackpackService _pack;
        readonly HomeService _home;
        public IHomeMaterials HomeMaterials { get; set; }
        readonly UpgradeService _upgrades;
        readonly Wallet _wallet;

        public TableModel(PlayerProgress progress, BackpackService pack, HomeService home, UpgradeService upgrades, Wallet wallet)
        { _progress = progress; _pack = pack; _home = home; _upgrades = upgrades; _wallet = wallet; }

        public static string PageName(TablePage p)
        {
            switch (p) { case TablePage.Character: return "Personaje"; case TablePage.Level: return "Nivel"; case TablePage.Backpacks: return "Mochilas"; case TablePage.Upgrades: return "Mejoras"; default: return "La casa"; }
        }

        /// <summary>Hay algo para hacer ya mismo en esa pagina (se usa para el punto de aviso en la pestaña).</summary>
        public bool HasAction(TablePage p)
        {
            if (p == TablePage.Character) return _progress.PendingLevels > 0;
            foreach (var c in Cards(p)) if (c.CanAct) return true;
            return false;
        }

        public List<TableCard> Cards(TablePage page)
        {
            switch (page)
            {
                case TablePage.Character: return new List<TableCard>();
                case TablePage.Level: return LevelCards();
                case TablePage.Backpacks: return BackpackCards();
                case TablePage.Upgrades: return UpgradeCards();
                default: return HomeCards();
            }
        }

        static string Money(int v) => "$" + v;

        /// <summary>Icono del nivel: el de lo mas llamativo que habilita (la casa, una mejora de la casa o una mochila).</summary>
        static string LevelIcon(int level)
        {
            foreach (var s in HomeCatalog.Stages) if (s.Index > 0 && s.MinLevel == level) return StageIcon(s.Index);
            foreach (var f in HomeCatalog.Features) if (f.MinLevel == level) return FeatureIcon(f.Id);
            foreach (var b in Backpacks.All) if (b.Index > 0 && b.MinLevel == level) return b.Index >= 3 ? "backpack" : "knapsack";
            return "book-cover";
        }

        // ---- Nivel: una tarjeta por cada nivel que habilita algo ----
        List<TableCard> LevelCards()
        {
            var list = new List<TableCard>();
            int claimed = _progress.Level, reached = _progress.ReachedLevel;
            for (int l = 2; l <= PlayerProgress.MaxLevel; l++)
            {
                var unl = LevelUnlocks.At(l);
                if (unl.Count == 0) continue;
                int target = l;
                bool done = l <= claimed, ready = !done && l <= reached;
                var c = new TableCard
                {
                    Id = "lvl" + l, Name = "Nivel " + l, Icon = LevelIcon(l),
                    Subtitle = unl[0] + (unl.Count > 1 ? "  +" + (unl.Count - 1) : ""),
                    State = done ? CardState.Owned : (ready ? CardState.Available : CardState.Locked),
                    Price = done ? "" : (ready ? "¡Listo!" : PlayerProgress.XpForLevel(l) + " XP"),
                    Description = "Habilita: " + string.Join(", ", unl) + ".",
                    ButtonLabel = done ? "Ya subiste" : (ready ? "Subir al nivel " + l : "Te falta experiencia"),
                    CanAct = ready,
                    Act = () => { bool any = false; while (_progress.Level < target && _progress.ClaimLevel()) any = true; return any; },
                };
                if (!done) c.Reqs.Add(new CardReq { Text = "Experiencia " + _progress.Xp + " / " + PlayerProgress.XpForLevel(l), Met = _progress.Xp >= PlayerProgress.XpForLevel(l) });
                if (ready && l > claimed + 1) c.Description += " Sube también los niveles anteriores.";
                list.Add(c);
            }
            return list;
        }

        // ---- Mochilas ----
        List<TableCard> BackpackCards()
        {
            var list = new List<TableCard>();
            foreach (var r in _pack.Rows())
            {
                var t = r.Tier;
                var c = new TableCard
                {
                    Id = "pack" + t.Index, Name = t.Name, Icon = t.Index >= 3 ? "backpack" : "knapsack",
                    Subtitle = t.CapacityKg.ToString("0") + " kg · " + t.Slots + " ranuras", Description = t.Description,
                    Price = r.State == BackpackState.Owned ? "" : Money(t.Cost),
                };
                switch (r.State)
                {
                    case BackpackState.Owned: c.State = t.Index == _pack.Tier ? CardState.Current : CardState.Owned; c.ButtonLabel = t.Index == _pack.Tier ? "En uso" : "La superaste"; break;
                    case BackpackState.Available: c.State = CardState.Available; c.ButtonLabel = "Comprar  " + Money(t.Cost); c.CanAct = true; break;
                    default: c.State = CardState.Locked; c.ButtonLabel = r.State == BackpackState.Later ? "Más adelante" : "Todavía no"; break;
                }
                if (r.State != BackpackState.Owned)
                {
                    c.Reqs.Add(new CardReq { Text = "Nivel " + t.MinLevel, Met = _progress.Level >= t.MinLevel });
                    c.Reqs.Add(new CardReq { Text = Money(t.Cost), Met = _wallet.Money >= t.Cost });
                    if (r.State == BackpackState.Later) c.Reqs.Add(new CardReq { Text = "Primero la mochila anterior", Met = false });
                    c.Preview.Add("Peso  " + _pack.CapacityKg.ToString("0") + " kg  →  " + t.CapacityKg.ToString("0") + " kg");
                    c.Preview.Add("Ranuras  " + _pack.Slots + "  →  " + t.Slots);
                }
                c.Act = () => _pack.BuyNext();
                list.Add(c);
            }
            return list;
        }

        // ---- Mejoras personales (las del vehiculo se compran en el taller) ----
        static string UpgradeIcon(string id)
        {
            switch (id) { case "detector": return "detector"; case "shovel": return "spade"; case "trunk": return "backpack"; default: return "compass"; }
        }

        List<TableCard> UpgradeCards()
        {
            var list = new List<TableCard>();
            foreach (var def in _upgrades.Definitions)
            {
                if (UpgradeKinds.IsGarage(def.Kind) || UpgradeKinds.IsRetired(def.Kind)) continue;
                string id = def.Id;
                int lvl = _upgrades.Level(id), cost = _upgrades.NextCost(id);
                bool maxed = cost < 0;
                var c = new TableCard
                {
                    Id = id, Name = def.Name, Icon = UpgradeIcon(id), Description = def.Description,
                    Subtitle = "Nivel " + lvl + " de " + def.MaxLevel,
                    Price = maxed ? "" : Money(cost),
                    State = maxed ? CardState.Owned : (_wallet.Money >= cost ? CardState.Available : CardState.Locked),
                    ButtonLabel = maxed ? "Al máximo" : "Comprar  " + Money(cost),
                    CanAct = !maxed && _wallet.Money >= cost,
                    Act = () => _upgrades.TryPurchase(id, _wallet),
                };
                if (!maxed) c.Reqs.Add(new CardReq { Text = Money(cost), Met = _wallet.Money >= cost });
                list.Add(c);
            }
            return list;
        }

        // ---- La casa: etapas y mejoras ----
        static string FeatureIcon(string id) => id == HomeCatalog.Restoration ? "brush" : "amphora";
        static string StageIcon(int i) => i == 0 ? "home_caravan" : (i == 1 ? "home_cabin_wood" : "home_cabin_log");

        List<TableCard> HomeCards()
        {
            var list = new List<TableCard>();
            foreach (var r in _home.StageRows())
            {
                int idx = int.Parse(r.Id);
                var c = new TableCard { Id = "stage" + idx, Name = r.Name, Icon = StageIcon(idx), Description = r.Description, Subtitle = "Casa", Price = r.State == HomeState.Owned ? "" : Money(r.Cost) };
                Fill(c, r, idx == _home.Stage, () => _home.BuyNextStage());
                if (r.State != HomeState.Owned && idx == _home.Stage + 1) AddAlt(c, "stage" + idx, r.Cost, () => _home.CanBuyNextStageWithMaterials(HomeMaterials), () => _home.BuyNextStageWithMaterials(HomeMaterials));
                if (r.State != HomeState.Owned) c.Preview.Add("Casa  " + _home.CurrentStage.Name + "  →  " + r.Name);
                list.Add(c);
            }
            foreach (var r in _home.FeatureRows())
            {
                string id = r.Id;
                var c = new TableCard { Id = id, Name = r.Name, Icon = FeatureIcon(id), Description = r.Description, Subtitle = "Mejora", Price = r.State == HomeState.Owned ? "" : Money(r.Cost) };
                Fill(c, r, false, () => _home.BuyFeature(id));
                if (r.State != HomeState.Owned && r.State != HomeState.NeedsStage) AddAlt(c, id, r.Cost, () => _home.CanBuyFeatureWithMaterials(id, HomeMaterials), () => _home.BuyFeatureWithMaterials(id, HomeMaterials));
                list.Add(c);
            }
            return list;
        }

        void AddAlt(TableCard c, string id, int cost, Func<bool> can, Func<bool> act)
        {
            if (HomeMaterials == null || !HomeMaterials.HasRecipe(id)) return;
            c.AltLabel = "Con materiales  " + Money(HomeService.DiscountedCost(cost));
            c.AltDetail = HomeMaterials.Describe(id);
            c.AltCanAct = can(); c.AltAct = act;
        }

        void Fill(TableCard c, HomeRow r, bool current, Func<bool> buy)
        {
            c.Act = buy;
            switch (r.State)
            {
                case HomeState.Owned: c.State = current ? CardState.Current : CardState.Owned; c.ButtonLabel = current ? "Tu casa" : "La tenés"; break;
                case HomeState.Available: c.State = CardState.Available; c.ButtonLabel = "Comprar  " + Money(r.Cost); c.CanAct = true; break;
                default: c.State = CardState.Locked; c.ButtonLabel = r.State == HomeState.Later ? "Más adelante" : "Todavía no"; break;
            }
            if (r.State == HomeState.Owned) return;
            c.Reqs.Add(new CardReq { Text = "Nivel " + r.MinLevel, Met = _progress.Level >= r.MinLevel });
            if (r.MinStage > 0) c.Reqs.Add(new CardReq { Text = HomeCatalog.Stages[r.MinStage].Name, Met = _home.Stage >= r.MinStage });
            c.Reqs.Add(new CardReq { Text = Money(r.Cost), Met = _wallet.Money >= r.Cost });
            if (r.State == HomeState.Later) c.Reqs.Add(new CardReq { Text = "Primero la etapa anterior", Met = false });
        }
    }
}
