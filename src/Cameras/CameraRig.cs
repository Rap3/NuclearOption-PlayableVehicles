using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class CameraRig
    {
        private const float MinPivotHeight = 2.8f;
        private const float RoofClearance = 1.2f;
        private const float DefaultPitch = 6f;
        private const float MaxPitch = 85f;
        private const float MinDistance = 3.5f;
        private const float MinCollisionDistance = 0.8f;
        private const float GroundClearance = 0.6f;
        private const float HullMargin = 0.4f;
        private const float LoweredPivotClearance = 0.6f;
        private const float PivotDropSpeed = 14f;

        private static readonly RaycastHit[] ObstacleHits = new RaycastHit[24];
        private static readonly RaycastHit[] CrowdedHits = new RaycastHit[128];

        private Unit _vehicle;
        private Rigidbody _rb;
        private Camera _cam;
        private Bounds _hull;
        private float _bodyRadius = 3f;
        private float _pivotHeight = MinPivotHeight;
        private bool _isShip;
        private float _shipDeckHeight;
        private float _shipTopHeight;
        private float _shipMinDist;
        private float _shipMaxDist;
        private Vector3 _bridgeLocal;
        private float _bridgeHeightSmooth;
        private float _bridgeHeightVel;
        private bool _hasBridge;

        private float _yaw;
        private float _pitch = DefaultPitch;
        private float _distance;
        private CameraZoom _zoom;
        private float _sightZoomDefault;
        private float _zoomSpeed;
        private bool _zoomed;
        private bool _binocular;

        private Vector3 _lookDir = Vector3.forward;
        private bool _hasLook;
        private GroundOrbit _orbit;
        private CameraClearance _roof, _arm;
        public float RoofDrop { get; private set; }
        private GroundCameraMotion _motion;
        private GroundCameraMotion _opticMotion;
        public float OpticOffsetY { get; private set; }
        public Vector3 PivotOffset { get; private set; }
        private float _heightSmooth;
        private float _heightVel;
        private bool _hasPivot;
        private const float LeadVelocityTau = 0.25f;
        private Vector3 _leadVelocity;
        private float _distanceMult = 1f;
        private float _pivotDrop;
        private Vector3 _datum;

        public float DefaultFov { get; private set; } = 60f;
        public bool ZoomForced { get; set; }
        public bool IsZoomed => ZoomForced || _zoomed || _binocular;
        public bool BinocularHeld => _binocular;
        public float BodyRadius => _bodyRadius;
        public float CollisionMultiplier => _distanceMult;
        public Vector3 LookDirection => _lookDir;
        public bool IsShip => _isShip;
        public bool BridgeView { get; private set; }

        public void ToggleBridgeView()
        {
            if (!_isShip) return;
            BridgeView = !BridgeView;
            _hasBridge = false;
            ModLog.Notify(BridgeView ? "Bridge view" : "External view");
        }

        private float MinThirdPersonDistance => _isShip ? _shipMinDist : Mathf.Max(MinDistance, _bodyRadius + 2f);
        private float MaxThirdPersonDistance => _isShip ? _shipMaxDist : Mathf.Max(ModConfig.CameraMaxDistance.Value, MinThirdPersonDistance);
        public float SightZoom => _zoom.Current;
        private float BinocularMin => Mathf.Clamp(ModConfig.BinocularZoom.Value, 1f, SightZoomMax);
        private float SightZoomMin => Mathf.Clamp(ModConfig.SightZoomDefault.Value, 1f, SightZoomMax);
        private float SightZoomMax => _isShip
            ? Mathf.Max(ModConfig.SightZoomMax.Value * 2.5f, 25f)
            : Mathf.Max(ModConfig.SightZoomMax.Value, 1f);

        private void SelectZoom()
        {
            if (_zoom.Select(ZoomForced || _zoomed, _binocular, _sightZoomDefault, BinocularMin))
                _zoomSpeed = 0f;
        }

        public void SetSightZoom(float magnification)
        {
            _sightZoomDefault = Mathf.Clamp(magnification, 1f, SightZoomMax);
            _zoom.Set(_sightZoomDefault);
        }

        public void Attach(Unit vehicle, Camera camera)
        {
            ResetPivot();
            _vehicle = vehicle;
            _cam = camera;
            _rb = vehicle.GetComponent<Rigidbody>();
            if (_cam != null) DefaultFov = _cam.fieldOfView;

            float centerOfMass = _rb != null ? _rb.centerOfMass.y : 0f;
            Bounds hull = VehicleGeometry.LocalBounds(vehicle);
            float hullRadius = 0.5f * Mathf.Sqrt(hull.size.x * hull.size.x + hull.size.y * hull.size.y + hull.size.z * hull.size.z);
            _bodyRadius = Mathf.Max(hullRadius, 2f);
            _isShip = vehicle is Ship;
            BridgeView = false;
            _hasBridge = false;
            if (_isShip)
            {
                ShipCameraProfile shipCam = ShipCameraProfiles.Resolve(vehicle, hull, centerOfMass, RoofClearance);
                _shipDeckHeight = shipCam.DeckHeight;
                _shipTopHeight = shipCam.TopHeight;
                _shipMinDist = shipCam.MinDist;
                _shipMaxDist = shipCam.MaxDist;
                _pivotHeight = _shipDeckHeight;
                _bridgeLocal = shipCam.BridgeLocal;
            }
            else
            {
                _pivotHeight = Mathf.Max(MinPivotHeight, hull.max.y - centerOfMass + RoofClearance);
            }
            hull.Expand(HullMargin * 2f);
            _hull = hull;

            _yaw = vehicle.transform.eulerAngles.y;
            _pitch = DefaultPitch;
            _zoomed = false;
            _binocular = false;
            ZoomForced = false;
            _zoomSpeed = 0f;
            _distance = _isShip ? _shipMinDist * 1.1f : MinThirdPersonDistance;
            _sightZoomDefault = Mathf.Clamp(ModConfig.SightZoomDefault.Value, 1f, SightZoomMax);
            _zoom = default;
            SelectZoom();
            _heightSmooth = 0f;
            _heightVel = 0f;
            _bridgeHeightSmooth = 0f;
            _bridgeHeightVel = 0f;
            _datum = Datum.originPosition;
        }

        public void Detach()
        {
            ResetPivot();
            _vehicle = null;
            _rb = null;
            _cam = null;
            _hasBridge = false;
            BridgeView = false;
            _isShip = false;
            _zoomed = false;
            _binocular = false;
        }

        public void ResetPivot()
        {
            ResetOptic();
            ResetClearance();
            _motion = default;
            PivotOffset = Vector3.zero;
            _hasPivot = false;
            _hasLook = false;
        }

        public void ResetClearance()
        {
            _arm = _roof = default;
            RoofDrop = _pivotDrop = 0f;
            _distanceMult = 1f;
        }

        public void SetLook(float yaw, float pitch)
        {
            _yaw += Mathf.DeltaAngle(_yaw, yaw);
            _pitch = Mathf.Clamp(pitch, -ModConfig.CameraMaxLookUp.Value, MaxPitch);
        }

        public void SyncLookTo(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-4f) return;
            Vector3 euler = Quaternion.LookRotation(direction.normalized, Vector3.up).eulerAngles;
            _yaw = euler.y;
            _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        }

        public Vector3 WishDirection => Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward;

        public Vector3 SmoothLook(Vector3 wishDir, float tau, float dt, bool projectile, bool onOptic)
        {
            if (!_hasLook || _lookDir.sqrMagnitude < 1e-6f)
            {
                _orbit.Reset(_yaw, _pitch);
                _lookDir = wishDir;
                _hasLook = true;
                return _lookDir;
            }
            if (!projectile && _vehicle is GroundVehicle)
            {
                _orbit.Step(_yaw, _pitch, tau, dt, !onOptic && ModConfig.CameraLookTau.Value > 0f);
                _lookDir = Quaternion.Euler(_orbit.Pitch, _orbit.Yaw, 0f) * Vector3.forward;
                return _lookDir;
            }
            Quaternion from = Quaternion.LookRotation(_lookDir, Vector3.up);
            Quaternion to = Quaternion.LookRotation(wishDir, Vector3.up);
            float a = 1f - Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f));
            _lookDir = (Quaternion.Slerp(from, to, a) * Vector3.forward).normalized;
            return _lookDir;
        }

        public Vector3 Pivot(float dt, float frameTime)
        {
            Transform vt = _vehicle.transform;
            float pivotH = _pivotHeight;
            if (_isShip)
            {
                float zoomT = Mathf.InverseLerp(_shipMinDist, _shipMaxDist, _distance);
                pivotH = Mathf.Lerp(_shipDeckHeight, _shipTopHeight, zoomT);
            }
            Vector3 now = (_rb != null ? vt.TransformPoint(_rb.centerOfMass) : vt.position) + Vector3.up * pivotH;
            if (_vehicle is GroundVehicle && _rb != null)
            {
                PivotOffset = _motion.Step(now, _rb.linearVelocity, frameTime, ModConfig.CameraTau.Value,
                    ModConfig.CameraAnimTau.Value, ModConfig.CameraAimTau.Value);
                return now + PivotOffset;
            }
            if (_isShip && _rb != null)
            {
                _leadVelocity = Vector3.Lerp(_leadVelocity, _rb.linearVelocity, 1f - Mathf.Exp(-dt / LeadVelocityTau));
                float lag = Mathf.Clamp(_leadVelocity.magnitude * 0.08f, 0f, 3.5f);
                Vector3 flatDir = _leadVelocity.sqrMagnitude > 0.25f
                    ? new Vector3(_leadVelocity.x, 0f, _leadVelocity.z).normalized
                    : Vector3.zero;
                now -= flatDir * lag;
            }
            if (!_hasPivot)
            {
                _leadVelocity = _rb != null ? _rb.linearVelocity : Vector3.zero;
                _heightSmooth = now.y;
                _heightVel = 0f;
                _hasPivot = true;
                return now;
            }

            if (dt > 0f)
                _heightSmooth = Mathf.SmoothDamp(_heightSmooth, now.y, ref _heightVel,
                    Mathf.Max(ModConfig.CameraAnimTau.Value, 1e-3f), Mathf.Infinity, dt);
            return new Vector3(now.x, _heightSmooth, now.z);
        }

        public void ResetOptic()
        {
            _opticMotion = default;
            OpticOffsetY = 0f;
        }

        public Vector3 GroundOpticPosition(Vector3 sight, float dt)
        {
            float offset = _opticMotion.StepOptic(sight, dt, ModConfig.CameraAnimTau.Value, ModConfig.CameraAimTau.Value);
            if (Mathf.Abs(offset) > 0.001f && SphereHit(sight, sight + Vector3.up * offset, 0.02f, out float distance))
                offset = Mathf.Sign(offset) * Mathf.Max(0f, distance - 0.001f);
            OpticOffsetY = offset;
            sight.y += offset;
            return sight;
        }

        public Vector3 ThirdPersonPosition(Vector3 pivot, Vector3 forward, Vector3 up, float dt)
        {
            float distance = _distance * Mathf.Max(ModConfig.VehicleOffsetMultiplier.Value, 0.1f);
            if (_vehicle is GroundVehicle)
                return GroundOrbitPosition(pivot, forward, up, distance, dt);
            Vector3 cameraOffset = -forward * distance;
            Vector3 pivotOffset = up * 0.25f;
            float wishMult = 1f;
            if (distance > 0.01f)
            {
                float radius = ModConfig.CameraCollisionRadius.Value;
                if (SphereHit(pivot, pivot + pivotOffset, radius, out float pivotAlong))
                    pivotOffset = pivotOffset.normalized * Mathf.Max(pivotAlong - radius, 0f);
                Vector3 armStart = pivot + pivotOffset;
                if (SphereHit(armStart, armStart + cameraOffset, radius, out float hitAlong))
                {
                    float usable = Mathf.Max(hitAlong - radius, 0f);
                    wishMult = Mathf.Clamp01(usable / Mathf.Max(cameraOffset.magnitude, 1e-4f));
                }
            }
            float speed = wishMult > _distanceMult ? ModConfig.CameraMoveOutSpeed.Value : ModConfig.CameraMoveInSpeed.Value;
            _distanceMult = MoveTo(_distanceMult, wishMult, speed, dt);
            Vector3 wishPos = pivot + pivotOffset + cameraOffset * _distanceMult;

            Transform vt = _vehicle.transform;
            if (!(_vehicle is Ship) && InsideHull(vt, wishPos))
            {
                Vector3 loweredPivot = pivot;
                loweredPivot.y = Mathf.Min(pivot.y,
                    vt.TransformPoint(new Vector3(0f, _hull.max.y - HullMargin, 0f)).y + LoweredPivotClearance);
                float drop = pivot.y - loweredPivot.y;
                if (drop > 0.05f)
                {
                    Vector3 lowered = loweredPivot + cameraOffset * _distanceMult;
                    if (!InsideHull(vt, lowered))
                    {
                        _pivotDrop = Mathf.Lerp(_pivotDrop, drop, 1f - Mathf.Exp(-PivotDropSpeed * dt));
                        wishPos = lowered;
                    }
                    else
                    {
                        wishPos = pivot + cameraOffset * (MinCollisionDistance / Mathf.Max(distance, 0.01f));
                    }
                }
                else
                {
                    wishPos = pivot + cameraOffset * (MinCollisionDistance / Mathf.Max(distance, 0.01f));
                }
            }
            else
            {
                _pivotDrop = Mathf.Lerp(_pivotDrop, 0f, 1f - Mathf.Exp(-PivotDropSpeed * dt));
            }
            wishPos.y -= _pivotDrop;
            wishPos = KeepAboveGround(wishPos);
            if (_vehicle is Ship)
            {
                float seaMin = Datum.LocalSeaY + 2f;
                if (wishPos.y < seaMin) wishPos.y = seaMin;
            }
            return wishPos;
        }

        private Vector3 GroundOrbitPosition(Vector3 pivot, Vector3 forward, Vector3 up, float distance, float dt)
        {
            float radius = ModConfig.CameraCollisionRadius.Value;
            float moveIn = ModConfig.CameraMoveInSpeed.Value;
            float moveOut = ModConfig.CameraMoveOutSpeed.Value;

            Vector3 anchor = pivot - Vector3.up * (_pivotHeight - 0.6f);
            Vector3 top = pivot + up * 0.25f;
            float rise = Vector3.Distance(anchor, top);
            SphereHit(anchor, top, radius, out float roofHit, true);
            float height = _roof.Step(rise, roofHit, radius, moveIn, moveOut, dt);
            Vector3 start = Vector3.Lerp(anchor, top, height / rise);
            RoofDrop = top.y - start.y;

            SphereHit(start, start - forward * distance, radius, out float wallHit, true);
            float reach = _arm.Step(distance, wallHit, radius, moveIn, moveOut, dt);
            Vector3 end = start - forward * reach;
            Transform root = _vehicle.transform;
            Vector3 localEnd = root.InverseTransformPoint(end);
            float lift = CameraClearance.HullLift(localEnd, _hull.min, _hull.max);
            if (lift > 0f)
            {
                Vector3 lifted = root.TransformPoint(localEnd + Vector3.up * lift);
                if (lifted.y > end.y && !SphereHit(start, lifted, radius, out _, true))
                    end = lifted;
                else
                {
                    float fraction = CameraClearance.BeforeHull(root.InverseTransformPoint(start), localEnd, _hull.min, _hull.max);
                    reach *= fraction;
                    end = start - forward * reach;
                }
            }
            _distanceMult = reach / distance;
            Vector3 raised = KeepAboveGround(end);
            if (raised.y > end.y && SphereHit(end, raised, radius, out float above, true))
                raised.y = end.y + Mathf.Max(0f, above - 0.01f);
            return raised;
        }

        public Vector3 BridgePosition(float dt)
        {
            Transform vt = _vehicle.transform;
            Vector3 target = vt.TransformPoint(_bridgeLocal);
            if (!_hasBridge)
            {
                _bridgeHeightSmooth = target.y;
                _bridgeHeightVel = 0f;
                _hasBridge = true;
            }
            else if (dt > 0f)
            {
                _bridgeHeightSmooth = Mathf.SmoothDamp(_bridgeHeightSmooth, target.y, ref _bridgeHeightVel, 0.06f, Mathf.Infinity, dt);
            }
            float seaMin = Datum.LocalSeaY + 2f;
            float y = Mathf.Max(_bridgeHeightSmooth, seaMin);
            return new Vector3(target.x, y, target.z);
        }

        public void FollowOriginShift(out Vector3 shift)
        {
            Vector3 datum = Datum.originPosition;
            shift = datum - _datum;
            _datum = datum;
            if (shift.sqrMagnitude < 1e-6f) return;
            _motion.ShiftOrigin(shift);
            _opticMotion.ShiftOrigin(shift);
            _heightSmooth += shift.y;
            _bridgeHeightSmooth += shift.y;
        }

        public void ReadInput()
        {
            if (_isShip && InputGate.GameplayInputAllowed && InputGate.KeyDown(ModConfig.ShipBridgeKey.Value))
            {
                ToggleBridgeView();
            }
            _binocular = InputGate.KeyHeld(ModConfig.BinocularKey.Value);
            if (ModConfig.GameViewControls.Value)
            {
                ReadGameActions();
                return;
            }

            _zoomed = Input.GetMouseButton(1);
            SelectZoom();

            float sens = ZoomSensitivityScale();
            _yaw += Input.GetAxis("Mouse X") * ModConfig.MouseSensitivityX.Value * sens;
            _pitch -= Input.GetAxis("Mouse Y") * ModConfig.MouseSensitivityY.Value * sens;
            _pitch = Mathf.Clamp(_pitch, -ModConfig.CameraMaxLookUp.Value, MaxPitch);

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.01f)
            {
                if (IsZoomed)
                {
                    _zoom.Scroll(scroll * 1.5f, SightZoomMin, BinocularMin, SightZoomMax);
                }
                else
                {
                    _distance = Mathf.Clamp(_distance - scroll * 10f, MinThirdPersonDistance, MaxThirdPersonDistance);
                }
            }
        }

        private void ReadGameActions()
        {
            if (InputGate.ActionClicked(GameActions.FreeLook)) _zoomed = !_zoomed;
            SelectZoom();

            float dt = Time.unscaledDeltaTime;
            float rate = ZoomSensitivityScale() * 90f * PlayerSettings.viewSensitivity * dt;
            _yaw += InputGate.ActionAxis(GameActions.PanView) * rate;
            _pitch += InputGate.ActionAxis(GameActions.TiltView) * rate * (PlayerSettings.viewInvertPitch ? -1f : 1f);
            _pitch = Mathf.Clamp(_pitch, -ModConfig.CameraMaxLookUp.Value, MaxPitch);

            _zoomSpeed -= InputGate.ActionAxis(GameActions.ZoomView) * 60f * dt;
            _zoomSpeed = Mathf.Clamp(Mathf.Lerp(_zoomSpeed, 0f, 4f * dt), -10f, 10f);
            if (IsZoomed)
            {
                _zoom.Scroll(-_zoomSpeed * dt * 0.5f, SightZoomMin, BinocularMin, SightZoomMax);
            }
            else
            {
                _distance = Mathf.Clamp(_distance + _zoomSpeed * dt * _bodyRadius, MinThirdPersonDistance, MaxThirdPersonDistance);
            }
        }

        private float ZoomSensitivityScale()
        {
            if (!IsZoomed) return 1f;
            float fov = _cam != null ? _cam.fieldOfView : DefaultFov;
            float halfRad = Mathf.Clamp(fov, 0.5f, 170f) * 0.5f * Mathf.Deg2Rad;
            float baseHalfRad = Mathf.Clamp(DefaultFov, 1f, 170f) * 0.5f * Mathf.Deg2Rad;
            return Mathf.Clamp(Mathf.Tan(halfRad) / Mathf.Tan(baseHalfRad), 0.02f, 1f);
        }

        private bool SphereHit(Vector3 from, Vector3 to, float radius, out float along, bool includeOverlap = false)
        {
            along = float.MaxValue;
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 1e-4f) return false;
            int mask = ~(PhysicsLayers.ExclusionZonesMask | PhysicsLayers.WaterMask);
            RaycastHit[] hits = ObstacleHits;
            int count = Physics.SphereCastNonAlloc(from, radius, delta / length, hits, length,
                mask, QueryTriggerInteraction.Ignore);
            if (includeOverlap && count == hits.Length)
            {
                hits = CrowdedHits;
                count = Physics.SphereCastNonAlloc(from, radius, delta / length, hits, length,
                    mask, QueryTriggerInteraction.Ignore);
            }
            Transform own = _vehicle.transform;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                Collider collider = hit.collider;
                if (collider == null || collider.transform.IsChildOf(own)) continue;
                Rigidbody body = collider.attachedRigidbody;
                if (body != null && !body.isKinematic) continue;
                if (!includeOverlap && hit.distance <= 0f) continue;
                if (hit.distance < along) along = hit.distance;
            }
            return along < float.MaxValue;
        }

        private bool InsideHull(Transform vehicleTransform, Vector3 worldPoint)
        {
            return _hull.Contains(vehicleTransform.InverseTransformPoint(worldPoint));
        }

        internal static Vector3 KeepAboveGround(Vector3 position)
        {
            const float probeHeight = 0.35f;
            Vector3 origin = position + Vector3.up * probeHeight;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit ground, probeHeight + 20f,
                    PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore))
            {
                float minY = ground.point.y + GroundClearance;
                if (position.y < minY) position.y = minY;
            }
            float seaFloor = Datum.LocalSeaY + GroundClearance;
            if (position.y < seaFloor) position.y = seaFloor;
            return position;
        }

        private static float MoveTo(float from, float to, float speed, float dt)
        {
            return Mathf.MoveTowards(from, to, Mathf.Max(speed, 0f) * dt);
        }
    }
}
