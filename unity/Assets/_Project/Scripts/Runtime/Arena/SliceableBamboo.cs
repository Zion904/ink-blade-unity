using System.Collections.Generic;
using UnityEngine;

namespace InkBlade.Arena
{
    public sealed class SliceableBamboo : MonoBehaviour
    {
        public const float DefaultMinCutY = 0.75f;
        public const float DefaultMaxCutY = 1.75f;
        private const float SinkStartSeconds = 3.5f;
        private const float SinkDurationSeconds = 1.2f;

        public static readonly List<SliceableBamboo> AllBamboos = new List<SliceableBamboo>();

        public static int SlicedCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < AllBamboos.Count; i++)
                {
                    if (AllBamboos[i] != null && AllBamboos[i].IsSliced)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        [SerializeField] private float totalHeight = 6.0f;
        [SerializeField] private float diameter = 0.11f;
        [SerializeField] private GameObject intactVisual;
        [SerializeField] private Collider intactCollider;
        [SerializeField] private Material bambooMaterial;
        [SerializeField] private Material bambooCoreMaterial;
        [SerializeField] private Mesh bambooSegmentMesh;

        private GameObject _lowerStump;
        private GameObject _upperDynamic;
        private Rigidbody _upperBody;
        private Collider _upperCollider;
        private float _elapsedSinceSlice;
        private float _sinkStartY;
        private bool _sinking;

        public bool IsSliced { get; private set; }
        public float TotalHeight => totalHeight;
        public float Diameter => diameter;

        public void Configure(
            float height,
            float diam,
            GameObject intact,
            Collider col,
            Material outerMat,
            Material coreMat,
            Mesh segmentMesh = null)
        {
            totalHeight = height;
            diameter = diam;
            intactVisual = intact;
            intactCollider = col;
            bambooMaterial = outerMat;
            bambooCoreMaterial = coreMat;
            bambooSegmentMesh = segmentMesh;
        }

        public static void ComputeSplitHeights(
            float totalHeight,
            float hitWorldY,
            float minCutY,
            float maxCutY,
            out float lowerHeight,
            out float upperHeight)
        {
            var clampedMax = Mathf.Min(maxCutY, totalHeight - 0.5f);
            var clampedMin = Mathf.Min(minCutY, clampedMax);
            lowerHeight = Mathf.Clamp(hitWorldY, clampedMin, clampedMax);
            upperHeight = totalHeight - lowerHeight;
        }

        public static void ResetAll()
        {
            for (var i = 0; i < AllBamboos.Count; i++)
            {
                if (AllBamboos[i] != null)
                {
                    AllBamboos[i].ResetBamboo();
                }
            }
        }

        private void OnEnable()
        {
            if (!AllBamboos.Contains(this))
            {
                AllBamboos.Add(this);
            }
        }

        private void OnDisable()
        {
            AllBamboos.Remove(this);
        }

        private void Update()
        {
            if (!IsSliced || _upperDynamic == null || !_upperDynamic.activeSelf)
            {
                return;
            }

            _elapsedSinceSlice += Time.deltaTime;
            if (!_sinking && _elapsedSinceSlice >= SinkStartSeconds)
            {
                _sinking = true;
                _sinkStartY = _upperDynamic.transform.position.y;
                if (_upperBody != null) _upperBody.isKinematic = true;
                if (_upperCollider != null) _upperCollider.enabled = false;
            }

            if (_sinking)
            {
                var t = Mathf.Clamp01((_elapsedSinceSlice - SinkStartSeconds) / SinkDurationSeconds);
                var p = _upperDynamic.transform.position;
                _upperDynamic.transform.position = new Vector3(p.x, Mathf.Lerp(_sinkStartY, _sinkStartY - 1.25f, t * t), p.z);
                if (t >= 1f)
                {
                    _upperDynamic.SetActive(false);
                }
            }
        }

        public bool Slice(Vector3 hitWorldPoint, Vector3 slashDirection, bool isIaiSlash)
        {
            if (IsSliced)
            {
                return false;
            }

            IsSliced = true;
            _elapsedSinceSlice = 0f;
            _sinking = false;

            var localHitY = hitWorldPoint.y - transform.position.y;
            ComputeSplitHeights(totalHeight, localHitY, DefaultMinCutY, DefaultMaxCutY, out var lowerH, out var upperH);

            if (intactVisual != null) intactVisual.SetActive(false);
            if (intactCollider != null) intactCollider.enabled = false;

            // Static lower stump with exposed core cross-section.
            _lowerStump = CreateSegment("LowerStump", transform, lowerH, 0f, true);

            // Dynamic upper half with bottom core cap and clean rigidbody topple.
            _upperDynamic = new GameObject("UpperHalf");
            _upperDynamic.transform.SetParent(transform, false);
            _upperDynamic.transform.localPosition = new Vector3(0f, lowerH + upperH * 0.5f, 0f);
            _upperDynamic.transform.localRotation = Quaternion.identity;

            CreateBambooBodyMesh(_upperDynamic.transform, upperH);
            CreateCoreCap(_upperDynamic.transform, -upperH * 0.5f - 0.002f);

            var upperCol = _upperDynamic.AddComponent<CapsuleCollider>();
            upperCol.radius = diameter * 0.5f;
            upperCol.height = upperH;
            upperCol.center = Vector3.zero;
            _upperCollider = upperCol;

            _upperBody = _upperDynamic.AddComponent<Rigidbody>();
            _upperBody.mass = 2.4f;
            _upperBody.drag = 0.2f;
            _upperBody.angularDrag = 0.45f;
            _upperBody.collisionDetectionMode = CollisionDetectionMode.Continuous;

            var flatSlash = new Vector3(slashDirection.x, 0f, slashDirection.z);
            if (flatSlash.sqrMagnitude < 1e-4f)
            {
                flatSlash = Vector3.right;
            }
            flatSlash.Normalize();

            var slideSpeed = isIaiSlash ? 1.85f : 1.05f;
            var upPop = isIaiSlash ? 0.95f : 0.40f;
            _upperBody.velocity = flatSlash * slideSpeed + Vector3.up * upPop;

            // Tilt naturally along the slash direction.
            var torqueAxis = Vector3.Cross(Vector3.up, flatSlash).normalized;
            _upperBody.angularVelocity = torqueAxis * (isIaiSlash ? 1.9f : 1.35f);
            return true;
        }

        public void ResetBamboo()
        {
            if (_lowerStump != null)
            {
                Destroy(_lowerStump);
                _lowerStump = null;
            }

            if (_upperDynamic != null)
            {
                Destroy(_upperDynamic);
                _upperDynamic = null;
                _upperBody = null;
                _upperCollider = null;
            }

            if (intactVisual != null) intactVisual.SetActive(true);
            if (intactCollider != null) intactCollider.enabled = true;
            IsSliced = false;
            _elapsedSinceSlice = 0f;
            _sinking = false;
        }

        private GameObject CreateSegment(string name, Transform parent, float height, float baseLocalY, bool capOnTop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, baseLocalY + height * 0.5f, 0f);

            CreateBambooBodyMesh(go.transform, height);
            var capY = capOnTop ? height * 0.5f + 0.002f : -height * 0.5f - 0.002f;
            CreateCoreCap(go.transform, capY);
            return go;
        }

