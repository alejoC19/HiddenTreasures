using System;

namespace HuesoOxido.Core
{
    /// <summary>Reglas fisicas del agua (logica pura): cuanto frena vadear, cuanto flota un cuerpo y cuanto arrastra a un vehiculo.</summary>
    public static class WaterPhysics
    {
        /// <summary>Multiplicador de velocidad a pie segun la profundidad (m): 1 en seco, hasta 0.38 con el agua al pecho.</summary>
        public static float WadeFactor(float depth)
        {
            if (depth <= 0.08f) return 1f;
            float t = Math.Min(1f, (depth - 0.08f) / 1.0f);
            return 1f - 0.62f * t * (0.6f + 0.4f * t);
        }

        /// <summary>Fraccion sumergida (0..1) de un cuerpo de altura <paramref name="height"/> cuyo centro esta a <paramref name="centerAboveWater"/> de la superficie.</summary>
        public static float Submerged(float centerAboveWater, float height)
        {
            if (height <= 0f) return 0f;
            float top = centerAboveWater + height * 0.5f, bottom = centerAboveWater - height * 0.5f;
            if (bottom >= 0f) return 0f;
            if (top <= 0f) return 1f;
            return -bottom / height;
        }

        /// <summary>Aceleracion hacia arriba (m/s2) de un cuerpo con la <paramref name="submerged"/> fraccion dentro del agua y densidad relativa <paramref name="density"/> (1 = flota justo).</summary>
        public static float BuoyantAcceleration(float submerged, float density, float gravity = 9.81f)
        {
            if (submerged <= 0f || density <= 0f) return 0f;
            return gravity * Math.Min(1f, submerged) / density;
        }

        /// <summary>Coeficiente de frenado lineal (1/s) de un vehiculo con las ruedas en <paramref name="depth"/> metros de agua.</summary>
        public static float VehicleDrag(float depth)
        {
            if (depth <= 0.12f) return 0f;
            return Math.Min(3.2f, (depth - 0.12f) * 2.6f);
        }

        /// <summary>Velocidad de la corriente (m/s) segun la caida del cauce: 0.5 en tramos planos, hasta 1.8 en los empinados.</summary>
        public static float FlowSpeed(float slope) => Math.Max(0.5f, Math.Min(1.8f, 0.5f + slope * 25f));

        /// <summary>Cuanta corriente siente un cuerpo a pie segun la profundidad: nada en seco o con un charco, todo con el agua a las rodillas o mas.</summary>
        public static float CurrentExposure(float depth) => depth <= 0.2f ? 0f : Math.Min(1f, (depth - 0.2f) / 0.5f);

        /// <summary>Cantidad de gotas de un chapoteo segun la velocidad (m/s) con la que se entra al agua.</summary>
        public static int SplashDroplets(float speed) => Math.Max(0, Math.Min(60, (int)(speed * 7f)));
    }
}
