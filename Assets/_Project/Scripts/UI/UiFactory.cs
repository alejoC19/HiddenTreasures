using System;
using UnityEngine;
using UnityEngine.UI;

namespace HuesoOxido.UI
{
    /// <summary>Constructores de uGUI por codigo (sin prefabs). Solo presentacion.</summary>
    public static class UiFactory
    {
        public static readonly Color PanelColor = new Color(0.62f, 0.52f, 0.46f, 0.98f);      // marron oscurecido: el texto crema se lee bien encima
        public static readonly Color DarkPanel = new Color(0.48f, 0.4f, 0.36f, 0.98f);
        public static readonly Color Accent = new Color(1f, 0.87f, 0.48f);
        public static readonly Color TextColor = new Color(0.93f, 0.90f, 0.82f);
        public static readonly Color Muted = new Color(0.86f, 0.79f, 0.66f);
        public static readonly Color Good = new Color(0.55f, 0.86f, 0.5f);
        public static readonly Color Bad = new Color(0.92f, 0.42f, 0.36f);
        public static readonly Color ButtonColor = new Color(0.22f, 0.18f, 0.12f, 0.96f);

        static Font _font;

        public static Font DefaultFont
        {
            get
            {
                if (_font != null) return _font;
                _font = UiSkin.Font;
                if (_font != null) return _font;
                try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { }
                if (_font == null) { try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (Exception) { } }
                return _font;
            }
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        public static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = anchor; r.anchorMax = anchor; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
        }

        public static void Region(RectTransform r, float xMin, float yMin, float xMax, float yMax)
        {
            r.anchorMin = new Vector2(xMin, yMin); r.anchorMax = new Vector2(xMax, yMax);
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var r = Rect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            // Los paneles principales usan el marco redondeado del kit (los velos y filas translucidas quedan lisos)
            if (color == PanelColor || color == DarkPanel)
            {
                var s = UiSkin.Get("Kit/panel_grey", 24f, 160f);
                if (s != null) { img.sprite = s; img.type = Image.Type.Sliced; }
            }
            return img;
        }

        static string StyleName(ButtonStyle s) { switch (s) { case ButtonStyle.Yellow: return "yellow"; case ButtonStyle.Green: return "green"; case ButtonStyle.Red: return "red"; default: return "grey"; } }

        /// <summary>Cambia el color del boton (gris normal, amarillo seleccionado, verde activo, rojo roto) usando el sprite del kit.</summary>
        public static void SetStyle(Button b, ButtonStyle style)
        {
            var img = b.GetComponent<Image>();
            var s = UiSkin.Get("Kit/rect_" + StyleName(style), 24f, 160f);
            if (s != null) img.sprite = s;
            img.color = Color.white;
        }

        public static Text Label(Transform parent, string text, int size, Color color,
                                 TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var r = Rect("Label", parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = DefaultFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            if (style == FontStyle.Bold && UiSkin.BoldFont != null) { t.font = UiSkin.BoldFont; t.fontStyle = FontStyle.Normal; }   // negrita de verdad, no sintetica
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        public static Button MakeButton(Transform parent, string text, Action onClick, float width = 140f, float height = 40f, int fontSize = 20)
        {
            var img = Panel(parent, "Button_" + text, ButtonColor);
            var skin = UiSkin.Get("Kit/rect_grey", 24f, 160f);
            if (skin != null) { img.sprite = skin; img.type = Image.Type.Sliced; img.color = Color.white; }
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = skin != null ? new Color(1.12f, 1.06f, 0.9f) : new Color(1.25f, 1.15f, 0.9f);
            colors.pressedColor = skin != null ? new Color(0.78f, 0.74f, 0.66f) : new Color(0.8f, 0.7f, 0.5f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            btn.colors = colors;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.preferredHeight = height; le.minWidth = width;
            var label = Label(img.transform, text, fontSize, skin != null ? UiSkin.ButtonText : TextColor, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        /// <summary>Barra horizontal: devuelve el rect de relleno, cuyo ancho se ajusta con SetBar.</summary>
        public static RectTransform Bar(Transform parent, string name, Color fill, out Image backImage)
        {
            backImage = Panel(parent, name, new Color(0f, 0f, 0f, 0.55f));
            var back = UiSkin.Get("Kit/bar_back", 7f, 120f);
            if (back != null) { backImage.sprite = back; backImage.type = Image.Type.Sliced; backImage.color = Color.white; }
            var f = Panel(backImage.transform, "Fill", fill);
            ApplyBarSprite(f, fill);
            f.rectTransform.anchorMin = new Vector2(0f, 0f);
            f.rectTransform.anchorMax = new Vector2(1f, 1f);
            f.rectTransform.offsetMin = new Vector2(2f, 2f);
            f.rectTransform.offsetMax = new Vector2(-2f, -2f);
            return f.rectTransform;
        }

        /// <summary>El relleno de las barras usa los sprites del kit (verde, amarillo o rojo segun el color pedido).</summary>
        static void ApplyBarSprite(Image fillImage, Color c)
        {
            string name = c == Bad ? "bar_red" : (c == Accent ? "bar_yellow" : "bar_green");
            var s = UiSkin.Get("Kit/" + name, 7f, 120f);
            if (s == null) { fillImage.color = c; return; }
            fillImage.sprite = s; fillImage.type = Image.Type.Sliced; fillImage.color = Color.white;
        }

        public static void SetBar(RectTransform fill, float fraction, Color? color = null)
        {
            fraction = Mathf.Clamp01(fraction);
            fill.anchorMax = new Vector2(fraction, 1f);
            if (color.HasValue) ApplyBarSprite(fill.GetComponent<Image>(), color.Value);
        }

        public static RectTransform ScrollList(Transform parent, string name, out RectTransform content)
        {
            var root = Panel(parent, name, new Color(0f, 0f, 0f, 0.28f));
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            var viewport = Rect("Viewport", root.transform);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = new Vector2(4f, 0f); content.offsetMax = new Vector2(-4f, 0f);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.padding = new RectOffset(2, 2, 4, 4);
            vlg.childControlHeight = true; vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false; vlg.childForceExpandWidth = true;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return root.rectTransform;
        }

        /// <summary>Fila horizontal para listas (texto flexible + botones a la derecha).</summary>
        public static RectTransform Row(Transform parent, float height = 46f)
        {
            var img = Panel(parent, "Row", new Color(1f, 1f, 1f, 0.05f));
            var h = img.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8f;
            h.padding = new RectOffset(10, 6, 3, 3);
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            return img.rectTransform;
        }

        public static Text RowText(Transform row, string text, int size = 20)
        {
            var t = Label(row, text, size, TextColor, TextAnchor.MiddleLeft);
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f; le.minWidth = 60f;
            return t;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
        }
    }
}