        private void CreateBambooBodyMesh(Transform parent, float height)
        {
            if (bambooSegmentMesh != null)
            {
                var meshGo = new GameObject("Mesh");
                meshGo.transform.SetParent(parent, false);
                var diamScale = diameter / 0.11f;
                // Env_BambooStalk.fbx has origin at bottom (Y=0) and height 1.0m.
                meshGo.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);
                meshGo.transform.localScale = new Vector3(diamScale, height, diamScale);
                meshGo.AddComponent<MeshFilter>().sharedMesh = bambooSegmentMesh;
                var renderer = meshGo.AddComponent<MeshRenderer>();
                if (bambooMaterial != null)
                {
                    renderer.sharedMaterial = bambooMaterial;
                }
                return;
            }

            var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "Mesh";
            cyl.transform.SetParent(parent, false);
            cyl.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            var col = cyl.GetComponent<Collider>();
            if (col != null) Destroy(col);
            if (bambooMaterial != null)
            {
                cyl.GetComponent<MeshRenderer>().sharedMaterial = bambooMaterial;
            }
        }

        private void CreateCoreCap(Transform parent, float localY)
        {
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "BambooCoreCap";
            cap.transform.SetParent(parent, false);
            cap.transform.localPosition = new Vector3(0f, localY, 0f);
            cap.transform.localScale = new Vector3(diameter * 0.96f, 0.003f, diameter * 0.96f);
            var capCol = cap.GetComponent<Collider>();
            if (capCol != null) Destroy(capCol);
            if (bambooCoreMaterial != null)
            {
                cap.GetComponent<MeshRenderer>().sharedMaterial = bambooCoreMaterial;
            }
        }
    }
}
