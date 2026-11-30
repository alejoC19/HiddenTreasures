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

    /// <summary>Nombre del icono (Resources/UI/Icons, game-icons.net) de cada herramienta, y de la imagen de tecla (Resources/UI/Keys, Kenney).</summary>
    public static class ToolIcons
    {
        public static string Of(EquipmentKind k)
        {
            switch (k)
            {
                case EquipmentKind.Compass: return "compass";
                case EquipmentKind.Flashlight: return "flashlight";
                case EquipmentKind.Detector: return "metal-detector";
                case EquipmentKind.Shovel: return "spade";
                case EquipmentKind.Trowel: return "trowel";
                case EquipmentKind.Pick: return "war-pick";
                case EquipmentKind.Brush: return "paint-brush";
                case EquipmentKind.Pinpointer: return "radar-sweep";
                case EquipmentKind.Camera: return "photo-camera";
                case EquipmentKind.WorkLight: return "lantern";
                default: return null;
            }
        }

        /// <summary>Imagen de la tecla de la ranura (0..8 -> "key_1".."key_9").</summary>
        public static string KeyOf(int slot) => slot >= 0 && slot < 9 ? "key_" + (slot + 1) : null;
    }
}
