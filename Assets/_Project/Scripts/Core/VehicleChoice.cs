using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Interruptor del modelo de vehiculo. Por defecto sigue la Silverado de siempre; "old_pickup" activa la camioneta vieja
    /// (Resources/Art/World/pickup_old_*). Se cambia con F10 (depuracion), la linea de comandos <c>-htvehicle old</c> o PlayerPrefs "ht_vehicle".
    /// </summary>
    public static class VehicleChoice
    {
        public const string Silverado = "silverado", OldPickup = "old_pickup";
        const string Key = "ht_vehicle";

        /// <summary>Acepta variantes ("old", "vieja", "OLD_PICKUP"...) y cae a la camioneta vieja (la del arranque pobre) ante cualquier otro valor; la Silverado se elige a proposito.</summary>
        public static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return OldPickup;
            string s = raw.Trim().ToLowerInvariant();
            return s == Silverado || s == "chevrolet" || s == "nueva" ? Silverado : OldPickup;
        }

        public static string Next(string current) => Normalize(current) == OldPickup ? Silverado : OldPickup;

        public static string Current
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-htvehicle") return Normalize(args[i + 1]);
                try { return Normalize(PlayerPrefs.GetString(Key, OldPickup)); } catch { return OldPickup; }
            }
        }

        public static bool UseOldPickup => Current == OldPickup;

        public static string Toggle()
        {
            string next = Next(Current);
            try { PlayerPrefs.SetString(Key, next); PlayerPrefs.Save(); } catch { }
            return next;
        }
    }
}
