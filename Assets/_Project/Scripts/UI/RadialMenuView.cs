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
            public RectTransform Root;            // portador del icono (no rota)
            public Image Back, Icon, Key;         // Back = sector del anillo (rota y se rellena en arco), Key (sin usar en este estilo)
            public Image Arc;                     // arco fino de color del sector elegido
            public Text Label;
        }

        sealed class Entry
        {
            public string Label, Icon, KeyImage;
            public ButtonStyle Style = ButtonStyle.Grey;
            public bool Dim;
        }

        const float Radius = 245f, OuterR = 310f, InnerR = 185f, DeadZone = 120f, MaxMedallions = 11;
        static readonly Color Dark = new Color(0.10f, 0.085f, 0.07f, 0.80f), Orange = new Color(0.93f, 0.50f, 0.07f, 0.92f), OrangeLine = new Color(1f, 0.62f, 0.12f, 1f);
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
            var dim = UiFactory.Panel(canvas, "RadialMenu", new Color(0.02f, 0.02f, 0.02f, 0.18f));
            _root = dim.gameObject;
            UiFactory.Stretch(dim.rectTransform);
            _wheel = UiFactory.Rect("Wheel", dim.transform);
            UiFactory.Place(_wheel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1f, 1f));

            for (int i = 0; i < MaxMedallions; i++) _meds.Add(MakeMedallion());

            _center = UiFactory.Label(_wheel, "", 38, new Color(1f, 0.94f, 0.78f), TextAnchor.MiddleCenter);
            UiFactory.Place(_center.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(360f, 50f));
            _center.horizontalOverflow = HorizontalWrapMode.Overflow;
            _sub = UiFactory.Label(_wheel, "", 22, new Color(0.82f, 0.85f, 0.76f), TextAnchor.MiddleCenter);
            UiFactory.Place(_sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(360f, 36f));
            _sub.horizontalOverflow = HorizontalWrapMode.Overflow;
            _hint = UiFactory.Label(_wheel, "", 22, new Color(0.9f, 0.9f, 0.82f), TextAnchor.MiddleCenter);
            _hint.transform.SetParent(dim.transform, false);
            UiFactory.Place(_hint.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 70f), new Vector2(430f, 90f));
            _hint.alignment = TextAnchor.LowerLeft; _hint.horizontalOverflow = HorizontalWrapMode.Wrap; _hint.verticalOverflow = VerticalWrapMode.Overflow;
            _root.SetActive(false);
        }

        static Sprite _ringSprite, _arcSprite;

        /// <summary>Mascara anular (forma del sector del anillo): se rellena en arco con Image.Filled, asi un solo sprite sirve para todos los sectores.</summary>
        static Sprite Ring(float innerRatio, ref Sprite cache)
        {
            if (cache != null) return cache;
            const int N = 512; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "RingMask" };
            var px = new Color32[N * N]; float c = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;       // 0 centro .. 1 borde
                    float a = Mathf.Clamp01((1f - d) * c * 0.5f) * Mathf.Clamp01((d - innerRatio) * c * 0.5f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return cache = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        Image MakeSector(string name, Sprite sprite, float size)
        {
            var im = UiFactory.Panel(_wheel, name, Color.white);
            im.sprite = sprite; im.type = Image.Type.Filled; im.fillMethod = Image.FillMethod.Radial360; im.fillOrigin = 2; im.fillClockwise = true;
            im.raycastTarget = false;
            UiFactory.Place(im.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            return im;
        }

        Medallion MakeMedallion()
        {
            var m = new Medallion();
            m.Back = MakeSector("Sector", Ring(InnerR / OuterR, ref _ringSprite), OuterR * 2f);
            m.Arc = MakeSector("Arco", Ring((OuterR - 7f) / (OuterR + 7f), ref _arcSprite), (OuterR + 7f) * 2f);
            var holder = UiFactory.Rect("Icono", _wheel);
            m.Root = holder;
            m.Icon = UiFactory.Panel(holder, "Icon", Color.white);
            UiFactory.Region(m.Icon.rectTransform, 0f, 0f, 1f, 1f);
            m.Icon.raycastTarget = false; m.Icon.preserveAspect = true;
            m.Root.gameObject.SetActive(false); m.Back.gameObject.SetActive(false); m.Arc.gameObject.SetActive(false);
            return m;
        }

        void SetShown(Medallion m, bool on) { m.Root.gameObject.SetActive(on); m.Back.gameObject.SetActive(on); if (!on) m.Arc.gameObject.SetActive(false); }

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
                _hint.text = "SOLTÁ Q PARA ELEGIR\nCLIC DERECHO: CAMBIAR ESA TECLA";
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
                _hint.text = "ELEGÍ QUÉ PONER EN LA TECLA " + (_slot + 1) + "\nCLIC DERECHO: VOLVER";
            }
            for (int i = 0; i < _meds.Count; i++) SetShown(_meds[i], i < _entries.Count);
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
            float step = RadialMath.Step(n), gap = Mathf.Min(2.2f, step * 0.12f);
            for (int i = 0; i < n; i++)
            {
                _meds[i].Root.anchoredPosition = new Vector2(RadialMath.X(i, n, Radius), RadialMath.Y(i, n, Radius));
                float start = RadialMath.SlotAngle(i, n) - step * 0.5f + gap * 0.5f;
                float fill = (step - gap) / 360f;
                foreach (var im in new[] { _meds[i].Back, _meds[i].Arc })
                {
                    im.fillAmount = fill;
                    im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -start);
                }
            }
        }

        void Refresh()
        {
            int n = _entries.Count;
            for (int i = 0; i < n; i++)
            {
                var e = _entries[i]; var m = _meds[i];
                bool hov = i == _hover;
                Color body = Dark;
                if (e.Style == ButtonStyle.Green) body = new Color(0.16f, 0.22f, 0.10f, 0.84f);      // la herramienta en la mano
                else if (e.Style == ButtonStyle.Red) body = new Color(0.30f, 0.08f, 0.07f, 0.84f);
                if (hov) body = Orange * new Color(1f, 1f, 1f, 0.55f) + new Color(0f, 0f, 0f, 0.25f);
                float alpha = e.Dim && !hov ? 0.42f : 1f;
                m.Back.color = new Color(body.r, body.g, body.b, body.a * (e.Dim && !hov ? 0.7f : 1f));
                m.Arc.gameObject.SetActive(hov); m.Arc.color = OrangeLine;
                float size = hov ? 118f : 100f;
                m.Root.sizeDelta = new Vector2(size, size);
                var icon = string.IsNullOrEmpty(e.Icon) ? UiSkin.Get("Kit/cross") : UiSkin.Icon(e.Icon);
                m.Icon.sprite = icon; m.Icon.enabled = icon != null;
                m.Icon.color = UiSkin.IconTint(e.Icon, hov ? new Color(1f, 0.72f, 0.28f) : Color.white, alpha);
            }
            _center.transform.SetAsLastSibling(); _sub.transform.SetAsLastSibling();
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
