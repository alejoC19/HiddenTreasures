using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Core;
using HuesoOxido.Economy;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Mesa de trabajo de la casilla. Tres zonas, como las tiendas de mejoras de los buenos juegos:
    /// pestañas con icono a la izquierda, cuadricula de tarjetas grandes al centro y a la derecha el detalle de lo elegido
    /// (que pide, que mejora, y un unico boton de accion). Solo llama a <see cref="TableModel"/>.
    /// </summary>
    public sealed class TableView : MonoBehaviour
    {
        public sealed class Deps
        {
            public TableModel Model; public PlayerProgress Progress; public BackpackService Pack; public HomeService Home;
            public UpgradeService Upgrades; public Wallet Wallet; public ToolBelt Belt; public Action OpenCleaning;
        }

        static readonly TablePage[] Pages = { TablePage.Character, TablePage.Level, TablePage.Backpacks, TablePage.Upgrades, TablePage.Home };

        Deps _d;
        GameObject _root;
        Text _money, _summary;
        RectTransform _gridContent, _detail, _summaryBarFill, _charInfo;
        Image _summaryBarBack;
        TablePage _page = TablePage.Character;
        RectTransform _charPanel;
        PortraitView _portrait;
        /// <summary>Apagado hasta tener un personaje realista (el modelo gratis de bajo poligono se ve como muñeco).</summary>
        const bool ShowPortrait = false;
        Image _gridBack, _detailBack;
        string _selected;
        bool _open, _dirty;
        readonly Dictionary<TablePage, Button> _tabs = new Dictionary<TablePage, Button>();
        readonly Dictionary<TablePage, Image> _dots = new Dictionary<TablePage, Image>();

        public bool IsOpen => _open;

        static string TabIcon(TablePage p)
        {
            switch (p) { case TablePage.Character: return "knapsack"; case TablePage.Level: return "book-cover"; case TablePage.Backpacks: return "knapsack"; case TablePage.Upgrades: return "spade"; default: return "home_caravan"; }
        }

        public void Initialize(Transform canvas, Deps deps)
        {
            _d = deps;
            var dim = UiFactory.Panel(canvas, "TableView", new Color(0f, 0f, 0f, 0.55f));
            _root = dim.gameObject;
            UiFactory.Stretch(dim.rectTransform);
            var panel = UiFactory.Panel(dim.transform, "Panel", UiFactory.PanelColor);
            UiFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 780f));

            var title = UiFactory.Label(panel.transform, "MESA DE TRABAJO", 30, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Region(title.rectTransform, 0.03f, 0.92f, 0.5f, 0.99f);
            _money = UiFactory.Label(panel.transform, "", 28, UiFactory.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            UiFactory.Region(_money.rectTransform, 0.5f, 0.92f, 0.97f, 0.99f);

            // Pestañas verticales con icono
            var tabCol = UiFactory.Rect("Tabs", panel.transform);
            UiFactory.Region(tabCol, 0.02f, 0.06f, 0.19f, 0.9f);
            var v = tabCol.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8f; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            foreach (var p in Pages) AddTab(tabCol, p);
            if (_d.OpenCleaning != null)
            {
                var clean = UiFactory.MakeButton(tabCol, "Limpiar piezas", () => _d.OpenCleaning(), 100f, 56f, 18);
                clean.GetComponent<LayoutElement>().minHeight = 56f;
                UiFactory.SetStyle(clean, ButtonStyle.Green);
            }

            // Resumen (nivel / mochila / casa) sobre la cuadricula
            _summary = UiFactory.Label(panel.transform, "", 22, UiFactory.TextColor, TextAnchor.MiddleLeft);
            UiFactory.Region(_summary.rectTransform, 0.21f, 0.835f, 0.66f, 0.9f);
            _summaryBarFill = UiFactory.Bar(panel.transform, "SummaryBar", UiFactory.Good, out _summaryBarBack);
            _summaryBarBack.color = new Color(0.32f, 0.3f, 0.27f, 1f);
            UiFactory.Region(_summaryBarBack.rectTransform, 0.21f, 0.80f, 0.66f, 0.825f);

            // Cuadricula de tarjetas
            var list = UiFactory.ScrollList(panel.transform, "Grid", out _gridContent);
            UiFactory.Region(list, 0.21f, 0.06f, 0.66f, 0.79f);
            var vlg = _gridContent.GetComponent<VerticalLayoutGroup>(); if (vlg != null) DestroyImmediate(vlg);
            var grid = _gridContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(178f, 206f); grid.spacing = new Vector2(10f, 10f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.UpperCenter;

            // Detalle
            var detail = UiFactory.Panel(panel.transform, "Detail", new Color(0f, 0f, 0f, 0.35f));
            UiFactory.Region(detail.rectTransform, 0.68f, 0.06f, 0.98f, 0.9f);
            _detail = detail.rectTransform;
            _detailBack = detail;
            _gridBack = list.GetComponent<Image>();

            // Pagina del personaje: retrato, nivel y herramientas (ocupa el lugar de la cuadricula y el detalle)
            _charPanel = UiFactory.Rect("CharPanel", panel.transform);
            UiFactory.Region(_charPanel, 0.21f, 0.06f, 0.98f, 0.9f);
            if (ShowPortrait)
            {
                _portrait = PortraitView.Create(_charPanel, 420, 640);
                UiFactory.Region(_portrait.Image.rectTransform, 0.0f, 0.0f, 0.4f, 1.0f);
            }
            var info = UiFactory.Rect("Info", _charPanel);
            UiFactory.Region(info, ShowPortrait ? 0.42f : 0.03f, 0.0f, ShowPortrait ? 1.0f : 0.8f, 1.0f);
            _charInfo = info;

            var hint = UiFactory.Label(panel.transform, "Esc para cerrar", 16, UiFactory.Muted, TextAnchor.LowerRight);
            UiFactory.Region(hint.rectTransform, 0.6f, 0.0f, 0.97f, 0.05f);

            _d.Wallet.Changed += _ => MarkDirty();
            _d.Progress.Changed += MarkDirty;
            _d.Pack.Changed += MarkDirty;
            _d.Home.Changed += MarkDirty;
            _d.Upgrades.Changed += MarkDirty;
            _root.SetActive(false);
        }

        void AddTab(Transform parent, TablePage p)
        {
            var b = UiFactory.MakeButton(parent, "", () => { _page = p; _selected = null; MarkDirty(); }, 100f, 78f, 20);
            var le = b.GetComponent<LayoutElement>(); le.preferredHeight = 78f; le.minHeight = 78f;
            var lbl = b.GetComponentInChildren<Text>();
            lbl.text = TableModel.PageName(p); lbl.fontSize = 20; lbl.alignment = TextAnchor.LowerCenter; lbl.fontStyle = FontStyle.Bold; lbl.rectTransform.offsetMin = new Vector2(0f, 8f);
            var ic = UiFactory.Panel(b.transform, "Icon", Color.white);
            ic.sprite = UiSkin.Icon(TabIcon(p)); ic.preserveAspect = true; ic.raycastTarget = false;
            ic.color = UiSkin.IconTint(TabIcon(p), UiSkin.ButtonText, 1f);
            UiFactory.Region(ic.rectTransform, 0.2f, 0.34f, 0.8f, 0.94f);
            var dot = UiFactory.Panel(b.transform, "Dot", Color.white);
            dot.sprite = UiSkin.Get("Kit/round_green"); dot.raycastTarget = false;
            UiFactory.Place(dot.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(22f, 22f));
            _tabs[p] = b; _dots[p] = dot;
        }

        void MarkDirty() { _dirty = true; }

        public void Open() { _open = true; _root.SetActive(true); _dirty = true; if (_d.Progress.PendingLevels > 0) { _page = TablePage.Level; _selected = null; } }
        public void Close() { _open = false; _root.SetActive(false); if (_portrait != null) _portrait.SetActive(false); }
        /// <summary>Solo para la herramienta de comprobacion en modo edicion.</summary>
        public void Preview(TablePage page, string selected = null) { _page = page; _selected = selected; Open(); _page = page; _selected = selected; _dirty = false; Rebuild(); }

        public void RenderPortrait() { if (_portrait != null) _portrait.RenderNow(); }

        void Update() { if (_open && _dirty) { _dirty = false; Rebuild(); } }

        void Rebuild()
        {
            _money.text = "<color=#" + UiFactory.Hex(UiFactory.Accent) + ">$ " + _d.Wallet.Money + "</color>";
            bool isChar = _page == TablePage.Character;
            _charPanel.gameObject.SetActive(isChar); _gridBack.gameObject.SetActive(!isChar); _detailBack.gameObject.SetActive(!isChar);
            if (_portrait != null) _portrait.SetActive(isChar && _open);
            foreach (var kv in _tabs) { UiFactory.SetStyle(kv.Value, kv.Key == _page ? ButtonStyle.Yellow : ButtonStyle.Grey); _dots[kv.Key].gameObject.SetActive(kv.Key != _page && _d.Model.HasAction(kv.Key)); }
            if (isChar) { _summary.text = ""; _summaryBarBack.gameObject.SetActive(false); BuildCharacter(); return; }
            BuildSummary();

            var cards = _d.Model.Cards(_page);
            if (_selected == null || cards.Find(c => c.Id == _selected) == null) _selected = DefaultSelection(cards);
            UiFactory.Clear(_gridContent);
            foreach (var c in cards) AddCard(c);
            var sel = cards.Find(c => c.Id == _selected);
            BuildDetail(sel);
        }

        static string DefaultSelection(List<TableCard> cards)
        {
            foreach (var c in cards) if (c.CanAct) return c.Id;
            foreach (var c in cards) if (c.State == CardState.Current) return c.Id;
            foreach (var c in cards) if (c.State == CardState.Locked) return c.Id;
            return cards.Count > 0 ? cards[0].Id : null;
        }

        void BuildSummary()
        {
            bool bar = false; float frac = 0f; string text = "";
            switch (_page)
            {
                case TablePage.Level:
                    var p = _d.Progress;
                    text = "Nivel <b>" + p.Level + "</b>" + (p.PendingLevels > 0 ? "   <color=#" + UiFactory.Hex(UiFactory.Good) + ">+" + p.PendingLevels + " por subir</color>" : "")
                         + "   ·   <b>" + p.Xp + "</b>" + (p.ReachedLevel < PlayerProgress.MaxLevel ? " / " + PlayerProgress.XpForLevel(p.ReachedLevel + 1) + " XP" : " XP");
                    bar = true; frac = p.Progress01; break;
                case TablePage.Backpacks:
                    text = "Tu mochila: <b>" + _d.Pack.Current.Name + "</b>   " + _d.Pack.CapacityKg.ToString("0") + " kg · " + _d.Pack.Slots + " ranuras"; break;
                case TablePage.Home:
                    text = "Tu casa: <b>" + _d.Home.CurrentStage.Name + "</b>"; break;
                default:
                    text = "Mejoras para vos. Las del vehículo se compran en el taller (menú de pausa)."; break;
            }
            _summary.text = text;
            _summaryBarBack.gameObject.SetActive(bar);
            if (bar) UiFactory.SetBar(_summaryBarFill, frac, UiFactory.Good);
        }

        // ---------- personaje ----------
        void BuildCharacter()
        {
            UiFactory.Clear(_charInfo);
            var p = _d.Progress;
            var name = UiFactory.Label(_charInfo, "Explorador", 30, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Region(name.rectTransform, 0f, 0.9f, 1f, 1f);
            var lvl = UiFactory.Label(_charInfo, "Nivel <b>" + p.Level + "</b>" + (p.PendingLevels > 0 ? "   <color=#" + UiFactory.Hex(UiFactory.Good) + ">+" + p.PendingLevels + " por subir</color>" : ""), 24, UiFactory.TextColor, TextAnchor.MiddleLeft);
            UiFactory.Region(lvl.rectTransform, 0f, 0.82f, 1f, 0.9f);
            var bar = UiFactory.Bar(_charInfo, "XpBar", UiFactory.Good, out var back);
            back.color = new Color(0.32f, 0.3f, 0.27f, 1f);
            UiFactory.Region(back.rectTransform, 0f, 0.775f, 1f, 0.805f);
            UiFactory.SetBar(bar, p.Progress01, UiFactory.Good);
            var xp = UiFactory.Label(_charInfo, p.Xp + (p.ReachedLevel < PlayerProgress.MaxLevel ? " / " + PlayerProgress.XpForLevel(p.ReachedLevel + 1) : "") + " XP", 17, UiFactory.Muted, TextAnchor.MiddleLeft);
            UiFactory.Region(xp.rectTransform, 0f, 0.725f, 1f, 0.775f);

            if (p.PendingLevels > 0)
            {
                var b = UiFactory.MakeButton(_charInfo, "Subir al nivel " + (p.Level + 1), () => { p.ClaimLevel(); MarkDirty(); }, 100f, 52f, 20);
                Destroy(b.GetComponent<LayoutElement>());
                UiFactory.Region(b.GetComponent<RectTransform>(), 0f, 0.6f, 1f, 0.71f);
                UiFactory.SetStyle(b, ButtonStyle.Green);
            }
            else
            {
                var t = UiFactory.Label(_charInfo, p.ReachedLevel >= PlayerProgress.MaxLevel ? "Nivel máximo." : "Te faltan " + p.XpToNext + " XP para el nivel " + (p.ReachedLevel + 1) + ".", 18, UiFactory.Muted, TextAnchor.MiddleLeft);
                UiFactory.Region(t.rectTransform, 0f, 0.6f, 1f, 0.71f);
            }

            var pack = UiFactory.Label(_charInfo, "Mochila: <b>" + _d.Pack.Current.Name + "</b>   " + _d.Pack.CapacityKg.ToString("0") + " kg · " + _d.Pack.Slots + " ranuras", 18, UiFactory.TextColor, TextAnchor.MiddleLeft);
            UiFactory.Region(pack.rectTransform, 0f, 0.52f, 1f, 0.59f);
            var home = UiFactory.Label(_charInfo, "Casa: <b>" + _d.Home.CurrentStage.Name + "</b>", 18, UiFactory.TextColor, TextAnchor.MiddleLeft);
            UiFactory.Region(home.rectTransform, 0f, 0.45f, 1f, 0.52f);

            var head = UiFactory.Label(_charInfo, "Herramientas (teclas 1 a 9)", 17, UiFactory.Muted, TextAnchor.MiddleLeft);
            UiFactory.Region(head.rectTransform, 0f, 0.36f, 1f, 0.42f);
            if (_d.Belt == null) return;
            for (int i = 0; i < ToolBelt.SlotCount; i++)
            {
                var k = _d.Belt.KindAt(i);
                var cell = UiFactory.Panel(_charInfo, "Tool" + i, Color.white);
                cell.sprite = UiSkin.Get("Kit/square_grey"); cell.raycastTarget = false;
                float x0 = (i % 5) * 0.2f, y0 = i < 5 ? 0.2f : 0.03f;
                UiFactory.Region(cell.rectTransform, x0 + 0.005f, y0, x0 + 0.195f, y0 + 0.15f);
                if (k.HasValue)
                {
                    var ic = UiFactory.Panel(cell.transform, "Icon", Color.white);
                    string icon = ToolIcons.Of(k.Value);
                    ic.sprite = UiSkin.Icon(icon); ic.preserveAspect = true; ic.raycastTarget = false;
                    ic.color = UiSkin.IconTint(icon, UiFactory.TextColor, _d.Belt.Owns(k.Value) ? 1f : 0.35f);
                    UiFactory.Region(ic.rectTransform, 0.14f, 0.14f, 0.86f, 0.86f);
                }
                var num = UiFactory.Label(cell.transform, (i + 1).ToString(), 14, UiFactory.Muted, TextAnchor.UpperLeft);
                UiFactory.Region(num.rectTransform, 0.08f, 0.55f, 0.5f, 0.98f);
            }
        }

        // ---------- tarjeta ----------
        static string KitFor(TableCard c, bool selected)
        {
            if (selected) return "yellow";
            switch (c.State) { case CardState.Available: return "green"; case CardState.Current: return "grey"; default: return "grey"; }
        }

        void AddCard(TableCard c)
        {
            bool selected = c.Id == _selected;
            var id = c.Id;
            var btn = UiFactory.MakeButton(_gridContent, "", () => { _selected = id; MarkDirty(); }, 178f, 206f, 18);
            UiFactory.SetStyle(btn, selected ? ButtonStyle.Yellow : (c.State == CardState.Available ? ButtonStyle.Green : ButtonStyle.Grey));
            var img = btn.GetComponent<Image>();
            if (c.State == CardState.Locked && !selected) img.color = new Color(0.7f, 0.7f, 0.7f, 1f);
            Destroy(btn.GetComponent<LayoutElement>());
            var lbl = btn.GetComponentInChildren<Text>(); lbl.gameObject.SetActive(false);

            float dim = c.State == CardState.Locked ? 0.45f : 1f;
            var ic = UiFactory.Panel(btn.transform, "Icon", Color.white);
            ic.sprite = UiSkin.Icon(c.Icon); ic.preserveAspect = true; ic.raycastTarget = false;
            ic.color = UiSkin.IconTint(c.Icon, UiSkin.ButtonText, dim);
            UiFactory.Region(ic.rectTransform, 0.12f, 0.48f, 0.88f, 0.95f);

            var name = UiFactory.Label(btn.transform, c.Name, 17, UiSkin.ButtonText, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Region(name.rectTransform, 0.04f, 0.28f, 0.96f, 0.48f);
            var sub = UiFactory.Label(btn.transform, c.Subtitle, 16, new Color(0.25f, 0.22f, 0.18f), TextAnchor.UpperCenter);
            UiFactory.Region(sub.rectTransform, 0.06f, 0.12f, 0.94f, 0.28f);

            string tag; Color tagColor;
            switch (c.State)
            {
                case CardState.Current: tag = "EN USO"; tagColor = new Color(0.12f, 0.45f, 0.15f); break;
                case CardState.Owned: tag = "LISTO"; tagColor = new Color(0.12f, 0.45f, 0.15f); break;
                case CardState.Available: tag = c.Price; tagColor = new Color(0.1f, 0.35f, 0.12f); break;
                default: tag = string.IsNullOrEmpty(c.Price) ? "BLOQUEADO" : c.Price; tagColor = new Color(0.45f, 0.18f, 0.14f); break;
            }
            var price = UiFactory.Label(btn.transform, tag, 18, tagColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Region(price.rectTransform, 0.05f, 0.015f, 0.95f, 0.13f);
        }

        // ---------- detalle ----------
        void BuildDetail(TableCard c)
        {
            UiFactory.Clear(_detail);
            if (c == null) return;
            var ic = UiFactory.Panel(_detail, "BigIcon", Color.white);
            ic.sprite = UiSkin.Icon(c.Icon); ic.preserveAspect = true; ic.raycastTarget = false;
            ic.color = UiSkin.IconTint(c.Icon, UiFactory.TextColor, 1f);
            UiFactory.Region(ic.rectTransform, 0.2f, 0.7f, 0.8f, 0.98f);

            var name = UiFactory.Label(_detail, c.Name, 28, UiFactory.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Region(name.rectTransform, 0.04f, 0.62f, 0.96f, 0.71f);
            var desc = UiFactory.Label(_detail, c.Description, 18, UiFactory.TextColor, TextAnchor.UpperCenter);
            bool hasAlt = c.AltLabel != null;
            UiFactory.Region(desc.rectTransform, 0.06f, hasAlt ? 0.52f : 0.46f, 0.94f, 0.62f);

            // Requisitos: una linea por cada uno, con el circulo verde o rojo del kit
            float y = hasAlt ? 0.50f : 0.44f;
            if (c.Reqs.Count > 0)
            {
                var head = UiFactory.Label(_detail, "Pide", 16, UiFactory.Muted, TextAnchor.MiddleLeft);
                UiFactory.Region(head.rectTransform, 0.08f, y - 0.045f, 0.9f, y);
                y -= 0.05f;
                foreach (var r in c.Reqs)
                {
                    var dot = UiFactory.Panel(_detail, "ReqDot", Color.white);
                    dot.sprite = UiSkin.Get(r.Met ? "Kit/round_green" : "Kit/round_red"); dot.raycastTarget = false;
                    UiFactory.Region(dot.rectTransform, 0.08f, y - 0.04f, 0.08f + 0.05f, y - 0.004f);
                    var t = UiFactory.Label(_detail, r.Text, 18, r.Met ? UiFactory.Good : UiFactory.Bad, TextAnchor.MiddleLeft);
                    UiFactory.Region(t.rectTransform, 0.16f, y - 0.045f, 0.96f, y);
                    y -= 0.048f;
                }
            }
            if (c.Preview.Count > 0 && !hasAlt)
            {
                y -= 0.01f;
                var head = UiFactory.Label(_detail, "Mejora", 16, UiFactory.Muted, TextAnchor.MiddleLeft);
                UiFactory.Region(head.rectTransform, 0.08f, y - 0.045f, 0.9f, y);
                y -= 0.05f;
                foreach (var line in c.Preview)
                {
                    var t = UiFactory.Label(_detail, line, 17, UiFactory.TextColor, TextAnchor.MiddleLeft);
                    UiFactory.Region(t.rectTransform, 0.08f, y - 0.045f, 0.96f, y);
                    y -= 0.048f;
                }
            }

            var act = c.Act;
            var b = UiFactory.MakeButton(_detail, c.ButtonLabel, () => { if (act != null) act(); MarkDirty(); }, 100f, 56f, 21);
            Destroy(b.GetComponent<LayoutElement>());
            UiFactory.Region(b.GetComponent<RectTransform>(), 0.06f, 0.03f, 0.94f, hasAlt ? 0.11f : 0.13f);
            b.interactable = c.CanAct;
            if (c.CanAct) UiFactory.SetStyle(b, ButtonStyle.Green);
            if (c.AltLabel != null)
            {
                var alt = c.AltAct;
                var ab = UiFactory.MakeButton(_detail, c.AltLabel, () => { if (alt != null) alt(); MarkDirty(); }, 100f, 48f, 18);
                Destroy(ab.GetComponent<LayoutElement>());
                UiFactory.Region(ab.GetComponent<RectTransform>(), 0.06f, 0.12f, 0.94f, 0.19f);
                ab.interactable = c.AltCanAct;
                if (c.AltCanAct) UiFactory.SetStyle(ab, ButtonStyle.Green);
                var det = UiFactory.Label(_detail, c.AltDetail ?? "", 15, c.AltCanAct ? UiFactory.Good : UiFactory.Muted, TextAnchor.UpperCenter);
                det.horizontalOverflow = HorizontalWrapMode.Wrap; det.verticalOverflow = VerticalWrapMode.Truncate;
                UiFactory.Region(det.rectTransform, 0.05f, 0.195f, 0.95f, 0.27f);
            }
        }
    }
}
