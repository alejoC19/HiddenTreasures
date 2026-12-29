using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Core;
using HuesoOxido.Discovery;
using HuesoOxido.Inventory;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Mesa de limpieza: eliges una pieza de la mochila o el baul, la cepillas por sectores (presion suave/media/fuerte), ves las pistas
    /// que aparecen e identificas la pieza. Toda la logica esta en CleaningBench/CleaningSession; aqui solo se dibuja y se pasan clics.
    /// </summary>
    public sealed class CleaningView : MonoBehaviour
    {
        public sealed class Deps
        {
            public CleaningBench Bench; public InventoryModel Backpack, Trunk; public IItemLookup Lookup; public ResearchLog Research;
            public FindWorkbook Workbook; public Func<bool> HasBrush; public Action<string> Notify;
        }

        const float BrushSeconds = 0.6f;
        static readonly float[] Pressures = { 0.25f, 0.5f, 0.85f };
        static readonly string[] PressureNames = { "Suave", "Media", "Fuerte" };

        Deps _d; GameObject _root; RectTransform _list, _detail;
        ItemInstance _item; CleaningSession _session; int _pressure = 0; string _message = "";
        readonly Dictionary<string, List<Clue>> _clues = new Dictionary<string, List<Clue>>();
        bool _open;
        public bool IsOpen => _open;

        public void Initialize(Transform canvas, Deps deps)
        {
            _d = deps;
            var dim = UiFactory.Panel(canvas, "CleaningView", new Color(0f, 0f, 0f, 0.6f));
            _root = dim.gameObject; UiFactory.Stretch(dim.rectTransform);
            var panel = UiFactory.Panel(dim.transform, "Panel", UiFactory.PanelColor);
            UiFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 740f));
            var title = UiFactory.Label(panel.transform, "MESA DE LIMPIEZA", 30, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Region(title.rectTransform, 0.03f, 0.92f, 0.6f, 0.99f);
            var hint = UiFactory.Label(panel.transform, "Esc para cerrar", 16, UiFactory.Muted, TextAnchor.MiddleRight);
            UiFactory.Region(hint.rectTransform, 0.6f, 0.92f, 0.97f, 0.99f);
            var list = UiFactory.ScrollList(panel.transform, "Items", out _list);
            UiFactory.Region(list, 0.03f, 0.04f, 0.35f, 0.9f);
            _detail = UiFactory.Rect("Detail", panel.transform);
            UiFactory.Region(_detail, 0.37f, 0.04f, 0.97f, 0.9f);
            _root.SetActive(false);
        }

        public void Open() { _open = true; _root.SetActive(true); _message = ""; Refresh(); }
        public void Close() { _open = false; if (_root != null) _root.SetActive(false); }

        IEnumerable<ItemInstance> Candidates()
        {
            foreach (var it in _d.Backpack.Items) if (_d.Bench.CanClean(it)) yield return it;
            foreach (var it in _d.Trunk.Items) if (_d.Bench.CanClean(it)) yield return it;
        }

        string NameOf(ItemInstance it) => _d.Lookup != null && _d.Lookup.TryGet(it.DefinitionId, out var info) ? info.DisplayName : it.DefinitionId;

        void Select(ItemInstance it)
        {
            _item = it; _message = "";
            _session = it == null ? null : _d.Bench.Begin(it, CleaningBench.ToolQuality(_d.HasBrush != null && _d.HasBrush()));
            Refresh();
        }

        void Refresh()
        {
            UiFactory.Clear(_list);
            int n = 0;
            foreach (var it in Candidates())
            {
                n++; var captured = it;
                float dirt = _d.Workbook.State(it).Dirt;
                string stage = _d.Research.StageOf(it.Uid) >= ResearchStage.Cleaned ? "limpia" : Mathf.RoundToInt(dirt * 100f) + "% sucia";
                var b = UiFactory.MakeButton(_list, NameOf(it) + "\n<size=15>" + stage + "</size>", () => Select(captured), 300f, 58f, 19);
                UiFactory.SetStyle(b, _item != null && _item.Uid == it.Uid ? ButtonStyle.Yellow : ButtonStyle.Grey);
            }
            if (_item != null && !_d.Bench.CanClean(_item)) { _item = null; _session = null; }
            if (n == 0)
            {
                var t = UiFactory.Label(_list, "No tenés piezas para limpiar. Los hallazgos con historia aparecen acá.", 18, UiFactory.Muted, TextAnchor.UpperLeft);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 90f;
            }
            BuildDetail();
        }

        void BuildDetail()
        {
            UiFactory.Clear(_detail);
            if (_item == null)
            {
                var t = UiFactory.Label(_detail, "Elegí una pieza de la lista.", 22, UiFactory.Muted, TextAnchor.MiddleCenter);
                UiFactory.Stretch(t.rectTransform); return;
            }
            bool brush = _d.HasBrush != null && _d.HasBrush();
            var name = UiFactory.Label(_detail, NameOf(_item), 28, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Region(name.rectTransform, 0f, 0.92f, 1f, 1f);
            var tool = UiFactory.Label(_detail, brush ? "Herramienta: cepillo de arqueólogo" : "Herramienta: a mano (más lento, más riesgo; un cepillo ayuda)", 17, UiFactory.Muted, TextAnchor.MiddleLeft);
            UiFactory.Region(tool.rectTransform, 0f, 0.86f, 1f, 0.92f);
            if (_session != null && _session.SafePressure < 0.5f)
            {
                var w = UiFactory.Label(_detail, "Pieza frágil: cuidado con la presión.", 17, UiFactory.Bad, TextAnchor.MiddleLeft);
                UiFactory.Region(w.rectTransform, 0f, 0.80f, 1f, 0.86f);
            }

            // presion
            var pr = UiFactory.Rect("Pressure", _detail); UiFactory.Region(pr, 0f, 0.70f, 1f, 0.79f);
            var h = pr.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8f; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childAlignment = TextAnchor.MiddleLeft;
            var lab = UiFactory.Label(pr, "Presión:", 20, UiFactory.TextColor, TextAnchor.MiddleLeft); lab.gameObject.AddComponent<LayoutElement>().preferredWidth = 90f;
            for (int i = 0; i < 3; i++)
            {
                int k = i; var b = UiFactory.MakeButton(pr, PressureNames[i], () => { _pressure = k; BuildDetail(); }, 110f, 42f, 19);
                UiFactory.SetStyle(b, _pressure == i ? ButtonStyle.Yellow : ButtonStyle.Grey);
            }

            // sectores
            var grid = UiFactory.Rect("Sectors", _detail); UiFactory.Region(grid, 0f, 0.36f, 1f, 0.69f);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(170f, 74f); g.spacing = new Vector2(10f, 10f); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 3;
            for (int i = 0; i < CleaningSession.Sectors; i++)
            {
                int s = i; float soil = _session != null ? _session.SoilAt(i) : 0f;
                string txt = "Sector " + (i + 1) + "\n<size=15>" + (soil <= 0.02f ? "limpio" : Mathf.RoundToInt(soil * 100f) + "% sucio") + (_session != null && _session.IsRevealed(i) ? "  ·  pista" : "") + "</size>";
                var b = UiFactory.MakeButton(grid, txt, () => Brush(s), 170f, 74f, 19);
                UiFactory.SetStyle(b, soil <= 0.02f ? ButtonStyle.Green : ButtonStyle.Grey);
            }

            // pistas y mensaje
            var clues = new List<string>();
            if (_session != null) foreach (var c in _session.RevealedClues()) clues.Add("• " + c.Text);
            else if (_clues.TryGetValue(_item.Uid, out var old)) foreach (var c in old) clues.Add("• " + c.Text);
            var ct = UiFactory.Label(_detail, (clues.Count > 0 ? "Pistas encontradas:\n" + string.Join("\n", clues) : "Cepillá los sectores para descubrir pistas sobre la pieza.") + (_message.Length > 0 ? "\n\n" + _message : ""),
                                     17, UiFactory.TextColor, TextAnchor.UpperLeft);
            UiFactory.Region(ct.rectTransform, 0f, 0.12f, 1f, 0.35f);

            // acciones
            var act = UiFactory.Rect("Actions", _detail); UiFactory.Region(act, 0f, 0f, 1f, 0.1f);
            var ah = act.gameObject.AddComponent<HorizontalLayoutGroup>();
            ah.spacing = 12f; ah.childControlWidth = true; ah.childControlHeight = true; ah.childForceExpandWidth = false; ah.childAlignment = TextAnchor.MiddleLeft;
            UiFactory.MakeButton(act, "Terminar limpieza", FinishCleaning, 230f, 46f, 20);
            var idb = UiFactory.MakeButton(act, "Identificar", IdentifyNow, 180f, 46f, 20);
            bool can = _d.Bench.CanIdentify(_item);
            UiFactory.SetStyle(idb, can ? ButtonStyle.Green : ButtonStyle.Grey); idb.interactable = can;
        }

        void Brush(int sector)
        {
            if (_session == null) return;
            var r = _session.Brush(sector, Pressures[_pressure], BrushSeconds);
            _message = r.Damaged ? "¡Cuidado! Esa presión puede dañar la pieza." : (r.Revealed != null ? "Apareció una pista." : "");
            BuildDetail();
        }

        void FinishCleaning()
        {
            if (_session == null) return;
            var rep = _d.Bench.Finish(_session, _item);
            _clues[_item.Uid] = rep.Clues;
            _message = "Limpieza: " + Mathf.RoundToInt(rep.CleanFraction * 100f) + "%" + (rep.ConditionLost > 0.001f ? " · la pieza perdió estado" : "")
                     + (rep.ReadyToIdentify ? " · ya se puede identificar." : " · todavía está muy sucia para identificarla.");
            _session = _d.Bench.Begin(_item, CleaningBench.ToolQuality(_d.HasBrush != null && _d.HasBrush()));
            Refresh();
        }

        void IdentifyNow()
        {
            if (_item == null) return;
            _clues.TryGetValue(_item.Uid, out var clues);
            var rep = _d.Bench.Identify(_item, clues);
            string nm = NameOf(_item);
            if (!rep.Ok) { _message = rep.Reason; BuildDetail(); return; }
            string opinion = rep.Opinion.BelievesAuthentic ? "parece auténtica" : "hay señales de que podría ser falsa";
            _d.Notify?.Invoke(nm + " identificada: " + opinion + " (seguridad " + Mathf.RoundToInt(rep.Opinion.Confidence * 100f) + "%).");
            if (rep.Inscription != null) _d.Notify?.Invoke("Inscripción: «" + rep.Inscription + "»");
            _item = null; _session = null; _message = "";
            Refresh();
        }
    }
}
