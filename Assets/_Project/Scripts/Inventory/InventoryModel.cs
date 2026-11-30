using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Inventory
{
    /// <summary>Contenedor con limite de peso (mochila o baul). Logica pura, sin MonoBehaviour.</summary>
    public sealed class InventoryModel
    {
        readonly List<ItemInstance> _items = new List<ItemInstance>();
        readonly IItemLookup _lookup;

        public InventoryModel(string label, float capacityKg, IItemLookup lookup)
        {
            Label = label;
            CapacityKg = capacityKg;
            _lookup = lookup ?? throw new ArgumentNullException(nameof(lookup));
        }

        public string Label { get; }
        public float CapacityKg { get; private set; }
        public IReadOnlyList<ItemInstance> Items => _items;
        public event Action Changed;

        public float TotalWeight
        {
            get
            {
                float w = 0f;
                for (int i = 0; i < _items.Count; i++) w += WeightOf(_items[i]);
                return w;
            }
        }

        /// <summary>Cantidad maxima de objetos distintos (ranuras). Por defecto sin limite (el baul del vehiculo).</summary>
        public int MaxSlots { get; private set; } = int.MaxValue;
        public int FreeSlots => MaxSlots == int.MaxValue ? int.MaxValue : Math.Max(0, MaxSlots - _items.Count);

        public void SetMaxSlots(int slots)
        {
            slots = Math.Max(1, slots);
            if (slots == MaxSlots) return;
            MaxSlots = slots;
            Changed?.Invoke();
        }

        /// <summary>Pone un objeto en otra posicion de la lista (la cuadricula muestra los objetos en ese orden). Pasarse del final lo manda al final.</summary>
        public bool MoveToIndex(string uid, int index)
        {
            int from = IndexOf(uid);
            if (from < 0) return false;
            var it = _items[from];
            _items.RemoveAt(from);
            _items.Insert(Math.Max(0, Math.Min(_items.Count, index)), it);
            Changed?.Invoke();
            return true;
        }

        public bool Swap(string uidA, string uidB)
        {
            int a = IndexOf(uidA), b = IndexOf(uidB);
            if (a < 0 || b < 0) return false;
            var t = _items[a]; _items[a] = _items[b]; _items[b] = t;
            Changed?.Invoke();
            return true;
        }

        int IndexOf(string uid)
        {
            for (int i = 0; i < _items.Count; i++) if (_items[i].Uid == uid) return i;
            return -1;
        }

        public float FreeWeight => Math.Max(0f, CapacityKg - TotalWeight);
        public float LoadFraction => CapacityKg <= 0f ? 1f : Math.Min(1f, TotalWeight / CapacityKg);

        public float WeightOf(ItemInstance item)
            => _lookup.TryGet(item.DefinitionId, out var info) ? info.WeightKg : 0f;

        public bool CanAdd(ItemInstance item) => item != null && _items.Count < MaxSlots && TotalWeight + WeightOf(item) <= CapacityKg + 1e-4f;

        public bool TryAdd(ItemInstance item)
        {
            if (!CanAdd(item) || Contains(item.Uid)) return false;
            _items.Add(item);
            Changed?.Invoke();
            return true;
        }

        public bool Contains(string uid) => Find(uid) != null;

        public ItemInstance Find(string uid)
        {
            for (int i = 0; i < _items.Count; i++) if (_items[i].Uid == uid) return _items[i];
            return null;
        }

        public bool Remove(string uid, out ItemInstance removed)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Uid != uid) continue;
                removed = _items[i];
                _items.RemoveAt(i);
                Changed?.Invoke();
                return true;
            }
            removed = null;
            return false;
        }

        /// <summary>Cambia el limite. Puede quedar por debajo del peso actual (no se podra agregar mas).</summary>
        public void SetCapacity(float kg)
        {
            if (Math.Abs(kg - CapacityKg) < 1e-5f) return;
            CapacityKg = Math.Max(0f, kg);
            Changed?.Invoke();
        }

        /// <summary>Mueve todo lo que entre en 'target'. Devuelve cuantos objetos se movieron.</summary>
        public int TransferAllTo(InventoryModel target)
        {
            int moved = 0;
            var snapshot = new List<ItemInstance>(_items);
            foreach (var it in snapshot)
            {
                if (!target.CanAdd(it)) continue;
                _items.Remove(it);
                target._items.Add(it);
                moved++;
            }
            if (moved > 0) { Changed?.Invoke(); target.Changed?.Invoke(); }
            return moved;
        }

        public bool TransferTo(InventoryModel target, string uid)
        {
            var it = Find(uid);
            if (it == null || !target.CanAdd(it)) return false;
            _items.Remove(it);
            target._items.Add(it);
            Changed?.Invoke();
            target.Changed?.Invoke();
            return true;
        }

        /// <summary>Quita 'fraction' (0..1) de los objetos al azar. Devuelve los removidos.</summary>
        public List<ItemInstance> RemoveRandomFraction(float fraction, Random rng)
        {
            int n = (int)Math.Ceiling(_items.Count * Math.Max(0f, Math.Min(1f, fraction)));
            var removed = new List<ItemInstance>();
            for (int i = 0; i < n && _items.Count > 0; i++)
            {
                int idx = rng.Next(_items.Count);
                removed.Add(_items[idx]);
                _items.RemoveAt(idx);
            }
            if (removed.Count > 0) Changed?.Invoke();
            return removed;
        }

        public void ReplaceAll(IEnumerable<ItemInstance> items)
        {
            _items.Clear();
            if (items != null) _items.AddRange(items);
            Changed?.Invoke();
        }
    }
}
