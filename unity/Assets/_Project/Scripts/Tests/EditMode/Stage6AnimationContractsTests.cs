using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace InkBlade.Tests.EditMode
{
    [TestFixture]
    public class Stage6AnimationContractsTests
    {
        private static readonly string[] RequiredHumanoidBones =
        {
            "Hips", "Spine", "Chest", "Head",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot",
            "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightUpperArm", "RightLowerArm", "RightHand"
        };

        [Test]
        public void CharacterFbxModels_HaveValidHumanoidAvatarsAndRequiredBones()
        {
            var paths = new[]
            {
                "Assets/_Project/Art/Characters/Samurai_Player.fbx",
                "Assets/_Project/Art/Characters/Ronin_Enemy.fbx"
            };

            foreach (var path in paths)
            {
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path)
                    .OfType<Avatar>()
                    .FirstOrDefault(a => a != null && a.isHuman && a.isValid);
                Assert.IsNotNull(avatar, $"Missing valid Humanoid Avatar in '{path}'.");

                var mapped = avatar.humanDescription.human.Select(h => h.humanName).ToHashSet();
                foreach (var bone in RequiredHumanoidBones)
                {
                    Assert.IsTrue(mapped.Contains(bone), $"Avatar '{path}' missing required bone '{bone}'.");
                }
            }
        }

        [Test]
        public void AnimatorControllers_HaveValidMotionsAndUpperBodyMaskBlocksLegs()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/_Project/Art/Animations/UpperBody_AvatarMask.mask");
            Assert.IsNotNull(mask);
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root));
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg));
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg));
            Assert.IsTrue(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Body));
            Assert.IsTrue(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm));
            Assert.IsTrue(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm));

            var playerAc = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Art/Animations/AC_SamuraiPlayer.controller");
            var roninAc = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Art/Animations/AC_BambooRonin.controller");
            Assert.IsNotNull(playerAc);
            Assert.IsNotNull(roninAc);
            Assert.GreaterOrEqual(playerAc.layers.Length, 2);
            Assert.AreEqual(mask, playerAc.layers[1].avatarMask);

            foreach (var cs in playerAc.layers[0].stateMachine.states)
            {
                Assert.IsNotNull(cs.state.motion, $"AC_SamuraiPlayer Base state '{cs.state.name}' has null motion.");
            }
            foreach (var cs in roninAc.layers[0].stateMachine.states)
            {
                Assert.IsNotNull(cs.state.motion, $"AC_BambooRonin Base state '{cs.state.name}' has null motion.");
            }
        }

        [Test]
        public void KeyMixamoClips_AreHumanoidAndBakedInPlace()
        {
            var keyFiles = new[]
            {
                "great sword idle.fbx",
                "great sword run.fbx",
                "great sword strafe.fbx",
                "great sword slash.fbx",
                "great sword blocking.fbx",
                "great sword crouching.fbx"
            };

            foreach (var file in keyFiles)
            {
                var path = $"Assets/_Project/Art/Animations/Great Sword Pack/{file}";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                Assert.IsNotNull(importer, $"Missing ModelImporter for '{path}'.");
                Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType, path);
                Assert.IsTrue(importer.clipAnimations.Length > 0, $"No clipAnimations on '{path}'.");

                var clip = importer.clipAnimations[0];
                Assert.IsTrue(clip.lockRootPositionXZ, $"Expected lockRootPositionXZ on '{path}'.");
                Assert.IsTrue(clip.lockRootHeightY, $"Expected lockRootHeightY on '{path}'.");
                Assert.IsTrue(clip.lockRootRotation, $"Expected lockRootRotation on '{path}'.");
            }
        }
    }
}
