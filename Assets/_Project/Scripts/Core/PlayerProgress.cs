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

        public int Xp { get; private set; }
        public int Level => LevelFor(Xp);
        public event Action<int> LevelUp;          // nivel alcanzado
        public event Action Changed;

        public static int XpForLevel(int level) => Thresholds[Math.Max(1, Math.Min(MaxLevel, level)) - 1];

        public static int LevelFor(int xp)
        {
            int lvl = 1;
            for (int i = 1; i < Thresholds.Length; i++) if (xp >= Thresholds[i]) lvl = i + 1;
            return lvl;
        }

        /// <summary>Avance dentro del nivel actual: 0..1 (1 en el nivel maximo).</summary>
        public float Progress01
        {
            get
            {
                int lvl = Level;
                if (lvl >= MaxLevel) return 1f;
                int a = XpForLevel(lvl), b = XpForLevel(lvl + 1);
                return Math.Max(0f, Math.Min(1f, (Xp - a) / (float)(b - a)));
            }
        }

        public int XpToNext => Level >= MaxLevel ? 0 : XpForLevel(Level + 1) - Xp;

        /// <summary>Suma experiencia. Devuelve cuantos niveles se subieron (0 si ninguno).</summary>
        public int Add(int xp)
        {
            if (xp <= 0) return 0;
            int before = Level;
            Xp = (int)Math.Min((long)Xp + xp, int.MaxValue / 2);
            int after = Level;
            for (int l = before + 1; l <= after; l++) LevelUp?.Invoke(l);
            Changed?.Invoke();
            return after - before;
        }

        /// <summary>Carga el valor guardado (sin avisar de subidas de nivel).</summary>
        public void Restore(int xp) { Xp = Math.Max(0, xp); Changed?.Invoke(); }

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
