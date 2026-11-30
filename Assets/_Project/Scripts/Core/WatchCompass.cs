using System;

namespace HuesoOxido.Core
{
    /// <summary>Momento del dia, tal como se dice: amanecer, mañana, mediodia, tarde, tardecita, noche, madrugada.</summary>
    public enum DayPhase { Madrugada, Amanecer, Manana, Mediodia, Tarde, Tardecita, Noche }

    /// <summary>Logica pura del reloj de pulsera y la brujula del jugador. El norte es +Z (igual que el mapa).</summary>
    public static class DayPhases
    {
        public static DayPhase Of(float hour)
        {
            float h = ((hour % 24f) + 24f) % 24f;
            if (h < 5f) return DayPhase.Madrugada;
            if (h < 7f) return DayPhase.Amanecer;
            if (h < 11.5f) return DayPhase.Manana;
            if (h < 14f) return DayPhase.Mediodia;
            if (h < 18f) return DayPhase.Tarde;
            if (h < 20.5f) return DayPhase.Tardecita;
            return DayPhase.Noche;
        }

        public static string NameOf(DayPhase p)
        {
            switch (p)
            {
                case DayPhase.Madrugada: return "Madrugada";
                case DayPhase.Amanecer: return "Amanecer";
                case DayPhase.Manana: return "Mañana";
                case DayPhase.Mediodia: return "Mediodía";
                case DayPhase.Tarde: return "Tarde";
                case DayPhase.Tardecita: return "Tardecita";
                default: return "Noche";
            }
        }

        /// <summary>"17:42" (24 h). Las horas fuera de rango se acotan al dia.</summary>
        public static string Clock(float hour)
        {
            float h = ((hour % 24f) + 24f) % 24f;
            int hh = (int)h;
            int mm = Math.Min(59, (int)((h - hh) * 60f));
            return hh.ToString("00") + ":" + mm.ToString("00");
        }

        public static string Day(int day) => "DÍA " + Math.Max(1, day).ToString("00");
    }

    public static class Bearing
    {
        static readonly string[] Names = { "N", "NE", "E", "SE", "S", "SO", "O", "NO" };

        /// <summary>Rumbo en grados 0..360 (0 = norte, 90 = este).</summary>
        public static float Normalize(float degrees)
        {
            float d = degrees % 360f;
            return d < 0f ? d + 360f : d;
        }

        /// <summary>Diferencia con signo entre un angulo y el rumbo actual, en -180..180 (positivo = a la derecha).</summary>
        public static float Offset(float heading, float target)
        {
            float d = Normalize(target - heading);
            return d > 180f ? d - 360f : d;
        }

        /// <summary>Punto cardinal de 8 vientos ("N", "NE", "E", "SE", "S", "SO", "O", "NO").</summary>
        public static string Cardinal(float heading)
        {
            int i = (int)Math.Floor((Normalize(heading) + 22.5f) / 45f) % 8;
            return Names[i];
        }

        /// <summary>"NE 047°".</summary>
        public static string Label(float heading)
        {
            int deg = (int)Math.Round(Normalize(heading)) % 360;
            return Cardinal(heading) + " " + deg.ToString("000") + "°";
        }
    }
}
