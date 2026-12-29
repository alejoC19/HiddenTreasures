using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Discovery
{
    /// <summary>Camino de una pieza: hallada -> limpiada -> identificada -> investigada -> restaurada. Solo avanza; repetir un paso no cambia nada.</summary>
    public enum ResearchStage { Found = 0, Cleaned = 1, Identified = 2, Researched = 3, Restored = 4 }

    /// <summary>Datos historicos de una pieza (dato, no codigo). El valor historico NO es el de mercado: puede ser alto en algo que no se vende.</summary>
    public sealed class HistoricalProfile
    {
        public string ItemId;
        /// <summary>0..100: importancia para la investigacion/coleccion.</summary>
        public int HistoricalValue;
        public string Inscription;      // texto que se lee al limpiar (null = no tiene)
        public string LeadId;           // pista que desbloquea al leerlo/investigarlo (D7)
        public string CollectionSet;    // coleccion a la que pertenece (null = ninguna)
    }

    public sealed class HistoricalCatalog
    {
        readonly Dictionary<string, HistoricalProfile> _p = new Dictionary<string, HistoricalProfile>();
        public HistoricalCatalog Add(HistoricalProfile p) { _p[p.ItemId] = p; return this; }
        public bool TryGet(string id, out HistoricalProfile p) { p = null; return id != null && _p.TryGetValue(id, out p); }
        public IEnumerable<HistoricalProfile> All => _p.Values;

        public static HistoricalCatalog Default()
        {
            var c = new HistoricalCatalog();
            HistoricalProfile H(string id, int v, string set = null, string insc = null, string lead = null) => new HistoricalProfile { ItemId = id, HistoricalValue = v, CollectionSet = set, Inscription = insc, LeadId = lead };
            // Basura y comunes: casi sin valor historico, pero sirven para fechar el lugar
            c.Add(H("junk_tin_can", 2, "modern_litter")); c.Add(H("junk_bottle_cap", 3, "modern_litter")); c.Add(H("junk_shell_casing", 6, "modern_litter"));
            c.Add(H("iron_nail", 8, "forged_iron")); c.Add(H("pottery_shard", 22, "ceramics"));
            c.Add(H("medieval_key", 35, "forged_iron", "Marca de herrero: «A. V.»", "lead_smith_av"));
            c.Add(H("expedition_journal", 55, null, "Diario de la expedición Valdés, página 3", "lead_valdes_camp"));
            c.Add(H("roman_denarius", 45, "coins", "Leyenda ilegible: «…IVS CAESAR…»", "lead_roman_road"));
            c.Add(H("bronze_fibula", 50, "bronze_age")); c.Add(H("bronze_axe", 60, "bronze_age"));
            c.Add(H("flint_arrowhead", 40, "stone_tools")); c.Add(H("ammonite", 25, "fossils")); c.Add(H("shark_tooth", 20, "fossils")); c.Add(H("trilobite_slab", 38, "fossils"));
            c.Add(H("relic_ceramic_vessel", 80, "ceramics", "Glifos en el borde", "lead_ceremonial_site"));
            c.Add(H("relic_jade_pendant", 85, null, "Símbolo tallado en el reverso", "lead_ceremonial_site"));
            c.Add(H("golden_torc", 92, "bronze_age")); c.Add(H("relic_gold_tunjo", 95, null));
            return c;
        }
    }

    /// <summary>Estado de investigacion de una pieza concreta (por uid).</summary>
    public sealed class ResearchRecord
    {
        public string Uid, ItemId;
        public ResearchStage Stage;
        public bool InscriptionRead, Compared;
        public float RestoredCondition = -1f;
    }

    public enum ResearchResult { Done, AlreadyDone, NotReady, Unknown }

    /// <summary>Registro de investigacion. Cada paso exige el anterior y es idempotente; nada se pierde ni se repite.</summary>
    public sealed class ResearchLog
    {
        readonly Dictionary<string, ResearchRecord> _r = new Dictionary<string, ResearchRecord>();
        readonly HistoricalCatalog _cat;
        public ResearchLog(HistoricalCatalog cat) { _cat = cat; }
        public event Action<string> LeadUnlocked;

        public ResearchRecord Get(string uid) => uid != null && _r.TryGetValue(uid, out var r) ? r : null;
        public ResearchStage StageOf(string uid) => Get(uid)?.Stage ?? ResearchStage.Found;

        ResearchRecord Ensure(ItemInstance item)
        {
            if (!_r.TryGetValue(item.Uid, out var r)) { r = new ResearchRecord { Uid = item.Uid, ItemId = item.DefinitionId }; _r[item.Uid] = r; }
            return r;
        }

        public ResearchResult MarkCleaned(ItemInstance item, float cleanFraction)
        {
            var r = Ensure(item);
            if (r.Stage >= ResearchStage.Cleaned) return ResearchResult.AlreadyDone;
            if (cleanFraction < 0.6f) return ResearchResult.NotReady;
            r.Stage = ResearchStage.Cleaned; return ResearchResult.Done;
        }

        public ResearchResult MarkIdentified(ItemInstance item)
        {
            var r = Ensure(item);
            if (r.Stage >= ResearchStage.Identified) return ResearchResult.AlreadyDone;
            if (r.Stage < ResearchStage.Cleaned) return ResearchResult.NotReady;
            r.Stage = ResearchStage.Identified; return ResearchResult.Done;
        }

        /// <summary>Leer la inscripcion exige haber limpiado y que la pieza tenga una. Desbloquea una pista (una sola vez).</summary>
        public ResearchResult ReadInscription(ItemInstance item, out string text)
        {
            text = null; var r = Ensure(item);
            if (!_cat.TryGet(item.DefinitionId, out var h) || h.Inscription == null) return ResearchResult.Unknown;
            if (r.Stage < ResearchStage.Cleaned) return ResearchResult.NotReady;
            text = h.Inscription;
            if (r.InscriptionRead) return ResearchResult.AlreadyDone;
            r.InscriptionRead = true;
            if (h.LeadId != null) LeadUnlocked?.Invoke(h.LeadId);
            return ResearchResult.Done;
        }

        /// <summary>Comparar con piezas ya documentadas del mismo conjunto mejora la certeza (alimenta Appraisal.From como referenceBonus).</summary>
        public static float ReferenceBonus(int documentedInSameSet) => Math.Min(0.25f, 0.06f * Math.Max(0, documentedInSameSet));

        public ResearchResult Compare(ItemInstance item, int documentedInSameSet)
        {
            var r = Ensure(item);
            if (r.Stage < ResearchStage.Identified) return ResearchResult.NotReady;
            if (r.Compared) return ResearchResult.AlreadyDone;
            if (documentedInSameSet < 1) return ResearchResult.NotReady;       // sin referencias no hay con que comparar
            r.Compared = true; return ResearchResult.Done;
        }

        /// <summary>Investigar exige estar identificada; las inscripciones leidas o la comparacion lo permiten.</summary>
        public ResearchResult Research(ItemInstance item)
        {
            var r = Ensure(item);
            if (r.Stage >= ResearchStage.Researched) return ResearchResult.AlreadyDone;
            if (r.Stage < ResearchStage.Identified) return ResearchResult.NotReady;
            if (!r.InscriptionRead && !r.Compared && _cat.TryGet(item.DefinitionId, out var h) && h.HistoricalValue >= 30) return ResearchResult.NotReady;
            r.Stage = ResearchStage.Researched; return ResearchResult.Done;
        }

        /// <summary>Restaurar: el estado final nunca supera lo que permiten los fragmentos hallados.</summary>
        public ResearchResult Restore(ItemInstance item, FragmentSet fragments, float skill)
        {
            var r = Ensure(item);
            if (r.Stage >= ResearchStage.Restored) return ResearchResult.AlreadyDone;
            if (r.Stage < ResearchStage.Identified) return ResearchResult.NotReady;
            float cap = fragments?.MaxRestoredCondition ?? 1f;
            float target = Math.Min(cap, Math.Max(item.Condition, 0.5f + 0.5f * Math.Max(0f, Math.Min(1f, skill))));
            item.Condition = Math.Max(item.Condition, Math.Min(1f, target));
            r.RestoredCondition = item.Condition; r.Stage = ResearchStage.Restored; return ResearchResult.Done;
        }

        /// <summary>Valor historico 0..100: base x etapa x autenticidad x integridad. No tiene nada que ver con el precio de venta.</summary>
        public float HistoricalValue(ItemInstance item, bool authentic, FragmentSet fragments = null)
        {
            if (!_cat.TryGet(item.DefinitionId, out var h)) return 0f;
            if (!authentic) return 0f;
            float stageMul = 0.35f + 0.65f * ((int)StageOf(item.Uid) / 4f);
            float integrity = fragments == null ? 1f : 0.4f + 0.6f * fragments.Completeness;
            return h.HistoricalValue * stageMul * integrity;
        }

        public List<(string uid, string itemId, int stage, bool inscription, bool compared, float restored)> Snapshot()
        {
            var l = new List<(string, string, int, bool, bool, float)>();
            foreach (var r in _r.Values) l.Add((r.Uid, r.ItemId, (int)r.Stage, r.InscriptionRead, r.Compared, r.RestoredCondition));
            l.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1)); return l;
        }

        public void Restore(IEnumerable<(string uid, string itemId, int stage, bool inscription, bool compared, float restored)> rows)
        {
            _r.Clear(); if (rows == null) return;
            foreach (var x in rows)
            {
                if (string.IsNullOrEmpty(x.uid) || x.stage < 0 || x.stage > 4) continue;
                _r[x.uid] = new ResearchRecord { Uid = x.uid, ItemId = x.itemId, Stage = (ResearchStage)x.stage, InscriptionRead = x.inscription, Compared = x.compared, RestoredCondition = x.restored };
            }
        }
    }
}
