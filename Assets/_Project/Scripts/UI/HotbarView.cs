using System;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Core;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Barra de herramientas en pantalla (teclas 1 a 9): nombre, herramienta en mano, bloqueada o rota, desgaste y bateria de la linterna.
    /// Solo lee el <see cref="ToolBelt"/>; no cambia nada.
    /// </summary>
    public sealed class HotbarView : MonoBehaviour
    {
        public sealed class Deps
        {
            public ToolBelt Belt;
            public Func<bool> CompassOn;
            /// <summary>La lampara de excavacion esta puesta en el suelo.</summary>
            public Func<bool> WorkLightOn;
            public Func<bool> Visible;
        }

        const float CellW = 80f, CellH = 56f, Gap = 6f;
        static readonly Color Ready = new Color(0.06f, 0.055f, 0.045f, 0.72f), Active = new Color(0.50f, 0.36f, 0.14f, 0.95f),
                              Locked = new Color(0.03f, 0.03f, 0.03f, 0.45f), Broken = new Color(0.42f, 0.10f, 0.08f, 0.85f);

        sealed class Cell { public Image Back; public Text Num, Name; public RectTransform Bar; public Image BarBack; public int State = -1; public EquipmentKind? Shown; public bool ShownInit; }

        Deps _d;
        GameObject _root;
        readonly Cell[] _cells = new Cell[9];

        public void Initialize(Transform canvas, Deps deps)
        {
            _d = deps;
            var row = UiFactory.Rect("Hotbar", canvas);
            _root = row.gameObject;
            float total = 9 * CellW + 8 * Gap;
            UiFactory.Place(row, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(total, CellH));
            for (int i = 0; i < 9; i++)
            {
                var c = new Cell();
                c.Back = UiFactory.Panel(row, "Slot" + (i + 1), Ready);
                UiFactory.Place(c.Back.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * (CellW + Gap), 0f), new Vector2(CellW, CellH));
                c.Num = UiFactory.Label(c.Back.transform, (i + 1).ToString(), 13, UiFactory.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
                UiFactory.Region(c.Num.rectTransform, 0.06f, 0.62f, 0.5f, 1f);
                c.Name = UiFactory.Label(c.Back.transform, "", 14, UiFactory.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
                c.Name.horizontalOverflow = HorizontalWrapMode.Overflow; c.Name.verticalOverflow = VerticalWrapMode.Overflow;
                UiFactory.Region(c.Name.rectTransform, 0f, 0.22f, 1f, 0.7f);
                c.Bar = UiFactory.Bar(c.Back.transform, "Bar", UiFactory.Good, out c.BarBack);
                UiFactory.Region(c.BarBack.rectTransform, 0.08f, 0.07f, 0.92f, 0.17f);
                c.Bar.anchorMin = new Vector2(0f, 0f); c.Bar.anchorMax = new Vector2(1f, 0f);
                _cells[i] = c;
            }
            _root.SetActive(false);
        }

        void Update() { Refresh(); }

        public void Refresh()
        {
            if (_d == null || _d.Belt == null) return;
            bool visible = _d.Visible == null || _d.Visible();
            if (_root.activeSelf != visible) _root.SetActive(visible);
            if (!visible) return;
            var belt = _d.Belt;
            for (int i = 0; i < 9; i++)
            {
                var c = _cells[i];
                var av = belt.AvailabilityOfSlot(i);
                var kindAt = belt.KindAt(i);
                if (!c.ShownInit || kindAt != c.Shown) { c.Shown = kindAt; c.ShownInit = true; c.Name.text = kindAt.HasValue ? ToolBelt.NameOfKind(kindAt.Value) : "—"; c.State = -1; }
                bool on = false;
                if (kindAt.HasValue)
                {
                    switch (kindAt.Value)
                    {
                        case EquipmentKind.Compass: on = _d.CompassOn != null && _d.CompassOn(); break;
                        case EquipmentKind.Flashlight: on = belt.LightOn; break;
                        case EquipmentKind.WorkLight: on = _d.WorkLightOn != null && _d.WorkLightOn(); break;
                        default: on = belt.ActiveSlot == i; break;
                    }
                }
                int state = av == ToolAvailability.Locked || av == ToolAvailability.Empty ? 0 : (av == ToolAvailability.Broken ? 1 : (on ? 3 : 2));
                if (state != c.State)
                {
                    c.State = state;
                    c.Back.color = state == 0 ? Locked : (state == 1 ? Broken : (state == 3 ? Active : Ready));
                    c.Name.color = state == 0 ? new Color(1f, 1f, 1f, 0.35f) : UiFactory.TextColor;
                }
                // Barra inferior: desgaste de las herramientas que se gastan, bateria de la linterna
                var kind = kindAt ?? EquipmentKind.Radio;   // Radio: valor de relleno, no se gasta ni tiene bateria
                if (kindAt.HasValue && ToolBelt.WearsOut(kind) && av != ToolAvailability.Locked && av != ToolAvailability.Empty)
                {
                    float d = belt.Durability(kind);
                    c.BarBack.gameObject.SetActive(true);
                    UiFactory.SetBar(c.Bar, d, d < 0.25f ? UiFactory.Bad : UiFactory.Good);
                }
                else if (kindAt.HasValue && kind == EquipmentKind.Flashlight && av != ToolAvailability.Locked && av != ToolAvailability.Empty)
                {
                    float f = belt.BatteryCapacity() > 0f ? belt.BatterySeconds / belt.BatteryCapacity() : 0f;
                    c.BarBack.gameObject.SetActive(true);
                    UiFactory.SetBar(c.Bar, f, f < 0.15f ? UiFactory.Bad : UiFactory.Accent);
                }
                else c.BarBack.gameObject.SetActive(false);
            }
        }
    }
}
