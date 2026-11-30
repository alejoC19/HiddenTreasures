using System;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Core;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Barra de herramientas en pantalla (teclas 1 a 9): medallones con el icono de lo que el jugador puso en cada tecla (menu radial, Q).
    /// Amarillo = herramienta en mano, verde = encendida o puesta (linterna, brujula, lampara), rojo = rota, apagado = vacia o sin tener.
    /// Abajo, desgaste de las herramientas y bateria de la linterna. Arte: Kenney UI Pack e Input Prompts (CC0), iconos de game-icons.net (CC BY 3.0).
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

        const float Size = 76f, Gap = 10f;
        static readonly Color Ink = new Color(0.14f, 0.12f, 0.10f);

        sealed class Cell
        {
            public Image Back, Icon, Key; public RectTransform Bar; public Image BarBack;
            public int State = -1; public EquipmentKind? Shown; public bool ShownInit;
        }

        Deps _d;
        GameObject _root;
        readonly Cell[] _cells = new Cell[ToolBelt.SlotCount];

        public void Initialize(Transform canvas, Deps deps)
        {
            _d = deps;
            var row = UiFactory.Rect("Hotbar", canvas);
            _root = row.gameObject;
            float total = ToolBelt.SlotCount * Size + (ToolBelt.SlotCount - 1) * Gap;
            UiFactory.Place(row, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(total, Size + 20f));
            for (int i = 0; i < ToolBelt.SlotCount; i++)
            {
                var c = new Cell();
                c.Back = UiFactory.Panel(row, "Slot" + (i + 1), Color.white);
                c.Back.sprite = UiSkin.Get("Kit/round_grey");
                UiFactory.Place(c.Back.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * (Size + Gap), 0f), new Vector2(Size, Size));
                c.Back.raycastTarget = false;
                c.Icon = UiFactory.Panel(c.Back.transform, "Icon", Ink);
                UiFactory.Region(c.Icon.rectTransform, 0.2f, 0.2f, 0.8f, 0.8f);
                c.Icon.preserveAspect = true; c.Icon.raycastTarget = false;
                c.Key = UiFactory.Panel(c.Back.transform, "Key", Color.white);
                c.Key.sprite = UiSkin.Key(ToolIcons.KeyOf(i));
                UiFactory.Place(c.Key.rectTransform, new Vector2(0f, 1f), new Vector2(0.45f, 0.55f), Vector2.zero, new Vector2(30f, 30f));
                c.Key.preserveAspect = true; c.Key.raycastTarget = false;
                c.Bar = UiFactory.Bar(row, "Bar" + (i + 1), UiFactory.Good, out c.BarBack);
                UiFactory.Place(c.BarBack.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * (Size + Gap) + 8f, -Size - 4f), new Vector2(Size - 16f, 11f));
                c.BarBack.raycastTarget = false;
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
            for (int i = 0; i < ToolBelt.SlotCount; i++)
            {
                var c = _cells[i];
                var av = belt.AvailabilityOfSlot(i);
                var kindAt = belt.KindAt(i);
                if (!c.ShownInit || kindAt != c.Shown)
                {
                    c.Shown = kindAt; c.ShownInit = true; c.State = -1;
                    var icon = kindAt.HasValue ? UiSkin.Icon(ToolIcons.Of(kindAt.Value)) : UiSkin.Get("Kit/cross");
                    c.Icon.sprite = icon; c.Icon.enabled = icon != null;
                }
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
                // 0 apagada, 1 rota, 2 lista, 3 en mano / encendida (amarilla), 4 encendida (verde)
                int state = av == ToolAvailability.Locked || av == ToolAvailability.Empty ? 0 : (av == ToolAvailability.Broken ? 1 : (on ? (kindAt.Value == EquipmentKind.Flashlight || kindAt.Value == EquipmentKind.Compass || kindAt.Value == EquipmentKind.WorkLight ? 4 : 3) : 2));
                if (state != c.State)
                {
                    c.State = state;
                    string sprite = state == 3 ? "round_yellow" : (state == 4 ? "round_green" : (state == 1 ? "round_red" : "round_grey"));
                    c.Back.sprite = UiSkin.Get("Kit/" + sprite);
                    float a = state == 0 ? 0.42f : 1f;
                    c.Back.color = new Color(1f, 1f, 1f, a);
                    c.Icon.color = UiSkin.IconTint(kindAt.HasValue ? ToolIcons.Of(kindAt.Value) : null, Ink, a);
                    c.Key.color = new Color(1f, 1f, 1f, a);
                }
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
