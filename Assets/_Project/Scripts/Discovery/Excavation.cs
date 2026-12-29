using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Discovery
{
    /// <summary>Una capa de suelo. <see cref="Hardness"/> multiplica el tiempo de excavarla (1 = tierra blanda).</summary>
    public struct SoilLayer { public string Name; public float Thickness; public float Hardness; }

    /// <summary>Estratigrafia de un sitio: capas de arriba hacia abajo. La ultima se considera infinita.</summary>
    public sealed class SoilProfile
    {
        public readonly List<SoilLayer> Layers = new List<SoilLayer>();
        public const float SecondsPerMeter = 3.2f, BaseSeconds = 2.8f;     // igual que la formula actual de WorldBuilder para tierra blanda

        public static SoilProfile For(SoilKind kind)
        {
            var p = new SoilProfile();
            void L(string n, float t, float h) => p.Layers.Add(new SoilLayer { Name = n, Thickness = t, Hardness = h });
            switch (kind)
            {
                case SoilKind.Hard: L("humus", 0.10f, 1f); L("arcilla compacta", 0.50f, 1.8f); L("arcilla dura", 9f, 2.2f); break;
                case SoilKind.Rooty: L("humus con raíces", 0.25f, 1.6f); L("tierra", 0.60f, 1.1f); L("arcilla", 9f, 1.4f); break;
                case SoilKind.Rocky: L("humus", 0.08f, 1f); L("grava", 0.40f, 1.7f); L("roca fragmentada", 9f, 2.6f); break;
                default: L("humus", 0.15f, 1f); L("tierra", 0.60f, 1f); L("arcilla suelta", 9f, 1.2f); break;
            }
            return p;
        }

        public SoilLayer LayerAt(float depth)
        {
            float acc = 0f;
            for (int i = 0; i < Layers.Count; i++) { acc += Layers[i].Thickness; if (depth < acc || i == Layers.Count - 1) return Layers[i]; }
            return default;
        }

        /// <summary>Segundos para llegar a una profundidad con una herramienta de velocidad 1 (el DigPlan divide por su multiplicador).</summary>
        public float SecondsToReach(float depth)
        {
            float t = BaseSeconds * 0.5f, acc = 0f;
            for (int i = 0; i < Layers.Count && acc < depth; i++)
            {
                float d = Math.Min(Layers[i].Thickness, depth - acc);
                t += d * SecondsPerMeter * Layers[i].Hardness; acc += d;
            }
            return t + BaseSeconds * 0.5f;
        }
    }

    /// <summary>Etapas visibles de la excavacion: la pieza se revela de forma gradual, no de golpe.</summary>
    public enum ExcavationStage { Soil = 0, ColorChange = 1, EdgeVisible = 2, PartlyExposed = 3, Extractable = 4 }

    public static class ExcavationStages
    {
        /// <param name="progress">0..1 del pozo.</param>
        /// <param name="depth">profundidad del fondo del objeto</param>
        /// <param name="topDepth">profundidad de su parte superior (parcialmente enterrado: cerca de 0)</param>
        public static ExcavationStage At(float progress, float depth, float topDepth)
        {
            float dug = Math.Max(0f, Math.Min(1f, progress)) * depth;
            if (progress >= 1f) return ExcavationStage.Extractable;
            if (dug >= topDepth + 0.5f * (depth - topDepth)) return ExcavationStage.PartlyExposed;
            if (dug >= topDepth || topDepth <= 0.05f) return ExcavationStage.EdgeVisible;   // parcialmente enterrado: ya asoma
            if (dug >= topDepth - 0.10f) return ExcavationStage.ColorChange;
            return ExcavationStage.Soil;
        }
    }

    /// <summary>Un objeto de un sitio: posicion relativa al centro del pozo, profundidad y, si es un trozo, que fragmento es.</summary>
    public struct SiteObject { public float OffsetX, OffsetZ, Depth, TopDepth; public int FragmentIndex; public int FragmentCount; }

    /// <summary>Distribucion de lo que hay bajo una señal: grupo (varios objetos relacionados) y/o fragmentos (una pieza rota). Determinista.</summary>
    public static class SiteLayout
    {
        public static List<SiteObject> Build(DiscoveredSite site, int worldSeed, string siteId, float depth, bool partlyBuried)
        {
            var list = new List<SiteObject>();
            int seed = DiscoveryGenerator.SeedFor(worldSeed, siteId + ":layout");
            int frags = Math.Max(1, site.Fragments);
            float topFor(float d) => partlyBuried ? Math.Max(0f, d - 0.12f) * 0.15f : Math.Max(0f, d - 0.10f);
            if (frags > 1)
            {
                // una pieza rota: los trozos quedan dispersos en ~0.6 m y a profundidades parecidas
                for (int i = 0; i < frags; i++)
                {
                    float a = (DetectorModel.Jitter(seed, 10 + i) + 1f) * Math.PI.ToFloat();
                    float r = (i == 0 ? 0f : 0.15f + 0.45f * (DetectorModel.Jitter(seed, 40 + i) + 1f) * 0.5f);
                    float d = Math.Max(0.05f, depth + DetectorModel.Jitter(seed, 70 + i) * 0.08f);
                    list.Add(new SiteObject { OffsetX = (float)Math.Cos(a) * r, OffsetZ = (float)Math.Sin(a) * r, Depth = d, TopDepth = topFor(d), FragmentIndex = i, FragmentCount = frags });
                }
                return list;
            }
            int n = Math.Max(1, site.Count);
            const float MinSep = 0.28f;
            for (int i = 0; i < n; i++)
            {
                float x = 0f, z = 0f;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    float a = (DetectorModel.Jitter(seed, 100 + i * 31 + attempt) + 1f) * Math.PI.ToFloat();
                    float r = i == 0 ? 0f : (0.25f + 0.55f * (DetectorModel.Jitter(seed, 200 + i * 31 + attempt) + 1f) * 0.5f);
                    x = (float)Math.Cos(a) * r; z = (float)Math.Sin(a) * r;
                    bool ok = true; foreach (var o in list) { float dx = o.OffsetX - x, dz = o.OffsetZ - z; if (dx * dx + dz * dz < MinSep * MinSep) { ok = false; break; } }
                    if (ok) break;
                }
                float d = Math.Max(0.05f, depth + DetectorModel.Jitter(seed, 300 + i) * 0.10f);
                list.Add(new SiteObject { OffsetX = x, OffsetZ = z, Depth = d, TopDepth = topFor(d), FragmentIndex = 0, FragmentCount = 1 });
            }
            return list;
        }
    }

    static class FloatExt { public static float ToFloat(this double d) => (float)d; }

    /// <summary>Rotura al excavar: depende del riesgo de la tecnica (DigPlan), la fragilidad de la pieza y la dureza de la capa. Determinista por golpe.</summary>
    public enum BreakOutcome { Intact, Chipped, Broken }

    public static class Breakage
    {
        /// <summary>0..1. Ceramica y vidrio muy fragiles; metales y fosiles de roca, resistentes.</summary>
        public static float Fragility(string itemId)
        {
            switch (itemId)
            {
                case "pottery_shard": case "relic_ceramic_vessel": return 0.9f;
                case "expedition_journal": return 0.7f;
                case "bronze_fibula": case "flint_arrowhead": case "relic_jade_pendant": return 0.45f;
                case "ammonite": case "trilobite_slab": case "shark_tooth": return 0.4f;
                case "roman_denarius": case "golden_torc": case "relic_gold_tunjo": return 0.2f;
                default: return 0.3f;
            }
        }

        /// <param name="damageRisk">DigPlan.DamageRisk de la herramienta usada (0..1).</param>
        public static BreakOutcome Evaluate(float damageRisk, float fragility, float layerHardness, int siteSeed, int strokeIndex)
        {
            float p = Math.Max(0f, Math.Min(1f, damageRisk * (0.4f + fragility) * (0.8f + 0.2f * layerHardness)));
            float u = (DetectorModel.Jitter(siteSeed, 900 + strokeIndex) + 1f) * 0.5f;
            if (u >= p) return BreakOutcome.Intact;
            return u < p * 0.35f && fragility >= 0.6f ? BreakOutcome.Broken : BreakOutcome.Chipped;
        }
    }

    /// <summary>Progreso de reconstruccion de una pieza fragmentada: cada trozo hallado suma; faltar alguno limita el estado maximo al restaurar.</summary>
    public sealed class FragmentSet
    {
        readonly bool[] _found;
        public FragmentSet(int count) { _found = new bool[Math.Max(1, count)]; }
        public int Count => _found.Length;
        public int Found { get { int n = 0; foreach (var f in _found) if (f) n++; return n; } }
        public bool Complete => Found == Count;
        public float Completeness => Found / (float)Count;
        /// <summary>Idempotente: devuelve true solo la primera vez que se halla ese trozo.</summary>
        public bool Add(int index) { if (index < 0 || index >= _found.Length || _found[index]) return false; _found[index] = true; return true; }
        /// <summary>Estado maximo alcanzable al restaurar (pieza incompleta = no queda como nueva).</summary>
        public float MaxRestoredCondition => 0.35f + 0.65f * Completeness;
        public bool[] Snapshot() => (bool[])_found.Clone();
        public void Restore(bool[] s) { if (s == null) return; for (int i = 0; i < _found.Length && i < s.Length; i++) _found[i] = s[i]; }
    }
}
