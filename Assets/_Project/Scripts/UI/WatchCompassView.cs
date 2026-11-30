using System;
using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Core;
using HuesoOxido.Survival;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Reloj de pulsera digital (N) y brujula (1). El reloj muestra la hora y el momento del dia (mañana, tarde, tardecita...);
    /// la brujula es una cinta de rumbos que se desplaza con la mirada. Solo lee datos: la logica esta en Core/WatchCompass.cs.
    /// </summary>
    public sealed class WatchCompassView : MonoBehaviour
    {
        public sealed class Deps
        {
            public GameClock Clock;
            public GameInput Input;
            /// <summary>Hacia donde mira el jugador, en grados (0 = norte).</summary>
            public Func<float> Heading;
            public Func<bool> Visible;
        }

        const float StripWidth = 560f, StripHeight = 52f, SpanDegrees = 100f;

        Deps _d;
        GameObject _watchRoot, _compassRoot;
        Text _time, _info, _heading;
        RectTransform[] _marks;
        float[] _markAngle;
        string _lastTime, _lastInfo, _lastHeading;
        bool _watchOn, _compassOn, _flat;

        static readonly Color Lcd = new Color(0.66f, 0.72f, 0.58f, 1f), LcdInk = new Color(0.09f, 0.12f, 0.07f, 1f);

        public bool WatchOn => _watchOn;
        public bool CompassOn => _compassOn;

        /// <param name="flatPanels">false (por defecto): no se dibujan paneles planos; el reloj y la brujula son objetos 3D (InstrumentVisual).</param>
        public void Initialize(Transform canvas, Deps deps, bool flatPanels = false)
        {
            _d = deps;
            _flat = flatPanels;
            if (!_flat) return;
            BuildWatch(canvas);
            BuildCompass(canvas);
            _watchRoot.SetActive(false); _compassRoot.SetActive(false);
        }

        void BuildWatch(Transform canvas)
        {
            var bezel = UiFactory.Panel(canvas, "Watch", new Color(0.05f, 0.05f, 0.05f, 0.95f));
            _watchRoot = bezel.gameObject;
            UiFactory.Place(bezel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 62f), new Vector2(232f, 112f));
            var lcd = UiFactory.Panel(bezel.transform, "Lcd", Lcd);
            UiFactory.Region(lcd.rectTransform, 0.04f, 0.07f, 0.96f, 0.93f);
            _time = UiFactory.Label(lcd.transform, "00:00", 50, LcdInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            _time.verticalOverflow = VerticalWrapMode.Overflow; _time.horizontalOverflow = HorizontalWrapMode.Overflow;   // con Truncate la hora desaparece si la caja queda baja
            UiFactory.Region(_time.rectTransform, 0f, 0.34f, 1f, 1f);
            _info = UiFactory.Label(lcd.transform, "", 19, LcdInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            _info.verticalOverflow = VerticalWrapMode.Overflow;
            UiFactory.Region(_info.rectTransform, 0f, 0.02f, 1f, 0.36f);
        }

        void BuildCompass(Transform canvas)
        {
            var strip = UiFactory.Panel(canvas, "Compass", new Color(0.04f, 0.04f, 0.03f, 0.72f));
            _compassRoot = strip.gameObject;
            UiFactory.Place(strip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(StripWidth, StripHeight));

            // Contenido recortado a la cinta
            var clip = UiFactory.Rect("Clip", strip.transform);
            UiFactory.Stretch(clip);
            clip.gameObject.AddComponent<RectMask2D>();

            var marks = new System.Collections.Generic.List<RectTransform>(); var angles = new System.Collections.Generic.List<float>();
            for (int a = 0; a < 360; a += 15)
            {
                bool cardinal = a % 45 == 0;
                if (cardinal)
                {
                    string name = Bearing.Cardinal(a);
                    bool main = a % 90 == 0;
                    var t = UiFactory.Label(clip, name, main ? 26 : 20, main ? UiFactory.Accent : UiFactory.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
                    UiFactory.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 34f));
                    marks.Add(t.rectTransform);
                }
                else
                {
                    var tick = UiFactory.Panel(clip, "Tick", new Color(1f, 1f, 1f, 0.55f));
                    UiFactory.Place(tick.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 12f));
                    marks.Add(tick.rectTransform);
                }
                angles.Add(a);
            }
            _marks = marks.ToArray(); _markAngle = angles.ToArray();

            // Marca central (rombo) y lectura del rumbo debajo
            var mark = UiFactory.Panel(strip.transform, "Center", UiFactory.Accent);
            UiFactory.Place(mark.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(9f, 9f));
            mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _heading = UiFactory.Label(strip.transform, "", 17, UiFactory.TextColor, TextAnchor.UpperCenter, FontStyle.Bold);
            UiFactory.Place(_heading.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(200f, 24f));
        }

        /// <summary>Muestra u oculta cada instrumento (lo usan las teclas y la herramienta de comprobacion).</summary>
        public void ToggleCompass() { _compassOn = !_compassOn; }

        public void SetState(bool watch, bool compass) { _watchOn = watch; _compassOn = compass; }

        void Update()
        {
            if (_d == null) return;
            if (_d.Input != null)
            {
                if (_d.Input.WatchPressed) _watchOn = !_watchOn;
                if (_d.Input.CompassPressed) _compassOn = !_compassOn;
            }
            Refresh();
        }

        public void Refresh()
        {
            if (_d == null) return;
            if (!_flat) return;
            bool visible = _d.Visible == null || _d.Visible();
            _watchRoot.SetActive(_watchOn && visible);
            _compassRoot.SetActive(_compassOn && visible);

            if (_watchOn && visible && _d.Clock != null) UpdateWatch();
            if (_compassOn && visible && _d.Heading != null) UpdateCompass(_d.Heading());
        }

        void UpdateWatch()
        {
            string t = DayPhases.Clock(_d.Clock.Hour);
            if (((int)(Time.unscaledTime * 2f) & 1) == 1) t = t.Replace(':', ' ');   // los dos puntos parpadean como en un reloj digital
            if (t != _lastTime) { _time.text = t; _lastTime = t; }
            string info = DayPhases.NameOf(DayPhases.Of(_d.Clock.Hour)).ToUpperInvariant() + "  " + DayPhases.Day(_d.Clock.Day);
            if (info != _lastInfo) { _info.text = info; _lastInfo = info; }
        }

        void UpdateCompass(float heading)
        {
            float pxPerDeg = StripWidth / SpanDegrees;
            for (int i = 0; i < _marks.Length; i++)
            {
                float off = Bearing.Offset(heading, _markAngle[i]);
                var p = _marks[i].anchoredPosition;
                p.x = off * pxPerDeg;
                _marks[i].anchoredPosition = p;
            }
            string label = Bearing.Label(heading);
            if (label != _lastHeading) { _heading.text = label; _lastHeading = label; }
        }
    }
}
