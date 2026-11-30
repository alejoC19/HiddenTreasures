using System.Collections.Generic;
using UnityEngine;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Arte de la interfaz, un solo estilo para todo el juego: marcos, botones y barras de Kenney UI Pack (CC0), teclas de Kenney Input Prompts (CC0),
    /// iconos de game-icons.net (CC BY 3.0: Lorc y Delapouite) y la tipografia Kenney Future Narrow (CC0). Todo en Resources/UI. Aqui solo se cargan.
    /// </summary>
    public static class UiSkin
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static Font _font;

        /// <summary>Sprite de Resources/UI/<paramref name="path"/> (sin extension). <paramref name="border"/> > 0 lo prepara para estirarse por los bordes; un <paramref name="pixelsPerUnit"/> mayor que 100 dibuja los bordes mas chicos.</summary>
        public static Sprite Get(string path, float border = 0f, float pixelsPerUnit = 100f)
        {
            string key = path + "|" + border + "|" + pixelsPerUnit;
            if (Cache.TryGetValue(key, out var s)) return s;
            var tex = Resources.Load<Texture2D>("UI/" + path);
            if (tex != null)
                s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            Cache[key] = s;
            return s;
        }

        /// <summary>Icono: la "foto" del modelo 3D real si existe (Icons3D, a color); si no, el dibujo de game-icons.net (Icons, blanco).</summary>
        public static Sprite Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return Get("Icons3D/" + name) ?? Get("Icons/" + name);
        }

        /// <summary>True si el icono es la foto de un modelo 3D (ya trae sus colores: no se tine).</summary>
        public static bool IconIsColored(string name) => !string.IsNullOrEmpty(name) && Get("Icons3D/" + name) != null;

        /// <summary>Color con el que dibujar un icono: blanco (sin tinte) para las fotos 3D; la tinta oscura para los dibujos planos.</summary>
        public static Color IconTint(string name, Color ink, float alpha) => (string.IsNullOrEmpty(name) || IconIsColored(name)) ? new Color(1f, 1f, 1f, alpha) : new Color(ink.r, ink.g, ink.b, alpha);
        public static Sprite Key(string name) => string.IsNullOrEmpty(name) ? null : Get("Keys/" + name);

        /// <summary>Alegreya Sans (OFL), clara de leer a tamaños chicos; si no esta, Kenney Future Narrow; null si tampoco (fuente por defecto de Unity) (entonces se usa la fuente por defecto de Unity).</summary>
        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.Load<Font>("UI/Fonts/AlegreyaSans-Medium") ?? Resources.Load<Font>("UI/Fonts/KenneyFutureNarrow");
                return _font;
            }
        }

        /// <summary>Version en negrita de la tipografia (para titulos); null si no esta.</summary>
        public static Font BoldFont
        {
            get
            {
                if (_bold == null) _bold = Resources.Load<Font>("UI/Fonts/AlegreyaSans-Bold");
                return _bold;
            }
        }
        static Font _bold;

        public static readonly Color ButtonText = new Color(0.13f, 0.11f, 0.09f);
    }

    public enum ButtonStyle { Grey, Yellow, Green, Red }
}
