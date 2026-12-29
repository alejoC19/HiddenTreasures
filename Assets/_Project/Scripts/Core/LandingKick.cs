using System;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Sacudida de camara al aterrizar (logica pura): un resorte amortiguado que baja la vista y la devuelve. Depende de la velocidad del impacto;
    /// bajo el umbral no hay efecto y el maximo esta acotado para no marear.
    /// </summary>
    public sealed class LandingKick
    {
        public const float MinImpact = 6f, MaxDip = 0.16f;
        float _pos, _vel;

        /// <summary>Desplazamiento vertical actual de la camara (m, negativo = mas abajo).</summary>
        public float Offset => _pos;

        public static float DipFor(float impactSpeed)
            => impactSpeed < MinImpact ? 0f : Math.Min(MaxDip, 0.02f + (impactSpeed - MinImpact) * 0.012f);

        public void Hit(float impactSpeed)
        {
            float d = DipFor(impactSpeed);
            if (d > 0f) _pos = -Math.Max(Math.Abs(_pos), d);
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;
            const float k = 140f, c = 18f;                 // casi critico: vuelve sin rebotar de mas
            _vel += (-k * _pos - c * _vel) * dt;
            _pos += _vel * dt;
            if (Math.Abs(_pos) < 0.0005f && Math.Abs(_vel) < 0.005f) { _pos = 0f; _vel = 0f; }
        }
    }
}
