using System;
using UnityEngine;
using HuesoOxido.Core;

namespace HuesoOxido.Camera
{
    /// <summary>
    /// Camara del jugador. DECISION DE DISEÑO: a pie el juego es solo en PRIMERA PERSONA (<see cref="firstPersonOnly"/>, activado). En el vehiculo
    /// se elige con V entre la CABINA (puesto del conductor) y la camara EXTERIOR de seguimiento, al estilo de los juegos de conduccion; se recuerda
    /// la eleccion. El codigo de tercera persona a pie (camara al hombro con colision) se conserva apagado por si mas adelante hay multijugador.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour, IViewState
    {
        [Header("Modo")]
        [SerializeField] bool firstPersonOnly = true;
        [Header("Tercera persona (apagada)")]
        [SerializeField] float thirdDistance = 3.1f;
        [SerializeField] float shoulderOffset = 0.55f;
        [SerializeField] float thirdHeightBoost = 0.18f;
        [SerializeField] float collisionRadius = 0.25f;
        [SerializeField] float followSharpness = 16f;
        [Header("Primera persona")]
        [SerializeField] float firstForward = 0.12f;
        [Header("Transicion y FOV")]
        [SerializeField] float blendTime = 0.22f;
        [SerializeField] float thirdFov = 62f;
        [SerializeField] float firstFov = 72f;

        UnityEngine.Camera _cam;
        GameInput _input;
        LookController _look;
        Transform _target;
        Func<float> _pivotHeight;
        IBodyVisibility _body;
        Transform _playerRoot;
        Func<float> _playerEye;
        float _fpWeight, _fpVelocity, _tpDistance;
        bool _vehicleMode;
        float _vehicleDistance = 6.5f;
        ViewMode _wanted = ViewMode.ThirdPerson;
        bool _vehicleFirst, _hasCabin;
        Vector3 _vehicleEye;
        float _lastVehicleYaw;

        public ViewMode Mode => _wanted;
        public float FirstPersonWeight => _fpWeight;
        public UnityEngine.Camera Camera => _cam;
        public event Action<ViewMode> ModeChanged;

        public void Initialize(UnityEngine.Camera cam, GameInput input, LookController look,
                               Transform player, Func<float> playerEyeHeight, IBodyVisibility body)
        {
            _cam = cam; _input = input; _look = look; _body = body;
            _playerRoot = player; _playerEye = playerEyeHeight;
            _target = player; _pivotHeight = playerEyeHeight;
            _tpDistance = thirdDistance;
            _cam.nearClipPlane = 0.05f;
            if (firstPersonOnly) _wanted = ViewMode.FirstPerson;
            _fpWeight = _wanted == ViewMode.FirstPerson ? 1f : 0f;
        }

        public void SetMode(ViewMode mode)
        {
            if (firstPersonOnly && mode != ViewMode.FirstPerson) return;
            if (_vehicleMode && !_vehicleFirst && mode == ViewMode.FirstPerson) return;
            if (_wanted == mode) return;
            _wanted = mode;
            ModeChanged?.Invoke(mode);
        }

        /// <summary>
        /// Sube al vehiculo. En primera persona (el modo del juego) la camara va en el puesto del conductor (<paramref name="driverEyeLocal"/>, en el
        /// espacio del vehiculo) y la vista gira junto con el vehiculo; sin ese dato se usa la camara de seguimiento en tercera persona.
        /// </summary>
        public void EnterVehicle(Transform vehicle, float distance, Vector3? driverEyeLocal = null)
        {
            _vehicleMode = true;
            _target = vehicle;
            _vehicleDistance = distance;
            _pivotHeight = () => 1.7f;
            if (driverEyeLocal.HasValue)
            {
                _vehicleEye = driverEyeLocal.Value;
                _hasCabin = true;
                SetVehicleCamera(LoadCabinPreference());
                return;
            }
            _hasCabin = false;
            SetVehicleCamera(false);
        }

        const string CabinPrefKey = "ht_vehicle_cabin";
        static bool LoadCabinPreference() { try { return PlayerPrefs.GetInt(CabinPrefKey, 1) != 0; } catch (Exception) { return true; } }
        static void SaveCabinPreference(bool cabin) { try { PlayerPrefs.SetInt(CabinPrefKey, cabin ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { } }

        /// <summary>Cabina (puesto del conductor) o exterior (seguimiento). Si el vehiculo no tiene puesto de conductor definido, siempre exterior.</summary>
        void SetVehicleCamera(bool cabin)
        {
            cabin &= _hasCabin;
            _vehicleFirst = cabin;
            if (cabin)
            {
                _lastVehicleYaw = _target.eulerAngles.y;
                _look.SetRotation(_lastVehicleYaw, 6f);
                _wanted = ViewMode.FirstPerson; _fpWeight = 1f; _fpVelocity = 0f;
            }
            else
            {
                if (_wanted != ViewMode.ThirdPerson) { _wanted = ViewMode.ThirdPerson; ModeChanged?.Invoke(_wanted); }
                _fpWeight = 0f; _fpVelocity = 0f;
                _look.SetRotation(_target.eulerAngles.y, 12f);
            }
        }

        public bool VehicleCabinView => _vehicleMode && _vehicleFirst;

        public void ExitVehicle()
        {
            _vehicleMode = false; _vehicleFirst = false;
            if (firstPersonOnly) { _wanted = ViewMode.FirstPerson; _fpWeight = 1f; _fpVelocity = 0f; }
            _target = _playerRoot;
            _pivotHeight = _playerEye;
        }

        readonly HuesoOxido.Core.LandingKick _kick = new HuesoOxido.Core.LandingKick();

        /// <summary>Aterrizaje: baja la vista un instante segun la velocidad del impacto.</summary>
        public void OnLanded(float impactSpeed) => _kick.Hit(impactSpeed);

        void LateUpdate()
        {
            if (_cam == null || _target == null || _look == null) return;
            float dt = Time.deltaTime;

            if (_input != null && _input.ToggleViewPressed)
            {
                if (_vehicleMode && _hasCabin) { bool cabin = !_vehicleFirst; SetVehicleCamera(cabin); SaveCabinPreference(cabin); }     // V en el vehiculo: cabina <-> exterior
                else if (!firstPersonOnly) SetMode(_wanted == ViewMode.ThirdPerson ? ViewMode.FirstPerson : ViewMode.ThirdPerson);
            }

            if (_vehicleFirst)
            {
                // Puesto del conductor: la mirada gira con el vehiculo (la cabeza va "pegada" a la cabina) y el jugador puede mirar alrededor
                float vy = _target.eulerAngles.y;
                _look.SetRotation(_look.Yaw + Mathf.DeltaAngle(_lastVehicleYaw, vy), _look.Pitch);
                _lastVehicleYaw = vy;
                _fpWeight = 1f; _fpVelocity = 0f;
                transform.position = _target.TransformPoint(_vehicleEye);
                transform.rotation = Quaternion.Euler(_look.Pitch, _look.Yaw, 0f);
                _cam.fieldOfView = firstFov;
                _body?.SetVisible(false);
                return;
            }

            float goal = _wanted == ViewMode.FirstPerson ? 1f : 0f;
            _fpWeight = Mathf.SmoothDamp(_fpWeight, goal, ref _fpVelocity, blendTime);
            if (Mathf.Abs(_fpWeight - goal) < 0.002f) _fpWeight = goal;

            var rot = Quaternion.Euler(_look.Pitch, _look.Yaw, 0f);
            Vector3 pivot = _target.position + Vector3.up * _pivotHeight();

            float dist = _vehicleMode ? _vehicleDistance : thirdDistance;
            float shoulder = _vehicleMode ? 0f : shoulderOffset;
            Vector3 offset = rot * new Vector3(shoulder, thirdHeightBoost, -dist);
            float desired = offset.magnitude;
            Vector3 dir = offset / Mathf.Max(0.0001f, desired);

            float allowed = desired;
            if (Physics.SphereCast(pivot, collisionRadius, dir, out RaycastHit hit, desired, ~0, QueryTriggerInteraction.Ignore))
                allowed = Mathf.Max(0.35f, hit.distance - 0.05f);

            // Se acerca de golpe (para no atravesar paredes) y se aleja suavemente.
            _tpDistance = allowed < _tpDistance ? allowed : Mathf.Lerp(_tpDistance, allowed, 1f - Mathf.Exp(-followSharpness * dt * 0.5f));

            Vector3 thirdPos = pivot + dir * _tpDistance;
            Vector3 firstPos = pivot + rot * new Vector3(0f, 0f, firstForward);
            transform.position = Vector3.Lerp(thirdPos, firstPos, Mathf.SmoothStep(0f, 1f, _fpWeight));
            transform.rotation = rot;
            _cam.fieldOfView = Mathf.Lerp(thirdFov, firstFov, _fpWeight);
            _kick.Tick(dt);
            if (_kick.Offset != 0f) transform.position += Vector3.up * (_kick.Offset * _fpWeight);

            _body?.SetVisible(_vehicleMode ? true : _fpWeight < 0.7f);
        }
    }
}
