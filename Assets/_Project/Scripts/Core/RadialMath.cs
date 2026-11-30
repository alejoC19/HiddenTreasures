using System;

namespace HuesoOxido.Core
{
    /// <summary>Geometria del menu radial: que sector apunta el cursor y donde va cada medallon. 0 grados = arriba, en sentido de las agujas del reloj.</summary>
    public static class RadialMath
    {
        public static float Step(int count) => count <= 0 ? 360f : 360f / count;

        /// <summary>Angulo del centro del sector <paramref name="index"/>.</summary>
        public static float SlotAngle(int index, int count) => index * Step(count);

        /// <summary>Sector que apunta el cursor (dx hacia la derecha, dy hacia arriba); -1 si esta dentro de la zona muerta del centro.</summary>
        public static int SlotAt(float dx, float dy, int count, float deadZone)
        {
            if (count <= 0) return -1;
            if (dx * dx + dy * dy < deadZone * deadZone) return -1;
            float ang = (float)(Math.Atan2(dx, dy) * 180.0 / Math.PI);
            if (ang < 0f) ang += 360f;
            int i = (int)Math.Floor((ang + Step(count) * 0.5f) / Step(count)) % count;
            return i;
        }

        public static float X(int index, int count, float radius) => radius * (float)Math.Sin(SlotAngle(index, count) * Math.PI / 180.0);
        public static float Y(int index, int count, float radius) => radius * (float)Math.Cos(SlotAngle(index, count) * Math.PI / 180.0);
    }

    /// <summary>
    /// Nombre del icono de cada herramienta y de la imagen de tecla (Resources/UI/Keys, Kenney). El icono de una herramienta es una "foto" de su
    /// MODELO 3D REAL del juego (Resources/UI/Icons3D, hecha con IconBaker); si no hay modelo se usa un dibujo de game-icons.net (Resources/UI/Icons).
    /// </summary>
    public static class ToolIcons
    {
        public static string Of(EquipmentKind k)
        {
            switch (k)
            {
                case EquipmentKind.Compass: return "compass";
                case EquipmentKind.Flashlight: return "flashlight";
                case EquipmentKind.Detector: return "detector";
                case EquipmentKind.Shovel: return "spade";
                case EquipmentKind.Trowel: return "trowel";
                case EquipmentKind.Pick: return "pick";
                case EquipmentKind.Brush: return "brush";
                case EquipmentKind.Pinpointer: return "radar-sweep";      // PROVISORIO: todavia no hay un modelo 3D de localizador de mano
                case EquipmentKind.Camera: return "camera";
                case EquipmentKind.WorkLight: return "worklight";
                default: return null;
            }
        }

        /// <summary>Icono (Resources/UI/Icons) de un objeto del catalogo; una roca generica si no tiene uno propio.</summary>
        public static string OfItem(string itemId)
        {
            switch (itemId)
            {
                case "flint_arrowhead": return "arrowhead";
                case "pottery_shard": return "broken-pottery";
                case "iron_nail": return "nails";
                case "shark_tooth": return "tooth";
                case "bronze_fibula": return "ring";
                case "ammonite": return "ammonite";
                case "medieval_key": return "key";
                case "roman_denarius": return "two-coins";
                case "bronze_axe": return "battle-axe";
                case "expedition_journal": return "book-cover";
                case "trilobite_slab": return "trilobite";
                case "relic_gold_tunjo": return "totem";
                case "relic_ceramic_vessel": return "amphora";
                case "relic_jade_pendant": return "gem-pendant";
                case "golden_torc": return "ring";
                default: return "rock";
            }
        }

        /// <summary>Imagen de la tecla de la ranura (0..8 -> "key_1".."key_9").</summary>
        public static string KeyOf(int slot) => slot >= 0 && slot < 9 ? "key_" + (slot + 1) : null;
    }
}
