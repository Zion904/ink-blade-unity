using UnityEngine;

namespace InkBlade.Character
{
    public sealed class CharacterSockets : MonoBehaviour
    {
        public const string HandRWeaponName = "Hand_R_Weapon";
        public const string HipLSheathName = "Hip_L_Sheath";
        public const string ChestTalismanName = "Chest_Talisman";
        public const string CameraLockAnchorName = "Camera_LockAnchor";
        public const string BladeBaseName = "Blade_Base";
        public const string BladeTipName = "Blade_Tip";

        [SerializeField] private Transform handRWeapon;
        [SerializeField] private Transform hipLSheath;
        [SerializeField] private Transform chestTalisman;
        [SerializeField] private Transform cameraLockAnchor;
        [SerializeField] private Transform bladeBase;
        [SerializeField] private Transform bladeTip;

        public Transform HandRWeapon => handRWeapon;
        public Transform HipLSheath => hipLSheath;
        public Transform ChestTalisman => chestTalisman;
        public Transform CameraLockAnchor => cameraLockAnchor;
        public Transform BladeBase => bladeBase;
        public Transform BladeTip => bladeTip;

        public void AutoBindFromHierarchy()
        {
            handRWeapon = FindChildRecursive(transform, HandRWeaponName);
            hipLSheath = FindChildRecursive(transform, HipLSheathName);
            chestTalisman = FindChildRecursive(transform, ChestTalismanName);
            cameraLockAnchor = FindChildRecursive(transform, CameraLockAnchorName);
            bladeBase = FindChildRecursive(transform, BladeBaseName);
            bladeTip = FindChildRecursive(transform, BladeTipName);
        }

        public bool ValidateSockets(out string error)
        {
            if (!CheckSocket(handRWeapon, HandRWeaponName, out error)) return false;
            if (!CheckSocket(hipLSheath, HipLSheathName, out error)) return false;
            if (!CheckSocket(chestTalisman, ChestTalismanName, out error)) return false;
            if (!CheckSocket(cameraLockAnchor, CameraLockAnchorName, out error)) return false;
            if (!CheckSocket(bladeBase, BladeBaseName, out error)) return false;
            if (!CheckSocket(bladeTip, BladeTipName, out error)) return false;
            error = null;
            return true;
        }

        private static bool CheckSocket(Transform socket, string expectedName, out string error)
        {
            if (socket == null)
            {
                error = $"Socket '{expectedName}' is null.";
                return false;
            }

            if (socket.name != expectedName)
            {
                error = $"Socket name mismatch: expected '{expectedName}', got '{socket.name}'.";
                return false;
            }

            error = null;
            return true;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root.name == targetName)
            {
                return root;
            }

            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
