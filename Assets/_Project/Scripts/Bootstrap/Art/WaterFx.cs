using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Fisica del agua del mundo (lagos y rio): el jugador vadea mas lento segun la profundidad y chapotea con gotas y sonido; la camioneta se frena
    /// y levanta una cortina de agua; los objetos sueltos flotan. Todo medido contra la profundidad real del terreno (WorldData.WaterDepthAt).
    /// </summary>
    public sealed class WaterFx : MonoBehaviour
    {
        WorldData _world; Transform _player; Player.PlayerMotor _motor; Vehicle.VehicleController _vehicle; Rigidbody _vehicleRb;
        ParticleSystem _spray; AudioSource _audio; AudioClip[] _splash;
        float _playerDepth, _stride; Vector3 _lastP; float _vehDepth;

        public static float VolumeScale = 1f;

        public void Initialize(WorldData world, Transform player, Player.PlayerMotor motor, Vehicle.VehicleController vehicle)
        {
            _world = world; _player = player; _motor = motor; _vehicle = vehicle;
            _vehicleRb = vehicle != null ? vehicle.GetComponent<Rigidbody>() : null;
            _audio = gameObject.AddComponent<AudioSource>(); _audio.spatialBlend = 0f; _audio.playOnAwake = false;
            _splash = new AudioClip[4];
            for (int i = 0; i < _splash.Length; i++)
            {
                var d = ProceduralSounds.Splash(500 + i);
                _splash[i] = AudioClip.Create("splash" + i, d.Length, 1, ProceduralSounds.Rate, false); _splash[i].SetData(d, 0);
            }
            BuildSpray();
            if (player != null) _lastP = player.position;
        }

        void BuildSpray()
        {
            var go = new GameObject("WaterSpray"); go.transform.SetParent(transform, false);
            _spray = go.AddComponent<ParticleSystem>();
            var main = _spray.main; main.loop = false; main.playOnAwake = false; main.maxParticles = 600;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f); main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f); main.gravityModifier = 1.5f;
            main.startColor = new Color(0.86f, 0.93f, 0.92f, 0.85f);
            var shape = _spray.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 30f; shape.radius = 0.15f; shape.rotation = new Vector3(-90f, 0f, 0f);
            var em = _spray.emission; em.enabled = false;
            var cl = _spray.colorOverLifetime; cl.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            cl.color = g;
            var r = _spray.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(MaterialUtil.ParticleShader()) { color = Color.white, name = "WaterSpray" };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Splash(Vector3 at, float speed, float volume)
        {
            int n = WaterPhysics.SplashDroplets(speed);
            if (n > 0 && _spray != null) { _spray.transform.position = at; _spray.Emit(n); }
            _audio.pitch = 0.9f + Random.value * 0.25f;
            _audio.PlayOneShot(_splash[Random.Range(0, _splash.Length)], Mathf.Clamp01(volume) * VolumeScale);
        }

        void Update()
        {
            if (_world == null || _player == null) return;
            Vector3 p = _player.position;
            float depth = _world.WaterDepthAt(p.x, p.z);
            Vector3 d = p - _lastP; d.y = 0f; _lastP = p;
            float moved = d.magnitude, speed = Time.deltaTime > 0f ? moved / Time.deltaTime : 0f;

            if (_motor != null)
            {
                _motor.SpeedMultiplier = WaterPhysics.WadeFactor(depth);
                var cur = _world.CurrentAt(p.x, p.z); _motor.ExternalVelocity = new Vector3(cur.x, 0f, cur.y);
            }

            bool wasIn = _playerDepth > 0.12f, isIn = depth > 0.12f;
            Vector3 surface = new Vector3(p.x, _world.WaterSurfaceAt(p.x, p.z), p.z);
            if (isIn && !wasIn && moved < 1.5f) Splash(surface, Mathf.Max(2f, speed), 0.55f);
            else if (isIn && moved > 0.0005f && moved < 1.5f)
            {
                _stride += moved;
                if (_stride > 0.85f) { _stride = 0f; Splash(surface + _player.forward * 0.3f, Mathf.Max(1.2f, speed * 0.6f), 0.3f + 0.2f * Mathf.Clamp01(depth)); }
            }
            _playerDepth = depth;
        }

        void FixedUpdate() { PhysicsStep(); }

        /// <summary>Un paso de fisica del agua (publico para que las pruebas de lote, que simulan a mano, lo ejecuten).</summary>
        public void PhysicsStep()
        {
            if (_world == null) return;
            // Objetos sueltos: flotan segun su densidad
            foreach (var pp in PhysicalProp.All)
            {
                if (pp == null || pp.Body == null) continue;
                Vector3 c = pp.Body.worldCenterOfMass;
                float surfaceY = _world.WaterSurfaceAt(c.x, c.z);
                if (_world.WaterDepthAt(c.x, c.z) <= 0.01f) continue;
                float sub = WaterPhysics.Submerged(c.y - surfaceY, pp.Height);
                if (sub <= 0f) continue;
                float acc = WaterPhysics.BuoyantAcceleration(sub, pp.Density) - 9.81f * 0f;
                pp.Body.AddForce(Vector3.up * acc * pp.Body.mass, ForceMode.Force);
                pp.Body.AddForce(-RbCompat.Velocity(pp.Body) * 2.2f * sub * pp.Body.mass, ForceMode.Force);   // el agua frena
                pp.Body.AddTorque(-pp.Body.angularVelocity * 0.6f * sub, ForceMode.Force);
            }
            // Camioneta: el agua la frena y levanta una cortina de gotas
            if (_vehicleRb != null)
            {
                Vector3 vp = _vehicleRb.position;
                float depth = _world.WaterDepthAt(vp.x, vp.z);
                float k = WaterPhysics.VehicleDrag(depth);
                Vector3 v = RbCompat.Velocity(_vehicleRb);
                if (k > 0f) _vehicleRb.AddForce(-new Vector3(v.x, 0f, v.z) * k * _vehicleRb.mass, ForceMode.Force);
                float sp = new Vector3(v.x, 0f, v.z).magnitude;
                Vector3 surface = new Vector3(vp.x, _world.WaterSurfaceAt(vp.x, vp.z), vp.z);
                if (depth > 0.12f && _vehDepth <= 0.12f && sp > 1.5f) Splash(surface + _vehicleRb.transform.forward * 1.2f, sp, Mathf.Clamp01(sp / 9f));
                else if (depth > 0.12f && sp > 2.5f && Time.frameCount % 6 == 0 && _spray != null)
                {
                    _spray.transform.position = surface + _vehicleRb.transform.forward * 1.6f; _spray.Emit(Mathf.Min(16, (int)(sp * 1.5f)));
                }
                _vehDepth = depth;
            }
        }
    }
}
