using System.Collections.Generic;

namespace HuesoOxido.Discovery
{
    /// <summary>
    /// Que trozos se recuperaron de cada pieza que estaba rota (por uid). Una pieza incompleta se restaura menos y vale menos.
    /// Las piezas sin registro se consideran completas. Logica pura.
    /// </summary>
    public sealed class FragmentLedger
    {
        public const int MaxFragments = 12;
        readonly Dictionary<string, FragmentSet> _s = new Dictionary<string, FragmentSet>();

        /// <summary>Anota los trozos hallados (found[i] = el trozo i salio). Si no hay ninguno, no se registra.</summary>
        public void Record(string uid, bool[] found)
        {
            if (string.IsNullOrEmpty(uid) || found == null || found.Length < 2 || found.Length > MaxFragments) return;
            var set = new FragmentSet(found.Length); for (int i = 0; i < found.Length; i++) if (found[i]) set.Add(i);
            if (set.Found > 0) _s[uid] = set;
        }

        public FragmentSet Get(string uid) => uid != null && _s.TryGetValue(uid, out var f) ? f : null;
        public bool IsIncomplete(string uid) { var f = Get(uid); return f != null && !f.Complete; }
        /// <summary>Estado maximo al que puede llegar la pieza (1 si esta completa o no tiene registro).</summary>
        public float CapFor(string uid) { var f = Get(uid); return f == null ? 1f : f.MaxRestoredCondition; }
        /// <summary>Multiplicador de valor por integridad (1 completa, 0.4 con casi nada).</summary>
        public float IntegrityFor(string uid) { var f = Get(uid); return f == null ? 1f : 0.4f + 0.6f * f.Completeness; }

        public List<(string uid, string mask)> Snapshot()
        {
            var l = new List<(string, string)>();
            foreach (var kv in _s) { var b = kv.Value.Snapshot(); var sb = new System.Text.StringBuilder(); foreach (var x in b) sb.Append(x ? '1' : '0'); l.Add((kv.Key, sb.ToString())); }
            l.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1)); return l;
        }

        public void Restore(IEnumerable<(string uid, string mask)> rows)
        {
            _s.Clear(); if (rows == null) return;
            foreach (var r in rows)
            {
                if (string.IsNullOrEmpty(r.uid) || r.mask == null || r.mask.Length < 2 || r.mask.Length > MaxFragments) continue;
                var b = new bool[r.mask.Length]; bool bad = false;
                for (int i = 0; i < b.Length; i++) { char c = r.mask[i]; if (c != '0' && c != '1') { bad = true; break; } b[i] = c == '1'; }
                if (!bad) Record(r.uid, b);
            }
        }

        /// <summary>Cuantos trozos salen al excavar: el primero siempre; cada otro se pierde con probabilidad <paramref name="loseChance"/> (riesgo de la tecnica). Determinista segun la tirada.</summary>
        public static bool[] RollFound(int total, float loseChance, System.Func<double> next)
        {
            total = System.Math.Max(1, System.Math.Min(MaxFragments, total));
            var f = new bool[total]; f[0] = true;
            float p = System.Math.Max(0f, System.Math.Min(0.9f, loseChance));
            for (int i = 1; i < total; i++) f[i] = next() >= p;
            return f;
        }
    }
}
