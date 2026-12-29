using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Core;
using HuesoOxido.Discovery;
using HuesoOxido.Materials;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Libreta de campo (tecla J): todos los sitios con tesoro del mapa. Lo no descubierto aparece como "???"; al desenterrarlo
    /// se muestra nombre, rareza y una descripcion breve. Solo lee datos (FieldJournal arma las lineas).
    /// </summary>
    public sealed class JournalView : MonoBehaviour
    {
        Func<IEnumerable<JournalSite>> _sites;
        IItemLookup _lookup;
        QuestManager _quests;
        GameObject _root;
        RectTransform _content;
        Text _summary, _questLine;
        bool _open;
        enum Tab { Sites, Codex, Leads, Materials }
        Tab _tab = Tab.Sites;
        Codex _codex; LeadBook _leads; LeadCatalog _leadCat;
        Button _tabSites, _tabCodex, _tabLeads, _tabMaterials;
        CampStore _camp; MaterialCatalog _matCat;

        public bool IsOpen => _open;

        public void Initialize(Transform canvas, Func<IEnumerable<JournalSite>> sites, IItemLookup lookup, QuestManager quests, Codex codex = null, LeadBook leads = null, LeadCatalog leadCat = null, CampStore camp = null, MaterialCatalog matCat = null)
        {
            _camp = camp; _matCat = matCat;
            _sites = sites; _lookup = lookup; _quests = quests; _codex = codex; _leads = leads; _leadCat = leadCat;
            var dim = UiFactory.Panel(canvas, "JournalView", new Color(0f, 0f, 0f, 0.6f));
            _root = dim.gameObject;
            UiFactory.Stretch(dim.rectTransform);
            var panel = UiFactory.Panel(dim.transform, "Panel", UiFactory.PanelColor);
            UiFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 760f));

            var title = UiFactory.Label(panel.transform, "LIBRETA DE CAMPO", 30, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Region(title.rectTransform, 0.03f, 0.92f, 0.6f, 0.99f);
            var hint = UiFactory.Label(panel.transform, "J / Esc para cerrar", 16, UiFactory.Muted, TextAnchor.MiddleRight);
            UiFactory.Region(hint.rectTransform, 0.6f, 0.92f, 0.97f, 0.99f);

            _summary = UiFactory.Label(panel.transform, "", 22, UiFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Region(_summary.rectTransform, 0.03f, 0.86f, 0.97f, 0.92f);
            _questLine = UiFactory.Label(panel.transform, "", 18, UiFactory.Muted, TextAnchor.MiddleLeft);
            UiFactory.Region(_questLine.rectTransform, 0.03f, 0.815f, 0.97f, 0.865f);

            var list = UiFactory.ScrollList(panel.transform, "Entries", out _content);
            UiFactory.Region(list, 0.03f, 0.04f, 0.97f, 0.81f);
            if (_codex != null)
            {
                var tabs = UiFactory.Rect("Tabs", panel.transform);
                UiFactory.Region(tabs, 0.03f, 0.005f, 0.97f, 0.045f);
                var h = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 10f; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true; h.childAlignment = TextAnchor.MiddleLeft;
                _tabSites = UiFactory.MakeButton(tabs, "Sitios", () => SetTab(Tab.Sites), 150f, 30f, 18);
                _tabCodex = UiFactory.MakeButton(tabs, "Códice", () => SetTab(Tab.Codex), 150f, 30f, 18);
                _tabLeads = UiFactory.MakeButton(tabs, "Pistas", () => SetTab(Tab.Leads), 150f, 30f, 18);
                if (_camp != null) _tabMaterials = UiFactory.MakeButton(tabs, "Materiales", () => SetTab(Tab.Materials), 170f, 30f, 18);
                UiFactory.Region(list, 0.03f, 0.055f, 0.97f, 0.81f);
            }
            _root.SetActive(false);
        }

        public void Open() { _open = true; _root.SetActive(true); Rebuild(); }
        /// <summary>0 = sitios, 1 = codice, 2 = pistas (para capturas y atajos).</summary>
        public void OpenTab(int tab) { _tab = (Tab)tab; Open(); }
        public void Close() { _open = false; if (_root != null) _root.SetActive(false); }

        void SetTab(Tab t) { _tab = t; Rebuild(); }

        void Rebuild()
        {
            if (_codex != null && _tab != Tab.Sites) { RebuildCodexTabs(); return; }
            var sum = FieldJournal.Build(_sites(), _lookup);
            _summary.text = "Descubiertos " + sum.TotalFound + " / " + sum.Total + "   ·   Reliquias " + sum.RelicsFound + " / " + sum.Relics.Count;
            _questLine.text = _quests != null && _quests.HasQuest ? "Objetivo: " + _quests.TitleText + "  (" + _quests.ProgressText + ")" : "";

            UiFactory.Clear(_content);
            Header("RELIQUIAS PREHISPÁNICAS", sum.RelicsFound, sum.Relics.Count);
            foreach (var e in sum.Relics) Entry(e);
            Header("HALLAZGOS DEL BOSQUE", sum.FindsFound, sum.Finds.Count);
            foreach (var e in sum.Finds) Entry(e);
        }

        void RebuildMaterials()
        {
            _questLine.text = "";
            var v = MaterialsPresenter.Build(_camp, _matCat);
            _summary.text = "MATERIALES · Mochila " + v.PersonalKg.ToString("0.0") + " / " + v.PersonalCapKg.ToString("0") + " kg  ·  Campamento " + v.SharedKg.ToString("0.0") + " kg";
            UiFactory.Clear(_content);
            if (v.Rows.Count == 0)
            {
                var t = UiFactory.Label(_content, "Todavía no tenés materiales. Al juntar chatarra con el detector, la desarmás y se guardan acá.", 18, UiFactory.Muted, TextAnchor.UpperLeft);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f; return;
            }
            MaterialGroup? last = null;
            foreach (var r in v.Rows)
            {
                if (last != r.Group) { last = r.Group; Header(MaterialsPresenter.GroupName(r.Group).ToUpperInvariant(), -1, 0); }
                var row = UiFactory.Row(_content, 46f);
                var rr = r;
                var name = UiFactory.RowText(row, "<b>" + r.Name + "</b>  <color=#" + UiFactory.Hex(UiFactory.Muted) + ">(" + MaterialsPresenter.GradeName(r.Grade) + ")</color>", 20);
                var cnt = UiFactory.Label(row, "Mochila " + r.Personal + "   ·   Campamento " + r.Shared, 18, UiFactory.TextColor, TextAnchor.MiddleRight);
                cnt.gameObject.AddComponent<LayoutElement>().preferredWidth = 300f;
                var put = UiFactory.MakeButton(row, "Guardar", () => MoveMaterial(rr, true), 110f, 36f, 17); put.interactable = r.Personal > 0;
                var take = UiFactory.MakeButton(row, "Retirar", () => MoveMaterial(rr, false), 110f, 36f, 17); take.interactable = r.Shared > 0;
            }
        }

        void MoveMaterial(MaterialRow r, bool toCamp)
        {
            string op = "ui:" + Guid.NewGuid().ToString("N");
            if (toCamp) _camp.Deposit(op, r.Id, r.Grade, r.Personal);
            else _camp.Withdraw(op, r.Id, r.Grade, r.Shared);
            Rebuild();
        }

        void RebuildCodexTabs()
        {
            if (_tab == Tab.Materials) { RebuildMaterials(); return; }
            _questLine.text = "";
            bool codexTab = _tab == Tab.Codex;
            _summary.text = codexTab ? "CÓDICE: lo que descubriste y lo que sabés de eso" : "PISTAS: lugares y líneas de investigación";
            UiFactory.Clear(_content);
            Func<string, string> nameOf = id => _lookup != null && _lookup.TryGet(id, out var info) ? info.DisplayName : null;
            var lines = codexTab ? CodexPresenter.BuildCodex(_codex, nameOf) : CodexPresenter.BuildLeads(_leadCat, _leads);
            foreach (var ln in lines) DrawLine(ln);
        }

        static Color TierColor(DiscoveryTier t)
        {
            switch (t)
            {
                case DiscoveryTier.Junk: return new Color(0.62f, 0.60f, 0.56f);
                case DiscoveryTier.Common: return RarityStyle.ColorOf(Rarity.Common);
                case DiscoveryTier.Uncommon: return RarityStyle.ColorOf(Rarity.Uncommon);
                case DiscoveryTier.Interesting: return new Color(0.55f, 0.82f, 0.85f);
                case DiscoveryTier.Rare: return RarityStyle.ColorOf(Rarity.Rare);
                case DiscoveryTier.Exceptional: return RarityStyle.ColorOf(Rarity.Epic);
                default: return RarityStyle.ColorOf(Rarity.Legendary);
            }
        }

        void DrawLine(CodexLine ln)
        {
            if (ln.Kind == CodexLineKind.Header) { Header(ln.Title, -1, 0); return; }
            int lines = string.IsNullOrEmpty(ln.Detail) ? 0 : ln.Detail.Split('\n').Length + (ln.Detail.Length > 90 ? 1 : 0);
            var row = UiFactory.Row(_content, 36f + lines * 22f);
            DestroyImmediate(row.GetComponent<HorizontalLayoutGroup>());          // antes de agregar el vertical: Unity no admite dos grupos de layout
            var v = row.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(12, 8, 4, 4); v.spacing = 2f;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            Color c = ln.Kind == CodexLineKind.Entry ? (ln.Known ? TierColor(ln.Tier) : UiFactory.Muted) : UiFactory.TextColor;
            var head = UiFactory.Label(row, "<b><color=#" + UiFactory.Hex(c) + ">" + ln.Title + "</color></b>", 20, UiFactory.TextColor, TextAnchor.MiddleLeft);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            if (lines > 0)
            {
                var d = UiFactory.Label(row, ln.Detail, 16, UiFactory.Muted, TextAnchor.UpperLeft);
                d.gameObject.AddComponent<LayoutElement>().preferredHeight = lines * 22f;
            }
        }

        void Header(string text, int found, int total)
        {
            var row = UiFactory.Row(_content, 38f);
            row.GetComponent<Image>().color = new Color(0.95f, 0.66f, 0.26f, 0.14f);
            UiFactory.RowText(row, "<b>" + text + "</b>" + (found >= 0 ? "   " + found + " / " + total : ""), 20).color = UiFactory.Accent;
        }

        void Entry(JournalEntry e)
        {
            var row = UiFactory.Row(_content, e.Discovered ? 66f : 40f);
            var le = row.GetComponent<LayoutElement>();
            DestroyImmediate(row.GetComponent<HorizontalLayoutGroup>());          // antes de agregar el vertical: Unity no admite dos grupos de layout
            var v = row.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(12, 8, 4, 4); v.spacing = 2f;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            string num = "<color=#" + UiFactory.Hex(UiFactory.Muted) + ">" + e.Title + "</color>   ";
            if (!e.Discovered)
            {
                var t = UiFactory.Label(row, num + "<color=#" + UiFactory.Hex(UiFactory.Muted) + ">" + FieldJournal.Hidden + "</color>", 20, UiFactory.TextColor, TextAnchor.MiddleLeft);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
                return;
            }
            string rar = RarityStyle.NameOf(e.Rarity);
            var head = UiFactory.Label(row, num + "<b><color=#" + UiFactory.Hex(RarityStyle.ColorOf(e.Rarity)) + ">" + e.Name + "</color></b>   <size=16><color=#"
                                       + UiFactory.Hex(RarityStyle.ColorOf(e.Rarity)) + ">" + rar + "</color></size>", 21, UiFactory.TextColor, TextAnchor.MiddleLeft);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            var desc = UiFactory.Label(row, e.Description, 16, UiFactory.Muted, TextAnchor.UpperLeft);
            desc.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
        }
    }
}
