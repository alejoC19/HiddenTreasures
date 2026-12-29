using System;
using System.Collections.Generic;

namespace HuesoOxido.Discovery
{
    public enum LeadState { Unknown = 0, Unlocked = 1, Investigating = 2, Completed = 3 }

    /// <summary>Zona de exploracion que abre una pista. Usa el mismo generador: su contexto define que puede aparecer alli.</summary>
    public sealed class LeadZone
    {
        public string Id, Name, Territory;
        public SiteKind Kind; public Era Era; public bool ArchaeologicalZone;
        public float MinDepth = 0.2f, MaxDepth = 1.4f;
        public DiscoveryContext Context(float depth) => new DiscoveryContext { TerritoryId = Territory, Kind = Kind, Era = Era, DepthMeters = depth, ArchaeologicalZone = ArchaeologicalZone };
    }

    /// <summary>Una pista: se desbloquea (inscripcion, hallazgo), se investiga durante N dias de juego y abre una zona y/o otras pistas.</summary>
    public sealed class Lead
    {
        public string Id, Title, Description;
        public int InvestigationDays = 1;
        public string RequiresLead;                 // otra pista completada
        public string RequiresZone; public int RequiresZoneFinds;   // hallazgos hechos en una zona abierta
        public string UnlocksZone;
        public string[] UnlocksLeads = new string[0];
    }

    public sealed class LeadResult { public bool Ok; public string Reason; public string Zone; public List<string> NewLeads = new List<string>(); }

    /// <summary>Grafo de pistas (dato). Las pistas conectan expediciones: lo que se encuentra aqui abre lugares nuevos alla.</summary>
    public sealed class LeadCatalog
    {
        readonly Dictionary<string, Lead> _l = new Dictionary<string, Lead>(); readonly Dictionary<string, LeadZone> _z = new Dictionary<string, LeadZone>();
        public IEnumerable<Lead> Leads => _l.Values; public IEnumerable<LeadZone> Zones => _z.Values;
        public LeadCatalog Add(Lead l) { _l[l.Id] = l; return this; }
        public LeadCatalog Add(LeadZone z) { _z[z.Id] = z; return this; }
        public bool TryGet(string id, out Lead l) { l = null; return id != null && _l.TryGetValue(id, out l); }
        public bool TryZone(string id, out LeadZone z) { z = null; return id != null && _z.TryGetValue(id, out z); }

        public static LeadCatalog Default()
        {
            var c = new LeadCatalog(); const string T = "forest_ruins";
            c.Add(new LeadZone { Id = "smithy_ruins", Name = "Ruinas de la herrería", Territory = T, Kind = SiteKind.Workshop, Era = Era.Medieval, ArchaeologicalZone = true });
            c.Add(new LeadZone { Id = "smith_cellar", Name = "Sótano del herrero", Territory = T, Kind = SiteKind.Workshop, Era = Era.Medieval, ArchaeologicalZone = true, MinDepth = 0.5f });
            c.Add(new LeadZone { Id = "valdes_camp", Name = "Campamento de la expedición Valdés", Territory = T, Kind = SiteKind.Campsite, Era = Era.TwentiethCentury });
            c.Add(new LeadZone { Id = "roman_road", Name = "Calzada antigua", Territory = T, Kind = SiteKind.Road, Era = Era.Ancient, MinDepth = 0.4f });
            c.Add(new LeadZone { Id = "roman_fort", Name = "Fortín", Territory = T, Kind = SiteKind.Village, Era = Era.Ancient, ArchaeologicalZone = true, MinDepth = 0.4f });
            c.Add(new LeadZone { Id = "ceremonial_site", Name = "Sitio ceremonial", Territory = T, Kind = SiteKind.Burial, Era = Era.Ancient, ArchaeologicalZone = true, MinDepth = 0.7f });

            c.Add(new Lead { Id = "lead_smith_av", Title = "La marca «A. V.»", Description = "La llave lleva la marca de un herrero. ¿Dónde trabajaba?", InvestigationDays = 1, UnlocksZone = "smithy_ruins", UnlocksLeads = new[] { "lead_smith_hoard" } });
            c.Add(new Lead { Id = "lead_smith_hoard", Title = "El escondite del herrero", Description = "En su taller debe haber algo más.", InvestigationDays = 2, RequiresLead = "lead_smith_av", RequiresZone = "smithy_ruins", RequiresZoneFinds = 2, UnlocksZone = "smith_cellar" });
            c.Add(new Lead { Id = "lead_valdes_camp", Title = "Página tres del diario", Description = "El diario menciona un campamento.", InvestigationDays = 1, UnlocksZone = "valdes_camp" });
            c.Add(new Lead { Id = "lead_roman_road", Title = "Una calzada olvidada", Description = "La moneda apareció donde no debía haber camino.", InvestigationDays = 1, UnlocksZone = "roman_road", UnlocksLeads = new[] { "lead_roman_fort" } });
            c.Add(new Lead { Id = "lead_roman_fort", Title = "Dónde termina la calzada", Description = "Toda calzada lleva a algún sitio.", InvestigationDays = 2, RequiresLead = "lead_roman_road", RequiresZone = "roman_road", RequiresZoneFinds = 3, UnlocksZone = "roman_fort" });
            c.Add(new Lead { Id = "lead_ceremonial_site", Title = "Glifos sin explicación", Description = "Los mismos símbolos en dos piezas distintas.", InvestigationDays = 3, UnlocksZone = "ceremonial_site" });
            return c;
        }
    }

