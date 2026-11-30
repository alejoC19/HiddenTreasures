using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Collection;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using HuesoOxido.Inventory;
using HuesoOxido.SaveSystem;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Dos pantallas de la casilla: el MOSTRADOR (vender, restaurar, equipo, permisos, viajar, museo, partida) y la MESA DE TRABAJO
    /// (nivel, mochilas, mejoras y la casa). Solo llama a los servicios.
    /// </summary>
    public sealed class ShopView : MonoBehaviour
    {
        enum Page { Sell, Restore, Backpacks, Upgrades, Equipment, Permits, Travel, Museum, Game, Level, Home }
        enum Mode { Counter, Table }

        static readonly Page[] CounterPages = { Page.Sell, Page.Restore, Page.Equipment, Page.Permits, Page.Travel, Page.Museum, Page.Game };
        static readonly Page[] TablePages = { Page.Level, Page.Backpacks, Page.Upgrades, Page.Home };

        public sealed class Deps
        {
            public TradingService Trade; public UpgradeService Upgrades; public PermitService Permits;
            public CollectionLog Collection; public Wallet Wallet; public IItemLookup Lookup;
            public IReadOnlyList<IItemInfo> AllItems;
            public InventoryModel Backpack; public InventoryModel Trunk;
            public ISessionActions Session;
            public ToolShop Tools;
            public BackpackService Pack;
            public PlayerProgress Progress;
            public HomeService Home;
            public Func<string> CurrentBiome;
            public Action<string> Travel;
            public Func<float> GetSensitivity;
            public Action<float> SetSensitivity;
        }

        Deps _d;
        GameObject _root;
        RectTransform _content;
        Text _money;
        Page _page = Page.Sell;
        Mode _mode = Mode.Counter;
        Text _title;
        bool _open, _dirty, _confirmNew;
        readonly Dictionary<Page, Button> _tabs = new Dictionary<Page, Button>();

        public bool IsOpen => _open;

        public void Initialize(Transform canvas, Deps deps)
        {
            _d = deps;
            var dim = UiFactory.Panel(canvas, "ShopView", new Color(0f, 0f, 0f, 0.55f));
            _root = dim.gameObject;
            UiFactory.Stretch(dim.rectTransform);
            var panel = UiFactory.Panel(dim.transform, "Panel", UiFactory.PanelColor);
            UiFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 780f));

            _title = UiFactory.Label(panel.transform, "MOSTRADOR", 30, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Region(_title.rectTransform, 0.03f, 0.92f, 0.4f, 0.99f);
            _money = UiFactory.Label(panel.transform, "", 28, UiFactory.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            UiFactory.Region(_money.rectTransform, 0.5f, 0.92f, 0.97f, 0.99f);

            var tabRow = UiFactory.Rect("Tabs", panel.transform);
            UiFactory.Region(tabRow, 0.03f, 0.84f, 0.97f, 0.915f);
            var h = tabRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8f; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            AddTab(tabRow, Page.Sell, "Vender");
            AddTab(tabRow, Page.Restore, "Restaurar");
            AddTab(tabRow, Page.Equipment, "Equipo");
            AddTab(tabRow, Page.Permits, "Permisos");
            AddTab(tabRow, Page.Travel, "Viajar");
            AddTab(tabRow, Page.Museum, "Museo");
            AddTab(tabRow, Page.Game, "Partida");
            AddTab(tabRow, Page.Level, "Nivel");
            AddTab(tabRow, Page.Backpacks, "Mochilas");
            AddTab(tabRow, Page.Upgrades, "Mejoras");
            AddTab(tabRow, Page.Home, "La casa");

            var list = UiFactory.ScrollList(panel.transform, "List", out _content);
            UiFactory.Region(list, 0.03f, 0.04f, 0.97f, 0.82f);

            var hint = UiFactory.Label(panel.transform, "Esc para cerrar", 16, UiFactory.Muted, TextAnchor.LowerRight);
            UiFactory.Region(hint.rectTransform, 0.6f, 0.0f, 0.97f, 0.04f);

            _d.Wallet.Changed += _ => MarkDirty();
            _d.Upgrades.Changed += MarkDirty;
            if (_d.Pack != null) _d.Pack.Changed += MarkDirty;
            if (_d.Progress != null) _d.Progress.Changed += MarkDirty;
            if (_d.Home != null) _d.Home.Changed += MarkDirty;
            _d.Permits.Changed += MarkDirty;
            _d.Collection.Changed += MarkDirty;
            _d.Backpack.Changed += MarkDirty;
            _d.Trunk.Changed += MarkDirty;
            _root.SetActive(false);
        }

        void AddTab(Transform parent, Page page, string label)
        {
            var b = UiFactory.MakeButton(parent, label, () => { _page = page; _confirmNew = false; MarkDirty(); }, 100f, 40f, 20);
            _tabs[page] = b;
        }

        void MarkDirty() { _dirty = true; }

        /// <summary>Abre el mostrador (vender, equipo, permisos...).</summary>
        public void Open() { SetMode(Mode.Counter); Show(); }
        /// <summary>Abre la mesa de trabajo (nivel, mochilas, mejoras, casa). Si hay un nivel por subir, empieza en esa pagina.</summary>
        public void OpenTable() { SetMode(Mode.Table); if (_d.Progress != null && _d.Progress.PendingLevels > 0) _page = Page.Level; Show(); }
        /// <summary>Solo para la herramienta de comprobacion en modo edicion: abre directo una pagina de la mesa.</summary>
        public void PreviewTable(int page = 0) { SetMode(Mode.Table); _page = TablePages[Mathf.Clamp(page, 0, TablePages.Length - 1)]; Show(); _dirty = false; Rebuild(); }
        public void PreviewBackpacks() => PreviewTable(1);
        public void PreviewCounter(int page = 0) { SetMode(Mode.Counter); _page = CounterPages[Mathf.Clamp(page, 0, CounterPages.Length - 1)]; Show(); _dirty = false; Rebuild(); }

        public void OpenMuseum() { SetMode(Mode.Counter); _page = Page.Museum; Show(); }

        void Show() { _open = true; _root.SetActive(true); _dirty = true; }

        void SetMode(Mode m)
        {
            _mode = m; _confirmNew = false;
            var pages = m == Mode.Table ? TablePages : CounterPages;
            if (System.Array.IndexOf(pages, _page) < 0) _page = pages[0];
            _title.text = m == Mode.Table ? "MESA DE TRABAJO" : "MOSTRADOR";
            foreach (var kv in _tabs) kv.Value.gameObject.SetActive(System.Array.IndexOf(pages, kv.Key) >= 0);
        }
        public void Close() { _open = false; _confirmNew = false; _root.SetActive(false); }

        void Update() { if (_open && _dirty) { _dirty = false; Rebuild(); } }

        void Rebuild()
        {
            UiFactory.Clear(_content);
            _money.text = "<color=#" + UiFactory.Hex(UiFactory.Accent) + ">$ " + _d.Wallet.Money + "</color>";
            foreach (var kv in _tabs)
                UiFactory.SetStyle(kv.Value, kv.Key == _page ? ButtonStyle.Yellow : ButtonStyle.Grey);

            switch (_page)
            {
                case Page.Sell: BuildSell(); break;
                case Page.Restore: BuildRestore(); break;
                case Page.Backpacks: BuildBackpacks(); break;
                case Page.Upgrades: BuildUpgrades(); break;
                case Page.Equipment: BuildEquipment(); break;
                case Page.Permits: BuildPermits(); break;
                case Page.Travel: BuildTravel(); break;
                case Page.Museum: BuildMuseum(); break;
                case Page.Level: BuildLevel(); break;
                case Page.Home: BuildHome(); break;
                default: BuildGame(); break;
            }
        }

        string Name(ItemInstance it)
        {
            if (!_d.Lookup.TryGet(it.DefinitionId, out var info)) return it.DefinitionId;
            string dup = _d.Collection.IsDisplayed(info.Id) ? "  <color=#" + UiFactory.Hex(UiFactory.Muted) + ">(duplicado)</color>" : "";
            return "<color=#" + UiFactory.Hex(RarityStyle.ColorOf(info.Rarity)) + ">" + info.DisplayName + "</color>  <color=#"
                   + UiFactory.Hex(UiFactory.Muted) + ">" + Mathf.RoundToInt(it.Condition * 100f) + "%</color>" + dup;
        }

        void Row(string text, string button, Action onClick, bool enabled = true)
        {
            var row = UiFactory.Row(_content, 50f);
            UiFactory.RowText(row, text);
            if (button != null)
            {
                var b = UiFactory.MakeButton(row, button, onClick, 150f, 38f, 18);
                b.interactable = enabled;
            }
        }

        void Header(string text) => UiFactory.Label(_content, "<b>" + text + "</b>", 22, UiFactory.Accent);

        IEnumerable<(string source, InventoryModel inv)> Sources()
        {
            yield return ("Mochila", _d.Backpack);
            yield return ("Baúl", _d.Trunk);
        }

        void BuildSell()
        {
            // Resumen: todo lo vendible (mochila + baul) y cuanto vale en total.
            int grandTotal = 0, grandCount = 0;
            foreach (var (_, inv0) in Sources())
                foreach (var it0 in inv0.Items) { int pr = _d.Trade.PriceOf(it0); if (pr > 0) { grandTotal += pr; grandCount++; } }
            UiFactory.Label(_content, "Tus hallazgos valen <b><color=#" + UiFactory.Hex(UiFactory.Accent) + ">$" + grandTotal + "</color></b>  (" + grandCount + " objetos)  ·  Dinero: $" + _d.Wallet.Money, 20, UiFactory.TextColor);

            bool any = false;
            foreach (var (source, inv) in Sources())
            {
                if (inv.Items.Count == 0) continue;
                any = true;
                int total = 0;
                foreach (var it in inv.Items) total += _d.Trade.PriceOf(it);
                Header(source + "  ·  " + inv.TotalWeight.ToString("0.0") + " kg");
                var inv2 = inv;
                Row("Vender todo de " + source.ToLower() + " (" + inv.Items.Count + " objetos)", "Todo  $" + total, () => _d.Trade.SellAll(inv2));
                var sorted = new List<ItemInstance>(inv.Items);
                sorted.Sort((x, y) => _d.Trade.PriceOf(y).CompareTo(_d.Trade.PriceOf(x)));   // lo mas valioso primero
                foreach (var it in sorted)
                {
                    var item = it;
                    Row(Name(item), "Vender  $" + _d.Trade.PriceOf(item), () => _d.Trade.Sell(inv2, item.Uid));
                }
            }
            if (!any) UiFactory.Label(_content, "No tenés hallazgos para vender. Explorá el bosque con el detector.", 20, UiFactory.Muted);
        }

        /// <summary>Si la mejora de la casa no esta comprada, muestra el aviso y devuelve true.</summary>
        bool Locked(string featureId, string what)
        {
            if (_d.Home == null || _d.Home.Has(featureId)) return false;
            var t = UiFactory.Label(_content, what + " todavía no está disponible. Mejorá la casa en la mesa de trabajo (pestaña La casa).", 21, UiFactory.Muted);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
            return true;
        }

        void BuildRestore()
        {
            if (Locked(HomeCatalog.Restoration, "La restauración")) return;
            bool any = false;
            foreach (var (source, inv) in Sources())
            {
                foreach (var it in new List<ItemInstance>(inv.Items))
                {
                    int cost = _d.Trade.RestoreCost(it);
                    if (cost < 0) continue;
                    any = true;
                    var item = it; var inv2 = inv;
                    Row(Name(item) + "  <color=#" + UiFactory.Hex(UiFactory.Muted) + ">(" + source.ToLower() + ")</color>", "Restaurar  $" + cost,
                        () => _d.Trade.Restore(inv2, item.Uid), _d.Wallet.Money >= cost);
                }
            }
            if (!any) UiFactory.Label(_content, "Nada para restaurar. Restaurar sube el valor de venta de una pieza hasta el máximo.", 20, UiFactory.Muted);
        }

        /// <summary>Mochilas: cada una aguanta mas peso y tiene mas ranuras; se compran en orden con el nivel y el dinero que piden.</summary>
        void BuildBackpacks()
        {
            if (_d.Pack == null) return;
            int lvl = _d.Progress != null ? _d.Progress.Level : 1;
            var head = UiFactory.Label(_content, "Tu nivel: <b>" + lvl + "</b>   ·   Tu mochila: <b>" + _d.Pack.Current.Name + "</b>   (" + _d.Pack.CapacityKg.ToString("0") + " kg, " + _d.Pack.Slots + " ranuras)", 22, UiFactory.TextColor);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            foreach (var r in _d.Pack.Rows())
            {
                var t = r.Tier;
                var row = UiFactory.Row(_content, 72f);
                var ic = UiFactory.Panel(row, "Icon", new Color(0.93f, 0.9f, 0.82f, r.State == BackpackState.Later ? 0.4f : 1f));
                ic.sprite = UiSkin.Icon(t.Index >= 3 ? "backpack" : "knapsack");
                ic.preserveAspect = true; ic.raycastTarget = false;
                var ile = ic.gameObject.AddComponent<LayoutElement>(); ile.preferredWidth = 54f; ile.preferredHeight = 54f;
                string state = r.State == BackpackState.Owned ? (t.Index == _d.Pack.Tier ? "  <color=#" + UiFactory.Hex(UiFactory.Good) + ">EN USO</color>" : "  <color=#" + UiFactory.Hex(UiFactory.Muted) + ">(la superaste)</color>") : "";
                UiFactory.RowText(row, "<b>" + t.Name + "</b>" + state + "\n<color=#" + UiFactory.Hex(UiFactory.Muted) + ">" + t.CapacityKg.ToString("0") + " kg  ·  " + t.Slots + " ranuras  ·  " + t.Description + "</color>", 19);
                string label; bool can = false;
                switch (r.State)
                {
                    case BackpackState.Owned: label = "TENÉS"; break;
                    case BackpackState.Available: label = "Comprar  $" + t.Cost; can = true; break;
                    case BackpackState.NeedsLevel: label = "Nivel " + t.MinLevel; break;
                    case BackpackState.NeedsMoney: label = "$" + t.Cost + "  (te falta plata)"; break;
                    default: label = "Nivel " + t.MinLevel + "  ·  $" + t.Cost; break;
                }
                var b = UiFactory.MakeButton(row, label, () => _d.Pack.BuyNext(), 230f, 46f, 17);
                b.interactable = can;
                if (r.State == BackpackState.Available) UiFactory.SetStyle(b, ButtonStyle.Green);
            }
            var tip = UiFactory.Label(_content, "Subís de nivel con lo que encontrás y vendés. Las mochilas se compran en orden.", 17, UiFactory.Muted);
            tip.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        }

        static string Grey(string t) => "<color=#" + UiFactory.Hex(UiFactory.Muted) + ">" + t + "</color>";

        /// <summary>Nivel: la experiencia se gana afuera, pero el nivel se sube aca, en la mesa. Muestra que habilita cada nivel.</summary>
        void BuildLevel()
        {
            var p = _d.Progress; if (p == null) return;
            var head = UiFactory.Label(_content, "Nivel <b>" + p.Level + "</b>   ·   experiencia <b>" + p.Xp + "</b>"
                + (p.ReachedLevel < PlayerProgress.MaxLevel ? "   (siguiente nivel: " + PlayerProgress.XpForLevel(p.ReachedLevel + 1) + ")" : "   (nivel máximo)"), 24, UiFactory.TextColor);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            var row = UiFactory.Row(_content, 84f);
            if (p.PendingLevels > 0)
            {
                int next = p.Level + 1;
                var unl = LevelUnlocks.At(next);
                UiFactory.RowText(row, "<b><color=#" + UiFactory.Hex(UiFactory.Good) + ">¡Nivel " + next + " listo para subir!</color></b>\n"
                    + Grey(unl.Count > 0 ? "Habilita: " + string.Join(", ", unl) : "Sin desbloqueos nuevos en este nivel.")
                    + (p.PendingLevels > 1 ? Grey("   ·   " + p.PendingLevels + " niveles pendientes") : ""), 21);
                var b = UiFactory.MakeButton(row, "Subir al nivel " + next, () => p.ClaimLevel(), 250f, 50f, 19);
                UiFactory.SetStyle(b, ButtonStyle.Green);
            }
            else
            {
                UiFactory.RowText(row, "<b>Al día.</b>\n" + Grey(p.ReachedLevel >= PlayerProgress.MaxLevel ? "Ya sos nivel máximo." : "Te faltan " + p.XpToNext + " de experiencia para el nivel " + (p.ReachedLevel + 1) + ". Se gana encontrando, restaurando y vendiendo."), 21);
            }

            Header("Lo que viene");
            bool any = false;
            for (int l = p.Level + 1; l <= PlayerProgress.MaxLevel; l++)
            {
                var unl = LevelUnlocks.At(l);
                if (unl.Count == 0) continue;
                any = true;
                var r = UiFactory.Row(_content, 46f);
                UiFactory.RowText(r, "<b>Nivel " + l + "</b>   " + string.Join(", ", unl) + (l <= p.ReachedLevel ? "   <color=#" + UiFactory.Hex(UiFactory.Good) + ">(listo)</color>" : ""), 20);
            }
            if (!any) UiFactory.Label(_content, "Ya desbloqueaste todo.", 20, UiFactory.Muted);
        }

        /// <summary>La casa: etapa actual (casilla, cabañas) y las mejoras que habilitan cosas.</summary>
        void BuildHome()
        {
            var h = _d.Home; if (h == null) return;
            int lvl = _d.Progress != null ? _d.Progress.Level : 1;
            var head = UiFactory.Label(_content, "Tu casa: <b>" + h.CurrentStage.Name + "</b>   ·   nivel <b>" + lvl + "</b>", 24, UiFactory.TextColor);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            Header("Casa");
            foreach (var r in h.StageRows())
            {
                var row = UiFactory.Row(_content, 72f);
                string state = r.State == HomeState.Owned ? (r.Id == h.Stage.ToString() ? "  <color=#" + UiFactory.Hex(UiFactory.Good) + ">ACTUAL</color>" : "  " + Grey("(la superaste)")) : "";
                UiFactory.RowText(row, "<b>" + r.Name + "</b>" + state + "\n" + Grey(r.Description), 20);
                HomeButton(row, r, () => h.BuyNextStage());
            }

            Header("Mejoras de la casa");
            foreach (var r in h.FeatureRows())
            {
                string id = r.Id;
                var row = UiFactory.Row(_content, 72f);
                string need = r.State == HomeState.NeedsStage ? "  " + Grey("(pide: " + HomeCatalog.Stages[r.MinStage].Name + ")") : "";
                UiFactory.RowText(row, "<b>" + r.Name + "</b>" + need + "\n" + Grey(r.Description), 20);
                HomeButton(row, r, () => h.BuyFeature(id));
            }
        }

        void HomeButton(Transform row, HomeRow r, Action buy)
        {
            string label; bool can = false;
            switch (r.State)
            {
                case HomeState.Owned: label = "TENÉS"; break;
                case HomeState.Available: label = "Comprar  $" + r.Cost; can = true; break;
                case HomeState.NeedsLevel: label = "Nivel " + r.MinLevel + "  ·  $" + r.Cost; break;
                case HomeState.NeedsMoney: label = "$" + r.Cost + "  (te falta plata)"; break;
                case HomeState.NeedsStage: label = "Mejorá la casa  ·  $" + r.Cost; break;
                default: label = "Más adelante"; break;
            }
            var b = UiFactory.MakeButton(row, label, buy, 250f, 46f, 17);
            b.interactable = can;
            if (r.State == HomeState.Available) UiFactory.SetStyle(b, ButtonStyle.Green);
        }

        /// <summary>Herramientas para la barra (teclas 4 a 9 y linterna 2) y reparaciones de las gastadas.</summary>
        void BuildEquipment()
        {
            if (_d.Tools == null) return;
            foreach (var r in _d.Tools.Rows())
            {
                string id = r.Id;
                var row = UiFactory.Row(_content, 66f);
                UiFactory.RowText(row, "<b>" + r.Name + "</b>\n<color=#" + UiFactory.Hex(UiFactory.Muted) + ">" + r.Description + "</color>", 20);
                var b = UiFactory.MakeButton(row, r.Owned ? "LO TENÉS" : "Comprar  $" + r.Cost, () => _d.Tools.Buy(id), 170f, 42f, 18);
                b.interactable = r.CanBuy;
            }
            var repairs = _d.Tools.Repairs();
            if (repairs.Count > 0)
            {
                UiFactory.Label(_content, "<b>Reparaciones</b>", 22, UiFactory.Accent);
                foreach (var r in repairs)
                {
                    var kind = r.Kind;
                    var row = UiFactory.Row(_content, 56f);
                    UiFactory.RowText(row, "<b>" + r.Name + "</b>  desgaste " + Mathf.RoundToInt((1f - r.Durability) * 100f) + "%", 20);
                    var b = UiFactory.MakeButton(row, "Reparar  $" + r.Cost, () => _d.Tools.Repair(kind), 170f, 42f, 18);
                    b.interactable = r.CanPay;
                }
            }
        }

        void BuildUpgrades()
        {
            foreach (var def in _d.Upgrades.Definitions)
            {
                if (UpgradeKinds.IsGarage(def.Kind) || UpgradeKinds.IsRetired(def.Kind)) continue;   // las mejoras del vehiculo se compran en el taller (menu de pausa)
                string id = def.Id;
                int lvl = _d.Upgrades.Level(id);
                int cost = _d.Upgrades.NextCost(id);
                string text = "<b>" + def.Name + "</b>  Nivel " + lvl + "/" + def.MaxLevel + "\n<color=#" + UiFactory.Hex(UiFactory.Muted) + ">" + def.Description + "</color>";
                var row = UiFactory.Row(_content, 66f);
                UiFactory.RowText(row, text, 20);
                var b = UiFactory.MakeButton(row, cost < 0 ? "MÁXIMO" : "Comprar  $" + cost, () => _d.Upgrades.TryPurchase(id, _d.Wallet), 170f, 42f, 18);
                b.interactable = cost >= 0 && _d.Wallet.Money >= cost;
            }
        }

        void BuildPermits()
        {
            UiFactory.Label(_content, "Sin permiso no se puede excavar. Cada terreno tiene el suyo.", 19, UiFactory.Muted);
            foreach (var p in _d.Permits.Definitions)
            {
                string id = p.Id;
                bool owned = _d.Permits.Owns(id);
                var row = UiFactory.Row(_content, 66f);
                UiFactory.RowText(row, "<b>" + p.Name + "</b>\n<color=#" + UiFactory.Hex(UiFactory.Muted) + ">" + p.Description + "</color>", 20);
                var b = UiFactory.MakeButton(row, owned ? "ACTIVO" : "Comprar  $" + p.Cost, () => _d.Permits.TryBuy(id, _d.Wallet), 170f, 42f, 18);
                b.interactable = !owned && _d.Wallet.Money >= p.Cost;
            }
        }

        void BuildTravel()
        {
            UiFactory.Label(_content, "Cada ecosistema tiene su propio terreno, clima y hallazgos. Necesitás su permiso para viajar. Se guarda la partida antes de partir.", 19, UiFactory.Muted);
            string here = _d.CurrentBiome != null ? _d.CurrentBiome() : Biomes.ForestId;
            foreach (var b in Biomes.All)
            {
                string id = b.Id;
                bool isHere = id == here;
                bool allowed = b.IsDefault || _d.Permits.Owns(b.PermitId);
                var row = UiFactory.Row(_content, 78f);
                string status = isHere ? "<color=#" + UiFactory.Hex(UiFactory.Good) + ">Estás aquí</color>" : (allowed ? "" : "<color=#" + UiFactory.Hex(UiFactory.Muted) + ">Requiere: Permiso ($" + b.PermitCost + ", en la pestaña Permisos)</color>");
                UiFactory.RowText(row, "<b>" + b.Name + "</b>   " + status + "\n<color=#" + UiFactory.Hex(UiFactory.Muted) + ">" + b.Description + "</color>", 20);
                var btn = UiFactory.MakeButton(row, isHere ? "AQUÍ" : (allowed ? "Viajar" : "Bloqueado"), () => { Close(); _d.Travel?.Invoke(id); }, 170f, 42f, 18);
                btn.interactable = !isHere && allowed && _d.Travel != null;
            }
        }

        void BuildMuseum()
        {
            if (Locked(HomeCatalog.Showcase, "El museo")) return;
            int total = _d.AllItems.Count;
            UiFactory.Label(_content, "Descubiertas: " + _d.Collection.DiscoveredCount + " / " + total + "     Exhibidas: " + _d.Collection.DisplayedCount + " / " + total, 22, UiFactory.TextColor);

            Header("Exhibir piezas");
            bool any = false;
            foreach (var (source, inv) in Sources())
            {
                foreach (var it in new List<ItemInstance>(inv.Items))
                {
                    if (_d.Collection.IsDisplayed(it.DefinitionId)) continue;
                    any = true;
                    var item = it; var inv2 = inv;
                    Row(Name(item) + "  <color=#" + UiFactory.Hex(UiFactory.Muted) + ">(" + source.ToLower() + ")</color>", "Exhibir", () => _d.Trade.Display(inv2, item.Uid));
                }
            }
            if (!any) UiFactory.Label(_content, "No tenés piezas nuevas para exhibir. Solo se exhibe una por tipo; las demás son duplicados para vender.", 19, UiFactory.Muted);

            Header("Catálogo");
            foreach (var info in _d.AllItems)
            {
                int times = _d.Collection.TimesFound(info.Id);
                string text;
                if (times == 0) text = "<color=#" + UiFactory.Hex(UiFactory.Muted) + ">???  (sin descubrir)</color>";
                else text = "<color=#" + UiFactory.Hex(RarityStyle.ColorOf(info.Rarity)) + ">" + info.DisplayName + "</color>  x" + times
                            + (_d.Collection.IsDisplayed(info.Id) ? "   <color=#" + UiFactory.Hex(UiFactory.Good) + ">EXHIBIDA</color>" : "")
                            + (info.IsFiction ? "   <color=#" + UiFactory.Hex(UiFactory.Accent) + ">ficción</color>" : "");
                Row(text, null, null);
            }
        }

        void BuildGame()
        {
            UiFactory.Label(_content, "El juego guarda al dormir en la casilla. También podés guardar con F5.", 20, UiFactory.Muted);
            var sens = UiFactory.Row(_content, 50f);
            UiFactory.RowText(sens, "Sensibilidad de cámara: <b>" + _d.GetSensitivity().ToString("0.0") + "</b>");
            UiFactory.MakeButton(sens, "−", () => { _d.SetSensitivity(_d.GetSensitivity() - 0.1f); MarkDirty(); }, 60f, 38f, 24);
            UiFactory.MakeButton(sens, "+", () => { _d.SetSensitivity(_d.GetSensitivity() + 0.1f); MarkDirty(); }, 60f, 38f, 24);
            Row("Guardar partida", "Guardar", () => { _d.Session.SaveGame(); MarkDirty(); });
            Row("Cargar la última partida guardada", "Cargar", () => _d.Session.LoadGame(), _d.Session.HasSave);
            Row(_confirmNew ? "<color=#" + UiFactory.Hex(UiFactory.Bad) + ">¿Seguro? Se borra todo el progreso.</color>" : "Empezar de cero",
                _confirmNew ? "Confirmar" : "Nueva partida",
                () => { if (_confirmNew) { _confirmNew = false; _d.Session.NewGame(); } else { _confirmNew = true; MarkDirty(); } });
        }
    }
}
