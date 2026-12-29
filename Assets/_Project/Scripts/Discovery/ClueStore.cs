using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Discovery
{
    /// <summary>Pistas halladas al limpiar cada pieza, para que sigan ahi despues de cerrar la pantalla o guardar. Una pista por tipo; logica pura.</summary>
    public sealed class ClueStore
    {
        public const int MaxPerItem = 8, MaxText = 240;
        readonly Dictionary<string, Dictionary<ClueKind, Clue>> _c = new Dictionary<string, Dictionary<ClueKind, Clue>>();

        public void Set(string uid, IEnumerable<Clue> clues)
        {
            if (string.IsNullOrEmpty(uid) || clues == null) return;
            if (!_c.TryGetValue(uid, out var d)) _c[uid] = d = new Dictionary<ClueKind, Clue>();
            foreach (var c in clues) if (c != null && !string.IsNullOrEmpty(c.Text)) d[c.Kind] = c;   // volver a limpiar nunca pierde pistas
        }

        public List<Clue> Get(string uid)
        {
            var l = new List<Clue>();
            if (uid != null && _c.TryGetValue(uid, out var d)) { var keys = new List<ClueKind>(d.Keys); keys.Sort(); foreach (var k in keys) l.Add(d[k]); }
            return l;
        }

        public List<(string uid, int kind, int tone, string text)> Snapshot()
        {
            var rows = new List<(string, int, int, string)>(); var uids = new List<string>(_c.Keys); uids.Sort(System.StringComparer.Ordinal);
            foreach (var u in uids) foreach (var c in Get(u)) rows.Add((u, (int)c.Kind, (int)c.Tone, c.Text));
            return rows;
        }

        public void Restore(IEnumerable<(string uid, int kind, int tone, string text)> rows)
        {
            _c.Clear(); if (rows == null) return;
            foreach (var r in rows)
            {
                if (string.IsNullOrEmpty(r.uid) || string.IsNullOrEmpty(r.text)) continue;
                if (!System.Enum.IsDefined(typeof(ClueKind), r.kind) || !System.Enum.IsDefined(typeof(ClueTone), r.tone)) continue;
                if (_c.TryGetValue(r.uid, out var d) && d.Count >= MaxPerItem) continue;
                string t = r.text.Length > MaxText ? r.text.Substring(0, MaxText) : r.text;
                Set(r.uid, new[] { new Clue { Kind = (ClueKind)r.kind, Tone = (ClueTone)r.tone, Text = t } });
            }
        }
    }
}
