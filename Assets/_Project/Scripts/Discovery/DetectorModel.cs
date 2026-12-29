using System;
using System.Collections.Generic;

namespace HuesoOxido.Discovery
{
    /// <summary>Clase de equipo. Mejor equipo = informacion mas PRECISA (menos error y ruido, mejor resolucion), nunca revela valor ni rareza.</summary>
    public enum DetectorClass { Basic = 0, Standard = 1, Advanced = 2 }

    public sealed class DetectorSpec
    {
        public float RangeMeters;
        /// <summary>Tamaño del escalon del identificador de material (0..99): menor = distingue mejor metales parecidos.</summary>
        public int IdResolution;
        /// <summary>0..1: cuanta interferencia electromagnetica filtra.</summary>
        public float NoiseFilter;
        /// <summary>0..1: cuanto compensa la mineralizacion del suelo.</summary>
        public float GroundBalance;
        /// <summary>Error relativo base de la profundidad estimada.</summary>
        public float DepthError;

        public static DetectorSpec For(DetectorClass c)
        {
            switch (c)
            {
                case DetectorClass.Basic: return new DetectorSpec { RangeMeters = 3.8f, IdResolution = 12, NoiseFilter = 0.15f, GroundBalance = 0.10f, DepthError = 0.40f };
                case DetectorClass.Advanced: return new DetectorSpec { RangeMeters = 5.6f, IdResolution = 2, NoiseFilter = 0.85f, GroundBalance = 0.85f, DepthError = 0.08f };
                default: return new DetectorSpec { RangeMeters = 4.5f, IdResolution = 5, NoiseFilter = 0.50f, GroundBalance = 0.50f, DepthError = 0.20f };
            }
        }
    }

    /// <summary>Lo FISICO que ve el detector. Sin valor, rareza ni nombre: por construccion no puede filtrarse nada de eso.</summary>
    public struct DetectorTarget
    {
        public int Seed;                // identidad estable del blanco (para el ruido determinista)
        public float X, Z, Depth;       // metros
        public int Conductivity;        // 0..99 (hierro bajo ... oro/aluminio altos y solapados)
        public float SizeCm;
        public float Orientation;       // 0 = plano (peor señal) ... 1 = de canto
        public bool IsFalse;            // roca caliente / suelo mineralizado: señal sin objeto
    }

    public struct DetectorEnvironment
    {
        public float Mineralization;    // 0..1 (suelo)
        public float Interference;      // 0..1 (lineas electricas, tormenta, otro detector)
    }

    public struct DetectorReading
    {
        public float Intensity;         // 0..1
        public int TargetId;            // identificador mostrado (con error y resolucion del equipo)
        public float DepthEstimate;     // m
        public float DepthError;        // +- m
        public float WidthCm;           // tamaño aproximado
        public float Noise;             // 0..1
        public bool Ambiguous;          // señales mezcladas o ruido alto
        public int OverlappingTargets;  // otros blancos que tambien suenan
    }

    public static class DetectorModel
    {
        /// <summary>Ruido determinista en [-1,1] a partir de semilla y sal (sin azar por fotograma: la misma lectura da lo mismo).</summary>
        public static float Jitter(int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 747796405u + (uint)salt * 2891336453u + 12345u;
                h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x7FFFFF - 1f;
            }
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        public static float NoiseLevel(DetectorSpec s, in DetectorEnvironment e)
            => Clamp01(e.Interference * (1f - s.NoiseFilter) + e.Mineralization * (1f - s.GroundBalance) * 0.35f);

        public static float IntensityOf(DetectorSpec s, in DetectorEnvironment e, in DetectorTarget t, float headX, float headZ)
        {
            float dx = t.X - headX, dz = t.Z - headZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz + t.Depth * t.Depth);
            float size = (float)Math.Sqrt(Math.Max(1f, t.SizeCm) / 8f);
            size = Math.Max(0.5f, Math.Min(1.5f, size));
            float range = s.RangeMeters * (0.6f + 0.4f * size);
            if (d >= range) return 0f;
            float orient = 0.7f + 0.3f * Clamp01(t.Orientation);
            float ground = 1f - e.Mineralization * (1f - s.GroundBalance) * 0.5f;
            return Clamp01((float)Math.Pow(1f - d / range, 1.4) * orient * ground);
        }

