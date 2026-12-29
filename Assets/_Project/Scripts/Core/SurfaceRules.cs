namespace HuesoOxido.Core
{
    /// <summary>Parametros de sonido de una pisada segun la superficie (volumen y tono relativos).</summary>
    public struct StepProfile { public float Volume, Pitch; }

    /// <summary>
    /// Reglas puras de que superficie suena bajo los pies. <see cref="SurfaceKind"/> base (pasto/tierra/piedra) viene del mapa;
    /// aqui se agregan la orilla (grava) y el barro (tierra mojada por lluvia). El agarre del vehiculo y el tipo de suelo de excavacion
    /// NO usan estas reglas: siguen leyendo la superficie base.
    /// </summary>
    public static class SurfaceRules
    {
        public const float MudWetness = 0.5f;

        /// <param name="wetness">0..1: cuanto esta empapado el suelo (GroundWetness): el barro aparece con el suelo mojado y se seca solo.</param>
        /// <param name="shoreHeight">altura del agua menos la del suelo: entre -0.8 (orilla alta) y 0.12 (casi mojado) = orilla.</param>
        public static SurfaceKind Footstep(SurfaceKind baseKind, bool hasWater, float shoreHeight, float wetness)
        {
            if (baseKind == SurfaceKind.Stone) return baseKind;
            if (hasWater && shoreHeight <= 0.12f && shoreHeight >= -0.8f) return SurfaceKind.Gravel;
            if (wetness >= MudWetness && baseKind == SurfaceKind.Dirt) return SurfaceKind.Mud;
            return baseKind;
        }

        public static StepProfile ProfileOf(SurfaceKind k)
        {
            switch (k)
            {
                case SurfaceKind.Gravel: return new StepProfile { Volume = 1.25f, Pitch = 1.00f };
                case SurfaceKind.Mud: return new StepProfile { Volume = 0.95f, Pitch = 0.88f };
                case SurfaceKind.Wood: return new StepProfile { Volume = 1.15f, Pitch = 1.00f };
                case SurfaceKind.Leaves: return new StepProfile { Volume = 0.80f, Pitch = 1.05f };
                case SurfaceKind.Stone: return new StepProfile { Volume = 1.10f, Pitch = 1.00f };
                default: return new StepProfile { Volume = 1f, Pitch = 1f };
            }
        }
    }
}

namespace HuesoOxido.Core
{
    /// <summary>Agarre del jugador a pie: el barro, la grava suelta y la piedra mojada frenan un poco. Pocos puntos: se siente, no frustra.</summary>
    public static class PlayerGrip
    {
        public static float Multiplier(SurfaceKind kind, float wetness)
        {
            float w = wetness < 0f ? 0f : (wetness > 1f ? 1f : wetness);
            switch (kind)
            {
                case SurfaceKind.Mud: return 1f - 0.16f * (0.5f + 0.5f * w);      // 0.92 .. 0.84
                case SurfaceKind.Gravel: return 0.97f;
                case SurfaceKind.Stone: return 1f - 0.06f * w;
                case SurfaceKind.Leaves: return 1f - 0.04f * w;
                default: return 1f - 0.03f * w;
            }
        }
    }
}