    /// <summary>
    /// Estado de pistas y zonas del perfil. Solo avanza (Unknown -> Unlocked -> Investigating -> Completed), asi que fusionar
    /// dos libros (offline/multijugador) es el maximo por pista: conmutativo e idempotente.
    /// </summary>
    public sealed class LeadBook
    {
        readonly LeadCatalog _cat;
        readonly Dictionary<string, LeadState> _state = new Dictionary<string, LeadState>();
        readonly Dictionary<string, int> _start = new Dictionary<string, int>();
        readonly HashSet<string> _zones = new HashSet<string>();
        readonly Dictionary<string, HashSet<string>> _zoneFinds = new Dictionary<string, HashSet<string>>();
        public LeadBook(LeadCatalog cat) { _cat = cat; }
        public LeadCatalog Catalog => _cat;
        public event Action<string> ZoneOpened;
        public event Action<string> LeadUnlockedEvent;

        public LeadState StateOf(string id) => _state.TryGetValue(id ?? "", out var s) ? s : LeadState.Unknown;
        public bool ZoneOpen(string id) => _zones.Contains(id ?? "");
        public IEnumerable<string> OpenZones => _zones;

        /// <summary>Lo llama la investigacion (p. ej. ResearchLog.LeadUnlocked al leer una inscripcion). Idempotente.</summary>
        public bool Unlock(string id)
        {
            if (!_cat.TryGet(id, out _) || StateOf(id) != LeadState.Unknown) return false;
            _state[id] = LeadState.Unlocked; LeadUnlockedEvent?.Invoke(id); return true;
        }

        public int ZoneFinds(string zoneId) => _zoneFinds.TryGetValue(zoneId ?? "", out var s) ? s.Count : 0;

        /// <summary>Cuenta un hallazgo hecho en una zona (una vez por uid).</summary>
        public bool NoteZoneFind(string zoneId, string uid)
        {
            if (!ZoneOpen(zoneId) || string.IsNullOrEmpty(uid)) return false;
            if (!_zoneFinds.TryGetValue(zoneId, out var set)) _zoneFinds[zoneId] = set = new HashSet<string>();
            return set.Add(uid);
        }

        public LeadResult CanStart(string id)
        {
            if (!_cat.TryGet(id, out var l)) return new LeadResult { Reason = "Pista desconocida." };
            var st = StateOf(id);
            if (st == LeadState.Unknown) return new LeadResult { Reason = "Aún no conoces esta pista." };
            if (st >= LeadState.Investigating) return new LeadResult { Reason = "Ya está en marcha." };
            if (l.RequiresLead != null && StateOf(l.RequiresLead) != LeadState.Completed) return new LeadResult { Reason = "Antes debes resolver otra pista." };
            if (l.RequiresZone != null && ZoneFinds(l.RequiresZone) < l.RequiresZoneFinds)
                return new LeadResult { Reason = "Necesitas " + (l.RequiresZoneFinds - ZoneFinds(l.RequiresZone)) + " hallazgo(s) más en la zona." };
            return new LeadResult { Ok = true };
        }

