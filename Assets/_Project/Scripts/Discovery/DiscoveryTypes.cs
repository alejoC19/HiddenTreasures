using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Discovery
{
    /// <summary>Categoria de DESCUBRIMIENTO (rareza de encontrarlo), no de precio: un objeto comun puede ser historicamente importante.</summary>
    public enum DiscoveryTier { Junk = 0, Common = 1, Uncommon = 2, Interesting = 3, Rare = 4, Exceptional = 5, Legendary = 6 }

    /// <summary>Epoca de la actividad humana que dejo el objeto (de mas reciente a mas antigua).</summary>
    public enum Era { Modern = 0, TwentiethCentury = 1, Colonial = 2, Medieval = 3, Ancient = 4, Prehistoric = 5 }

    /// <summary>Que fue el lugar donde se cava (la historia del sitio).</summary>
    public enum SiteKind { Wilderness = 0, Campsite, Village, Road, Ford, Burial, Workshop, Dump, Shipwreck, Battlefield }

    public static class TierMap
    {
        /// <summary>Mapeo por defecto desde la <see cref="Rarity"/> del catalogo actual (que no cambia).</summary>
        public static DiscoveryTier FromRarity(Rarity r)
        {
            switch (r)
            {
                case Rarity.Common: return DiscoveryTier.Common;
                case Rarity.Uncommon: return DiscoveryTier.Uncommon;
                case Rarity.Rare: return DiscoveryTier.Rare;
                case Rarity.Epic: return DiscoveryTier.Exceptional;
                default: return DiscoveryTier.Legendary;
            }
        }

        public static string NameOf(DiscoveryTier t)
        {
            switch (t)
            {
                case DiscoveryTier.Junk: return "Basura";
                case DiscoveryTier.Common: return "Común";
                case DiscoveryTier.Uncommon: return "Poco común";
                case DiscoveryTier.Interesting: return "Interesante";
                case DiscoveryTier.Rare: return "Raro";
                case DiscoveryTier.Exceptional: return "Excepcional";
                default: return "Legendario";
            }
        }
    }

    /// <summary>Donde y como se esta cavando: lo unico que puede cambiar lo que aparece.</summary>
    public struct DiscoveryContext
    {
        public string TerritoryId;
        public SiteKind Kind;
        public Era Era;
        public float DepthMeters;
        public string Soil;                 // "soft", "hard", "rocky"... (null = cualquiera)
        public bool ArchaeologicalZone;
        public IReadOnlyCollection<string> Events;   // eventos historicos activos en el lugar
    }

    /// <summary>Una posibilidad de la tabla: que objeto, con que peso y en que condiciones puede aparecer.</summary>
    public sealed class DiscoveryEntry
    {
        public string ItemId;
        public DiscoveryTier Tier;
        /// <summary>Peso relativo dentro de las entradas elegibles (no es un porcentaje).</summary>
        public float Weight = 1f;
        public SiteKind[] Kinds;            // null/vacio = cualquiera
        public Era[] Eras;
        public float MinDepth = 0f, MaxDepth = 99f;
        public string[] Soils;
        public bool RequiresZone;
        public string RequiredEvent;
        /// <summary>Cuantos objetos relacionados entrega el sitio (grupo).</summary>
        public int GroupMin = 1, GroupMax = 1;
        /// <summary>Aparece roto en varias partes que hay que reconstruir.</summary>
        public int Fragments = 1;

        public bool Matches(in DiscoveryContext c)
        {
            if (Weight <= 0f) return false;
            if (c.DepthMeters < MinDepth || c.DepthMeters > MaxDepth) return false;
            if (Kinds != null && Kinds.Length > 0 && Array.IndexOf(Kinds, c.Kind) < 0) return false;
            if (Eras != null && Eras.Length > 0 && Array.IndexOf(Eras, c.Era) < 0) return false;
            if (Soils != null && Soils.Length > 0 && (c.Soil == null || Array.IndexOf(Soils, c.Soil) < 0)) return false;
            if (RequiresZone && !c.ArchaeologicalZone) return false;
            if (!string.IsNullOrEmpty(RequiredEvent))
            {
                bool has = false;
                if (c.Events != null) foreach (var e in c.Events) if (e == RequiredEvent) { has = true; break; }
                if (!has) return false;
            }
            return true;
        }
    }

    /// <summary>Tabla de descubrimientos de un territorio. Es dato: se versiona y tiene un hash estable para que cliente y servidor comprueben que usan la misma.</summary>
    public sealed class DiscoveryTable
    {
        public string Id, TerritoryId;
        public int Version = 1;
        public readonly List<DiscoveryEntry> Entries = new List<DiscoveryEntry>();

        public List<DiscoveryEntry> Eligible(in DiscoveryContext c)
        {
            var l = new List<DiscoveryEntry>();
            foreach (var e in Entries) if (e.Matches(c)) l.Add(e);
            return l;
        }

        /// <summary>Huella estable (FNV-1a) del contenido: cualquier cambio de una probabilidad o condicion la cambia.</summary>
        public uint Hash()
        {
            uint h = 2166136261u;
            void Mix(string s) { foreach (char ch in s ?? "") { h ^= ch; h *= 16777619u; } h ^= 0xFF; h *= 16777619u; }
            Mix(Id); Mix(TerritoryId); Mix(Version.ToString());
            foreach (var e in Entries)
            {
                Mix(e.ItemId); Mix(((int)e.Tier).ToString()); Mix(e.Weight.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                Mix(Join(e.Kinds)); Mix(Join(e.Eras)); Mix(e.MinDepth.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); Mix(e.MaxDepth.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                Mix(Join(e.Soils)); Mix(e.RequiresZone ? "z" : "-"); Mix(e.RequiredEvent); Mix(e.GroupMin + ":" + e.GroupMax + ":" + e.Fragments);
            }
            return h;
        }

        static string Join<T>(T[] a) => a == null ? "" : string.Join(",", a);
    }

    /// <summary>Resultado de sortear un sitio.</summary>
    public sealed class DiscoveredSite
    {
        public DiscoveryEntry Entry;
        /// <summary>Cantidad de objetos del grupo (&gt;= 1).</summary>
        public int Count;
        public int Fragments => Entry.Fragments;
    }
}
