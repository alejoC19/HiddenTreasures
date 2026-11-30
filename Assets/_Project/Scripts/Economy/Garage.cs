using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Economy
{
    /// <summary>Una mejora del vehiculo tal como la muestra el taller.</summary>
    public sealed class GarageRow
    {
        public string Id, Name, Description;
        public int Level, MaxLevel;
        /// <summary>-1 si ya esta al maximo.</summary>
        public int NextCost;
        public bool CanBuy;
    }

    /// <summary>
    /// Taller del vehiculo (se abre desde el menu de pausa, sin necesidad de un lugar en el mundo): compra las mejoras del vehiculo
    /// con el mismo <see cref="UpgradeService"/> y <see cref="Wallet"/> del resto del juego. Logica pura.
    /// </summary>
    public sealed class GarageService
    {
        readonly UpgradeService _upgrades;
        readonly Wallet _wallet;

        public GarageService(UpgradeService upgrades, Wallet wallet) { _upgrades = upgrades; _wallet = wallet; }

        public int Money => _wallet.Money;

        public List<GarageRow> Rows()
        {
            var rows = new List<GarageRow>();
            foreach (var d in _upgrades.Definitions)
            {
                if (!UpgradeKinds.IsGarage(d.Kind)) continue;
                int cost = _upgrades.NextCost(d.Id);
                rows.Add(new GarageRow { Id = d.Id, Name = d.Name, Description = d.Description, Level = _upgrades.Level(d.Id), MaxLevel = d.MaxLevel, NextCost = cost, CanBuy = cost >= 0 && _wallet.Money >= cost });
            }
            return rows;
        }

        /// <summary>Compra el siguiente nivel de una mejora de taller. No sirve para mejoras de otras categorias.</summary>
        public bool Buy(string id)
        {
            foreach (var d in _upgrades.Definitions) if (d.Id == id) return UpgradeKinds.IsGarage(d.Kind) && _upgrades.TryPurchase(id, _wallet);
            return false;
        }

        // ---- Lo que cambian las mejoras (una sola fuente de verdad para el vehiculo y para el texto del taller) ----
        public static float EnginePower(UpgradeService u) => 1f + 0.12f * u.Bonus(UpgradeKind.VehicleEngine);
        public static int TireLevel(UpgradeService u) => (int)u.Bonus(UpgradeKind.VehicleTires);
        public static float LightBoost(UpgradeService u) => 1f + 0.4f * u.Bonus(UpgradeKind.VehicleBattery);

        public string[] Stats()
        {
            float power = EnginePower(_upgrades);
            int tires = TireLevel(_upgrades);
            var mud = TractionModel.Evaluate(TerrainSurface.Mud, 0f, tires);
            var wetDirt = TractionModel.Evaluate(TerrainSurface.Dirt, 1f, tires);
            return new[]
            {
                "Fuerza del motor: " + (int)System.Math.Round((power - 1f) * 100f) + "% sobre la de fábrica",
                "Agarre en barro profundo: " + (int)System.Math.Round(mud.Grip * 100f) + "%   ·   tierra empapada: " + (int)System.Math.Round(wetDirt.Grip * 100f) + "%",
                "Tanque: " + (int)System.Math.Round(GameServicesConstants.BaseFuel + _upgrades.Bonus(UpgradeKind.FuelTank)) + " L   ·   Baúl: " + (int)System.Math.Round(GameServicesConstants.BaseTrunkKg + _upgrades.Bonus(UpgradeKind.TrunkCapacity)) + " kg",
            };
        }
    }

    /// <summary>Valores base del vehiculo (los mismos que usa GameServices).</summary>
    public static class GameServicesConstants
    {
        public const float BaseFuel = 40f, BaseTrunkKg = 40f;
    }
}
