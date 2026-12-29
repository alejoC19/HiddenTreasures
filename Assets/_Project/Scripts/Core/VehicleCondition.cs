using System;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Estado de la camioneta (logica pura): 1 = como nueva, 0 = muy danada. Los golpes fuertes la danan; baja la potencia hasta un 60%
    /// (nunca queda inservible) y se repara en el mostrador con dinero o materiales. Los roces suaves no cuentan.
    /// </summary>
    public sealed class VehicleCondition
    {
        public const float SafeImpact = 4f, MaxHitDamage = 0.35f, MinPower = 0.6f, MoneyForFullRepair = 60f;
        float _value = 1f;

        public event Action Changed;
        public float Value => _value;
        public float Damage => 1f - _value;
        public bool NeedsRepair => Damage > 0.001f;
        public float PowerFactor => MinPower + (1f - MinPower) * _value;

        /// <summary>Danio que causa un impacto a esa velocidad relativa (m/s).</summary>
        public static float DamageFor(float impactSpeed) => impactSpeed <= SafeImpact ? 0f : Math.Min(MaxHitDamage, (impactSpeed - SafeImpact) * 0.015f);

        public float Hit(float impactSpeed)
        {
            float d = DamageFor(impactSpeed);
            if (d > 0f) { _value = Math.Max(0f, _value - d); Changed?.Invoke(); }
            return d;
        }

        public void Set(float v) { _value = Math.Max(0f, Math.Min(1f, v)); Changed?.Invoke(); }
        public void Repair() { if (_value < 1f) { _value = 1f; Changed?.Invoke(); } }

        public int MoneyCost => NeedsRepair ? Math.Max(1, (int)Math.Round(Damage * MoneyForFullRepair)) : 0;

        public string Label => _value > 0.85f ? "en buen estado" : (_value > 0.55f ? "algo golpeada" : (_value > 0.25f ? "dañada" : "muy dañada"));
    }
}
