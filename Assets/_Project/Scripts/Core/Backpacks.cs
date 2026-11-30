using System;
using System.Collections.Generic;

namespace HuesoOxido.Core
{
    /// <summary>Un modelo de mochila: cuanto peso aguanta, cuantas ranuras tiene, cuanto cuesta y desde que nivel se puede comprar.</summary>
    public sealed class BackpackTier
    {
        public int Index;
        public string Name, Description;
        public float CapacityKg;
        public int Slots;
        public int Cost;
        public int MinLevel;
    }

    public static class Backpacks
    {
        public static IReadOnlyList<BackpackTier> All { get; } = new[]
        {
            new BackpackTier { Index = 0, Name = "Mochila vieja", CapacityKg = 8f, Slots = 12, Cost = 0, MinLevel = 1, Description = "La que traías puesta. Alcanza para empezar." },
            new BackpackTier { Index = 1, Name = "Mochila de campo", CapacityKg = 14f, Slots = 18, Cost = 150, MinLevel = 2, Description = "Lona gruesa y correas reforzadas." },
            new BackpackTier { Index = 2, Name = "Mochila de explorador", CapacityKg = 22f, Slots = 24, Cost = 420, MinLevel = 4, Description = "Con bolsillos para separar las piezas." },
            new BackpackTier { Index = 3, Name = "Mochila de expedición", CapacityKg = 32f, Slots = 32, Cost = 1000, MinLevel = 7, Description = "Armazón de aluminio para jornadas largas." },
            new BackpackTier { Index = 4, Name = "Mochila técnica", CapacityKg = 45f, Slots = 40, Cost = 2200, MinLevel = 10, Description = "La mejor: reparte el peso y casi no se siente." },
        };

        public static BackpackTier Get(int index) => All[Math.Max(0, Math.Min(All.Count - 1, index))];
        public static int MaxTier => All.Count - 1;
    }
}
