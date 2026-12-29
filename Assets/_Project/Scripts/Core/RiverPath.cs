using System;
using System.Collections.Generic;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Un rio que serpentea de un borde del mundo al otro. Logica pura: busca un trazado que no cruce el camino, el campamento ni las ruinas,
    /// calcula la altura del agua (siempre cuesta abajo) y la del lecho. El terreno lo talla <see cref="HeightField"/> y el agua la dibuja el WorldBuilder.
    /// </summary>
    public sealed class RiverPath
    {
        public const float StepMeters = 4f;
        public const float WaterHalfWidth = 3.0f;
        public const float BankWidth = 6f;
        public const float DepthBelowWater = 1.1f;

        public float[] X, Z, WaterY;
        public int Count => X == null ? 0 : X.Length;

        /// <summary>Distancia al eje del rio (grande si no hay rio).</summary>
        public float DistanceTo(float x, float z) => DistanceTo(x, z, out _, out _);

        public float DistanceTo(float x, float z, out int seg, out float t)
        {
            float best = float.MaxValue; seg = 0; t = 0f;
            for (int i = 0; i < Count - 1; i++)
            {
                float ax = X[i], az = Z[i], bx = X[i + 1] - ax, bz = Z[i + 1] - az;
                float len2 = bx * bx + bz * bz;
                float u = len2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((x - ax) * bx + (z - az) * bz) / len2));
                float dx = x - (ax + bx * u), dz = z - (az + bz * u);
                float d2 = dx * dx + dz * dz;
                if (d2 < best) { best = d2; seg = i; t = u; }
            }
            return (float)Math.Sqrt(best);
        }

        /// <summary>Corriente del rio en ese tramo: direccion (hacia donde baja el agua) y caida por metro. (0,0,0) si el tramo es plano.</summary>
        public (float dirX, float dirZ, float slope) FlowAt(int seg)
        {
            if (Count < 2) return (0f, 0f, 0f);
            seg = Math.Max(0, Math.Min(seg, Count - 2));
            float dx = X[seg + 1] - X[seg], dz = Z[seg + 1] - Z[seg], len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f) return (0f, 0f, 0f);
            float drop = WaterY[seg] - WaterY[seg + 1];
            float sign = drop >= 0f ? 1f : -1f;                       // el agua baja hacia el extremo mas bajo
            return (sign * dx / len, sign * dz / len, Math.Abs(drop) / len);
        }

        public float WaterAt(int seg, float t) => WaterY[seg] + (WaterY[Math.Min(seg + 1, Count - 1)] - WaterY[seg]) * t;

        /// <summary>
        /// Busca un trazado valido (varios intentos con angulos distintos). Devuelve null si no hay ninguno: el juego sigue sin rio.
        /// <paramref name="heightAt"/> da la altura original del terreno.
        /// </summary>
        public static RiverPath TryCreate(int seed, Func<float, float> unused, Func<float, float, float> heightAt, Func<float, float> boundaryRadius,
                                          Func<float, float, float> roadDistance, float campX, float campZ, float ruinsX, float ruinsZ)
        {
            var rnd = new Random(seed * 7 + 13);
            for (int attempt = 0; attempt < 90; attempt++)
            {
                double a0 = rnd.NextDouble() * Math.PI * 2.0, a1 = a0 + Math.PI * (0.55 + rnd.NextDouble() * 0.9);
                float r0 = boundaryRadius((float)a0) * 0.9f, r1 = boundaryRadius((float)a1) * 0.9f;
                float ax = (float)Math.Cos(a0) * r0, az = (float)Math.Sin(a0) * r0, bx = (float)Math.Cos(a1) * r1, bz = (float)Math.Sin(a1) * r1;
                float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                int n = Math.Max(12, (int)(len / StepMeters));
                float px = -(bz - az) / len, pz = (bx - ax) / len;                       // perpendicular
                float amp = 10f + (float)rnd.NextDouble() * 14f, f1 = 1.2f + (float)rnd.NextDouble() * 1.2f, f2 = 2.9f + (float)rnd.NextDouble() * 1.5f;
                float ph1 = (float)(rnd.NextDouble() * 6.28), ph2 = (float)(rnd.NextDouble() * 6.28);
                var xs = new float[n + 1]; var zs = new float[n + 1];
                bool ok = true;
                for (int i = 0; i <= n && ok; i++)
                {
                    float u = i / (float)n, w = (float)Math.Sin(Math.PI * u);
                    float off = amp * w * ((float)Math.Sin(6.2832 * f1 * u + ph1) + 0.45f * (float)Math.Sin(6.2832 * f2 * u + ph2));
                    xs[i] = ax + (bx - ax) * u + px * off; zs[i] = az + (bz - az) * u + pz * off;
                    float dc = (float)Math.Sqrt((xs[i] - campX) * (xs[i] - campX) + (zs[i] - campZ) * (zs[i] - campZ));
                    float dr = (float)Math.Sqrt((xs[i] - ruinsX) * (xs[i] - ruinsX) + (zs[i] - ruinsZ) * (zs[i] - ruinsZ));
                    if (dc < 36f || dr < 36f || roadDistance(xs[i], zs[i]) < 16f) ok = false;
                }
                if (!ok) continue;

                // Altura: promedio del terreno a lo largo del trazado, y siempre cuesta abajo desde el extremo mas alto
                var h = new float[n + 1];
                for (int i = 0; i <= n; i++) h[i] = heightAt(xs[i], zs[i]);
                for (int pass = 0; pass < 4; pass++)
                {
                    var t2 = new float[n + 1];
                    for (int i = 0; i <= n; i++) { float s = 0; int c = 0; for (int k = -5; k <= 5; k++) { int j = i + k; if (j >= 0 && j <= n) { s += h[j]; c++; } } t2[i] = s / c; }
                    h = t2;
                }
                if (h[0] < h[n]) { Array.Reverse(xs); Array.Reverse(zs); Array.Reverse(h); }
                var wy = new float[n + 1];
                float prev = h[0] - 0.45f;
                for (int i = 0; i <= n; i++) { wy[i] = Math.Min(prev, h[i] - 0.45f); prev = wy[i] - 0.01f; }
                return new RiverPath { X = xs, Z = zs, WaterY = wy };
            }
            return null;
        }
    }
}
