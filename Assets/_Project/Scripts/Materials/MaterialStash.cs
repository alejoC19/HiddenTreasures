using System;
using System.Collections.Generic;

namespace HuesoOxido.Materials
{
    /// <summary>
    /// Reserva de materiales apilables: (material, grado) -> cantidad. Sin identidad por unidad (no llena ranuras).
    /// Topes configurables: por material (catalogo) y de peso total. Add devuelve cuanto entro de verdad; nunca pierde ni inventa unidades.
    /// </summary>
    public sealed class MaterialStash
    {
        readonly MaterialCatalog _cat;
        readonly Dictionary<string, int> _q = new Dictionary<string, int>();

        public MaterialStash(string label, MaterialCatalog catalog, float capacityKg = float.MaxValue)
        { Label = label; _cat = catalog ?? throw new ArgumentNullException(nameof(catalog)); CapacityKg = capacityKg; }

        public string Label { get; }
        public float CapacityKg { get; private set; }
        public event Action Changed;

        static string Key(string id, Grade g) => id + "|" + (int)g;

        public int Count(string id, Grade g) => _q.TryGetValue(Key(id, g), out var n) ? n : 0;
        public int Count(string id) { int t = 0; for (int g = 0; g < 3; g++) t += Count(id, (Grade)g); return t; }
        public int Total { get { int t = 0; foreach (var v in _q.Values) t += v; return t; } }

        public float TotalWeightKg
        {
            get
            {
                float w = 0f;
                foreach (var kv in _q) { var id = kv.Key.Substring(0, kv.Key.LastIndexOf('|')); if (_cat.TryGet(id, out var d)) w += d.UnitWeightKg * kv.Value; }
                return w;
            }
        }

        public void SetCapacity(float kg) { CapacityKg = Math.Max(0f, kg); Changed?.Invoke(); }

        /// <summary>Cuantas unidades mas de ese material caben (tope por material y de peso).</summary>
        public int RoomFor(string id, Grade g)
        {
            if (!_cat.TryGet(id, out var d)) return 0;
            int byStack = Math.Max(0, d.StackLimit - Count(id, g));
            if (CapacityKg >= float.MaxValue / 2 || d.UnitWeightKg <= 0f) return byStack;
            int byWeight = (int)Math.Floor((CapacityKg - TotalWeightKg + 1e-4f) / d.UnitWeightKg);
            return Math.Max(0, Math.Min(byStack, byWeight));
        }

        /// <summary>Suma hasta donde quepa; devuelve lo aceptado (0 si el material no existe).</summary>
        public int Add(string id, Grade g, int amount)
        {
            if (amount <= 0) return 0;
            int n = Math.Min(amount, RoomFor(id, g));
            if (n <= 0) return 0;
            var k = Key(id, g); _q.TryGetValue(k, out var cur); _q[k] = cur + n;
            Changed?.Invoke();
            return n;
        }

        public bool Has(string id, Grade g, int amount) => amount > 0 && Count(id, g) >= amount;

        /// <summary>Todo o nada.</summary>
        public bool TryRemove(string id, Grade g, int amount)
        {
            if (!Has(id, g, amount)) return false;
            var k = Key(id, g); int left = _q[k] - amount;
            if (left == 0) _q.Remove(k); else _q[k] = left;
            Changed?.Invoke();
            return true;
        }

        public IEnumerable<(string id, Grade grade, int amount)> Entries()
        {
            foreach (var kv in _q) { int i = kv.Key.LastIndexOf('|'); yield return (kv.Key.Substring(0, i), (Grade)int.Parse(kv.Key.Substring(i + 1)), kv.Value); }
        }

        public List<(string id, int grade, int amount)> Snapshot()
        {
            var l = new List<(string, int, int)>();
            foreach (var e in Entries()) l.Add((e.id, (int)e.grade, e.amount));
            l.Sort((a, b) => { int c = string.CompareOrdinal(a.Item1, b.Item1); return c != 0 ? c : a.Item2.CompareTo(b.Item2); });
            return l;
        }

        /// <summary>Restaura validando: ignora materiales desconocidos, grados invalidos y cantidades negativas; respeta los topes.</summary>
        public int Restore(IEnumerable<(string id, int grade, int amount)> entries)
        {
            _q.Clear(); int dropped = 0;
            if (entries != null)
                foreach (var e in entries)
                {
                    if (e.grade < 0 || e.grade > 2 || e.amount <= 0 || !_cat.Has(e.id)) { dropped++; continue; }
                    int ok = Math.Min(e.amount, _cat.TryGet(e.id, out var d) ? d.StackLimit - Count(e.id, (Grade)e.grade) : 0);
                    if (ok <= 0) { dropped++; continue; }
                    var k = Key(e.id, (Grade)e.grade); _q.TryGetValue(k, out var cur); _q[k] = cur + ok;
                    if (ok < e.amount) dropped++;
                }
            Changed?.Invoke();
            return dropped;
        }
    }
}
