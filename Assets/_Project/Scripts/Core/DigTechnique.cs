using System;
using System.Collections.Generic;

namespace HuesoOxido.Core
{
    public enum DigTool { Hands, Trowel, Shovel, Pick }

    /// <summary>Lo que importa de un sitio para decidir como excavarlo.</summary>
    public struct DigContext
    {
        public SoilKind Soil;
        public float DepthMeters;
        public Rarity Rarity;
        /// <summary>De noche o bajo un dosel muy cerrado.</summary>
        public bool Dark;
        /// <summary>La lampara de excavacion ya esta puesta junto al pozo.</summary>
        public bool WorkLightPlaced;
        /// <summary>Hay linterna pero esta apagada (de noche rinde como no tener ninguna).</summary>
        public bool FlashlightOff;
        /// <summary>La pieza ya se ubico con el localizador de mano: se sabe donde esta y se excava con menos golpes.</summary>
        public bool Pinpointed;
    }

    /// <summary>Resultado de elegir una herramienta para un sitio.</summary>
    public sealed class DigPlan
    {
        public bool Possible;
        public string Reason;
        public DigTool Tool;
        /// <summary>1 = velocidad de la pala en tierra blanda.</summary>
        public float SpeedMultiplier;
        /// <summary>1 = gasto de energia normal; las manos cansan mas.</summary>
        public float EnergyMultiplier;
        /// <summary>0..1: probabilidad de golpear y dañar la pieza.</summary>
        public float DamageRisk;
        /// <summary>Estado que se pierde (0..1) si la pieza se daña.</summary>
        public float ConditionLossIfDamaged;
        public bool RequiresCrouch;
    }

    /// <summary>
    /// Reglas para excavar con lo que se lleva. Reusa <see cref="EquipmentEffects.DigMultiplier"/> para pala y pico y suma las
    /// herramientas de mano. Logica pura; todavia NO esta conectada a <c>DigController</c>.
    /// Decision de juego: la pala es rapida pero puede romper piezas poco profundas; la minipala y las manos son lentas y precisas.
    /// </summary>
    public static class DigTechnique
    {
        public const float HandsMaxDepth = 0.25f, TrowelMaxDepth = 0.55f;

        static float ToolSpeed(Loadout l, DigTool tool, SoilKind soil)
        {
            switch (tool)
            {
                case DigTool.Hands: return soil == SoilKind.Soft ? 0.3f : 0f;
                case DigTool.Trowel:
                    if (l == null || !l.Has(EquipmentKind.Trowel)) return 0f;
                    switch (soil) { case SoilKind.Soft: return 0.55f; case SoilKind.Hard: return 0.25f; case SoilKind.Rooty: return 0.3f; default: return 0f; }
                case DigTool.Shovel: return l != null && l.Has(EquipmentKind.Shovel) ? EquipmentEffects.DigMultiplier(l, soil) : 0f;
                default: return l != null && l.Has(EquipmentKind.Pick) ? EquipmentEffects.DigMultiplier(l, soil) : 0f;
            }
        }

        static float MaxDepth(DigTool t) => t == DigTool.Hands ? HandsMaxDepth : (t == DigTool.Trowel ? TrowelMaxDepth : float.MaxValue);
        static float BaseRisk(DigTool t) => t == DigTool.Hands ? 0.02f : (t == DigTool.Trowel ? 0.05f : (t == DigTool.Shovel ? 0.30f : 0.40f));
        static float Energy(DigTool t) => t == DigTool.Hands ? 1.3f : (t == DigTool.Trowel ? 0.8f : (t == DigTool.Shovel ? 1f : 1.2f));

        /// <summary>Herramienta de excavar que corresponde a la ranura activa de la barra (null si la mano tiene otra cosa).</summary>
        public static DigTool? ToolFor(EquipmentKind? active)
        {
            switch (active)
            {
                case EquipmentKind.Shovel: return DigTool.Shovel;
                case EquipmentKind.Pick: return DigTool.Pick;
                case EquipmentKind.Trowel: return DigTool.Trowel;
                default: return null;
            }
        }

