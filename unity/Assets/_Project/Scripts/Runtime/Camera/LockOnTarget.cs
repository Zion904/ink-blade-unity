using System.Collections.Generic;
using UnityEngine;

namespace InkBlade.Camera
{
    public sealed class LockOnTarget : MonoBehaviour
    {
        public static readonly List<LockOnTarget> ActiveTargets = new List<LockOnTarget>();

        [SerializeField] private Transform lockAnchor;
        [SerializeField] private bool isTargetable = true;

        public Transform LockAnchor
        {
            get
            {
                if (lockAnchor == null)
                {
                    var found = transform.Find("Camera_LockAnchor");
                    lockAnchor = found != null ? found : transform;
                }
                return lockAnchor;
            }
        }

        public bool IsTargetable
        {
            get => isTargetable && isActiveAndEnabled;
            set => isTargetable = value;
        }

        public void SetLockAnchor(Transform anchor)
        {
            lockAnchor = anchor;
        }

        private void Awake()
        {
            _ = LockAnchor;
        }

        private void OnEnable()
        {
            if (!ActiveTargets.Contains(this))
            {
                ActiveTargets.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveTargets.Remove(this);
        }
    }
}
