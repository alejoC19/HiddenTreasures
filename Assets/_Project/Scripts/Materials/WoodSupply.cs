using System;
using System.Collections.Generic;

namespace HuesoOxido.Materials
{
    /// <summary>
    /// Madera recuperable de troncos caidos (logica pura). Cada tronco tiene un id estable; se puede juntar una vez y vuelve a tener
    /// madera despues de unos dias. El rendimiento (2 o 3) sale del id: no hay azar oculto ni repeticion al recargar.
    /// </summary>
    public sealed class WoodSupply
    {
        public const int RegrowDays = 4;
        readonly Dictionary<string, int> _takenOnDay = new Dictionary<string, int>();

        public static int YieldFor(string id)
        {
            unchecked { uint h = 2166136261; foreach (char c in id ?? "") { h ^= c; h *= 16777619; } h ^= h >> 13; return 2 + (int)(h % 2u); }
        }

        public bool Available(string id, int today) => !_takenOnDay.TryGetValue(id ?? "", out var d) || today - d >= RegrowDays;

        /// <summary>Cuanta madera da ahora (0 si ya se junto hace poco).</summary>
        public int Peek(string id, int today) => Available(id, today) ? YieldFor(id) : 0;

        /// <summary>Junta la madera: la deposita en la reserva y solo marca el tronco si entro algo. Devuelve lo que entro.</summary>
        public int Gather(string id, int today, MaterialStash into, Grade grade = Grade.Normal)
        {
            if (!Available(id, today)) return 0;
            int got = into.Add("timber", grade, YieldFor(id));
            if (got > 0) _takenOnDay[id] = today;
            return got;
        }

        public List<(string id, int day)> Snapshot()
        {
            var l = new List<(string, int)>(); foreach (var kv in _takenOnDay) l.Add((kv.Key, kv.Value));
            l.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1)); return l;
        }

        public void Restore(IEnumerable<(string id, int day)> rows)
        {
            _takenOnDay.Clear();
            if (rows == null) return;
            foreach (var (id, day) in rows) if (!string.IsNullOrEmpty(id) && day >= 0) _takenOnDay[id] = day;
        }
    }
}
