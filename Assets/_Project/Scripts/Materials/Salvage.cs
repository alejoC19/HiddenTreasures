using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Materials
{
    public enum SalvageMethod { ByHand = 0, WithTools = 1, Workshop = 2 }

    /// <summary>De que esta hecho un objeto (en unidades base). Si un objeto no tiene perfil, NO es reciclable.</summary>
    public sealed class SalvageProfile
    {
        public string ItemId;
        public readonly List<(string material, int units)> Composition = new List<(string, int)>();
        /// <summary>Piezas con valor historico/de coleccion: el asesor avisa antes de desarmarlas.</summary>
        public bool HistoricalInterest;
        public SalvageProfile Part(string material, int units) { Composition.Add((material, units)); return this; }
    }

    public sealed class SalvageLibrary
    {
        readonly Dictionary<string, SalvageProfile> _p = new Dictionary<string, SalvageProfile>();
        public SalvageLibrary Add(SalvageProfile p) { _p[p.ItemId] = p; return this; }
        public bool TryGet(string itemId, out SalvageProfile p) { p = null; return itemId != null && _p.TryGetValue(itemId, out p); }
        public IEnumerable<SalvageProfile> All => _p.Values;

        /// <summary>Composicion de la chatarra comun (ids de JunkItems). Solo lo que de verdad aporta algo; lo demas no es reciclable.</summary>
        public static SalvageLibrary Default(MaterialCatalog cat)
        {
            var l = new SalvageLibrary();
            SalvageProfile P(string id, bool hist = false) => new SalvageProfile { ItemId = id, HistoricalInterest = hist };
            l.Add(P("junk_tin_can").Part("steel", 2).Part("sheet_metal", 2));
            l.Add(P("junk_barbed_wire").Part("wire", 3).Part("steel", 1));
            l.Add(P("junk_bolt").Part("screws", 2).Part("iron", 1));
            l.Add(P("junk_shell_casing").Part("brass", 2));
            l.Add(P("junk_foil").Part("aluminum", 1));
            l.Add(P("junk_bottle_cap").Part("steel", 1));
            // junk_fish_hook, junk_pull_tab: sin perfil (no vale la pena desarmarlos)
            // Piezas del catalogo: lo historico se desaconseja desarmar
            l.Add(P("iron_nail").Part("nails", 3).Part("iron", 1));
            l.Add(P("medieval_key", true).Part("iron", 2));
            l.Add(P("bronze_axe", true).Part("bronze", 4));
            l.Add(P("bronze_fibula", true).Part("bronze", 1));
            return l;
        }
    }

    /// <summary>Calculo de rendimiento: composicion x estado x metodo. Determinista (el redondeo sale del uid, sin azar oculto).</summary>
    public static class SalvageRules
    {
        public static float MethodYield(SalvageMethod m) => m == SalvageMethod.ByHand ? 0.45f : m == SalvageMethod.WithTools ? 0.75f : 0.95f;
        public static Grade MethodGrade(SalvageMethod m, float condition)
        {
            // El grado maximo lo marca el metodo; un objeto muy deteriorado baja un escalon.
            int g = m == SalvageMethod.ByHand ? 0 : m == SalvageMethod.WithTools ? 1 : 2;
            if (condition < 0.30f) g--;
            return (Grade)Math.Max(0, g);
        }
        /// <summary>Estado 0..1 -> multiplicador 0.25..1.</summary>
        public static float ConditionFactor(float condition) => 0.25f + 0.75f * Math.Max(0f, Math.Min(1f, condition));

        static int StableByte(string uid, int salt)
        {
            unchecked { uint h = 2166136261u ^ (uint)salt; foreach (char c in uid ?? "") { h ^= c; h *= 16777619u; } h ^= h >> 15; h *= 0x2c1b3c6d; h ^= h >> 12; return (int)(h & 0x7fffffff); }
        }

        public static List<(string material, Grade grade, int amount)> Preview(SalvageProfile p, ItemInstance item, SalvageMethod m)
        {
            var r = new List<(string, Grade, int)>();
            if (p == null || item == null) return r;
            float f = MethodYield(m) * ConditionFactor(item.Condition);
            var g = MethodGrade(m, item.Condition);
            int salt = 0;
            foreach (var (mat, units) in p.Composition)
            {
                float exact = units * f;
                int n = (int)Math.Floor(exact);
                float frac = exact - n;
                // el decimal sobrante se resuelve de forma estable por uid (mismo objeto = mismo resultado)
                if (frac > 1e-4f && (StableByte(item.Uid, salt) % 1000) / 1000f < frac) n++;
                salt++;
                if (n > 0) r.Add((mat, g, n));
            }
            return r;
        }
    }

    public enum SalvageOutcome { Done, AlreadyDone, NotFound, NotSalvageable, NoRoom }

    public sealed class SalvageResult
    {
        public SalvageOutcome Outcome;
        public readonly List<(string material, Grade grade, int amount)> Gained = new List<(string, Grade, int)>();
        public int Lost;            // unidades que no cupieron (se pierden al desarmar, avisando)
    }

    /// <summary>Memoria de operaciones ya procesadas: repetir una (doble clic, reintento de red) devuelve lo mismo sin repetir efectos.</summary>
    public sealed class OperationLedger
    {
        readonly Dictionary<string, object> _done = new Dictionary<string, object>();
        public bool TryGet<T>(string opId, out T result) where T : class
        { result = null; if (opId != null && _done.TryGetValue(opId, out var o)) { result = o as T; return result != null; } return false; }
        public void Record(string opId, object result) { if (opId != null) _done[opId] = result; }
        public int Count => _done.Count;
        public bool Contains(string opId) => opId != null && _done.ContainsKey(opId);
    }

    /// <summary>Desarma un objeto de un contenedor y entrega los materiales. Atomico e idempotente por operationId.</summary>
    public sealed class SalvageService
    {
        readonly SalvageLibrary _lib; readonly OperationLedger _ledger;
        public SalvageService(SalvageLibrary lib, OperationLedger ledger) { _lib = lib; _ledger = ledger ?? new OperationLedger(); }

        public SalvageResult Salvage(string opId, Inventory.InventoryModel source, string uid, SalvageMethod method, MaterialStash target)
        {
            if (_ledger.TryGet<SalvageResult>(opId, out var prev)) return new SalvageResult { Outcome = SalvageOutcome.AlreadyDone };
            var item = source.Find(uid);
            if (item == null) return new SalvageResult { Outcome = SalvageOutcome.NotFound };
            if (!_lib.TryGet(item.DefinitionId, out var profile)) return new SalvageResult { Outcome = SalvageOutcome.NotSalvageable };

            var res = new SalvageResult { Outcome = SalvageOutcome.Done };
            var plan = SalvageRules.Preview(profile, item, method);
            // Si no cabe NADA, no se desarma (el objeto se conserva). Si cabe parte, se avisa de lo perdido.
            int fit = 0, total = 0;
            foreach (var (mat, g, n) in plan) { total += n; fit += Math.Min(n, target.RoomFor(mat, g)); }
            if (total > 0 && fit == 0) return new SalvageResult { Outcome = SalvageOutcome.NoRoom };
            if (!source.Remove(uid, out _)) return new SalvageResult { Outcome = SalvageOutcome.NotFound };
            foreach (var (mat, g, n) in plan)
            {
                int ok = target.Add(mat, g, n);
                if (ok > 0) res.Gained.Add((mat, g, ok));
                res.Lost += n - ok;
            }
            _ledger.Record(opId, res);
            return res;
        }
    }

    public enum SalvageAdvice { Keep, TakeToCamp, Salvage, NotUseful }

    public sealed class SalvageOption
    {
        public SalvageAdvice Advice;
        public string Reason;
        public bool HistoricalWarning;
        public List<(string material, Grade grade, int amount)> Preview = new List<(string, Grade, int)>();
    }

    /// <summary>Explica las consecuencias de cada decision para que el jugador elija con informacion (la interfaz solo lo muestra).</summary>
    public static class SalvageAdvisor
    {
        public static List<SalvageOption> Options(SalvageLibrary lib, ItemInstance item, SalvageMethod method, float packFreeKg, float itemKg)
        {
            var list = new List<SalvageOption>();
            if (item == null) return list;
            bool has = lib.TryGet(item.DefinitionId, out var p);
            bool hist = has && p.HistoricalInterest;
            list.Add(new SalvageOption { Advice = SalvageAdvice.Keep, Reason = hist ? "Puede importar para una investigación o colección." : "Lo guardas contigo." });
            if (itemKg > packFreeKg) list.Add(new SalvageOption { Advice = SalvageAdvice.TakeToCamp, Reason = "Pesa demasiado para tu mochila: llévalo al campamento." });
            if (has)
            {
                var o = new SalvageOption { Advice = SalvageAdvice.Salvage, HistoricalWarning = hist, Preview = SalvageRules.Preview(p, item, method) };
                o.Reason = hist ? "Desarmarlo destruye una pieza con interés histórico." : "Recuperas materiales útiles.";
                list.Add(o);
            }
            else list.Add(new SalvageOption { Advice = SalvageAdvice.NotUseful, Reason = "No se puede reciclar." });
            return list;
        }
    }
}
