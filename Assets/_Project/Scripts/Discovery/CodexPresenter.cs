using System;
using System.Collections.Generic;

namespace HuesoOxido.Discovery
{
    public enum CodexLineKind { Header, Entry, Set, Lead, Note }

    /// <summary>Una linea de pantalla ya decidida (texto + tipo + nivel para colorear). La vista solo la dibuja.</summary>
    public sealed class CodexLine
    {
        public CodexLineKind Kind; public string Title, Detail; public DiscoveryTier Tier; public bool Known = true;
    }

    /// <summary>
    /// Arma lo que muestran las pestañas Codice y Pistas de la libreta (logica pura, con tests). Reglas: lo no identificado muestra "???"
    /// y no regala historia; nunca se muestra valor ni probabilidades; las pistas sin desbloquear no aparecen.
    /// </summary>
    public static class CodexPresenter
    {
        public const string Hidden = "???";

        public static string Name(Func<string, string> nameOf, string id)
        {
            var n = nameOf != null ? nameOf(id) : null;
            return string.IsNullOrEmpty(n) ? id : n;
        }

        public static string SetName(string id)
        {
            switch (id)
            {
                case "modern_litter": return "Basura moderna";
                case "forged_iron": return "Hierro forjado";
                case "ceramics": return "Cerámica";
                case "coins": return "Monedas";
                case "bronze_age": return "Edad del Bronce";
                case "stone_tools": return "Herramientas de piedra";
                case "fossils": return "Fósiles";
                default: return id;
            }
        }

        static string StageName(ResearchStage s)
        {
            switch (s)
            {
                case ResearchStage.Cleaned: return "limpiada";
                case ResearchStage.Identified: return "identificada";
                case ResearchStage.Researched: return "investigada";
                case ResearchStage.Restored: return "restaurada";
                default: return "sin limpiar";
            }
        }

        public static List<CodexLine> BuildCodex(Codex codex, Func<string, string> nameOf)
        {
            var l = new List<CodexLine>();
            l.Add(new CodexLine { Kind = CodexLineKind.Header, Title = "Piezas distintas: " + codex.DistinctItems + "   ·   Hallazgos: " + codex.TotalFinds });

            var special = codex.SpecialDiscoveries();
            if (special.Count > 0)
            {
                l.Add(new CodexLine { Kind = CodexLineKind.Header, Title = "DESCUBRIMIENTOS ESPECIALES" });
                foreach (var f in special)
                    l.Add(new CodexLine { Kind = CodexLineKind.Entry, Tier = f.Tier, Title = Name(nameOf, f.ItemId), Detail = "Día " + f.Day + " · " + TierMap.NameOf(f.Tier) });
            }

            l.Add(new CodexLine { Kind = CodexLineKind.Header, Title = "PIEZAS DOCUMENTADAS" });
            var seen = new HashSet<string>(); var ids = new List<string>();
            foreach (var f in codex.Finds) if (seen.Add(f.ItemId)) ids.Add(f.ItemId);
            ids.Sort((a, b) => string.Compare(Name(nameOf, a), Name(nameOf, b), StringComparison.CurrentCulture));
            foreach (var id in ids)
            {
                var first = codex.FirstFind(id); int n = codex.TimesFound(id);
                bool ident = codex.Identified(id);
                string head = ident ? Name(nameOf, id) : Name(nameOf, id) + "  (" + Hidden + ")";
                string detail = "x" + n + " · " + StageName(codex.BestStage(id)) + (first != null ? " · primera vez: día " + first.Day : "");
                string story = codex.StoryFor(id);
                if (ident && !string.IsNullOrEmpty(story)) detail += "\n" + story;
                l.Add(new CodexLine { Kind = CodexLineKind.Entry, Tier = first != null ? first.Tier : DiscoveryTier.Common, Title = head, Detail = detail, Known = ident });
            }
            if (ids.Count == 0) l.Add(new CodexLine { Kind = CodexLineKind.Note, Title = "Aún no documentaste ningún hallazgo. Detectá y excavá." });
            var sets = codex.Sets();
            if (sets.Count > 0)
            {
                l.Add(new CodexLine { Kind = CodexLineKind.Header, Title = "CONJUNTOS" });
                foreach (var s in sets)
                    l.Add(new CodexLine { Kind = CodexLineKind.Set, Title = SetName(s.Set), Detail = s.Found + " / " + s.Total + (s.Complete ? "  ·  completo" : "") });
            }

            return l;
        }

        public static List<CodexLine> BuildLeads(LeadCatalog cat, LeadBook book)
        {
            var l = new List<CodexLine>();
            var active = new List<CodexLine>(); var done = new List<CodexLine>(); var ready = new List<CodexLine>();
            foreach (var lead in cat.Leads)
            {
                var st = book.StateOf(lead.Id);
                if (st == LeadState.Unknown) continue;                                   // lo no descubierto no se anticipa
                string detail = lead.Description;
                if (st == LeadState.Investigating) detail += "\nInvestigando: " + lead.InvestigationDays + " día(s) de investigación.";
                var line = new CodexLine { Kind = CodexLineKind.Lead, Title = lead.Title, Detail = detail };
                (st == LeadState.Completed ? done : (st == LeadState.Investigating ? active : ready)).Add(line);
            }
            Add(l, "EN INVESTIGACIÓN", active); Add(l, "PISTAS NUEVAS", ready); Add(l, "COMPLETADAS", done);
            var zones = new List<string>();
            foreach (var z in cat.Zones) if (book.ZoneOpen(z.Id)) zones.Add(z.Name + "  ·  hallazgos: " + book.ZoneFinds(z.Id));
            zones.Sort(StringComparer.CurrentCulture);
            if (zones.Count > 0)
            {
                l.Add(new CodexLine { Kind = CodexLineKind.Header, Title = "ZONAS ABIERTAS" });
                foreach (var z in zones) l.Add(new CodexLine { Kind = CodexLineKind.Set, Title = z });
            }
            if (l.Count == 0) l.Add(new CodexLine { Kind = CodexLineKind.Note, Title = "Sin pistas todavía. Limpiá e identificá piezas: las inscripciones pueden señalar lugares." });
            return l;
        }

        static void Add(List<CodexLine> dst, string header, List<CodexLine> items)
        {
            if (items.Count == 0) return;
            dst.Add(new CodexLine { Kind = CodexLineKind.Header, Title = header });
            items.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCulture));
            dst.AddRange(items);
        }
    }
}
