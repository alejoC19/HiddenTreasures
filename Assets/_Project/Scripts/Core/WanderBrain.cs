using System;

namespace HuesoOxido.Core
{
    public enum WanderMode { Idle, Walk, Flee, Drink }

    /// <summary>
    /// Cerebro simple de un animal terrestre: se queda quieto un rato, camina a un punto cercano (dentro de su zona) y huye si el jugador se acerca.
    /// Logica pura: no mueve nada, solo dice que hacer (modo, destino, velocidad). Determinista con una semilla.
    /// </summary>
    public sealed class WanderBrain
    {
        public WanderMode Mode { get; private set; } = WanderMode.Idle;
        public float TargetX { get; private set; }
        public float TargetZ { get; private set; }
        /// <summary>Quieto (parado o bebiendo): no se mueve.</summary>
        public bool IsStill => Mode == WanderMode.Idle || Mode == WanderMode.Drink;
        public float Speed => Mode == WanderMode.Flee ? RunSpeed : (Mode == WanderMode.Walk ? WalkSpeed : 0f);

        public float WalkSpeed = 1.1f, RunSpeed = 5.5f;
        public float FleeDistance = 16f, CalmDistance = 30f, Roam = 18f;
        public float IdleMin = 3f, IdleMax = 9f, WalkMax = 8f;

        /// <summary>Busca un punto de la orilla cerca de (x, z). Si es null o no encuentra, el animal no bebe.</summary>
        public Func<float, float, (bool found, float x, float z)> FindWater;
        public float DrinkChance = 0.3f, DrinkMin = 5f, DrinkMax = 12f;
        bool _goingToDrink;

        readonly Random _rng;
        float _timer;
        readonly float _homeX, _homeZ;

        public WanderBrain(int seed, float homeX, float homeZ)
        {
            _rng = new Random(seed); _homeX = homeX; _homeZ = homeZ;
            _timer = Range(IdleMin, IdleMax) * (float)_rng.NextDouble();
        }

        float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        /// <summary>Avanza el cerebro. <paramref name="allowed"/> dice si un punto sirve de destino (no es agua, no es muy empinado, esta dentro del mundo).</summary>
        public void Update(float dt, float x, float z, float playerX, float playerZ, Func<float, float, bool> allowed)
        {
            float dx = x - playerX, dz = z - playerZ, d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (Mode == WanderMode.Flee)
            {
                if (d > CalmDistance) { Mode = WanderMode.Idle; _timer = Range(IdleMin, IdleMax); return; }
            }
            else if (d < FleeDistance)
            {
                // huye en la direccion contraria al jugador
                _goingToDrink = false; Mode = WanderMode.Flee; Pick(x, z, dx / Math.Max(d, 0.01f), dz / Math.Max(d, 0.01f), 24f, allowed); return;
            }
            _timer -= dt;
            if (Mode == WanderMode.Flee) { if (Arrived(x, z)) Pick(x, z, dx / Math.Max(d, 0.01f), dz / Math.Max(d, 0.01f), 24f, allowed); return; }
            if (Mode == WanderMode.Drink)
            {
                if (_timer <= 0f) { Mode = WanderMode.Idle; _timer = Range(IdleMin, IdleMax); }
                return;
            }
            if (Mode == WanderMode.Idle && _timer <= 0f && FindWater != null && _rng.NextDouble() < DrinkChance)
            {
                var w = FindWater(x, z);
                if (w.found) { Mode = WanderMode.Walk; _goingToDrink = true; _timer = WalkMax * 3f; TargetX = w.x; TargetZ = w.z; return; }
            }
            if (Mode == WanderMode.Idle && _timer <= 0f)
            {
                double a = _rng.NextDouble() * Math.PI * 2;
                Mode = WanderMode.Walk; _timer = WalkMax * 2f;
                Pick(x, z, (float)Math.Cos(a), (float)Math.Sin(a), Range(4f, WalkMax), allowed);     // si no hay destino valido, Pick lo deja quieto
            }
            else if (Mode == WanderMode.Walk && Arrived(x, z) && _goingToDrink) { Mode = WanderMode.Drink; _goingToDrink = false; _timer = Range(DrinkMin, DrinkMax); }
            else if (Mode == WanderMode.Walk && (Arrived(x, z) || _timer <= 0f)) { Mode = WanderMode.Idle; _goingToDrink = false; _timer = Range(IdleMin, IdleMax); }
        }

        bool Arrived(float x, float z) { float dx = TargetX - x, dz = TargetZ - z; return dx * dx + dz * dz < 1.2f * 1.2f; }

        void Pick(float x, float z, float dirX, float dirZ, float dist, Func<float, float, bool> allowed)
        {
            for (int i = 0; i < 8; i++)
            {
                float jitter = (float)(_rng.NextDouble() - 0.5) * 1.2f;
                float c = (float)Math.Cos(jitter), s = (float)Math.Sin(jitter);
                float dx2 = dirX * c - dirZ * s, dz2 = dirX * s + dirZ * c;
                float tx = x + dx2 * dist, tz = z + dz2 * dist;
                float hx = tx - _homeX, hz = tz - _homeZ;
                bool inZone = Mode == WanderMode.Flee || hx * hx + hz * hz <= Roam * Roam;      // al huir puede salirse de su zona
                if (inZone && (allowed == null || allowed(tx, tz))) { TargetX = tx; TargetZ = tz; return; }
            }
            // sin destino valido: se queda quieto
            Mode = WanderMode.Idle; _timer = Range(IdleMin, IdleMax); TargetX = x; TargetZ = z;
        }
    }
}
