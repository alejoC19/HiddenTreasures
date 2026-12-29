using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Discovery
{
    /// <summary>
    /// Tablas de descubrimiento por territorio (datos). Esta es la del bosque de las ruinas, escrita con los objetos que YA existen en el
    /// catalogo; cada entrada solo aparece donde tiene sentido historico (un denario romano no sale en un vertedero moderno).
    /// Los pesos son un punto de partida a ajustar con pruebas de juego y simulacion, no cifras definitivas.
    /// </summary>
    public static class DiscoveryTables
    {
        static DiscoveryEntry E(string id, DiscoveryTier tier, float weight, SiteKind[] kinds = null, Era[] eras = null, float min = 0f, float max = 99f, bool zone = false, int gmin = 1, int gmax = 1, int frag = 1)
            => new DiscoveryEntry { ItemId = id, Tier = tier, Weight = weight, Kinds = kinds, Eras = eras, MinDepth = min, MaxDepth = max, RequiresZone = zone, GroupMin = gmin, GroupMax = gmax, Fragments = frag };

        public static DiscoveryTable ForestRuins()
        {
            var t = new DiscoveryTable { Id = "forest_ruins.v1", TerritoryId = "forest_ruins", Version = 1 };
            var modern = new[] { Era.Modern, Era.TwentiethCentury };
            var recent = new[] { SiteKind.Campsite, SiteKind.Road, SiteKind.Dump, SiteKind.Wilderness, SiteKind.Village };
            // Basura y restos comunes: la mayoria de las señales
            foreach (var j in new[] { "junk_tin_can", "junk_bottle_cap", "junk_barbed_wire", "junk_shell_casing", "junk_foil", "junk_bolt", "junk_fish_hook", "junk_pull_tab" })
                t.Entries.Add(E(j, DiscoveryTier.Junk, 9f, recent, modern, 0f, 0.5f));
            // Recientes con algo de historia
            t.Entries.Add(E("iron_nail", DiscoveryTier.Common, 5f, new[] { SiteKind.Village, SiteKind.Workshop, SiteKind.Campsite }, new[] { Era.Medieval, Era.Colonial, Era.TwentiethCentury }, 0.1f, 0.8f, false, 1, 4));
            t.Entries.Add(E("pottery_shard", DiscoveryTier.Common, 3.5f, new[] { SiteKind.Village, SiteKind.Dump, SiteKind.Workshop }, new[] { Era.Ancient, Era.Medieval, Era.Colonial }, 0.2f, 1.0f, false, 1, 3, 3));
            t.Entries.Add(E("medieval_key", DiscoveryTier.Uncommon, 2.4f, new[] { SiteKind.Village, SiteKind.Road }, new[] { Era.Medieval }, 0.3f, 1.0f));
            t.Entries.Add(E("expedition_journal", DiscoveryTier.Interesting, 1.2f, new[] { SiteKind.Campsite }, new[] { Era.TwentiethCentury }, 0.2f, 0.7f));
            t.Entries.Add(E("roman_denarius", DiscoveryTier.Interesting, 1.5f, new[] { SiteKind.Road, SiteKind.Ford, SiteKind.Village }, new[] { Era.Ancient }, 0.4f, 1.1f));
            t.Entries.Add(E("bronze_fibula", DiscoveryTier.Rare, 0.9f, new[] { SiteKind.Burial, SiteKind.Village, SiteKind.Workshop }, new[] { Era.Ancient }, 0.5f, 1.2f));
            t.Entries.Add(E("flint_arrowhead", DiscoveryTier.Uncommon, 2.0f, new[] { SiteKind.Wilderness, SiteKind.Campsite }, new[] { Era.Prehistoric }, 0.4f, 1.2f));
            t.Entries.Add(E("bronze_axe", DiscoveryTier.Rare, 0.7f, new[] { SiteKind.Burial, SiteKind.Workshop }, new[] { Era.Ancient }, 0.6f, 1.3f, true));
            // Fosiles: no dependen de actividad humana
            t.Entries.Add(E("ammonite", DiscoveryTier.Uncommon, 1.6f, new[] { SiteKind.Wilderness }, new[] { Era.Prehistoric }, 0.5f, 1.5f));
            t.Entries.Add(E("shark_tooth", DiscoveryTier.Uncommon, 1.2f, new[] { SiteKind.Wilderness }, new[] { Era.Prehistoric }, 0.5f, 1.5f));
            t.Entries.Add(E("trilobite_slab", DiscoveryTier.Rare, 0.6f, new[] { SiteKind.Wilderness }, new[] { Era.Prehistoric }, 0.8f, 1.6f));
            // Excepcionales y legendarios: solo en zonas arqueologicas y mas profundos
            t.Entries.Add(E("relic_ceramic_vessel", DiscoveryTier.Exceptional, 0.35f, new[] { SiteKind.Burial, SiteKind.Village }, new[] { Era.Ancient }, 0.7f, 1.4f, true, 1, 1, 4));
            t.Entries.Add(E("relic_jade_pendant", DiscoveryTier.Exceptional, 0.3f, new[] { SiteKind.Burial, SiteKind.Workshop }, new[] { Era.Ancient }, 0.7f, 1.4f, true));
            t.Entries.Add(E("golden_torc", DiscoveryTier.Legendary, 0.08f, new[] { SiteKind.Burial }, new[] { Era.Ancient }, 0.9f, 1.6f, true));
            t.Entries.Add(E("relic_gold_tunjo", DiscoveryTier.Legendary, 0.08f, new[] { SiteKind.Burial }, new[] { Era.Ancient }, 0.9f, 1.6f, true));
            return t;
        }
    }
}
