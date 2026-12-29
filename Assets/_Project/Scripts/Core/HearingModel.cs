using System;

namespace HuesoOxido.Core
{
    /// <summary>Que esta haciendo el jugador, a efectos de ruido.</summary>
    public struct NoiseContext
    {
        public bool Moving, Sprinting, Crouched, Digging, InVehicle, Wading, Raining;
        public SurfaceKind Surface;
    }

    /// <summary>
    /// Oido de los animales (logica pura). El ruido del jugador depende de lo que hace y de donde pisa; la distancia a la que un animal
    /// huye es proporcional. Agacharse y quedarse quieto permiten acercarse; correr sobre grava o hojas los espanta de lejos.
    /// </summary>
    public static class HearingModel
    {
        public const float FlareDistance = 26f, MinDistance = 4f, MaxDistance = 45f;

        public static float SurfaceNoise(SurfaceKind k)
        {
            switch (k)
            {
                case SurfaceKind.Gravel: return 1.4f;
                case SurfaceKind.Leaves: return 1.3f;
                case SurfaceKind.Wood: return 1.2f;
                case SurfaceKind.Stone: return 1.1f;
                case SurfaceKind.Grass: return 0.85f;
                case SurfaceKind.Mud: return 0.75f;
                default: return 1f;
            }
        }

        /// <summary>0..~1.5: 0 = silencio.</summary>
        public static float Level(in NoiseContext c)
        {
            float baseNoise;
            if (c.InVehicle) baseNoise = 1.4f;
            else if (c.Digging) baseNoise = 0.8f;
            else if (!c.Moving) baseNoise = 0.10f;
            else if (c.Sprinting) baseNoise = 1.0f;
            else if (c.Crouched) baseNoise = 0.25f;
            else baseNoise = 0.6f;
            if (c.Moving && !c.InVehicle) baseNoise *= SurfaceNoise(c.Surface);
            if (c.Wading) baseNoise *= 1.2f;
            if (c.Raining) baseNoise *= 0.8f;       // la lluvia tapa los sonidos
            return Math.Max(0f, baseNoise);
        }

        /// <summary>Distancia a la que un animal reacciona al jugador.</summary>
        public static float FleeDistance(float noiseLevel)
            => Math.Max(MinDistance, Math.Min(MaxDistance, FlareDistance * noiseLevel));
    }
}