        public LeadResult StartInvestigation(string id, int today)
        {
            var r = CanStart(id); if (!r.Ok) return r;
            _state[id] = LeadState.Investigating; _start[id] = today; return r;
        }

        /// <summary>Completa las pistas cuyo tiempo ya paso. Devuelve cuales se completaron (vacio si repites la llamada).</summary>
        public List<LeadResult> Advance(int today)
        {
            var done = new List<LeadResult>(); var ids = new List<string>();
            foreach (var kv in _state) if (kv.Value == LeadState.Investigating) ids.Add(kv.Key);
            ids.Sort(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                _cat.TryGet(id, out var l);
                if (today < _start[id] + l.InvestigationDays) continue;
                _state[id] = LeadState.Completed;
                var r = new LeadResult { Ok = true, Zone = l.UnlocksZone };
                if (l.UnlocksZone != null && _zones.Add(l.UnlocksZone)) ZoneOpened?.Invoke(l.UnlocksZone);
                foreach (var n in l.UnlocksLeads) if (Unlock(n)) r.NewLeads.Add(n);
                done.Add(r);
            }
            return done;
        }

        /// <summary>Contexto de generacion de una zona abierta (null si aun no se abrio): lo que aparece alli sale de la misma tabla y semilla.</summary>
        public bool TryZoneContext(string zoneId, float depth, out DiscoveryContext ctx)
        {
            ctx = default; if (!ZoneOpen(zoneId) || !_cat.TryZone(zoneId, out var z)) return false;
            ctx = z.Context(Math.Max(z.MinDepth, Math.Min(z.MaxDepth, depth))); return true;
        }

        public void Merge(LeadBook o)
        {
            foreach (var kv in o._state) { _state.TryGetValue(kv.Key, out var c); if (kv.Value > c) _state[kv.Key] = kv.Value; }
            foreach (var kv in o._start) { if (!_start.TryGetValue(kv.Key, out var c) || kv.Value < c) _start[kv.Key] = kv.Value; }
            foreach (var z in o._zones) _zones.Add(z);
            foreach (var kv in o._zoneFinds) { if (!_zoneFinds.TryGetValue(kv.Key, out var s)) _zoneFinds[kv.Key] = s = new HashSet<string>(); s.UnionWith(kv.Value); }
        }

        public List<(string id, int state, int start)> SnapshotLeads()
        {
            var l = new List<(string, int, int)>(); foreach (var kv in _state) l.Add((kv.Key, (int)kv.Value, _start.TryGetValue(kv.Key, out var s) ? s : 0));
            l.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1)); return l;
        }
        public List<string> SnapshotZones() { var l = new List<string>(_zones); l.Sort(StringComparer.Ordinal); return l; }
        public List<(string zone, string uid)> SnapshotZoneFinds()
        {
            var l = new List<(string, string)>(); foreach (var kv in _zoneFinds) foreach (var u in kv.Value) l.Add((kv.Key, u));
            l.Sort((a, b) => { int c = string.CompareOrdinal(a.Item1, b.Item1); return c != 0 ? c : string.CompareOrdinal(a.Item2, b.Item2); }); return l;
        }

        public void Restore(IEnumerable<(string id, int state, int start)> leads, IEnumerable<string> zones, IEnumerable<(string zone, string uid)> zoneFinds)
        {
            _state.Clear(); _start.Clear(); _zones.Clear(); _zoneFinds.Clear();
            if (leads != null) foreach (var x in leads) if (_cat.TryGet(x.id, out _) && x.state >= 1 && x.state <= 3) { _state[x.id] = (LeadState)x.state; _start[x.id] = x.start; }
            if (zones != null) foreach (var z in zones) if (_cat.TryZone(z, out _)) _zones.Add(z);
            if (zoneFinds != null) foreach (var f in zoneFinds) if (_zones.Contains(f.zone) && !string.IsNullOrEmpty(f.uid)) { if (!_zoneFinds.TryGetValue(f.zone, out var s)) _zoneFinds[f.zone] = s = new HashSet<string>(); s.Add(f.uid); }
        }
    }
}
