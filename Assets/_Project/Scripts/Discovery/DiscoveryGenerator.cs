using System;
using System.Collections.Generic;

namespace HuesoOxido.Discovery
{
    /// <summary>
    /// Decide que hay bajo una señal a partir de (semilla del mundo, id del sitio, contexto). Funcion PURA: el mismo sitio da siempre el mismo
    /// resultado, no depende de lo encontrado antes ni de cuanto lleva jugando el usuario (sin "piedad" oculta, sin ajustes de probabilidad
    /// en vivo) y se puede verificar y auditar. Pensada para correr en el servidor; el cliente nunca elige.
    /// </summary>
    public static class DiscoveryGenerator
    {
        /// <summary>Semilla estable por sitio: mezcla (FNV-1a + avalancha) de la semilla del mundo y el id.</summary>
        public static int SeedFor(int worldSeed, string siteId)
        {
            unchecked
            {
                uint h = 2166136261u ^ (uint)worldSeed;
                foreach (char c in siteId ?? "") { h ^= c; h *= 16777619u; }
                h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
                return (int)h;
            }
        }

        public static DiscoveredSite Roll(in DiscoveryContext ctx, DiscoveryTable table, int worldSeed, string siteId)
            => Roll(ctx, table, new Random(SeedFor(worldSeed, siteId)));

        public static DiscoveredSite Roll(in DiscoveryContext ctx, DiscoveryTable table, Random rng)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            var list = table.Eligible(ctx);
            if (list.Count == 0) return null;                       // nada plausible en este contexto
            double total = 0;
            foreach (var e in list) total += e.Weight;
            double roll = rng.NextDouble() * total;
            DiscoveryEntry picked = list[list.Count - 1];
            foreach (var e in list) { roll -= e.Weight; if (roll < 0) { picked = e; break; } }
            int count = picked.GroupMax > picked.GroupMin ? rng.Next(picked.GroupMin, picked.GroupMax + 1) : Math.Max(1, picked.GroupMin);
            return new DiscoveredSite { Entry = picked, Count = Math.Max(1, count) };
        }
    }

    /// <summary>Herramienta de verificacion: compara las frecuencias esperadas (de los pesos) con las simuladas.</summary>
    public static class DistributionCheck
    {
        /// <summary>Probabilidad esperada de cada categoria en un contexto, calculada directamente de los pesos.</summary>
        public static Dictionary<DiscoveryTier, double> Expected(in DiscoveryContext ctx, DiscoveryTable table)
        {
            var d = new Dictionary<DiscoveryTier, double>(); double total = 0;
            var list = table.Eligible(ctx);
            foreach (var e in list) total += e.Weight;
            foreach (var e in list) { d.TryGetValue(e.Tier, out var v); d[e.Tier] = v + e.Weight / total; }
            return d;
        }

        public static Dictionary<DiscoveryTier, double> Simulate(in DiscoveryContext ctx, DiscoveryTable table, int samples, int worldSeed)
        {
            var counts = new Dictionary<DiscoveryTier, int>(); int none = 0;
            for (int i = 0; i < samples; i++)
            {
                var r = DiscoveryGenerator.Roll(ctx, table, worldSeed, "site_" + i);
                if (r == null) { none++; continue; }
                counts.TryGetValue(r.Entry.Tier, out var c); counts[r.Entry.Tier] = c + 1;
            }
            var d = new Dictionary<DiscoveryTier, double>();
            int n = samples - none;
            if (n > 0) foreach (var kv in counts) d[kv.Key] = kv.Value / (double)n;
            return d;
        }

        /// <summary>Mayor desviacion absoluta entre lo esperado y lo simulado.</summary>
        public static double MaxDeviation(Dictionary<DiscoveryTier, double> expected, Dictionary<DiscoveryTier, double> observed)
        {
            double m = 0;
            foreach (DiscoveryTier t in Enum.GetValues(typeof(DiscoveryTier)))
            {
                expected.TryGetValue(t, out var a); observed.TryGetValue(t, out var b);
                m = Math.Max(m, Math.Abs(a - b));
            }
            return m;
        }
    }
}
