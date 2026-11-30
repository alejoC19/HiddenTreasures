using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>Como se sostiene una herramienta de excavar: que modelo real usa y como se gira/desplaza para que el agarre quede en la mano.</summary>
    public sealed class HandToolSpec
    {
        /// <summary>Nombre del modelo en Resources/Art/World (ver CREDITS_ASSETS.md).</summary>
        public string Asset;
        /// <summary>Giro del modelo para que su extremo de trabajo apunte a +Z del soporte (+Z = hacia donde apunta el brazo).</summary>
        public float EulerX, EulerY, EulerZ;
        /// <summary>Punto del modelo (en sus ejes originales: y=0 en la base, XZ centrado) que queda en la mano.</summary>
        public float GripX, GripY, GripZ;

        // Los Vector3 solo se arman al usarse dentro del juego (la logica y sus tests no tocan tipos de UnityEngine).
        public Vector3 Euler => new Vector3(EulerX, EulerY, EulerZ);
        public Vector3 Grip => new Vector3(GripX, GripY, GripZ);
    }

    public static class HandToolSpecs
    {
        /// <summary>Null para las manos (no hay modelo).</summary>
        public static HandToolSpec For(DigTool tool)
        {
            switch (tool)
            {
                // Pala: hoja abajo (y=0), mango arriba (1,10 m). Se gira para que la hoja apunte hacia delante; el agarre a 0,85 m de la hoja.
                case DigTool.Shovel: return new HandToolSpec { Asset = "rusted_spade_01", EulerX = -90f, GripY = 0.85f };
                // Pico: mango abajo, cabeza arriba (1,12 m): la cabeza apunta hacia delante; se agarra cerca del extremo del mango (0,18 m).
                case DigTool.Pick: return new HandToolSpec { Asset = "picke_dirty_01", EulerX = 90f, GripY = 0.18f };
                // Minipala: mango en -Z, hoja en +Z (ya mira hacia delante); se agarra por el mango.
                case DigTool.Trowel: return new HandToolSpec { Asset = "trowel_01", GripY = 0.02f, GripZ = -0.10f };
                default: return null;
            }
        }
    }
}
