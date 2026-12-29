using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Discovery
{
    /// <summary>Un hallazgo registrado (por uid): de donde sale. Es la unidad del codice.</summary>
    public sealed class CodexFind
    {
        public string Uid, ItemId, Territory, SiteId, Finder;
        public int Day;
        public float Depth;
        public DiscoveryTier Tier;
    }

    public sealed class CodexSetProgress { public string Set; public int Found, Total; public bool Complete => Total > 0 && Found >= Total; }

    /// <summary>
    /// Codice de expedicion: registro persistente de lo descubierto, con procedencia, estado de investigacion y colecciones.
    /// Funciona sin conexion. Se construye como UNION de hallazgos por uid + maximos, asi que fusionar dos codices
    /// (multijugador, o lo jugado sin conexion) es conmutativo, asociativo e idempotente: no hay conflictos ni duplicados.
    /// </summary>
    public sealed class Codex
    {
        readonly Dictionary<string, CodexFind> _finds = new Dictionary<string, CodexFind>();
        readonly Dictionary<string, int> _stage = new Dictionary<string, int>();     // itemId -> mejor etapa (ResearchStage) alcanzada
        readonly HistoricalCatalog _cat;
        public Codex(HistoricalCatalog cat) { _cat = cat; }
        public event Action Changed;

        public int TotalFinds => _finds.Count;
        public int DistinctItems { get { var s = new HashSet<string>(); foreach (var f in _finds.Values) s.Add(f.ItemId); return s.Count; } }
        public IEnumerable<CodexFind> Finds => _finds.Values;

        /// <summary>Registra un hallazgo. Idempotente por uid: repetirlo (reintento, red) no cuenta dos veces.</summary>
        public bool Register(CodexFind f)
        {
            if (f == null || string.IsNullOrEmpty(f.Uid) || string.IsNullOrEmpty(f.ItemId)) return false;
            if (_finds.ContainsKey(f.Uid)) return false;
            _finds[f.Uid] = f; Changed?.Invoke(); return true;
        }

        public int TimesFound(string itemId) { int n = 0; foreach (var f in _finds.Values) if (f.ItemId == itemId) n++; return n; }
        public bool Has(string itemId) => TimesFound(itemId) > 0;

        /// <summary>Primer hallazgo de esa pieza (procedencia): el mas antiguo; a igual dia, el de menor uid (determinista).</summary>
        public CodexFind FirstFind(string itemId)
        {
            CodexFind best = null;
            foreach (var f in _finds.Values)
            {
                if (f.ItemId != itemId) continue;
                if (best == null || f.Day < best.Day || (f.Day == best.Day && string.CompareOrdinal(f.Uid, best.Uid) < 0)) best = f;
            }
            return best;
        }

        public void NoteStage(string itemId, ResearchStage stage)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            _stage.TryGetValue(itemId, out var cur);
            if ((int)stage > cur) { _stage[itemId] = (int)stage; Changed?.Invoke(); }
        }
        public ResearchStage BestStage(string itemId) => _stage.TryGetValue(itemId, out var s) ? (ResearchStage)s : ResearchStage.Found;
        public bool Identified(string itemId) => BestStage(itemId) >= ResearchStage.Identified;
        public bool Restored(string itemId) => BestStage(itemId) >= ResearchStage.Restored;

        /// <summary>Descubrimientos especiales: Excepcional o Legendario.</summary>
        public List<CodexFind> SpecialDiscoveries()
        {
            var l = new List<CodexFind>();
            foreach (var f in _finds.Values) if (f.Tier >= DiscoveryTier.Exceptional) l.Add(f);
            l.Sort((a, b) => a.Day != b.Day ? a.Day.CompareTo(b.Day) : string.CompareOrdinal(a.Uid, b.Uid));
            return l;
        }

        /// <summary>La historia de la pieza solo se muestra una vez identificada; antes, "???" (no se regala informacion).</summary>
        public string StoryFor(string itemId)
        {
            if (!Has(itemId) || !Identified(itemId)) return "???";
            var p = FindProfiles.Get(itemId);
            return p != null ? p.Story : "";
        }

        public List<CodexSetProgress> Sets()
        {
            var total = new Dictionary<string, int>(); var found = new Dictionary<string, int>();
            foreach (var p in _cat.All) if (p.CollectionSet != null) { total.TryGetValue(p.CollectionSet, out var t); total[p.CollectionSet] = t + 1; if (Has(p.ItemId)) { found.TryGetValue(p.CollectionSet, out var f); found[p.CollectionSet] = f + 1; } }
            var l = new List<CodexSetProgress>();
            foreach (var kv in total) { found.TryGetValue(kv.Key, out var f); l.Add(new CodexSetProgress { Set = kv.Key, Found = f, Total = kv.Value }); }
            l.Sort((a, b) => string.CompareOrdinal(a.Set, b.Set)); return l;
        }

        /// <summary>Piezas ya documentadas del mismo conjunto: lo que usa la comparacion historica (ResearchLog.Compare).</summary>
        public int DocumentedInSameSet(string itemId)
        {
            if (!_cat.TryGet(itemId, out var h) || h.CollectionSet == null) return 0;
            int n = 0; foreach (var p in _cat.All) if (p.ItemId != itemId && p.CollectionSet == h.CollectionSet && Has(p.ItemId)) n++;
            return n;
        }

        /// <summary>Fusion conmutativa/idempotente: union de hallazgos y maximo de etapas.</summary>
        public void Merge(Codex other)
        {
            if (other == null) return;
            foreach (var f in other._finds.Values) if (!_finds.ContainsKey(f.Uid)) _finds[f.Uid] = f;
            foreach (var kv in other._stage) { _stage.TryGetValue(kv.Key, out var c); if (kv.Value > c) _stage[kv.Key] = kv.Value; }
            Changed?.Invoke();
        }

        public List<CodexFind> SnapshotFinds()
        {
            var l = new List<CodexFind>(_finds.Values); l.Sort((a, b) => string.CompareOrdinal(a.Uid, b.Uid)); return l;
        }
        public List<(string itemId, int stage)> SnapshotStages()
        {
            var l = new List<(string, int)>(); foreach (var kv in _stage) l.Add((kv.Key, kv.Value)); l.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1)); return l;
        }

        public void Restore(IEnumerable<CodexFind> finds, IEnumerable<(string itemId, int stage)> stages)
        {
            _finds.Clear(); _stage.Clear();
            if (finds != null) foreach (var f in finds) { if (f != null && !string.IsNullOrEmpty(f.Uid) && !string.IsNullOrEmpty(f.ItemId) && !_finds.ContainsKey(f.Uid)) _finds[f.Uid] = f; }
            if (stages != null) foreach (var s in stages) if (!string.IsNullOrEmpty(s.itemId) && s.stage >= 0 && s.stage <= 4) _stage[s.itemId] = s.stage;
            Changed?.Invoke();
        }
    }
}