        /// <param name="practice">0..1: cuantas pasadas dio el jugador sobre el blanco (mejora la estimacion de profundidad).</param>
        public static DetectorReading Read(DetectorSpec s, in DetectorEnvironment e, in DetectorTarget t, float headX, float headZ, float practice = 0f)
        {
            var r = new DetectorReading { Intensity = IntensityOf(s, e, t, headX, headZ), Noise = NoiseLevel(s, e) };
            if (r.Intensity <= 0f) return r;
            float unc = r.Noise + e.Mineralization * (1f - s.GroundBalance) * 0.5f;
            // Identificador: valor real + error por ruido/suelo, redondeado al escalon del equipo
            float id = t.Conductivity + Jitter(t.Seed, 1) * (4f + 28f * unc);
            int res = Math.Max(1, s.IdResolution);
            r.TargetId = Math.Max(0, Math.Min(99, (int)Math.Round(id / res) * res));
            // Profundidad con error que baja con equipo, poco ruido y practica de barrido
            float rel = s.DepthError * (1f + 2f * r.Noise) * (1f - 0.5f * Clamp01(practice));
            r.DepthError = Math.Max(0.01f, t.Depth * rel);
            r.DepthEstimate = Math.Max(0.02f, t.Depth + Jitter(t.Seed, 2) * r.DepthError);
            r.WidthCm = Math.Max(1f, t.SizeCm * (1f + Jitter(t.Seed, 3) * (0.15f + r.Noise * 0.4f)));
            r.Ambiguous = r.Noise > 0.45f;
            return r;
        }

        /// <summary>Lectura del blanco mas fuerte entre varios; marca ambiguedad si otros tambien suenan.</summary>
        public static DetectorReading ReadStrongest(DetectorSpec s, in DetectorEnvironment e, IReadOnlyList<DetectorTarget> targets, float headX, float headZ, float practice, out int index)
        {
            index = -1; float best = 0f;
            for (int i = 0; i < targets.Count; i++) { float v = IntensityOf(s, e, targets[i], headX, headZ); if (v > best) { best = v; index = i; } }
            if (index < 0) return default;
            var r = Read(s, e, targets[index], headX, headZ, practice);
            int others = 0;
            for (int i = 0; i < targets.Count; i++) if (i != index && IntensityOf(s, e, targets[i], headX, headZ) > 0.35f * best) others++;
            r.OverlappingTargets = others; if (others > 0) r.Ambiguous = true;
            return r;
        }

        /// <summary>Rocas calientes: señales sin objeto, deterministas por celda del terreno y mas frecuentes con suelo mineralizado.</summary>
        public static bool HasFalseSignal(int worldSeed, int cellX, int cellZ, float mineralization)
        {
            int h = DiscoveryGenerator.SeedFor(worldSeed, cellX + ":" + cellZ + ":hot");
            float u = (Jitter(h, 7) + 1f) * 0.5f;
            return u < Clamp01(mineralization) * 0.30f;
        }
    }

    /// <summary>Propiedades fisicas por objeto (material, tamaño). El aluminio imita al oro: ids solapados.</summary>
    public static class TargetProfiles
    {
        public const int Iron = 18, Steel = 24, Lead = 14, Copper = 58, Brass = 55, Bronze = 50, Silver = 68, Aluminum = 78, Gold = 82;

        static readonly Dictionary<string, (int cond, float cm)> Map = new Dictionary<string, (int, float)>
        {
            { "junk_tin_can", (Steel, 10f) }, { "junk_bottle_cap", (Steel, 3f) }, { "junk_barbed_wire", (Iron, 12f) },
            { "junk_shell_casing", (Brass, 5f) }, { "junk_foil", (Aluminum, 6f) }, { "junk_bolt", (Iron, 5f) },
            { "junk_fish_hook", (Steel, 2f) }, { "junk_pull_tab", (Aluminum, 3f) },
            { "iron_nail", (Iron, 8f) }, { "medieval_key", (Iron, 12f) }, { "bronze_axe", (Bronze, 18f) }, { "bronze_fibula", (Bronze, 6f) },
            { "roman_denarius", (Silver, 2f) }, { "golden_torc", (Gold, 16f) }, { "relic_gold_tunjo", (Gold, 8f) },
            { "expedition_journal", (Steel, 6f) },
        };

        /// <summary>Conductividad y tamaño. Lo no metalico (fosiles, ceramica) apenas suena (conductividad 0, señal minima via tamaño).</summary>
        public static (int conductivity, float sizeCm) For(string itemId)
            => itemId != null && Map.TryGetValue(itemId, out var p) ? p : (0, 6f);
    }
}
