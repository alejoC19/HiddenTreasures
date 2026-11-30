using System;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Localizador de mano: suena mas rapido y mas agudo cuanto mas cerca esta la pieza; si se lo mantiene sobre ella un momento, queda
    /// "ubicada" y se excava con menos golpes que la dañen. Logica pura.
    /// </summary>
    public static class Pinpointer
    {
        public const float Range = 3f;              // metros: mas lejos no suena
        public const float LocateRadius = 0.6f;     // metros: sobre la pieza
        public const float LocateSeconds = 1.2f;    // tiempo sobre la pieza hasta ubicarla

        /// <summary>0 (lejos o fuera de alcance) a 1 (encima).</summary>
        public static float Proximity(float distance)
        {
            if (float.IsNaN(distance) || distance >= Range) return 0f;
            return Math.Max(0f, Math.Min(1f, 1f - distance / Range));
        }

        /// <summary>Segundos entre pitidos: 1,0 s al borde del alcance hasta 0,1 s encima. Sin señal = no suena (PositiveInfinity).</summary>
        public static float BeepInterval(float proximity)
        {
            if (proximity <= 0f) return float.PositiveInfinity;
            float p = Math.Min(1f, proximity);
            return 1.0f + (0.1f - 1.0f) * (float)Math.Pow(p, 1.2);
        }

        public static float Frequency(float proximity) => 880f + 880f * Math.Max(0f, Math.Min(1f, proximity));
    }

    /// <summary>Tiempo sosteniendo el localizador sobre una pieza hasta ubicarla.</summary>
    public sealed class PinpointSession
    {
        float _dwell;

        public bool Located { get; private set; }
        public float Progress01 => Located ? 1f : Math.Min(1f, _dwell / Pinpointer.LocateSeconds);

        public void Reset() { _dwell = 0f; Located = false; }

        /// <summary>Avanza el tiempo; devuelve true en el instante en que la pieza queda ubicada.</summary>
        public bool Update(float dt, float distance)
        {
            if (Located || dt <= 0f) return false;
            if (distance <= Pinpointer.LocateRadius) _dwell += dt;
            else _dwell = Math.Max(0f, _dwell - dt * 2f);      // si se aleja pierde el progreso rapido
            if (_dwell >= Pinpointer.LocateSeconds) { Located = true; return true; }
            return false;
        }
    }

    public enum WorkLightAction { Placed, PickedUp }

    /// <summary>
    /// Lampara de excavacion: se deja en el suelo y alumbra las excavaciones cercanas (de noche no se excava a ciegas). Pulsar su tecla
    /// cerca de la lampara la guarda; lejos de ella (o sin lampara puesta) la coloca ahi. Logica pura (posiciones como numeros).
    /// </summary>
    public sealed class WorkLightModel
    {
        public const float CoverRadius = 12f, PickupRadius = 3f;

        public bool Placed { get; private set; }
        public float X { get; private set; }
        public float Y { get; private set; }
        public float Z { get; private set; }

        public float DistanceTo(float x, float z) { float dx = x - X, dz = z - Z; return (float)Math.Sqrt(dx * dx + dz * dz); }

        /// <summary>Alumbra ese punto (solo si esta puesta y dentro del radio).</summary>
        public bool Covers(float x, float z) => Placed && DistanceTo(x, z) <= CoverRadius;

        public WorkLightAction Toggle(float playerX, float playerY, float playerZ, float placeX, float placeY, float placeZ)
        {
            if (Placed && DistanceTo(playerX, playerZ) <= PickupRadius) { Placed = false; return WorkLightAction.PickedUp; }
            Placed = true; X = placeX; Y = placeY; Z = placeZ;
            return WorkLightAction.Placed;
        }

        public void PickUp() { Placed = false; }
    }
}
