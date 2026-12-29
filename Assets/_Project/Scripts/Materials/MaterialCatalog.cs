using System;
using System.Collections.Generic;

namespace HuesoOxido.Materials
{
    public enum MaterialGroup { Metal, Component, Construction, CeramicGlass, Textile, Electronic, Organic }

    /// <summary>Calidad de un material recuperado. Tres grados: apilan sin multiplicar entradas y se entienden en pantalla.</summary>
    public enum Grade { Poor = 0, Normal = 1, Good = 2 }

    /// <summary>Un tipo de material apilable. Es dato: se amplia sin tocar la logica.</summary>
    public sealed class MaterialDefinition
    {
        public MaterialDefinition(string id, string name, MaterialGroup group, float unitKg, int stackLimit)
        { Id = id; Name = name; Group = group; UnitWeightKg = unitKg; StackLimit = stackLimit; }
        public string Id { get; }
        public string Name { get; }
        public MaterialGroup Group { get; }
        /// <summary>Peso de una unidad (kg). Pensado para el futuro sistema de carga y vehiculos.</summary>
        public float UnitWeightKg { get; }
        /// <summary>Tope de acumulacion por grado (configurable por material).</summary>
        public int StackLimit { get; }
    }

    public sealed class MaterialCatalog
    {
        readonly Dictionary<string, MaterialDefinition> _d = new Dictionary<string, MaterialDefinition>();
        public IEnumerable<MaterialDefinition> All => _d.Values;
        public int Count => _d.Count;

        public MaterialCatalog Add(MaterialDefinition def)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (string.IsNullOrEmpty(def.Id)) throw new ArgumentException("id vacio");
            if (def.UnitWeightKg < 0f || def.StackLimit < 1) throw new ArgumentException("peso o tope invalido: " + def.Id);
            _d[def.Id] = def; return this;
        }
        public bool TryGet(string id, out MaterialDefinition def) { def = null; return id != null && _d.TryGetValue(id, out def); }
        public bool Has(string id) => id != null && _d.ContainsKey(id);

        public static MaterialCatalog Default()
        {
            var c = new MaterialCatalog();
            // Metales
            c.Add(new MaterialDefinition("iron", "Hierro", MaterialGroup.Metal, 0.25f, 60));
            c.Add(new MaterialDefinition("steel", "Acero", MaterialGroup.Metal, 0.25f, 40));
            c.Add(new MaterialDefinition("copper", "Cobre", MaterialGroup.Metal, 0.20f, 40));
            c.Add(new MaterialDefinition("aluminum", "Aluminio", MaterialGroup.Metal, 0.08f, 60));
            c.Add(new MaterialDefinition("brass", "Latón", MaterialGroup.Metal, 0.20f, 40));
            c.Add(new MaterialDefinition("bronze", "Bronce", MaterialGroup.Metal, 0.22f, 30));
            // Componentes
            c.Add(new MaterialDefinition("screws", "Tornillos y pernos", MaterialGroup.Component, 0.03f, 99));
            c.Add(new MaterialDefinition("wire", "Cable y alambre", MaterialGroup.Component, 0.05f, 60));
            c.Add(new MaterialDefinition("springs", "Resortes", MaterialGroup.Component, 0.04f, 40));
            c.Add(new MaterialDefinition("mech_parts", "Piezas mecánicas", MaterialGroup.Component, 0.30f, 20));
            // Construccion
            c.Add(new MaterialDefinition("timber", "Madera recuperable", MaterialGroup.Construction, 0.60f, 20));
            c.Add(new MaterialDefinition("nails", "Clavos", MaterialGroup.Construction, 0.01f, 200));
            c.Add(new MaterialDefinition("sheet_metal", "Chapa", MaterialGroup.Construction, 0.50f, 20));
            // Ceramica y vidrio
            c.Add(new MaterialDefinition("ceramic", "Cerámica", MaterialGroup.CeramicGlass, 0.15f, 30));
            c.Add(new MaterialDefinition("glass", "Vidrio", MaterialGroup.CeramicGlass, 0.10f, 40));
            // Textil y cuero
            c.Add(new MaterialDefinition("cloth", "Tela", MaterialGroup.Textile, 0.05f, 40));
            c.Add(new MaterialDefinition("leather", "Cuero", MaterialGroup.Textile, 0.10f, 30));
            // Electronica
            c.Add(new MaterialDefinition("electronics", "Componentes electrónicos", MaterialGroup.Electronic, 0.04f, 30));
            c.Add(new MaterialDefinition("battery_cells", "Celdas de batería", MaterialGroup.Electronic, 0.10f, 12));
            // Organico / natural
            c.Add(new MaterialDefinition("bone", "Hueso", MaterialGroup.Organic, 0.08f, 20));
            c.Add(new MaterialDefinition("plant_fiber", "Fibra vegetal", MaterialGroup.Organic, 0.03f, 60));
            c.Add(new MaterialDefinition("resin", "Resina", MaterialGroup.Organic, 0.05f, 20));
            return c;
        }
    }
}
