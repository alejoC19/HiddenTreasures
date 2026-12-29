using System;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Forma del monton de tierra que queda junto al pozo (y del borde levantado alrededor del hoyo). Logica pura: devuelve alturas en metros
    /// segun la distancia al centro, para construir la malla y para probarla sin Unity.
    /// </summary>
    public static class MoundProfile
    {
        /// <summary>Altura del monton (campana suave) a la distancia <paramref name="r"/> del centro; 0 fuera de <paramref name="radius"/>.</summary>
        public static float Heap(float r, float radius, float height, float lump = 0f)
        {
            if (radius <= 0f || r >= radius) return 0f;
            float t = r / radius, s = 1f - t * t;
            return height * s * (float)Math.Sqrt(s) * (1f + lump);        // cima redondeada (pendiente 0 en el centro)
        }

        /// <summary>Altura del labio de tierra alrededor del hoyo: un anillo bajo entre <paramref name="inner"/> y <paramref name="outer"/>.</summary>
        public static float Rim(float r, float inner, float outer, float height)
        {
            if (r <= inner || r >= outer) return 0f;
            float t = (r - inner) / (outer - inner);
            return height * (float)Math.Sin(t * Math.PI);
        }

        /// <summary>Cuanto crece el monton con el progreso del cavado: empieza chico y llega a 1 (sube mas rapido al principio, se asienta al final).</summary>
        public static float Growth(float progress)
        {
            float p = Math.Max(0f, Math.Min(1f, progress));
            return 0.12f + 0.88f * (1f - (1f - p) * (1f - p));
        }
    }
}
