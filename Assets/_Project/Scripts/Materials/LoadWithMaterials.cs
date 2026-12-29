using HuesoOxido.Core;
using HuesoOxido.Inventory;

namespace HuesoOxido.Materials
{
    /// <summary>Carga total que frena al jugador: lo de la mochila mas los materiales que lleva encima (no los del campamento). Logica pura.</summary>
    public sealed class LoadWithMaterials : ILoadSource
    {
        readonly InventoryModel _pack; readonly MaterialStash _mats;
        public LoadWithMaterials(InventoryModel pack, MaterialStash personalMaterials) { _pack = pack; _mats = personalMaterials; }

        public float LoadFraction
        {
            get
            {
                float cap = _pack.CapacityKg + (_mats != null ? _mats.CapacityKg : 0f);
                if (cap <= 0f) return 1f;
                float kg = _pack.TotalWeight + (_mats != null ? _mats.TotalWeightKg : 0f);
                return kg >= cap ? 1f : kg / cap;
            }
        }
    }
}
