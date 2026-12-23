using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class HltTbmPose : MonoBehaviour
    {
        private GroundVehicle _vehicle;
        private Transform _arm, _flap;
        private GameObject _legs;
        private bool _manual;
        private float _armAngle, _flapAngle;

        public static bool Matches(string prefab) => prefab == "HLT-TBM" || prefab == "HLT-TBM-N";

        public static bool StowCopy(GameObject copy)
        {
            Transform root = copy.transform;
            Transform arm = root.Find("upfit/TEL");
            Transform flap = arm != null ? arm.Find("flap") : null;
            Transform legs = root.Find("upfit/legs");
            if (arm == null || flap == null || legs == null || copy.GetComponent<FireControl>() == null)
            {
                ModLog.Warning("Unexpected HLT TBM hierarchy on " + copy.name + ", keeping original pose");
                return false;
            }
            arm.localRotation = flap.localRotation = Quaternion.identity;
            legs.gameObject.SetActive(false);
            return true;
        }

        private void Awake()
        {
            _vehicle = GetComponent<GroundVehicle>();
            _arm = transform.Find("upfit/TEL");
            _flap = _arm.Find("flap");
            _legs = transform.Find("upfit/legs").gameObject;
        }

        public static float Step(float angle, bool deploy, float dt)
            => Mathf.MoveTowards(angle, deploy ? -90f : 0f, 9f * dt);

        public static bool AtTarget(float arm, float flap, bool deploy)
        {
            float target = deploy ? -90f : 0f;
            return Mathf.Abs(arm - target) < 0.001f && Mathf.Abs(flap - target) < 0.001f;
        }

        public static bool Moving(GroundVehicle vehicle)
        {
            if (!vehicle.TryGetComponent<HltTbmPose>(out var pose)) return false;
            bool deploy = VehicleDeploy.IsDeployed(vehicle);
            return !AtTarget(pose._armAngle, pose._flapAngle, deploy)
                || (deploy && (!pose._manual || pose._arm == null || pose._flap == null || pose._legs == null || !pose._legs.activeSelf));
        }

        private void FixedUpdate()
        {
            if (_vehicle == null || _vehicle.disabled || _arm == null || _flap == null || _legs == null) return;
            bool controlled = ControlRegistry.TurretsOverridden(_vehicle);
            bool deploy = controlled && VehicleDeploy.IsDeployed(_vehicle);
            float arm = Mathf.DeltaAngle(0f, _arm.localEulerAngles.x);
            float flap = Mathf.DeltaAngle(0f, _flap.localEulerAngles.x);
            if (!controlled && (!_manual || Mathf.Abs(arm - _armAngle) > 0.1f || Mathf.Abs(flap - _flapAngle) > 0.1f))
            {
                _manual = false;
                _armAngle = arm;
                _flapAngle = flap;
                SetLegs(!AtTarget(arm, flap, false));
                return;
            }
            if (!_manual)
            {
                _armAngle = arm;
                _flapAngle = flap;
            }
            _armAngle = Step(_armAngle, deploy, Time.fixedDeltaTime);
            _flapAngle = Step(_flapAngle, deploy, Time.fixedDeltaTime);
            if (Mathf.Abs(arm - _armAngle) > 0.0001f) _arm.localRotation = Quaternion.Euler(_armAngle, 0f, 0f);
            if (Mathf.Abs(flap - _flapAngle) > 0.0001f) _flap.localRotation = Quaternion.Euler(_flapAngle, 0f, 0f);
            bool raised = !AtTarget(_armAngle, _flapAngle, false);
            SetLegs(deploy || raised);
            _manual = controlled || raised;
        }

        private void SetLegs(bool show)
        {
            if (_legs.activeSelf != show) _legs.SetActive(show);
        }
    }
}
