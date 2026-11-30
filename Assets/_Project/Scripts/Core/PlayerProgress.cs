using System;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Nivel del jugador: sube con la experiencia (XP) que dan los hallazgos, las ventas y las misiones. Cada nivel desbloquea cosas
    /// (por ejemplo, mochilas mas grandes). Logica pura.
    /// </summary>
    public sealed class PlayerProgress
    {
        /// <summary>XP total necesaria para ALCANZAR cada nivel (el nivel 1 es el de partida).</summary>
        static readonly int[] Thresholds = { 0, 60, 160, 300, 480, 700, 970, 1300, 1700, 2200, 2800, 3500, 4300, 5200, 6200, 7300, 8500, 9800, 11200, 12700 };

        public const int MaxLevel = 20;

        int _claimed = 1;

        /// <summary>Experiencia acumulada (sube en el campo, con hallazgos y ventas).</summary>
        public int Xp { get; private set; }

        /// <summary>
        /// Nivel que el jugador YA reclamo. La experiencia se gana afuera, pero el nivel se sube en la mesa de trabajo de la casilla: asi las mochilas
        /// y lo demas que desbloquea cada nivel dependen de volver a casa. Nunca supera a <see cref="ReachedLevel"/>.
        /// </summary>
        public int Level => Math.Min(_claimed, ReachedLevel);

        /// <summary>Nivel que alcanzan los puntos de experiencia (puede estar por delante del reclamado).</summary>
        public int ReachedLevel => LevelFor(Xp);

        /// <summary>Cuantos niveles esperan en la mesa de trabajo.</summary>
        public int PendingLevels => ReachedLevel - Level;

        public event Action<int> LevelReached;     // la experiencia alcanza un nuevo nivel (todavia por reclamar)
        public event Action<int> LevelUp;          // se reclama un nivel en la mesa
        public event Action Changed;

        public static int XpForLevel(int level) => Thresholds[Math.Max(1, Math.Min(MaxLevel, level)) - 1];

        public static int LevelFor(int xp)
        {
            int lvl = 1;
            for (int i = 1; i < Thresholds.Length; i++) if (xp >= Thresholds[i]) lvl = i + 1;
            return lvl;
        }

        /// <summary>Avance de la experiencia dentro del nivel alcanzado: 0..1 (1 en el nivel maximo).</summary>
        public float Progress01
        {
            get
            {
                int lvl = ReachedLevel;
                if (lvl >= MaxLevel) return 1f;
                int a = XpForLevel(lvl), b = XpForLevel(lvl + 1);
                return Math.Max(0f, Math.Min(1f, (Xp - a) / (float)(b - a)));
            }
        }

        public int XpToNext => ReachedLevel >= MaxLevel ? 0 : XpForLevel(ReachedLevel + 1) - Xp;

        /// <summary>Suma experiencia. Devuelve cuantos niveles nuevos se alcanzaron (quedan por reclamar en la casilla).</summary>
        public int Add(int xp)
        {
            if (xp <= 0) return 0;
            int before = ReachedLevel;
            Xp = (int)Math.Min((long)Xp + xp, int.MaxValue / 2);
            int after = ReachedLevel;
            for (int l = before + 1; l <= after; l++) LevelReached?.Invoke(l);
            Changed?.Invoke();
            return after - before;
        }

        /// <summary>Reclama el siguiente nivel pendiente (en la mesa de trabajo). Devuelve false si no hay ninguno.</summary>
        public bool ClaimLevel()
        {
            if (PendingLevels <= 0) return false;
            _claimed = Level + 1;
            LevelUp?.Invoke(_claimed);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Carga lo guardado (sin avisar). <paramref name="claimedLevel"/> &lt;= 0 = guardado viejo: se reclama todo lo alcanzado.</summary>
        public void Restore(int xp, int claimedLevel = 0)
        {
            Xp = Math.Max(0, xp);
            _claimed = claimedLevel <= 0 ? ReachedLevel : Math.Max(1, Math.Min(claimedLevel, ReachedLevel));
            Changed?.Invoke();
        }

        public int ClaimedLevelForSave => Level;

        // ---- Cuanta experiencia da cada cosa ----
        public static int XpForFind(Rarity rarity, bool firstTime, bool relic)
        {
            int baseXp;
            switch (rarity)
            {
                case Rarity.Common: baseXp = 6; break;
                case Rarity.Uncommon: baseXp = 14; break;
                case Rarity.Rare: baseXp = 35; break;
                case Rarity.Epic: baseXp = 80; break;
                default: baseXp = 160; break;
            }
            float xp = baseXp * (firstTime ? 1.5f : 1f);
            if (relic) xp += 120f;
            return (int)Math.Round(xp);
        }

        /// <summary>Vender da un poco de experiencia: 1 punto por cada 10 de ganancia.</summary>
        public static int XpForSale(int money) => Math.Max(0, money / 10);

        /// <summary>
        /// Para guardados anteriores (sin XP guardada): estima la experiencia a partir de lo ya coleccionado, asi el jugador no vuelve al nivel 1.
        /// <paramref name="countsByRarity"/> = cuantas piezas distintas tiene de cada rareza (Common..Legendary).
        /// </summary>
        public static int EstimateFromCollection(int[] countsByRarity)
        {
            if (countsByRarity == null) return 0;
            int xp = 0;
            for (int i = 0; i < countsByRarity.Length && i <= (int)Rarity.Legendary; i++) xp += Math.Max(0, countsByRarity[i]) * XpForFind((Rarity)i, true, false);
            return xp;
        }
    }
}
