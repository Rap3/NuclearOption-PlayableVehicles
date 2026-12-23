using System;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class VehicleCamera
    {
        private const float ProjectileDistance = 0.25f;
        private const float ProjectileLookTau = 0.06f;
        private const float SightLookTau = 0.015f;
        private const float ZoomTransitionSeconds = 0.4f;

        private readonly CameraRig _rig = new CameraRig();
        private readonly CameraShake _shake = new CameraShake();
        private GroundCameraResponse _response;
        private static readonly ErrorThrottle StabilizerErrors = new ErrorThrottle("TurretController.StabilizeTurrets");

        private Unit _vehicle;
        private Camera _cam;
        private float _defaultFov = 60f;
        private float _fovSmooth = 60f;
        private float _magnification = 1f;
        private bool _wasZoomed;
        private bool _wasOptic;
        private float _tauInc;
        private Vector3 _aimOrigin;
        private bool _hasAimOrigin;
        private bool _projectileMode;
        private float _rollSmooth;

        public bool IsZoomed { get; private set; }
        public bool BridgeView => _rig.BridgeView;

        public void ToggleBridgeView()
        {
            _rig.ToggleBridgeView();
        }

        public Ray AimRay { get; private set; }
        public bool HasAimRay { get; private set; }

        public Camera CurrentCamera => _cam;

        public float SightMagnification => _rig.SightZoom;

        public void SetSightMagnification(float magnification)
        {
            _rig.SetSightZoom(magnification);
        }

        public void SetZoomForced(bool forced)
        {
            _rig.ZoomForced = forced;
        }

        public void AddShake(float lowFreqShake, float highFreqShake)
        {
            _shake.Add(lowFreqShake, highFreqShake);
        }

        public void SampleDrive(float speed, float verticalSpeed, bool grounded, float brake,
            Vector3 forward, float mass, float dt)
        {
            if (!_projectileMode)
                _response.Sample(speed, verticalSpeed, grounded, brake, forward, mass, dt);
        }

        public void StopDrive() => _response.StopDrive();

        public void BodyImpact(Vector3 normal, float speed, float impulse)
        {
            if (!_projectileMode) _response.Collision(normal, speed, impulse);
        }

        public void PartDamaged(Vector3 towardPart, float lostHp)
        {
            if (!_projectileMode) _response.Damage(towardPart, lostHp);
        }

        internal static VehicleCamera ActiveView
        {
            get
            {
                if (ShipSession.IsActive) return ShipSession.Camera;
                if (BuildingSession.IsActive) return BuildingSession.Camera;
                return VehicleSession.IsActive ? VehicleSession.ViewCamera : null;
            }
        }

        public static Ray ViewRay(Camera camera)
        {
            VehicleCamera view = ActiveView;
            if (view != null && view.HasAimRay) return view.AimRay;
            return camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        }

        public void Attach(Unit vehicle)
        {
            _vehicle = vehicle;
            _cam = ResolveCamera();
            if (_cam != null) _defaultFov = _cam.fieldOfView;
            _rig.Attach(vehicle, _cam);
            _shake.Attach(vehicle);
            _response = default;
            if (vehicle is GroundVehicle ground)
            {
                VehicleDefinition definition = ground.definition as VehicleDefinition;
                _response.Attach(definition != null ? definition.vehicleType : VehicleType.TRUCK,
                    ground.rb != null ? ground.rb.mass : definition != null ? definition.mass : 0f);
            }

            IsZoomed = false;
            _fovSmooth = _defaultFov;
            _rollSmooth = 0f;
            _magnification = 1f;
            _wasZoomed = false;
            _wasOptic = false;
            _tauInc = 0f;
            _hasAimOrigin = false;
            _projectileMode = false;
            HasAimRay = false;
        }

        public void ProjectileStarted(Vector3 initialVelocity)
        {
            _projectileMode = true;
            _response.ResetMotion();
            _rig.ResetPivot();
            _hasAimOrigin = false;
            if (initialVelocity.sqrMagnitude < 1f) return;
            _rig.SyncLookTo(initialVelocity);
        }

        public void ProjectileEnded()
        {
            if (!_projectileMode) return;
            _projectileMode = false;
            _rig.ResetPivot();
            _hasAimOrigin = false;
        }

        public void Detach()
        {
            if (_cam != null) _cam.fieldOfView = _defaultFov;

            CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
            if (csm != null) csm.desiredFOV = _defaultFov;

            _shake.Detach();
            _response = default;
            _rig.Detach();
            GunSight.RestoreOcclusion();
            GunSight.ResetCache();
            _vehicle = null;
            _cam = null;
            IsZoomed = false;
            HasAimRay = false;
        }

        private static Camera ResolveCamera()
        {
            CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
            if (csm != null && csm.mainCamera != null) return csm.mainCamera;
            return Camera.main;
        }

        public void UpdateCamera()
        {
            if (_vehicle == null) return;
            if (_cam == null)
            {
                _cam = ResolveCamera();
                if (_cam == null) return;
            }

            if (InputGate.MouseLookAllowed && !VehicleRadialMenu.IsOpen) _rig.ReadInput();
            IsZoomed = _rig.IsZoomed;
            _shake.Watch(_vehicle);

            float frameTime = Time.deltaTime;
            float dt = Mathf.Clamp(frameTime, 0f, 0.05f);

            try
            {
                if (_vehicle is GroundVehicle && _vehicle == VehicleSession.Vehicle)
                    VehicleSession.Driver?.Turrets.StabilizeTurrets(dt);
            }
            catch (Exception e)
            {
                StabilizerErrors.Report(e);
            }

            _rig.FollowOriginShift(out Vector3 shift);
            _aimOrigin += shift;

            bool projectile = false;
            Vector3 projectilePos = default;
            Vector3 projectileVel = default;
            if (_projectileMode)
            {
                projectile = ProjectileCam.TryUpdate(dt, out projectilePos, out projectileVel);
                if (!projectile) _projectileMode = false;
            }

            if (IsZoomed != _wasZoomed)
            {
                _tauInc = Mathf.Max(_tauInc, ModConfig.CameraZoomTauInc.Value);
                _wasZoomed = IsZoomed;
            }
            float decay = 0.4f;
            if (_vehicle is GroundVehicle)
            {
                _tauInc = Mathf.Min(_tauInc, ModConfig.CameraZoomTauInc.Value);
                decay = ModConfig.CameraZoomTauInc.Value / ZoomTransitionSeconds;
            }
            _tauInc = Mathf.MoveTowards(_tauInc, 0f, decay * dt);
            Vector3 sightPos = default;
            bool onOptic = !projectile && IsZoomed && !_rig.BinocularHeld &&
                GunSight.TryGetOpticPoint(_vehicle, out sightPos);
            if (onOptic != _wasOptic)
            {
                _rig.ResetOptic();
                if (_vehicle is GroundVehicle) _rig.ResetClearance();
                _wasOptic = onOptic;
                if (onOptic) GunSight.ApplyOcclusion(_vehicle);
                else GunSight.RestoreOcclusion();
            }

            float baseFov = _defaultFov;
            if (!IsZoomed && !projectile && _vehicle is Ship shipForFov && ModConfig.ShipDynamicFov.Value)
            {
                baseFov += Mathf.Clamp01(shipForFov.speed / 25f) * 4.5f;
            }
            float targetFov = IsZoomed ? SightFov(_rig.SightZoom) : baseFov;
            _fovSmooth = _vehicle is GroundVehicle
                ? CameraZoom.StepFov(_fovSmooth, targetFov, dt, ModConfig.CameraZoomTau.Value)
                : Approach(_fovSmooth, targetFov, ModConfig.CameraZoomTau.Value, dt);
            _cam.fieldOfView = _fovSmooth;
            _magnification = _defaultFov > 1f
                ? Mathf.Tan(_defaultFov * Mathf.Deg2Rad * 0.5f) / Mathf.Max(Mathf.Tan(_fovSmooth * Mathf.Deg2Rad * 0.5f), 1e-4f)
                : 1f;

            Vector3 wishDir = _rig.WishDirection;
            if (projectile && projectileVel.sqrMagnitude > 1f)
            {
                wishDir = projectileVel.normalized;
                _rig.SyncLookTo(wishDir);
            }
            float lookTau = projectile
                ? ProjectileLookTau
                : IsZoomed
                    ? SightLookTau
                    : Mathf.Max(ModConfig.CameraLookTau.Value + _tauInc, 1e-4f);
            Vector3 forward = _rig.SmoothLook(wishDir, lookTau, dt, projectile, onOptic);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(forward, right);

            float wishRoll = 0f;
            if (!onOptic && !projectile && _vehicle is Ship shipForRoll && ModConfig.ShipCameraRoll.Value)
            {
                float yawRate = shipForRoll.rb != null ? shipForRoll.rb.angularVelocity.y * Mathf.Rad2Deg : 0f;
                float hullRoll = Mathf.Asin(Mathf.Clamp(Vector3.Dot(shipForRoll.transform.right, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
                wishRoll = Mathf.Clamp(-yawRate * 0.35f + hullRoll * 0.35f, -2.5f, 2.5f);
            }
            _rollSmooth = Approach(_rollSmooth, wishRoll, 0.35f, dt);
            Vector3 rolledUp = Mathf.Abs(_rollSmooth) > 0.01f ? (Quaternion.AngleAxis(_rollSmooth, forward) * up) : up;

            Vector3 pivot = _rig.Pivot(dt, frameTime);
            bool bridge = _rig.IsShip && _rig.BridgeView && !IsZoomed && !projectile;
            Vector3 position;
            Quaternion rotation;
            Vector3 aimOrigin;

            if (projectile)
            {
                position = projectilePos - forward * ProjectileDistance;
                rotation = Quaternion.LookRotation(forward, Vector3.up);
                aimOrigin = position;
                _hasAimOrigin = false;
            }
            else if (IsZoomed)
            {
                if (onOptic && _vehicle is GroundVehicle)
                    sightPos = _rig.GroundOpticPosition(sightPos, frameTime);
                position = onOptic ? sightPos : (_rig.IsShip && _rig.BridgeView ? _rig.BridgePosition(dt) : _rig.ThirdPersonPosition(pivot, forward, up, dt));
                rotation = Quaternion.LookRotation(forward, rolledUp);
                aimOrigin = position;
                _aimOrigin = position;
                _hasAimOrigin = true;
            }
            else
            {
                position = bridge ? _rig.BridgePosition(dt) : _rig.ThirdPersonPosition(pivot, forward, up, dt);
                rotation = Quaternion.LookRotation(forward, rolledUp);
                _aimOrigin = _vehicle is GroundVehicle || !_hasAimOrigin
                    ? position : Approach(_aimOrigin, position, ModConfig.CameraAimTau.Value, dt);
                _hasAimOrigin = true;
                aimOrigin = _aimOrigin;
            }

            AimRay = new Ray(aimOrigin, forward);
            HasAimRay = true;

            float fovRatio = _defaultFov > 1f ? Mathf.Clamp(_fovSmooth / _defaultFov, 0.01f, 1f) : 1f;
            _shake.Tick(dt, fovRatio, out Quaternion shakeRotation, out Vector3 shakeOffset);
            if (_vehicle is GroundVehicle && !projectile)
            {
                Vector3 body = _response.Step(frameTime, forward, right,
                    ModConfig.ShakeScale.Value, ModConfig.ShakeMaxDegrees.Value) * fovRatio;
                if (body.sqrMagnitude > 1e-10f) shakeRotation = Quaternion.Euler(body) * shakeRotation;
            }
            ApplyPose(position + rotation * shakeOffset, rotation * shakeRotation);
        }

        private float SightFov(float magnification)
        {
            float mag = Mathf.Max(magnification, 1f);
            float half = _defaultFov * Mathf.Deg2Rad * 0.5f;
            float fov = 2f * Mathf.Atan(Mathf.Tan(half) / mag) * Mathf.Rad2Deg;
            return Mathf.Clamp(fov, 1f, _defaultFov - 1f);
        }

        private static float Approach(float from, float to, float tau, float dt)
        {
            return Mathf.Lerp(from, to, 1f - Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f)));
        }

        private static Vector3 Approach(Vector3 from, Vector3 to, float tau, float dt)
        {
            return Vector3.Lerp(from, to, 1f - Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f)));
        }

        private void ApplyPose(Vector3 position, Quaternion rotation)
        {
            Transform camT = _cam.transform;
            CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
            Transform rigT = csm != null ? csm.transform : null;
            bool hasSeparateRig = rigT != null && rigT != camT;

            if (hasSeparateRig && !rigT.IsChildOf(camT)) rigT.SetPositionAndRotation(position, rotation);
            camT.SetPositionAndRotation(position, rotation);
            if (hasSeparateRig && rigT.IsChildOf(camT)) rigT.SetPositionAndRotation(position, rotation);
        }
    }
}
