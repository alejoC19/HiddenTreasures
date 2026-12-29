using UnityEngine;
using HuesoOxido.Detection;

namespace HuesoOxido.Core
{
    public sealed class WorldData
    {
        public HeightField Field;
        public RoadPath Road;
        public GameObject Ground;
        public InstancedVegetation Vegetation;
        /// <summary>Semilla con la que se colocaron los sitios (0 = disposicion fija anterior).</summary>
        public int SiteSeed;

        public float HeightAt(float x, float z) => Field.HeightAt(x, z);
        public float HeightAt(Vector3 p) => Field.HeightAt(p.x, p.z);

        /// <summary>Terreno blando donde se marcan las pisadas: camino de tierra, explanada del campamento y suelo de las ruinas.</summary>
        public bool IsSoftGround(float x, float z)
        {
            if (Road != null && Road.DistanceTo(x, z) < 2.4f) return true;
            float dc = Mathf.Sqrt((x - CampPosition.x) * (x - CampPosition.x) + (z - CampPosition.z) * (z - CampPosition.z));
            if (dc < 13f) return true;
            float dr = Mathf.Sqrt((x - RuinsCenter.x) * (x - RuinsCenter.x) + (z - RuinsCenter.z) * (z - RuinsCenter.z));
            return dr < 9f;
        }

        /// <summary>Superficie bajo los pies: piedra en las ruinas, tierra en camino/campamento, pasto en el resto.</summary>
        public SurfaceKind SurfaceAt(float x, float z)
        {
            float dr = Mathf.Sqrt((x - RuinsCenter.x) * (x - RuinsCenter.x) + (z - RuinsCenter.z) * (z - RuinsCenter.z));
            if (dr < 8f) return SurfaceKind.Stone;
            return IsSoftGround(x, z) ? SurfaceKind.Dirt : SurfaceKind.Grass;
        }

        /// <summary>Superficie que SUENA bajo los pies (suma orilla de grava y barro con lluvia a la superficie base).</summary>
        public SurfaceKind FootstepSurfaceAt(float x, float z, float wetness)
        {
            float s = WaterSurfaceAt(x, z);
            bool water = !float.IsNegativeInfinity(s);
            return SurfaceRules.Footstep(SurfaceAt(x, z), water, water ? s - HeightAt(x, z) : 0f, wetness);
        }

        /// <summary>Altura de la superficie del agua en ese punto (rio o lago); -infinito si no hay agua cerca.</summary>
        public float WaterSurfaceAt(float x, float z)
        {
            float best = WaterLevel;
            var r = Field != null ? Field.River : null;
            if (r != null && r.DistanceTo(x, z, out int seg, out float t) < RiverPath.WaterHalfWidth + 2f) best = Mathf.Max(best, r.WaterAt(seg, t));
            return best;
        }

        /// <summary>Velocidad (m/s) con la que la corriente del rio empuja a quien esta en el agua en ese punto; cero en lagos y en seco.</summary>
        public Vector2 CurrentAt(float x, float z)
        {
            var r = Field != null ? Field.River : null;
            if (r == null || r.DistanceTo(x, z, out int seg, out _) > RiverPath.WaterHalfWidth) return Vector2.zero;
            float exposure = WaterPhysics.CurrentExposure(WaterDepthAt(x, z));
            if (exposure <= 0f) return Vector2.zero;
            var f = r.FlowAt(seg); float v = WaterPhysics.FlowSpeed(f.slope) * exposure;
            return new Vector2(f.dirX * v, f.dirZ * v);
        }

        /// <summary>Profundidad (m) del agua sobre el suelo en ese punto; 0 en seco.</summary>
        public float WaterDepthAt(float x, float z)
        {
            float s = WaterSurfaceAt(x, z);
            if (float.IsNegativeInfinity(s)) return 0f;
            return Mathf.Max(0f, s - HeightAt(x, z));
        }

        public Vector3 CampPosition;
        public Vector3 RuinsCenter;
        public Vector3 PlayerSpawn;
        public Vector3 VehicleSpawn;
        public SiteRegistry Sites = new SiteRegistry();
        public BiomeProfile Biome;
        public float WaterLevel = float.NegativeInfinity;
        public Texture2D MapTexture;
        public Rect MapBounds;
        public Light Sun, Moon;
        public Material Skybox;
        public Transform ShopPoint, TentPoint, FuelPoint, MuseumPoint;
        /// <summary>La mesa de trabajo de la casilla (nivel, mochilas, mejoras de la casa) y la raiz de la casa para cambiar de modelo.</summary>
        public Transform TablePoint, HomeRoot;
        /// <summary>La puerta de la casilla: afuera (entrar) y adentro (salir), y donde queda el jugador al cruzarla.</summary>
        public Transform DoorOutPoint, DoorInPoint, BedInPoint, ShopInPoint;
        public Vector3 HomeEntry, HomeExit;
        public float HomeEntryYaw, HomeExitYaw;
    }
}
