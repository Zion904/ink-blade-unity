using System.Collections.Generic;
using InkBlade.Input;
using UnityEngine;

namespace InkBlade.Camera
{
    public sealed class LockOnController : MonoBehaviour
    {
        private const float GamepadSwitchThreshold = 0.65f;
        private const float MouseSwitchAccumThreshold = 90f;
        private const float SwitchCooldownSeconds = 0.30f;

        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private Transform lockOrigin;
        [SerializeField] private float reticleSize = 0.18f;

        private readonly List<LockOnCandidate> _candidateBuffer = new List<LockOnCandidate>(16);
        private float _switchCooldown;
        private float _mouseAccumX;
        private GameObject _reticleObj;
        private Material _reticleMat;

        public LockOnTarget CurrentTarget { get; private set; }
        public bool IsLocked => CurrentTarget != null;

        public void Configure(PlayerInputReader reader, Transform origin)
        {
            inputReader = reader;
            lockOrigin = origin;
        }

        private void Awake()
        {
            if (inputReader == null)
            {
                inputReader = GetComponent<PlayerInputReader>();
            }

            if (lockOrigin == null)
            {
                lockOrigin = transform;
            }

            CreateReticle();
        }

        private void OnEnable()
        {
            if (inputReader != null)
            {
                inputReader.OnLockOnPressed += HandleToggleLockOn;
            }
        }

        private void OnDisable()
        {
            if (inputReader != null)
            {
                inputReader.OnLockOnPressed -= HandleToggleLockOn;
            }

            ClearLock();
        }

        private void OnDestroy()
        {
            if (_reticleObj != null)
            {
                Destroy(_reticleObj);
            }

            if (_reticleMat != null)
            {
                Destroy(_reticleMat);
            }
        }

        private void LateUpdate()
        {
            if (_switchCooldown > 0f)
            {
                _switchCooldown -= Time.deltaTime;
            }

            if (CurrentTarget != null)
            {
                var distance = Vector3.Distance(lockOrigin.position, CurrentTarget.LockAnchor.position);
                if (LockOnSelector.ShouldBreakLock(distance, CurrentTarget.IsTargetable))
                {
                    ClearLock();
                }
                else
                {
                    TrySwitchByLookInput();
                }
            }

            UpdateReticle();
        }

        public void ClearLock()
        {
            CurrentTarget = null;
            _mouseAccumX = 0f;
            if (_reticleObj != null)
            {
                _reticleObj.SetActive(false);
            }
        }

        private void HandleToggleLockOn()
        {
            if (CurrentTarget != null)
            {
                ClearLock();
                return;
            }

            var cam = UnityEngine.Camera.main;
            var camForward = cam != null ? cam.transform.forward : transform.forward;
            FillCandidates();
            var idx = LockOnSelector.SelectBestTarget(lockOrigin.position, camForward, _candidateBuffer);
            if (idx >= 0)
            {
                CurrentTarget = LockOnTarget.ActiveTargets[idx];
                _mouseAccumX = 0f;
            }
        }

        private void TrySwitchByLookInput()
        {
            if (inputReader == null || _switchCooldown > 0f)
            {
                return;
            }

            var dir = 0f;
            if (inputReader.IsUsingGamepad)
            {
                _mouseAccumX = 0f;
                var gx = inputReader.GamepadLookInput.x;
                if (Mathf.Abs(gx) >= GamepadSwitchThreshold)
                {
                    dir = gx;
                }
            }
            else
            {
                _mouseAccumX = Mathf.Lerp(_mouseAccumX, 0f, Time.deltaTime * 6f) + inputReader.MouseLookDelta.x;
                if (Mathf.Abs(_mouseAccumX) >= MouseSwitchAccumThreshold)
                {
                    dir = _mouseAccumX;
                    _mouseAccumX = 0f;
                }
            }

            if (Mathf.Abs(dir) < 1e-4f)
            {
                return;
            }

            FillCandidates();
            var currentIndex = LockOnTarget.ActiveTargets.IndexOf(CurrentTarget);
            var cam = UnityEngine.Camera.main;
            var camRight = cam != null ? cam.transform.right : transform.right;
            var nextIdx = LockOnSelector.SelectSwitchTarget(
                lockOrigin.position,
                camRight,
                currentIndex,
                dir,
                _candidateBuffer);

            if (nextIdx >= 0)
            {
                CurrentTarget = LockOnTarget.ActiveTargets[nextIdx];
                _switchCooldown = SwitchCooldownSeconds;
            }
        }

        private void FillCandidates()
        {
            _candidateBuffer.Clear();
            var targets = LockOnTarget.ActiveTargets;
            for (var i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                _candidateBuffer.Add(new LockOnCandidate(target.LockAnchor.position, target.IsTargetable));
            }
        }

        private void CreateReticle()
        {
            _reticleObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _reticleObj.name = "LockOnReticle";
            var col = _reticleObj.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _reticleMat = new Material(shader);
            var vermilion = new Color(0.722f, 0.231f, 0.180f, 1f);
            if (_reticleMat.HasProperty("_BaseColor"))
            {
                _reticleMat.SetColor("_BaseColor", vermilion);
            }
            if (_reticleMat.HasProperty("_Color"))
            {
                _reticleMat.SetColor("_Color", vermilion);
            }

            var renderer = _reticleObj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _reticleMat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _reticleObj.transform.localScale = Vector3.one * reticleSize;
            _reticleObj.SetActive(false);
        }

        private void UpdateReticle()
        {
            if (_reticleObj == null)
            {
                return;
            }

            if (CurrentTarget == null)
            {
                if (_reticleObj.activeSelf)
                {
                    _reticleObj.SetActive(false);
                }
                return;
            }

            if (!_reticleObj.activeSelf)
            {
                _reticleObj.SetActive(true);
            }

            var cam = UnityEngine.Camera.main;
            var anchorPos = CurrentTarget.LockAnchor.position;
            if (cam != null)
            {
                var toCam = (cam.transform.position - anchorPos).normalized;
                _reticleObj.transform.position = anchorPos + toCam * 0.45f;
                _reticleObj.transform.rotation = Quaternion.LookRotation(-toCam, Vector3.up) * Quaternion.Euler(0f, 0f, 45f);
            }
            else
            {
                _reticleObj.transform.position = anchorPos;
                _reticleObj.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            }
        }
    }
}
