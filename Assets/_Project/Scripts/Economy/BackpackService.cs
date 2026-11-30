using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Economy
{
    public enum BackpackState { Owned, Available, NeedsLevel, NeedsMoney, Later }

    public sealed class BackpackRow
    {
        public BackpackTier Tier;
        public BackpackState State;
    }

    /// <summary>
    /// Mochilas del jugador: la actual, cuales se pueden comprar y que falta para cada una (nivel y dinero). Se compran en orden, de a una.
    /// La capacidad en kilos suma, solo para guardados viejos, lo que ya habian comprado como "mochila reforzada" (esa mejora ya no se vende).
    /// Logica pura.
    /// </summary>
    public sealed class BackpackService
    {
        readonly PlayerProgress _progress;
        readonly Wallet _wallet;
        float _legacyBonusKg;

        public BackpackService(PlayerProgress progress, Wallet wallet) { _progress = progress; _wallet = wallet; }

        public event Action Changed;
        public int Tier { get; private set; }
        public BackpackTier Current => Backpacks.Get(Tier);
        public float CapacityKg => Current.CapacityKg + _legacyBonusKg;
        public int Slots => Current.Slots;
        public BackpackTier Next => Tier >= Backpacks.MaxTier ? null : Backpacks.Get(Tier + 1);

        public void SetLegacyBonus(float kg) { _legacyBonusKg = Math.Max(0f, kg); Changed?.Invoke(); }

        public void Restore(int tier) { Tier = Math.Max(0, Math.Min(Backpacks.MaxTier, tier)); Changed?.Invoke(); }

        public BackpackState StateOf(int index)
        {
            if (index <= Tier) return BackpackState.Owned;
            if (index > Tier + 1) return BackpackState.Later;
            var t = Backpacks.Get(index);
            if (_progress.Level < t.MinLevel) return BackpackState.NeedsLevel;
            if (_wallet.Money < t.Cost) return BackpackState.NeedsMoney;
            return BackpackState.Available;
        }

        public List<BackpackRow> Rows()
        {
            var rows = new List<BackpackRow>();
            foreach (var t in Backpacks.All) rows.Add(new BackpackRow { Tier = t, State = StateOf(t.Index) });
            return rows;
        }

        /// <summary>Compra la siguiente mochila si hay nivel y dinero.</summary>
        public bool BuyNext()
        {
            var next = Next;
            if (next == null || StateOf(next.Index) != BackpackState.Available) return false;
            if (!_wallet.TrySpend(next.Cost)) return false;
            Tier = next.Index;
            Changed?.Invoke();
            return true;
        }
    }
}
