using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class TankSpec : DriveSpec
    {
        public TrackTuning Tuning = TrackTuning.Standard;
        public float TrackX;
        public float TrackZ;
        public float TrackLength;
        public float TrackBottomY;
        public int RoadWheels = 7;
        public float WheelRadius = 0.35f;
        public float RoadInset = 0.75f;
        public float EndWheelRaise = 0.22f;
        public float RoadFrontZ = float.NaN;
        public float RoadRearZ = float.NaN;
        public float SprocketRaise = float.NaN;

        public static readonly Dictionary<string, TankSpec> ByPrefab = new Dictionary<string, TankSpec>
        {
            ["MBT1"] = new TankSpec
            {
                Tuning = TrackTuning.Tank,
                Prefab = "MBT1", Prototype = "Leopard 2A7", Mass = 64000f, PowerKw = 1103f, MaxRpm = 2600f, IdleRpm = 700f,
                Gears = new[] { 5.0f, 2.8f, 1.65f, 1.0f }, TopKmh = 80f, ReverseKmh = 31f,
                TrackX = 1.42f, TrackZ = -0.07f, TrackLength = 7.67f, TrackBottomY = -1.355f, CenterOfMassY = -0.35f,
            },
            ["MBT"] = new TankSpec
            {
                Tuning = TrackTuning.Tank,
                Prefab = "MBT", Prototype = "T-90M", Mass = 46500f, PowerKw = 831f, MaxRpm = 2000f, IdleRpm = 800f,
                Gears = new[] { 5.4f, 3.5f, 2.5f, 1.9f, 1.5f, 1.2f, 1.0f }, TopKmh = 85f, ReverseKmh = 5f,
                TrackX = 1.51f, TrackZ = -0.19f, TrackLength = 7.2f, TrackBottomY = -1.535f, CenterOfMassY = -0.45f,
            },
            ["Linebreaker_IFV"] = Bradley("Linebreaker_IFV", "M2A3 Bradley", 30400f, 447f),
            ["Linebreaker_APC"] = Bradley("Linebreaker_APC", "AMPV M1283", 36000f, 503f),
            ["Linebreaker_SAM"] = Bradley("Linebreaker_SAM", "M6 Linebacker", 30000f, 447f),
            ["SPAAG1"] = new TankSpec
            {
                Tuning = TrackTuning.AirDefense,
                Prefab = "SPAAG1", Prototype = "Gepard 1A2", Mass = 47500f, PowerKw = 610f, MaxRpm = 2200f, IdleRpm = 650f,
                Gears = new[] { 4.6f, 2.6f, 1.6f, 1.0f }, TopKmh = 75f, ReverseKmh = 25f,
                TrackX = 1.422f, TrackZ = -0.285f, TrackLength = 7.666f, TrackBottomY = -1.325f, CenterOfMassY = -0.3f,
            },
            ["SPAAG2"] = new TankSpec
            {
                Tuning = TrackTuning.AirDefense,
                Prefab = "SPAAG2", Prototype = "2S38 Derivatsiya-PVO", Mass = 20000f, PowerKw = 368f, MaxRpm = 2600f, IdleRpm = 800f,
                Gears = new[] { 4.4f, 2.5f, 1.6f, 1.0f }, TopKmh = 85f, ReverseKmh = 20f, RoadWheels = 6,
                TrackX = 1.41f, TrackZ = -0.059f, TrackLength = 6.644f, TrackBottomY = -1.291f, CenterOfMassY = -0.4f,
            },
            ["RadarSAM1"] = new TankSpec
            {
                Tuning = TrackTuning.AirDefense,
                Prefab = "RadarSAM1", Prototype = "Tor-M1", Mass = 34000f, PowerKw = 618f, MaxRpm = 2000f, IdleRpm = 800f,
                Gears = new[] { 4.6f, 2.6f, 1.6f, 1.0f }, TopKmh = 75f, ReverseKmh = 15f,
                TrackX = 1.422f, TrackZ = -0.285f, TrackLength = 7.666f, TrackBottomY = -1.529f, CenterOfMassY = -0.5f,
            },
            ["UGVDozer1"] = new TankSpec
            {
                Tuning = TrackTuning.Engineer,
                Prefab = "UGVDozer1", Prototype = "DOK-ING MV-4", Mass = 6000f, PowerKw = 129f, MaxRpm = 2300f, IdleRpm = 900f,
                Gears = new[] { 1.0f }, TopKmh = 40f, ReverseKmh = 20f, RoadWheels = 4, WheelRadius = 0.15f,
                EndWheelRaise = 0.08f, RoadFrontZ = 1.2f, RoadRearZ = -0.8f, SprocketRaise = 0.3f,
                TrackX = 0.684f, TrackZ = 0.003f, TrackLength = 2.951f, TrackBottomY = -0.716f, CenterOfMassY = -0.35f,
            },
            ["Aryx_ADLT_01"] = Frcv("Aryx_ADLT_01", false),
            ["Aryx_FRCV_Artillery"] = Frcv("Aryx_FRCV_Artillery", true),
            ["Aryx_CRVL_1_Recon"] = Serval("Aryx_CRVL_1_Recon"),
            ["Aryx_CRVL_1_Mortar"] = Serval("Aryx_CRVL_1_Mortar"),
            ["Aryx_HeavyCEV"] = new TankSpec
            {
                Tuning = TrackTuning.Engineer,
                Prefab = "Aryx_HeavyCEV", Prototype = "Heavy combat engineer vehicle", Mass = 53000f, PowerKw = 970f, MaxRpm = 2600f, IdleRpm = 700f,
                Gears = new[] { 5.0f, 2.8f, 1.65f, 1.0f }, TopKmh = 80f, ReverseKmh = 15f, RoadWheels = 6,
                TrackX = 1.511f, TrackZ = -0.187f, TrackLength = 7.195f, TrackBottomY = -1.532f, CenterOfMassY = -0.4f,
                RoadFrontZ = 1.978f, RoadRearZ = -2.414f,
            },
        };

        private static TankSpec Frcv(string prefab, bool artillery) => new TankSpec
        {
            Prefab = prefab, Tuning = artillery ? TrackTuning.Carrier : TrackTuning.Light,
            Prototype = artillery ? "M109-class SPH" : "Light tank (27 t)",
            Mass = artillery ? 28000f : 27000f, PowerKw = artillery ? 331f : 405f,
            MaxRpm = artillery ? 2300f : 2400f, IdleRpm = 700f,
            Gears = artillery ? new[] { 4.5f, 3.2f, 2.3f, 1.7f, 1.3f, 1.0f } : new[] { 5.0f, 2.8f, 1.65f, 1.0f },
            TopKmh = 70f, ReverseKmh = artillery ? 15f : 20f,
            TrackX = 1.332f, TrackZ = -0.285f, TrackLength = 7.666f, TrackBottomY = -1.325f, CenterOfMassY = -0.4f,
            RoadFrontZ = 2.115f, RoadRearZ = -2.748f,
        };

        private static TankSpec Serval(string prefab) => new TankSpec
        {
            Prefab = prefab, Tuning = TrackTuning.Light, Prototype = "Light tracked platform",
            Mass = 8000f, PowerKw = 200f, MaxRpm = 2600f, IdleRpm = 800f,
            Gears = new[] { 4.4f, 2.5f, 1.6f, 1.0f }, TopKmh = 87f, ReverseKmh = 20f, RoadWheels = 5,
            TrackX = 0.994f, TrackZ = 0.092f, TrackLength = 4.314f, TrackBottomY = -0.981f, CenterOfMassY = -0.4f,
            RoadFrontZ = 1.498f, RoadRearZ = -1.387f,
        };

        private static TankSpec Bradley(string prefab, string prototype, float mass, float powerKw)
        {
            return new TankSpec
            {
                Tuning = TrackTuning.Carrier,
                Prefab = prefab, Prototype = prototype, Mass = mass, PowerKw = powerKw, MaxRpm = 2600f, IdleRpm = 650f,
                Gears = new[] { 3.2f, 1.75f, 1.0f }, TopKmh = 80f, ReverseKmh = 20f, RoadWheels = 6,
                TrackX = 1.41f, TrackZ = -0.059f, TrackLength = 6.644f, TrackBottomY = -1.291f, CenterOfMassY = -0.4f,
            };
        }
    }

    internal sealed class TrackedDrive : IGroundDrive
    {
        private const float TravelUp = 0.25f;
        private const float TravelDown = Suspension.StaticCompression;
        private const float DampingRatio = 0.5f;
        private const float MaxLoadG = 5f;
        private const float LongSlipScale = 0.25f;
        private const float LateralSlipScale = 0.25f;
        private const float EngineBrake = 0.3f;
        private const float ParkBrake = 0.6f;
        private const float ParkSpeed = 1f;
        private const float PivotYawRate = 0.69f;
        private const float PivotForceBoost = 1.05f;
        private const float MaxLateralAccel = 5.5f;
        private const float SteerForce = 0.88f * 9.81f;
        private const float SteerYawSlack = 0.15f;
        private const float LateralGrip = 1.0f;
        private const float LateralGripMoving = 0.8f;
        private const float LateralGripSpeed = 10f;
        private const float DownhillFrom = 2f;
        private const float DownhillFull = 5f;
        private const float DownhillExtra = 18f / 3.6f;
        private const float SpeedLimitBand = 1.5f;
        private const float LimitBrakeMargin = 0.5f;
        private const int AiRoadWheels = 4;

        private struct Wheel
        {
            public int Side;
            public TrackStation Station;
            public Vector3 Top;
            public float Radius;
            public float Compression;
            public bool Contact;
            public Vector3 RestDeflection;
            public Vector3 Point;
            public Vector3 Normal;
            public float Load;
            public Surface Surface;
            public Grip Grip;
            public TrackTerrain Terrain;
            public Vector3 RelativeVelocity;
            public Vector3 Forward;
            public Rigidbody Support;
            public bool SupportChanged;
            public Vector3 PivotHold;
            public float PivotSpare, PivotSlip;
            public float RollBlend, RollWeight;
        }

        private static readonly Grip[] Grips =
        {
            new Grip(0.70f, 0.030f, 1.00f),
            new Grip(0.70f, 0.100f, 0.96f),
            new Grip(0.80f, 0.070f, 0.90f),
            new Grip(0.80f, 0.060f, 0.86f),
            new Grip(0.75f, 0.080f, 0.92f),
            new Grip(0.85f, 0.050f, 1.00f),
            new Grip(0.68f, 0.075f, 0.80f),
        };

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private readonly float[] _drive = new float[2];
        private readonly float[] _brake = new float[2];
        private readonly float[] _sideLoad = new float[2];
        private TrackBelt[] _belts;
        private readonly float[] _surfaceVotes = new float[Grips.Length];
        private readonly Powertrain _engine = new Powertrain();
        private Wheel[] _wheels;
        private TankSpec _spec;
        private GroundVehicle _vehicle;
        private Rigidbody _rb;
        private float _mass;
        private float _springRate;
        private bool _ai;
        private bool _holdingPivot;
        private float _damping;
        private float _maxLoad;

        public DriveSpec Spec => _spec;
        public TankSpec Tank => _spec;
        public float Mass => _mass;
        public float TopSpeed => _engine.TopSpeed;
        public bool CanPivot => true;
        public Powertrain Engine => _engine;
        public float Speed { get; private set; }
        public bool Grounded { get; private set; }
        public bool OnPaved { get; private set; }
        public Surface Surface { get; private set; }
        public float Brake { get; private set; }
        public int Contacts { get; private set; }
        public float RadarAlt { get; private set; }
        public float TrackSpeedLeft { get; private set; }
        public float TrackSpeedRight { get; private set; }

        public Vector2 ConsumeTravel(float alpha)
            => new Vector2(_belts[0].ConsumeTravel(alpha), _belts[1].ConsumeTravel(alpha));

        public bool Init(GroundVehicle vehicle, Rigidbody rb, bool ai)
        {
            _spec = DriveSpec.For(vehicle) as TankSpec;
            _vehicle = vehicle;
            _rb = rb;
            if (_spec == null || rb == null) return false;
            _mass = _spec.MassOf(vehicle);
            _ai = ai;
            _belts = ai ? null : new TrackBelt[2];
            _holdingPivot = false;
            int count = ai ? Mathf.Min(AiRoadWheels, _spec.RoadWheels) : _spec.RoadWheels;

            TrackStation[] layout = TrackStation.Layout(_spec, count, ai);
            _wheels = new Wheel[2 * layout.Length];
            float r = _spec.WheelRadius;
            int axes = count + 2;
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -_spec.TrackX : _spec.TrackX;
                for (int i = 0; i < layout.Length; i++)
                {
                    TrackStation p = layout[i];
                    int index = TrackStation.Index(i, side, axes, layout.Length);
                    _wheels[index] = new Wheel
                    {
                        Side = side, Station = p, Radius = r,
                        Top = new Vector3(x, _spec.TrackBottomY + r + p.Rise + TravelUp, p.Z)
                    };
                }
            }

            int support = 2 * count;
            _springRate = _mass * Physics.gravity.magnitude / (support * TravelDown);
            _damping = 2f * DampingRatio * Mathf.Sqrt(_springRate * _mass / support);
            _maxLoad = MaxLoadG * _mass * Physics.gravity.magnitude / support;

            _engine.Init(_spec);
            return true;
        }

        public void ApplyBody()
        {
            _rb.mass = _mass;
            _rb.centerOfMass = new Vector3(0f, _spec.CenterOfMassY, 0f);
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0.5f;
        }

        private static bool ShouldPark(bool ai, float throttle, float steer, float relativeSpeed)
            => Mathf.Abs(throttle) < 0.05f && Mathf.Abs(steer) < 0.05f && (ai || relativeSpeed <= ParkSpeed);

        private static float CoastBrake(float relativeSpeed)
            => Mathf.Lerp(1f, EngineBrake, Mathf.InverseLerp(ParkSpeed, 3f, relativeSpeed));

        public void Step(float throttle, float steer)
        {
            float dt = Time.fixedDeltaTime;
            Transform t = _vehicle.transform;
            throttle = Mathf.Clamp(throttle, -1f, 1f);
            steer = Mathf.Clamp(steer, -1f, 1f);

            Vector3 forward = t.forward;
            Vector3 up = t.up;
            Vector3 down = _ai ? Vector3.down : Physics.gravity.normalized;
            float blend = Grip.BlendFactor(dt);
            SampleContacts(t, dt, up, down, blend);
            if (!_ai) BalanceTracks(up, dt);

            Vector3 velocity = _rb.linearVelocity;
            Speed = Vector3.Dot(velocity, forward);
            Vector3 angularVelocity = _rb.angularVelocity;
            float yaw = Vector3.Dot(angularVelocity, up);
            if (_ai)
            {
                TrackSpeedLeft = Speed + yaw * _spec.TrackX;
                TrackSpeedRight = Speed - yaw * _spec.TrackX;
            }
            else
            {
                _belts[0].ClearContacts();
                _belts[1].ClearContacts();
            }

            float[] sideLoad = _sideLoad;
            Array.Clear(sideLoad, 0, sideLoad.Length);
            float relativeSpeedSum = 0f;
            float gradeSum = 0f, rollingForce = 0f;
            bool movingSupport = false;
            int contacts = 0;
            float contactWeight = 0f;
            TrackFootprint footprint = default;
            Vector3 center = _ai ? Vector3.zero : _rb.worldCenterOfMass;
            Vector3 horizontalRight = _ai ? Vector3.zero : Vector3.Cross(forward, down).normalized;
            Vector3 rollUp = _ai ? Vector3.zero : Vector3.Cross(forward, horizontalRight);
            for (int i = 0; i < _wheels.Length; i++)
            {
                ref Wheel w = ref _wheels[i];
                if (!w.Contact) continue;
                contacts++;
                contactWeight += w.Station.Share;
                sideLoad[w.Side] += w.Load;
                if (w.Support != null) movingSupport = true;
                w.Forward = Vector3.ProjectOnPlane(forward, w.Normal).normalized;
                if (!_ai)
                {
                    Vector3 arm = w.Point - center;
                    footprint.Add(w.Side, Vector3.Dot(arm, horizontalRight), -Vector3.Dot(arm, rollUp));
                    Vector3 side = Vector3.Cross(w.Normal, w.Forward);
                    Vector3 relative = w.Support == null ? velocity : velocity - w.Support.GetPointVelocity(center);
                    float longitudinal = Vector3.Dot(w.RelativeVelocity, w.Forward);
                    float loadRatio = w.Load * MaxLoadG / (_maxLoad * w.Station.Share);
                    w.Terrain.Resolve(w.Grip, loadRatio, longitudinal, _belts[w.Side].Spin,
                        Vector3.Dot(down, side), Vector3.Dot(relative, side), blend);
                    gradeSum -= w.Load * Vector3.Dot(down, w.Forward);
                    rollingForce += w.Load * w.Terrain.Rolling;
                    relativeSpeedSum += w.Load * Vector3.ProjectOnPlane(w.RelativeVelocity, w.Normal).magnitude;
                    _belts[w.Side].AddContact(w.Load, longitudinal, w.Terrain.Mu, w.Terrain.Rolling);
                }
            }
            float forecast = _ai || movingSupport ? footprint.Margin
                : footprint.Forecast(Vector3.Dot(angularVelocity, forward), sideLoad[0], sideLoad[1]);
            float driveScale = footprint.DriveScale(forecast);
            float totalLoad = sideLoad[0] + sideLoad[1];
            float relativeSpeed = totalLoad > 0f ? relativeSpeedSum / totalLoad : Mathf.Abs(Speed);
            bool pivot = Mathf.Abs(throttle) < 0.1f && Mathf.Abs(steer) > 0.1f;
            _holdingPivot = !_ai && driveScale >= 1f && pivot && !movingSupport && sideLoad[0] > 0f && sideLoad[1] > 0f
                && PivotTraction.ShouldHold(_holdingPivot, throttle, steer, Vector3.ProjectOnPlane(_rb.linearVelocity, up).magnitude);
            bool parked = (_ai || footprint.Margin > 0f || contacts == 0) && ShouldPark(_ai, throttle, steer, relativeSpeed);
            float demand = Mathf.Max(Mathf.Abs(throttle), Mathf.Abs(steer));
            float spin = _ai || pivot ? 0f : TrackBelt.EngineSpin(throttle, _belts[0].Spin, _belts[1].Spin);
            if (_ai) _engine.Update(throttle, pivot, demand, Speed, spin);
            else
            {
                float weight = _mass * Physics.gravity.magnitude;
                bool supported = !movingSupport && totalLoad > 0.2f * weight && driveScale > 0f;
                _engine.UpdateTrackedAt(Time.time, dt, throttle, pivot, demand, Speed, spin,
                    supported ? gradeSum / totalLoad : 0f, rollingForce, supported ? weight : 0f);
            }

            float[] drive = _drive;
            float[] brake = _brake;
            Array.Clear(drive, 0, drive.Length);
            Array.Clear(brake, 0, brake.Length);
            float engine = 0f;
            bool braking = false;
            if (parked)
            {
                brake[0] = brake[1] = ParkBrake;
            }
            else if (Mathf.Abs(throttle) < 0.05f)
            {
                if (!pivot) brake[0] = brake[1] = _ai ? EngineBrake : CoastBrake(relativeSpeed);
            }
            else if (Mathf.Abs(Speed) > 0.5f && Mathf.Sign(throttle) != Mathf.Sign(Speed))
            {
                brake[0] = brake[1] = Mathf.Abs(throttle);
                braking = true;
            }
            else
            {
                engine = Mathf.Sign(throttle) * _engine.Force(Mathf.Abs(throttle));
                if (!_ai && engine < 0f) engine *= Powertrain.ReverseScale(Speed, _engine.GearSpeed);
                drive[0] = drive[1] = engine * 0.5f;
            }

            float steerForce = TurnForce(steer, Speed, yaw, _mass, pivot, _holdingPivot);
            if (Mathf.Abs(steer) > 0.05f)
            {
                drive[0] += steerForce;
                drive[1] -= steerForce;
                if (!braking) brake[0] = brake[1] = 0f;
            }

            float downhill = Speed > 0f ? Mathf.Asin(Mathf.Clamp(-forward.y, -1f, 1f)) * Mathf.Rad2Deg : 0f;
            float speedLimit = TopSpeed + DownhillExtra * Mathf.Clamp01((downhill - DownhillFrom) / (DownhillFull - DownhillFrom));
            if (Speed > speedLimit)
            {
                for (int s = 0; s < 2; s++)
                {
                    drive[s] = 0f;
                    brake[s] = Mathf.Max(brake[s], Mathf.Clamp01((Speed - speedLimit - LimitBrakeMargin) / 2f));
                }
            }
            else if (Speed > speedLimit - SpeedLimitBand)
            {
                float cut = (speedLimit - Speed) / SpeedLimitBand;
                for (int s = 0; s < 2; s++) drive[s] *= cut;
            }
            if (!_ai)
            {
                if (!parked && !_holdingPivot)
                {
                    TrackTransmission split = TrackTransmission.Split(drive[0] + drive[1],
                        (drive[0] - drive[1]) * 0.5f, brake[0], Speed, _belts[0], _belts[1]);
                    drive[0] = split.Left;
                    drive[1] = split.Right;
                    brake[0] = split.BrakeLeft;
                    brake[1] = split.BrakeRight;
                    float descent = _engine.DescentBrake(_belts[0].Capacity + _belts[1].Capacity);
                    brake[0] = Mathf.Min(1f, brake[0] + descent);
                    brake[1] = Mathf.Min(1f, brake[1] + descent);
                }
                float gearSpeed = _engine.GearSpeed;
                for (int s = 0; s < 2; s++)
                {
                    drive[s] *= driveScale;
                    float freeSpeed = Speed + (s == 0 ? yaw : -yaw) * _spec.TrackX;
                    _belts[s].Prepare(dt, 0.5f * _mass, freeSpeed, gearSpeed, drive[s], brake[s], parked,
                        _holdingPivot || (pivot && Mathf.Abs(Speed) < 1.5f));
                }
            }

            Brake = Mathf.Max(brake[0], brake[1]);
            float restRate = GroundProbe.RestDampingRate(dt);
            PivotTraction traction = default;
            if (_holdingPivot)
            {
                steerForce = 0.5f * (_belts[0].Request - _belts[1].Request);
                Vector3 holdPerNewton = PivotTraction.HoldPerNewton(Physics.gravity, _rb.linearVelocity, restRate, _mass, totalLoad);
                for (int i = 0; i < _wheels.Length; i++)
                {
                    ref Wheel w = ref _wheels[i];
                    if (!w.Contact) continue;
                    w.PivotHold = w.Load * Vector3.ProjectOnPlane(holdPerNewton, w.Normal);
                    w.PivotSlip = w.Grip.Scrub * GroundProbe.Tanh(yaw * w.Top.z / LateralSlipScale);
                    float capacity = w.Terrain.Mu * w.Load * _belts[w.Side].GripFactor;
                    w.PivotSpare = traction.Add(w.Side, capacity, w.PivotHold.magnitude, w.PivotSlip);
                }
            }

            float[] surfaceVotes = _surfaceVotes;
            Array.Clear(surfaceVotes, 0, surfaceVotes.Length);
            float maxStopPerWheel = contactWeight > 0f ? _mass / contactWeight / dt : 0f;
            float lateralGrip = Mathf.Lerp(LateralGrip, LateralGripMoving, Mathf.Abs(Speed) / LateralGripSpeed);
            float traverse = _ai ? 0f : TrackTerrain.Traverse(steer, yaw, sideLoad[0], sideLoad[1], movingSupport);
            for (int i = 0; i < _wheels.Length; i++)
            {
                ref Wheel w = ref _wheels[i];
                if (!w.Contact) continue;
                surfaceVotes[(int)w.Surface] += w.Station.Share;

                Vector3 normal = w.Normal;
                Vector3 fwd = w.Forward;
                Vector3 side = Vector3.Cross(normal, fwd);
                Vector3 v = w.RelativeVelocity;
                float vLong = Vector3.Dot(v, fwd);
                float vLat = Vector3.Dot(v, side);

                Grip grip = w.Grip;
                float limit = (_ai ? grip.Mu : w.Terrain.Mu) * w.Load;
                if (!_ai && !parked) limit *= _belts[w.Side].GripFactor;
                float share = sideLoad[w.Side] > 0f ? w.Load / sideLoad[w.Side] : 0f;

                float fLong = drive[w.Side] * share;
                float fLat = 0f;
                if (parked)
                {
                    float supportedMass = totalLoad > 0f ? _mass * w.Load / totalLoad : 0f;
                    Vector3 friction = GroundProbe.RestFriction(normal, v, Physics.gravity, supportedMass, restRate, dt, limit, ref w.RestDeflection);
                    fLong = Vector3.Dot(friction, fwd);
                    fLat = Vector3.Dot(friction, side);
                }
                else if (_holdingPivot)
                {
                    w.RestDeflection = Vector3.zero;
                    traction.Resolve(w.Side, steerForce, w.PivotSpare, w.PivotSlip, out float thrust, out float drag);
                    fLong = Vector3.Dot(w.PivotHold, fwd) + thrust;
                    fLat = Vector3.Dot(w.PivotHold, side) + drag;
                    _belts[w.Side].ReactPivot(thrust);
                }
                else if (!_ai)
                {
                    w.RestDeflection = Vector3.zero;
                    Vector2 force = _belts[w.Side].Contact(w.Load, limit, vLong, vLat,
                        lateralGrip * grip.ScrubAt(vLat, yaw * w.Top.z),
                        w.Terrain.LateralScale(LateralSlipScale, traverse, vLat), maxStopPerWheel * w.Station.Share);
                    fLong = force.x;
                    fLat = force.y;
                }
                else
                {
                    w.RestDeflection = Vector3.zero;
                    fLong -= brake[w.Side] * limit * GroundProbe.Tanh(vLong / LongSlipScale);
                    fLat = -lateralGrip * grip.Mu * w.Load * GroundProbe.Tanh(vLat / LateralSlipScale);
                    fLong -= grip.Rolling * w.Load * GroundProbe.Tanh(vLong / 0.3f);
                    float stopLong = maxStopPerWheel * Mathf.Abs(vLong);
                    float resist = fLong - drive[w.Side] * share;
                    if (Mathf.Abs(resist) > stopLong) fLong = drive[w.Side] * share + Mathf.Sign(resist) * stopLong;
                    float stopLat = maxStopPerWheel * Mathf.Abs(vLat);
                    if (Mathf.Abs(fLat) > stopLat) fLat = Mathf.Sign(fLat) * stopLat;
                }

                if (_ai || parked || _holdingPivot)
                {
                    float total = Mathf.Sqrt(fLong * fLong + fLat * fLat);
                    if (total > limit && total > 0f)
                    {
                        float k = limit / total;
                        fLong *= k;
                        fLat *= k;
                    }
                }

                _rb.AddForceAtPosition(normal * w.Load + fwd * fLong + side * fLat, w.Point);
            }

            if (!_ai)
            {
                _belts[0].Finish(dt, parked);
                _belts[1].Finish(dt, parked);
                TrackSpeedLeft = _belts[0].Speed;
                TrackSpeedRight = _belts[1].Speed;
            }
            Contacts = contacts;
            Grounded = contacts > 0;
            OnPaved = contacts > 0 && surfaceVotes[(int)Surface.Paved] * 2f >= contactWeight;
            int best = 0;
            for (int s = 1; s < surfaceVotes.Length; s++)
            {
                if (surfaceVotes[s] > surfaceVotes[best]) best = s;
            }
            Surface = (Surface)best;
            RadarAlt = Grounded ? 0f : GroundProbe.Height(t, _rb, t.TransformPoint(new Vector3(0f, _spec.TrackBottomY, _spec.TrackZ)), 200f, _hits);
            EmitContactDust();
        }

        private const float ContactDustInterval = 0.11f;
        private int _dustWheel;
        private float _nextDustTime;

        private void EmitContactDust()
        {
            if (_vehicle == null || _wheels == null || _wheels.Length == 0) return;
            if (!Grounded || OnPaved) return;
            if (_vehicle.speed <= 2f) return;
            if (!GameManager.ShowEffects) return;
            if (Time.time < _nextDustTime) return;
            _nextDustTime = Time.time + ContactDustInterval;
            for (int tries = 0; tries < _wheels.Length; tries++)
            {
                _dustWheel = (_dustWheel + 1) % _wheels.Length;
                Wheel wheel = _wheels[_dustWheel];
                if (!wheel.Contact) continue;
                if (SurfaceMap.AllowsDust(wheel.Surface)) _vehicle.ContactDustParticles(wheel.Point);
                return;
            }
        }

        internal static float TurnForce(float steer, float speed, float yaw, float mass, bool pivot, bool holding)
        {
            float target = steer * MaxYawRate(speed) * (!holding && speed < -0.5f ? -1f : 1f);
            return Mathf.Clamp((target - yaw) / SteerYawSlack, -1f, 1f)
                * SteerForce * mass * 0.5f * (pivot ? PivotForceBoost : 1f);
        }

        private static float MaxYawRate(float speed)
        {
            float v = Mathf.Abs(speed);
            return v < 0.1f ? PivotYawRate : Mathf.Min(PivotYawRate, MaxLateralAccel / v);
        }

        private void BalanceTracks(Vector3 up, float dt)
        {
            int count = _spec.RoadWheels;
            int axes = count + 2;
            int n = _wheels.Length / 2;
            TrackRoll roll = default;
            for (int i = 0; i < n; i++)
            {
                ref Wheel left = ref _wheels[TrackStation.Index(i, 0, axes, n)];
                ref Wheel right = ref _wheels[TrackStation.Index(i, 1, axes, n)];
                left.RollWeight = 0f;
                bool paired = left.Station.Rise == 0f && left.Contact && right.Contact && left.Support == right.Support;
                float alignment = paired ? Vector3.Dot(left.Normal, right.Normal) : 0f;
                float previous = left.SupportChanged || right.SupportChanged ? 0f : left.RollBlend;
                left.RollBlend = TrackRoll.Blend(previous, alignment > TrackRoll.MinAlignment, dt);
                if (left.RollBlend <= 0f) continue;
                float speed = Vector3.Dot(right.RelativeVelocity - left.RelativeVelocity, up);
                left.RollWeight = roll.Add(left.Station.Share, Mathf.Min(left.Compression, TravelUp + TravelDown),
                    Mathf.Min(right.Compression, TravelUp + TravelDown), speed, alignment, left.RollBlend);
            }
            float request = roll.Request(count, _springRate, _damping, _spec.Tuning.AntiRoll);
            if (request == 0f) return;
            for (int i = 0; i < n; i++)
            {
                ref Wheel left = ref _wheels[TrackStation.Index(i, 0, axes, n)];
                if (left.RollWeight <= 0f) continue;
                ref Wheel right = ref _wheels[TrackStation.Index(i, 1, axes, n)];
                float transfer = TrackRoll.Transfer(request, left.RollWeight, left.Load, right.Load, _maxLoad * left.Station.Share);
                left.Load += transfer;
                right.Load -= transfer;
                left.Contact = left.Load > 0f;
                right.Contact = right.Load > 0f;
            }
        }

        private void SampleContacts(Transform t, float dt, Vector3 up, Vector3 down, float blend)
        {
            float travel = TravelUp + TravelDown;
            Vector3 right = _ai ? Vector3.zero : t.right;
            float upright = -Vector3.Dot(up, down);
            for (int i = 0; i < _wheels.Length; i++)
            {
                ref Wheel w = ref _wheels[i];
                float previous = w.Compression;
                bool hadContact = w.Contact;
                if (!hadContact) w.RestDeflection = Vector3.zero;
                w.Contact = false;
                w.Load = 0f;
                Rigidbody previousSupport = w.Support;
                w.Support = null;
                if (!GroundProbe.Cast(t, _rb, t.TransformPoint(w.Top), w.Radius, travel, _hits,
                    out RaycastHit ground, out float distance, minUp: _ai ? -1f : TrackStation.MinUp))
                {
                    w.Compression = 0f;
                    continue;
                }
                w.Compression = travel - distance;
                w.Point = ground.point;
                w.Normal = ground.normal;
                Rigidbody body = ground.collider.attachedRigidbody;
                w.Support = body != null && body != _rb ? body : null;
                bool sameSupport = w.Support == previousSupport;
                w.SupportChanged = !sameSupport;
                if (!sameSupport) w.RestDeflection = Vector3.zero;
                w.RelativeVelocity = _rb.GetPointVelocity(w.Point);
                if (w.Support != null) w.RelativeVelocity -= w.Support.GetPointVelocity(w.Point);
                float approach = _ai ? 0f : TrackStation.Approach(w.RelativeVelocity, up, w.Normal);
                w.Load = w.Station.Load(w.Compression, previous, sameSupport, dt, travel, _springRate, _damping, _maxLoad, approach);
                if (!_ai)
                    w.Load *= TrackFootprint.Support(upright, -Vector3.Dot(w.Normal, down), Vector3.Dot(w.Normal, right));
                w.Contact = w.Load > 0f;
                w.Surface = SurfaceMap.AtContact(ground.point, ground.collider, out float snow);
                Grip target = Grips[(int)w.Surface];
                w.Grip = previous > 0f && sameSupport ? w.Grip.Approach(target, blend) : target;
                if (!_ai)
                {
                    if (previous <= 0f || !sameSupport) w.Terrain = default;
                    w.Terrain.Sample(w.Surface, snow, previous > 0f && sameSupport ? blend : 1f);
                }
            }
        }
    }
}
