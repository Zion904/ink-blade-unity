using Cinemachine;
using InkBlade.Input;
using UnityEngine;

namespace InkBlade.Camera
{
    [DefaultExecutionOrder(-100)]
    public sealed class OverShoulderCameraRig : MonoBehaviour
    {
        private const int FreeLookPriority = 10;
        private const int LockOnActivePriority = 20;
        private const int LockOnInactivePriority = 5;

        [SerializeField] private Transform playerLockAnchor;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private CinemachineVirtualCamera freeLookCam;
        [SerializeField] private CinemachineVirtualCamera lockOnCam;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private LockOnController lockOnController;

        [Header("Free Look Tuning")]
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float gamepadYawSpeed = 160f;
        [SerializeField] private float gamepadPitchSpeed = 110f;
        [SerializeField] private float minPitch = -30f;
        [SerializeField] private float maxPitch = 60f;

        [Header("Lock-On Tuning")]
        [SerializeField] private float lockPitchDeg = 13.5f;
        [SerializeField] private float lockTurnSharpness = 12f;

        private float _yaw;
        private float _pitch = 12f;
        private bool _wasLocked;
        private float _shakeAmplitude;
        private float _shakeDuration;
        private float _shakeRemaining;

        public void SnapFreeLookAngles(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            if (cameraPivot != null)
            {
                cameraPivot.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
        }

        public void TriggerShake(float amplitude, float duration)
        {
            if (duration <= 0f || amplitude <= 0f)
            {
                return;
            }

            if (amplitude >= _shakeAmplitude || _shakeRemaining <= 0f)
            {
                _shakeAmplitude = amplitude;
                _shakeDuration = duration;
                _shakeRemaining = duration;
            }
        }

        public void Configure(
            Transform anchor,
            Transform pivot,
            CinemachineVirtualCamera freeCam,
            CinemachineVirtualCamera lockCam,
            PlayerInputReader reader,
            LockOnController lockCtrl)
        {
            playerLockAnchor = anchor;
            cameraPivot = pivot;
            freeLookCam = freeCam;
            lockOnCam = lockCam;
            inputReader = reader;
            lockOnController = lockCtrl;
        }

        private void Start()
        {
            if (cameraPivot != null)
            {
                SyncAnglesFromRotation(cameraPivot.rotation);
            }

            ApplyPriorities(lockOnController != null && lockOnController.IsLocked);
        }

        private void LateUpdate()
        {
            if (playerLockAnchor == null || cameraPivot == null)
            {
                return;
            }

            cameraPivot.position = playerLockAnchor.position;

            var isLocked = lockOnController != null && lockOnController.IsLocked;
            if (isLocked != _wasLocked)
            {
                ApplyPriorities(isLocked);
                if (!isLocked)
                {
                    SyncAnglesFromRotation(cameraPivot.rotation);
                }
                _wasLocked = isLocked;
            }

            if (isLocked)
            {
                UpdateLockedPivot();
            }
            else
            {
                UpdateFreePivot();
            }

            ApplyShakeOffset();
        }

        private void ApplyShakeOffset()
        {
            if (_shakeRemaining <= 0f)
            {
                return;
            }

            _shakeRemaining = Mathf.Max(0f, _shakeRemaining - Time.unscaledDeltaTime);
            var norm = _shakeDuration > 1e-4f ? _shakeRemaining / _shakeDuration : 0f;
            var decay = norm * norm * _shakeAmplitude;
            var t = Time.unscaledTime * 55f;
            var localOffset = new Vector3(
                Mathf.Sin(t * 1.13f) * decay,
                Mathf.Cos(t * 1.71f) * decay * 0.7f,
                0f);
            cameraPivot.position += cameraPivot.rotation * localOffset;
        }

        private void ApplyPriorities(bool isLocked)
        {
            if (freeLookCam != null)
            {
                freeLookCam.Priority = FreeLookPriority;
            }

            if (lockOnCam != null)
            {
                lockOnCam.Priority = isLocked ? LockOnActivePriority : LockOnInactivePriority;
            }
        }

        private void UpdateLockedPivot()
        {
            var toTarget = lockOnController.CurrentTarget.LockAnchor.position - playerLockAnchor.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 1e-4f)
            {
                return;
            }

            var targetYaw = Quaternion.LookRotation(toTarget.normalized, Vector3.up).eulerAngles.y;
            var desiredRot = Quaternion.Euler(Mathf.Clamp(lockPitchDeg, 8f, 18f), targetYaw, 0f);
            var blend = 1f - Mathf.Exp(-lockTurnSharpness * Time.deltaTime);
            cameraPivot.rotation = Quaternion.Slerp(cameraPivot.rotation, desiredRot, blend);
        }

        private void UpdateFreePivot()
        {
            if (inputReader != null)
            {
                var mouse = inputReader.MouseLookDelta;
                var stick = inputReader.GamepadLookInput;

                _yaw += mouse.x * mouseSensitivity;
                _pitch -= mouse.y * mouseSensitivity;

                _yaw += stick.x * gamepadYawSpeed * Time.deltaTime;
                _pitch -= stick.y * gamepadPitchSpeed * Time.deltaTime;
            }

            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            cameraPivot.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        private void SyncAnglesFromRotation(Quaternion rotation)
        {
            var euler = rotation.eulerAngles;
            _yaw = euler.y;
            var pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }
    }
}
