using UnityEngine;

namespace InkBlade.Combat
{
    public sealed class CombatDummy : MonoBehaviour
    {
        private const float SwayDuration = 0.18f;

        private Quaternion _restRotation;
        private Quaternion _targetSwayRotation;
        private float _swayRemaining;

        public int HitCount { get; private set; }
        public int TotalHpDamage { get; private set; }
        public int TotalPostureDamage { get; private set; }
        public int TotalInternalInjury { get; private set; }

        private void Awake()
        {
            _restRotation = transform.localRotation;
            _targetSwayRotation = _restRotation;
        }

        public void ReceiveHit(int hpDamage, int postureDamage, int internalInjury, Vector3 hitDirection, bool isHeavy)
        {
            HitCount++;
            TotalHpDamage += hpDamage;
            TotalPostureDamage += postureDamage;
            TotalInternalInjury += internalInjury;

            var flatDir = new Vector3(hitDirection.x, 0f, hitDirection.z);
            if (flatDir.sqrMagnitude < 1e-4f)
            {
                flatDir = -transform.forward;
            }
            flatDir.Normalize();

            var localDir = Quaternion.Inverse(_restRotation) * flatDir;
            var tiltDeg = isHeavy ? 14f : 8f;
            var tiltAxis = Vector3.Cross(Vector3.up, localDir).normalized;
            _targetSwayRotation = _restRotation * Quaternion.AngleAxis(tiltDeg, tiltAxis);
            _swayRemaining = SwayDuration;
        }

        private void Update()
        {
            if (_swayRemaining <= 0f)
            {
                return;
            }

            _swayRemaining = Mathf.Max(0f, _swayRemaining - Time.deltaTime);
            var norm = _swayRemaining / SwayDuration;
            // Quick snap back, then damped spring return to rest rotation.
            var spring = Mathf.Sin(norm * Mathf.PI);
            transform.localRotation = Quaternion.Slerp(_restRotation, _targetSwayRotation, spring);
        }
    }
}
