using System;

namespace HuesoOxido.Core
{
    /// <summary>Tipo de terreno bajo las ruedas (lo que decide cuanto agarra y cuanto cuesta avanzar).</summary>
    public enum TerrainSurface { Road, Dirt, Grass, Rock, Sand, Snow, Mud }

    /// <summary>Que tan bien se maneja sobre un terreno: <see cref="Grip"/> multiplica el agarre y <see cref="Drag"/> la resistencia al avance.</summary>
    public sealed class Traction
    {
        public TerrainSurface Surface;
        /// <summary>1 = camino seco. Menos de 1 = patina y acelera peor.</summary>
        public float Grip;
        /// <summary>1 = camino seco. Mas de 1 = frena mas por si solo (barro, arena, nieve).</summary>
        public float Drag;
        public string Label;
        /// <summary>Terreno dificil: conviene bajar la velocidad, y mejores neumaticos se notan.</summary>
        public bool IsHard => Grip < 0.6f;
    }

    /// <summary>
    /// Terreno + clima -> manejo, al estilo de los juegos de todoterreno: la lluvia convierte tierra y pasto en barro, la arena mojada
    /// se endurece y la nieve se ablanda; los neumaticos mejorados recuperan parte de lo que se pierde. Logica pura.
    /// </summary>
    public static class TractionModel
    {
        public const int MaxTireLevel = 3;

        static void Base(TerrainSurface s, out float grip, out float drag, out float gripPerWet, out float dragPerWet)
        {
            switch (s)
            {
                case TerrainSurface.Road: grip = 1.00f; drag = 1.0f; gripPerWet = -0.25f; dragPerWet = 0.4f; break;
                case TerrainSurface.Dirt: grip = 0.95f; drag = 1.1f; gripPerWet = -0.40f; dragPerWet = 1.0f; break;
                case TerrainSurface.Grass: grip = 0.88f; drag = 1.25f; gripPerWet = -0.30f; dragPerWet = 0.6f; break;
                case TerrainSurface.Rock: grip = 1.05f; drag = 1.0f; gripPerWet = -0.20f; dragPerWet = 0f; break;
                case TerrainSurface.Sand: grip = 0.72f; drag = 1.9f; gripPerWet = 0.10f; dragPerWet = -0.5f; break;   // la arena mojada se compacta
                case TerrainSurface.Snow: grip = 0.58f; drag = 1.6f; gripPerWet = -0.12f; dragPerWet = 0.3f; break;
                default: grip = 0.55f; drag = 2.2f; gripPerWet = -0.15f; dragPerWet = 0.6f; break;                       // Mud
            }
        }

        public static Traction Evaluate(TerrainSurface surface, float wetness, int tireLevel)
        {
            float w = Math.Max(0f, Math.Min(1f, wetness));
            int t = Math.Max(0, Math.Min(MaxTireLevel, tireLevel));
            Base(surface, out float grip, out float drag, out float gw, out float dw);
            grip += gw * w;
            drag += dw * w;
            // Los neumaticos mejores recuperan parte de lo perdido respecto del camino seco (no mejoran el asfalto ni dan agarre extra)
            if (grip < 1f) grip += (1f - grip) * 0.18f * t;
            if (drag > 1f) drag = 1f + (drag - 1f) * (1f - 0.15f * t);
            grip = Math.Max(0.25f, grip);
            drag = Math.Max(0.6f, drag);
            return new Traction { Surface = surface, Grip = grip, Drag = drag, Label = LabelOf(surface, w) };
        }

        public static string LabelOf(TerrainSurface s, float wetness)
        {
            bool wet = wetness >= 0.35f;
            switch (s)
            {
                case TerrainSurface.Road: return wet ? "Camino mojado" : "Camino";
                case TerrainSurface.Dirt: return wetness >= 0.65f ? "Barro" : (wet ? "Tierra mojada" : "Tierra");
                case TerrainSurface.Grass: return wetness >= 0.65f ? "Pasto embarrado" : (wet ? "Pasto mojado" : "Pasto");
                case TerrainSurface.Rock: return wet ? "Piedra mojada" : "Piedra";
                case TerrainSurface.Sand: return wet ? "Arena compacta" : "Arena suelta";
                case TerrainSurface.Snow: return wet ? "Nieve blanda" : "Nieve";
                default: return "Barro profundo";
            }
        }

        /// <summary>Terreno real segun el ecosistema: el mismo pasto es arena en el desierto, nieve en el pinar y barro en el pantano.</summary>
        public static TerrainSurface Map(string biomeId, SurfaceKind kind)
        {
            if (kind == SurfaceKind.Stone) return TerrainSurface.Rock;
            if (biomeId == Biomes.DesertId) return kind == SurfaceKind.Dirt ? TerrainSurface.Road : TerrainSurface.Sand;
            if (biomeId == Biomes.SnowId) return kind == SurfaceKind.Dirt ? TerrainSurface.Road : TerrainSurface.Snow;
            if (biomeId == Biomes.SwampId) return kind == SurfaceKind.Dirt ? TerrainSurface.Dirt : TerrainSurface.Mud;
            return kind == SurfaceKind.Dirt ? TerrainSurface.Road : TerrainSurface.Grass;
        }
    }

    /// <summary>
    /// Cuanto esta empapado el suelo (0 seco .. 1 encharcado). Sube con la lluvia, baja despacio con el sol; por eso el terreno
    /// sigue dificil un rato despues de llover. Tiempos en segundos reales (un clima dura entre 90 y 240 s).
    /// </summary>
    public sealed class GroundWetness
    {
        public const float SoakSecondsInRain = 90f, DrySecondsClear = 360f, DrySecondsCloudy = 900f, DewSecondsFog = 1200f;

        public float Value { get; private set; }

        public void Set(float v) { Value = Math.Max(0f, Math.Min(1f, v)); }

        public void Tick(float dt, WeatherKind weather)
        {
            if (dt <= 0f) return;
            switch (weather)
            {
                case WeatherKind.Rain: Value += dt / SoakSecondsInRain; break;
                case WeatherKind.Fog: Value += dt / DewSecondsFog; break;
                case WeatherKind.Cloudy: Value -= dt / DrySecondsCloudy; break;
                default: Value -= dt / DrySecondsClear; break;
            }
            Value = Math.Max(0f, Math.Min(1f, Value));
        }
    }
}