        /// <summary>Tipo de equipo que se desgasta con esa herramienta (null para las manos).</summary>
        public static EquipmentKind? KindOf(DigTool tool)
        {
            switch (tool)
            {
                case DigTool.Shovel: return EquipmentKind.Shovel;
                case DigTool.Pick: return EquipmentKind.Pick;
                case DigTool.Trowel: return EquipmentKind.Trowel;
                default: return null;
            }
        }

        /// <summary>Herramientas con las que se puede excavar este sitio, de la mas rapida a la mas lenta.</summary>
        public static List<DigTool> Feasible(Loadout l, DigContext c)
        {
            var list = new List<DigTool>();
            foreach (DigTool t in Enum.GetValues(typeof(DigTool)))
                if (ToolSpeed(l, t, c.Soil) > 0f && c.DepthMeters <= MaxDepth(t)) list.Add(t);
            list.Sort((a, b) => ToolSpeed(l, b, c.Soil).CompareTo(ToolSpeed(l, a, c.Soil)));
            return list;
        }

        /// <summary>Elige la herramienta preferida si sirve; si no, la mas rapida que sirva.</summary>
        public static DigPlan Plan(Loadout l, DigContext c, DigTool? preferred = null)
        {
            var ok = Feasible(l, c);
            if (ok.Count == 0)
                return new DigPlan { Possible = false, Reason = c.DepthMeters > HandsMaxDepth ? "Necesitás una herramienta para excavar tan hondo en este suelo" : "Este suelo es muy duro para las manos" };
            var tool = preferred.HasValue && ok.Contains(preferred.Value) ? preferred.Value : ok[0];

            float visibility = 1f;
            if (c.Dark && !c.WorkLightPlaced)
            {
                int tier = l != null && !c.FlashlightOff ? l.TierOf(EquipmentKind.Flashlight) : 0;
                visibility = tier >= 2 ? 0.85f : (tier == 1 ? 0.7f : 0.5f);
            }

            float risk = BaseRisk(tool);
            if (tool == DigTool.Shovel || tool == DigTool.Pick)
                risk *= c.DepthMeters < 0.4f ? 1.5f : (c.DepthMeters < 0.8f ? 1f : 0.7f);   // las piezas someras se golpean con mas facilidad
            if (c.Rarity >= Rarity.Rare) risk *= 1.3f;
            risk *= 2f - visibility;
            if (c.Pinpointed) risk *= 0.5f;
            risk = Math.Max(0f, Math.Min(0.9f, risk));

            return new DigPlan
            {
                Possible = true, Tool = tool,
                SpeedMultiplier = ToolSpeed(l, tool, c.Soil) * visibility,
                EnergyMultiplier = Energy(tool),
                DamageRisk = risk,
                ConditionLossIfDamaged = 0.25f,
                RequiresCrouch = tool == DigTool.Hands || tool == DigTool.Trowel,
            };
        }

        /// <summary>Estado que se pierde en esta excavacion (0 si no se golpeo la pieza). Determinista con un Random con semilla.</summary>
        public static float RollConditionLoss(DigPlan plan, Random rng)
        {
            if (plan == null || !plan.Possible) return 0f;
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            return rng.NextDouble() < plan.DamageRisk ? plan.ConditionLossIfDamaged : 0f;
        }
    }

    /// <summary>Que tipo de suelo se excava en cada lugar (decide si alcanza la pala, si hace falta pico o si se puede usar la mano).</summary>
    public static class SoilMap
    {
        public static SoilKind From(string biomeId, SurfaceKind surface)
        {
            if (surface == SurfaceKind.Stone) return SoilKind.Rocky;
            if (biomeId == Biomes.SnowId) return SoilKind.Hard;                 // tierra helada
            if (biomeId == Biomes.SwampId) return SoilKind.Soft;
            return surface == SurfaceKind.Dirt ? SoilKind.Hard : SoilKind.Soft;   // caminos y explanadas compactos; pasto y arena blandos
        }
    }
}
