using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using HuesoOxido.Core;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Menu radial de herramientas (estilo GTA V / Minecraft): se mantiene Q, se apunta con el mouse a una herramienta y al soltar se usa.
    /// Clic derecho sobre una ranura cambia lo que va en ESA tecla: aparece una segunda rueda con todo lo que se tiene y se elige ahi.
    /// Arte: medallones y teclas de Kenney (CC0), iconos de game-icons.net (CC BY 3.0). Mientras esta abierto el juego queda en pausa.
    /// </summary>
    public sealed class RadialMenuView : MonoBehaviour
    {
        public sealed class Deps
        {
            public ToolBelt Belt;
            public GameInput Input;
            /// <summary>Usa lo que hay en la ranura (la misma accion que apretar su tecla).</summary>
            public Action<int> UseSlot;
            /// <summary>false si hay otro menu abierto o se esta conduciendo.</summary>
            public Func<bool> CanOpen;
            public Func<bool> CompassOn, WorkLightOn;
        }

        enum State { Closed, Wheel, Assign }

        sealed class Medallion
        {
            public RectTransform Root; public Image Back, Icon, Key; public Text Label;
        }

        sealed class Entry
        {
            public string Label, Icon, KeyImage;
            public ButtonStyle Style = ButtonStyle.Grey;
            public bool Dim;
        }

        const float Radius = 230f, DeadZone = 60f, MaxMedallions = 11;
        static readonly Color IconInk = new Color(0.14f, 0.12f, 0.10f);

        Deps _d;
        GameObject _root;
        RectTransform _wheel;
        Text _center, _hint, _sub;
        readonly List<Medallion> _meds = new List<Medallion>();
        readonly List<Entry> _entries = new List<Entry>();
        State _state = State.Closed;
        int _hover = -1, _slot = -1, _closedFrame = -100;
        float _openT;

        public bool IsOpen => _state != State.Closed || Time.frameCount == _closedFrame;

        public void Initialize(Transform canvas, Deps deps)
        {
            _d = deps;
            var dim = UiFactory.Panel(canvas, "RadialMenu", new Color(0.02f, 0.03f, 0.02f, 0.62f));
            _root = dim.gameObject;
            UiFactory.Stretch(dim.rectTransform);
            _wheel = UiFactory.Rect("Wheel", dim.transform);
            UiFactory.Place(_wheel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1f, 1f));

            // Fondo del anillo (circulos del kit)
            var ring = UiFactory.Panel(_wheel, "Ring", new Color(0.07f, 0.09f, 0.06f, 0.82f));
            var circle = UiSkin.Get("Kit/circle");
            if (circle != null) ring.sprite = circle;
            UiFactory.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Radius * 2f + 190f, Radius * 2f + 190f));
            var hole = UiFactory.Panel(_wheel, "Hole", new Color(0.17f, 0.22f, 0.15f, 0.9f));
            if (circle != null) hole.sprite = circle;
            UiFactory.Place(hole.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Radius * 2f - 190f, Radius * 2f - 190f));
            ring.raycastTarget = false; hole.raycastTarget = false;

            for (int i = 0; i < MaxMedallions; i++) _meds.Add(MakeMedallion());

            _center = UiFactory.Label(_wheel, "", 38, new Color(1f, 0.94f, 0.78f), TextAnchor.MiddleCenter);
            UiFactory.Place(_center.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(360f, 50f));
            _center.horizontalOverflow = HorizontalWrapMode.Overflow;
            _sub = UiFactory.Label(_wheel, "", 22, new Color(0.82f, 0.85f, 0.76f), TextAnchor.MiddleCenter);
            UiFactory.Place(_sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(360f, 36f));
            _sub.horizontalOverflow = HorizontalWrapMode.Overflow;
            _hint = UiFactory.Label(_wheel, "", 22, new Color(0.9f, 0.9f, 0.82f), TextAnchor.MiddleCenter);
            UiFactory.Place(_hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, Radius + 150f), new Vector2(1500f, 40f));
            _hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            _root.SetActive(false);
        }

        Medallion MakeMedallion()
        {
            var m = new Medallion();
            m.Back = UiFactory.Panel(_wheel, "Medallion", Color.white);
            m.Root = m.Back.rectTransform;
            m.Back.raycastTarget = false;
            m.Icon = UiFactory.Panel(m.Root, "Icon", IconInk);
            UiFactory.Region(m.Icon.rectTransform, 0.2f, 0.2f, 0.8f, 0.8f);
            m.Icon.raycastTarget = false; m.Icon.preserveAspect = true;
            m.Key = UiFactory.Panel(m.Root, "Key", Color.white);
            UiFactory.Place(m.Key.rectTransform, new Vector2(0f, 1f), new Vector2(0.4f, 0.6f), Vector2.zero, new Vector2(46f, 46f));
            m.Key.raycastTarget = false; m.Key.preserveAspect = true;
            m.Root.gameObject.SetActive(false);
            return m;
        }

        // ------------------------------------------------------------------ vida

        void Update()
        {
            if (_d == null || _d.Input == null) return;
            if (_state == State.Closed)
            {
                if (_d.Input.RadialPressed && (_d.CanOpen == null || _d.CanOpen())) Open();
                return;
            }
            _openT = Mathf.Min(1f, _openT + Time.unscaledDeltaTime * 8f);
            _wheel.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, Mathf.SmoothStep(0f, 1f, _openT));

            var mouse = Mouse.current;
            UpdateHover(mouse);
            bool left = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool right = mouse != null && mouse.rightButton.wasPressedThisFrame;
            bool esc = _d.Input.CancelPressed;

            if (_state == State.Wheel)
            {
                if (esc) { Close(); return; }
                if (right && _hover >= 0) { EnterAssign(_hover); return; }
                if (_d.Input.RadialReleased || left) { Confirm(); return; }
            }
            else
            {
                if (esc || right) { _state = State.Wheel; _hover = -1; Rebuild(); return; }
                if (left && _hover >= 0) ConfirmAssign();
            }
        }

        /// <summary>Solo para la herramienta de comprobacion en modo edicion: muestra la rueda (o la de cambiar) con un sector resaltado, sin entrada.</summary>
        public void PreviewState(bool assign, int slot, int hover)
        {
            _state = assign ? State.Assign : State.Wheel; _slot = slot; _hover = hover;
            _root.SetActive(true); _wheel.localScale = Vector3.one;
            Rebuild();
        }

        void Open()
        {
            _state = State.Wheel; _openT = 0f; _hover = -1; _slot = -1;
            _d.Input.SetUiMode(true);               // suelta el cursor y pausa el juego (UiRoot)
            _root.SetActive(true);
            var mouse = Mouse.current;
            if (mouse != null) mouse.WarpCursorPosition(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            Rebuild();
        }

        void Close()
        {
            if (_state == State.Closed) return;
            _state = State.Closed; _closedFrame = Time.frameCount;
            _root.SetActive(false);
            _d.Input.SetUiMode(false);
        }

        void OnDisable() { if (_state != State.Closed && _d != null && _d.Input != null) { _state = State.Closed; _d.Input.SetUiMode(false); } }

        void Confirm()
        {
            int slot = _hover;
            Close();
            if (slot < 0) return;
            if (_d.Belt.KindAt(slot).HasValue) _d.UseSlot?.Invoke(slot);
            else { /* ranura vacia: se abre para elegir */ Reopen(slot); }
        }

        void Reopen(int slot) { Open(); EnterAssign(slot); }

        void EnterAssign(int slot) { _slot = slot; _state = State.Assign; _hover = -1; Rebuild(); }

        void ConfirmAssign()
        {
            int idx = _hover;
            if (idx < 0) return;
            if (idx == ToolBelt.Assignable.Length) _d.Belt.Assign(_slot, null);                      // ultima entrada: dejar vacia
            else
            {
                var kind = ToolBelt.Assignable[idx];
                if (!_d.Belt.Owns(kind)) return;                                                     // no se puede poner lo que no se tiene
                _d.Belt.Assign(_slot, kind);
            }
            _state = State.Wheel; _hover = -1; Rebuild();
        }

        // ------------------------------------------------------------------ dibujo

        int EntryCount => _entries.Count;

        void UpdateHover(Mouse mouse)
        {
            if (mouse == null) return;
            Vector2 p = mouse.position.ReadValue() - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float scale = Screen.height / 1080f;       // el canvas escala con la altura (referencia 1920x1080, mitad ancho/alto)
            int h = RadialMath.SlotAt(p.x, p.y, EntryCount, DeadZone * scale);
            if (h != _hover) { _hover = h; Refresh(); }
        }

        void Rebuild()
        {
            _entries.Clear();
            if (_state == State.Wheel)
            {
                for (int i = 0; i < ToolBelt.SlotCount; i++) _entries.Add(EntryOfSlot(i));
                _hint.text = "SOLTÁ Q PARA ELEGIR   ·   CLIC DERECHO: CAMBIAR LO QUE VA EN ESA TECLA";
            }
            else
            {
                foreach (var k in ToolBelt.Assignable)
                {
                    bool owned = _d.Belt.Owns(k);
                    _entries.Add(new Entry
                    {
                        Label = ToolBelt.NameOfKind(k), Icon = ToolIcons.Of(k), Dim = !owned,
                        Style = _d.Belt.KindAt(_slot) == k ? ButtonStyle.Green : ButtonStyle.Grey,
                    });
                }
                _entries.Add(new Entry { Label = "Dejar vacía", Icon = "", Style = ButtonStyle.Grey });
                _hint.text = "ELEGÍ QUÉ PONER EN LA TECLA " + (_slot + 1) + "   ·   CLIC DERECHO: VOLVER";
            }
            for (int i = 0; i < _meds.Count; i++) _meds[i].Root.gameObject.SetActive(i < _entries.Count);
            Layout();
            Refresh();
        }

        Entry EntryOfSlot(int i)
        {
            var kind = _d.Belt.KindAt(i);
            var av = _d.Belt.AvailabilityOfSlot(i);
            var e = new Entry { KeyImage = ToolIcons.KeyOf(i) };
            if (!kind.HasValue) { e.Label = "Vacía"; e.Icon = ""; e.Dim = true; return e; }
            e.Label = ToolBelt.NameOfKind(kind.Value); e.Icon = ToolIcons.Of(kind.Value);
            if (av == ToolAvailability.Locked) e.Dim = true;
            else if (av == ToolAvailability.Broken) e.Style = ButtonStyle.Red;
            else
            {
                bool on;
                switch (kind.Value)
                {
                    case EquipmentKind.Compass: on = _d.CompassOn != null && _d.CompassOn(); break;
                    case EquipmentKind.Flashlight: on = _d.Belt.LightOn; break;
                    case EquipmentKind.WorkLight: on = _d.WorkLightOn != null && _d.WorkLightOn(); break;
                    default: on = _d.Belt.ActiveSlot == i; break;
                }
                if (on) e.Style = ButtonStyle.Green;
            }
            return e;
        }

        void Layout()
        {
            int n = _entries.Count;
            float r = n > 9 ? Radius + 20f : Radius;
            for (int i = 0; i < n; i++)
                _meds[i].Root.anchoredPosition = new Vector2(RadialMath.X(i, n, r), RadialMath.Y(i, n, r));
        }

        void Refresh()
        {
            int n = _entries.Count;
            for (int i = 0; i < n; i++)
            {
                var e = _entries[i]; var m = _meds[i];
                bool hov = i == _hover;
                var style = hov ? ButtonStyle.Yellow : e.Style;
                string spriteName = style == ButtonStyle.Yellow ? "round_yellow" : (style == ButtonStyle.Green ? "round_green" : (style == ButtonStyle.Red ? "round_red" : "round_grey"));
                var sp = UiSkin.Get("Kit/" + spriteName);
                if (sp != null) m.Back.sprite = sp;
                float size = hov ? 168f : 128f;
                m.Root.sizeDelta = new Vector2(size, size);
                float alpha = e.Dim && !hov ? 0.45f : 1f;
                m.Back.color = new Color(1f, 1f, 1f, alpha);
                var icon = string.IsNullOrEmpty(e.Icon) ? UiSkin.Get("Kit/cross") : UiSkin.Icon(e.Icon);
                m.Icon.sprite = icon; m.Icon.enabled = icon != null;
                m.Icon.color = new Color(IconInk.r, IconInk.g, IconInk.b, alpha);
                var key = UiSkin.Key(e.KeyImage);
                m.Key.sprite = key; m.Key.enabled = key != null;
                if (hov) m.Root.SetAsLastSibling();
            }
            _center.transform.SetAsLastSibling(); _sub.transform.SetAsLastSibling(); _hint.transform.SetAsLastSibling();
            if (_hover >= 0 && _hover < n)
            {
                _center.text = _entries[_hover].Label.ToUpperInvariant();
                _sub.text = SubtitleOf(_hover);
            }
            else { _center.text = _state == State.Wheel ? "HERRAMIENTAS" : "TECLA " + (_slot + 1); _sub.text = ""; }
        }

        string SubtitleOf(int i)
        {
            if (_state == State.Assign)
            {
                if (i == ToolBelt.Assignable.Length) return "vaciar la tecla " + (_slot + 1);
                var k = ToolBelt.Assignable[i];
                return _d.Belt.Owns(k) ? "poner en la tecla " + (_slot + 1) : "todavía no la tenés";
            }
            var kind = _d.Belt.KindAt(i);
            if (!kind.HasValue) return "tecla " + (i + 1) + " vacía: clic para elegir";
            switch (_d.Belt.AvailabilityOfSlot(i))
            {
                case ToolAvailability.Locked: return "no la tenés (se compra en el mostrador)";
                case ToolAvailability.Broken: return "rota: repará en el mostrador";
            }
            return "tecla " + (i + 1);
        }
    }
}
