using UnityEngine;
using UnityEngine.SceneManagement;

namespace HuesoOxido.Core
{
    /// <summary>Que hacer al arrancar la escena tras cambiar de ecosistema.</summary>
    public enum StartMode { Menu, Continue, NewGame }

    /// <summary>
    /// Ecosistema que se construye al iniciar la escena. Viajar guarda la partida, cambia esta seleccion y recarga la escena:
    /// el mundo se genera de nuevo con el perfil elegido y la partida se retoma sola.
    /// </summary>
    public static class BiomeSelection
    {
        public static BiomeProfile Current { get; private set; } = Biomes.Forest;
        public static StartMode Mode { get; private set; } = StartMode.Menu;
        /// <summary>Semilla de los sitios enterrados del mundo que se construye. 0 = disposicion fija anterior (guardados viejos).</summary>
        public static int SiteSeed { get; private set; } = NewSeed();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { Current = Biomes.Forest; Mode = StartMode.Menu; SiteSeed = NewSeed(); }

        /// <summary>Semilla nueva, siempre distinta de 0 (0 significa "disposicion vieja").</summary>
        public static int NewSeed() => new System.Random(unchecked(System.Environment.TickCount * 31 + System.Guid.NewGuid().GetHashCode())).Next(1, int.MaxValue);

        /// <summary>Cambia de ecosistema (misma partida: conserva la semilla de sitios) y recarga la escena activa.</summary>
        public static void SwitchTo(string biomeId, StartMode mode) => SwitchTo(biomeId, mode, SiteSeed);

        public static void SwitchTo(string biomeId, StartMode mode, int siteSeed)
        {
            Current = Biomes.ById(biomeId);
            Mode = mode;
            SiteSeed = siteSeed;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public static StartMode ConsumeMode()
        {
            var m = Mode;
            Mode = StartMode.Menu;
            return m;
        }
    }
}
