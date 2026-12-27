using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace InkBlade.Editor
{
    public static class Stage6AnimatorBuilder
    {
        public const string AnimationsDir = "Assets/_Project/Art/Animations";
        public const string MixamoDir = AnimationsDir + "/Great Sword Pack";
        public const string UpperBodyMaskPath = AnimationsDir + "/UpperBody_AvatarMask.mask";
        public const string PlayerControllerPath = AnimationsDir + "/AC_SamuraiPlayer.controller";
        public const string RoninControllerPath = AnimationsDir + "/AC_BambooRonin.controller";

        private struct LocomotionClips
        {
            public AnimationClip ForwardRun;
            public AnimationClip BackwardMove;
            public bool ReverseBackward;
            public AnimationClip StrafeLeft;
            public AnimationClip StrafeRight;
            public bool MirrorStrafeRight;
        }

        [MenuItem("InkBlade/Build Stage 6 Animator Controllers")]
        public static void BuildAllAnimators()
        {
            var mask = CreateOrUpdateUpperBodyMask();
            var loco = ProbeAndSelectLocomotionClips();
            BuildPlayerController(mask, loco);
            BuildRoninController(loco);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage6AnimatorBuilder] Generated UpperBody_AvatarMask, AC_SamuraiPlayer, and AC_BambooRonin.");
        }

        private static AvatarMask CreateOrUpdateUpperBodyMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
            if (mask == null)
            {
                mask = new AvatarMask { name = "UpperBody_AvatarMask" };
                AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
            }

            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);

            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);

            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static LocomotionClips ProbeAndSelectLocomotionClips()
        {
            var strafes = new[]
            {
                LoadClip("great sword strafe.fbx"),
                LoadClip("great sword strafe (2).fbx"),
                LoadClip("great sword strafe (3).fbx"),
                LoadClip("great sword strafe (4).fbx")
            };
            var walks = new[]
            {
                LoadClip("great sword walk.fbx"),
                LoadClip("great sword walk (2).fbx")
            };
            var runs = new[]
            {
                LoadClip("great sword run.fbx"),
                LoadClip("great sword run (2).fbx")
            };

            foreach (var c in strafes.Concat(walks).Concat(runs))
            {
                var d = ReadRootDelta(c);
                Debug.Log($"[Stage6AnimatorBuilder] MotionProbe: {c.name} avg=({c.averageSpeed.x:F2},{c.averageSpeed.z:F2}) rootDelta=({d.x:F2},{d.z:F2}) len={c.length:F2}s");
            }

            // Pick forward run with largest positive Z velocity/delta.
            var forwardRun = runs.OrderByDescending(c => MotionScoreZ(c)).First();

            // Pick backward clip with most negative Z; fallback to reversed walk.
            var allBackCandidates = walks.Concat(runs).Concat(strafes).ToArray();
            var bestBack = allBackCandidates.OrderBy(c => MotionScoreZ(c)).First();
            var backZ = MotionScoreZ(bestBack);
            var reverseBack = backZ > -0.05f;
            var backwardMove = reverseBack ? walks[0] : bestBack;

            // Pick left/right strafes from horizontal X velocity/delta.
            var bestLeft = strafes.OrderBy(c => MotionScoreX(c)).First();
            var bestRight = strafes.OrderByDescending(c => MotionScoreX(c)).First();
            var mirrorRight = MotionScoreX(bestRight) < 0.05f;
            var strafeRight = mirrorRight ? bestLeft : bestRight;

            Debug.Log($"[Stage6AnimatorBuilder] Selected Locomotion: Fwd={forwardRun.name}, Back={backwardMove.name}(rev={reverseBack},scoreZ={backZ:F2}), L={bestLeft.name}(scoreX={MotionScoreX(bestLeft):F2}), R={strafeRight.name}(mirror={mirrorRight},scoreX={MotionScoreX(bestRight):F2})");

            return new LocomotionClips
            {
                ForwardRun = forwardRun,
                BackwardMove = backwardMove,
                ReverseBackward = reverseBack,
                StrafeLeft = bestLeft,
                StrafeRight = strafeRight,
                MirrorStrafeRight = mirrorRight
            };
        }

        private static float MotionScoreX(AnimationClip clip)
        {
            var d = ReadRootDelta(clip);
            return Mathf.Abs(clip.averageSpeed.x) > 0.01f ? clip.averageSpeed.x : d.x;
        }

        private static float MotionScoreZ(AnimationClip clip)
        {
            var d = ReadRootDelta(clip);
            return Mathf.Abs(clip.averageSpeed.z) > 0.01f ? clip.averageSpeed.z : d.z;
        }

        private static Vector3 ReadRootDelta(AnimationClip clip)
        {
            float dx = 0f, dy = 0f, dz = 0f;
            var bindings = AnimationUtility.GetCurveBindings(clip);
            foreach (var b in bindings)
            {
                var p = b.propertyName;
                if (p != "RootT.x" && p != "RootT.y" && p != "RootT.z" &&
                    p != "MotionT.x" && p != "MotionT.y" && p != "MotionT.z")
                {
                    continue;
                }

                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length < 2)
                {
                    continue;
                }

                var delta = curve.keys[curve.length - 1].value - curve.keys[0].value;
                if (p.EndsWith(".x", StringComparison.Ordinal)) dx = Mathf.Abs(delta) > Mathf.Abs(dx) ? delta : dx;
                else if (p.EndsWith(".y", StringComparison.Ordinal)) dy = Mathf.Abs(delta) > Mathf.Abs(dy) ? delta : dy;
                else if (p.EndsWith(".z", StringComparison.Ordinal)) dz = Mathf.Abs(delta) > Mathf.Abs(dz) ? delta : dz;
            }
            return new Vector3(dx, dy, dz);
        }

        private static void BuildPlayerController(AvatarMask upperBodyMask, LocomotionClips loco)
        {
            RecreateController(PlayerControllerPath, out var controller);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsLocked", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGuarding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

            // Layer 0: Base Layer (8-dir Blend Tree + full-body combat states)
            var baseSm = controller.layers[0].stateMachine;
            var locoState = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
            ConfigureLocomotionTree(tree, LoadClip("great sword idle.fbx"), loco);
            baseSm.defaultState = locoState;

            AddActionState(baseSm, "Dash", LoadClip("great sword slide attack.fbx"), 1.45f, locoState);
            AddActionState(baseSm, "Jump", LoadClip("great sword jump.fbx"), 1.15f, locoState);

            var l1 = LoadClip("great sword slash.fbx");
            var l2 = LoadClip("great sword slash (2).fbx");
            var l3 = LoadClip("great sword slash (3).fbx");
            AddActionState(baseSm, "Light_1", l1, Mathf.Clamp(l1.length / 0.45f, 1.15f, 2.0f), locoState);
            AddActionState(baseSm, "Light_2", l2, Mathf.Clamp(l2.length / 0.45f, 1.15f, 2.0f), locoState);
            AddActionState(baseSm, "Light_3", l3, Mathf.Clamp(l3.length / 0.65f, 1.10f, 1.85f), locoState);

            AddLoopState(baseSm, "Iai_Charge", LoadClip("great sword crouching.fbx"), 1.0f);
            AddActionState(baseSm, "Iai_DrawSlash", LoadClip("great sword slash (5).fbx"), 1.55f, locoState);
            AddActionState(baseSm, "Golden_Counter", LoadClip("great sword slash (4).fbx"), 1.35f, locoState);
            AddActionState(baseSm, "Talisman_Dash", LoadClip("spell cast.fbx"), 1.40f, locoState);
            AddActionState(baseSm, "Mikiri_Counter", LoadClip("great sword kick.fbx"), 1.35f, locoState);
            AddActionState(baseSm, "HeadStomp_Counter", LoadClip("great sword jump attack.fbx"), 1.30f, locoState);
            AddActionState(baseSm, "Deathblow_Issen", LoadClip("great sword high spin attack.fbx"), 1.35f, locoState);
            AddActionState(baseSm, "Stagger", LoadClip("great sword impact.fbx"), 1.15f, locoState);
            AddLoopState(baseSm, "Dead", LoadClip("two handed sword death.fbx"), 1.0f);

            // Layer 1: UpperBody Guard (masked to torso/head/arms so legs keep stepping freely)
            controller.AddLayer("UpperBody Guard");
            var layers = controller.layers;
            layers[1].defaultWeight = 0f;
            layers[1].avatarMask = upperBodyMask;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            controller.layers = layers;

            var upperSm = controller.layers[1].stateMachine;
            var emptyState = upperSm.AddState("Upper_Empty");
            emptyState.motion = null;
            upperSm.defaultState = emptyState;

            var guardState = upperSm.AddState("Upper_Guard");
            guardState.motion = LoadClip("great sword blocking.fbx");
            guardState.speed = 1.0f;

            var deflectState = upperSm.AddState("Upper_DeflectImpact");
            deflectState.motion = LoadClip("great sword blocking (2).fbx");
            deflectState.speed = 1.25f;

            var toGuard = deflectState.AddTransition(guardState);
            toGuard.hasExitTime = true;
            toGuard.exitTime = 0.85f;
            toGuard.duration = 0.08f;
            toGuard.AddCondition(AnimatorConditionMode.If, 0f, "IsGuarding");

            var toEmpty = deflectState.AddTransition(emptyState);
            toEmpty.hasExitTime = true;
            toEmpty.exitTime = 0.85f;
            toEmpty.duration = 0.08f;
            toEmpty.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGuarding");

            EditorUtility.SetDirty(controller);
        }

        private static void BuildRoninController(LocomotionClips loco)
        {
            RecreateController(RoninControllerPath, out var controller);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

            var baseSm = controller.layers[0].stateMachine;
            var locoState = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
            ConfigureLocomotionTree(tree, LoadClip("great sword idle (2).fbx"), loco);
            baseSm.defaultState = locoState;

            AddActionState(baseSm, "Combo_2_Hit1", LoadClip("great sword slash.fbx"), 1.35f, locoState);
            AddActionState(baseSm, "Combo_2_Hit2", LoadClip("great sword slash (2).fbx"), 1.35f, locoState);
            AddActionState(baseSm, "DelayedHeavy", LoadClip("great sword attack.fbx"), 0.85f, locoState);
            AddActionState(baseSm, "Perilous_Thrust", LoadClip("great sword slide attack.fbx"), 1.15f, locoState);
            AddActionState(baseSm, "Perilous_Sweep", LoadClip("great sword high spin attack.fbx"), 1.15f, locoState);
            AddActionState(baseSm, "Stagger", LoadClip("great sword impact (2).fbx"), 1.15f, locoState);
            AddLoopState(baseSm, "PostureBroken", LoadClip("great sword crouching (2).fbx"), 1.0f);
            AddLoopState(baseSm, "DefeatedFrozen", LoadClip("great sword impact (3).fbx"), 0.0f);
            AddLoopState(baseSm, "DefeatedDead", LoadClip("two handed sword death (2).fbx"), 1.0f);

            EditorUtility.SetDirty(controller);
        }

        private static void ConfigureLocomotionTree(BlendTree tree, AnimationClip idleClip, LocomotionClips loco)
        {
            tree.blendType = BlendTreeType.FreeformDirectional2D;
            tree.blendParameter = "MoveX";
            tree.blendParameterY = "MoveZ";
            tree.useAutomaticThresholds = false;

            tree.AddChild(idleClip, Vector2.zero);
            tree.AddChild(loco.ForwardRun, new Vector2(0f, 1f));
            tree.AddChild(loco.BackwardMove, new Vector2(0f, -1f));
            tree.AddChild(loco.StrafeLeft, new Vector2(-1f, 0f));
            tree.AddChild(loco.StrafeRight, new Vector2(1f, 0f));

            var children = tree.children;
            if (loco.ReverseBackward)
            {
                children[2].timeScale = -1f;
            }
            if (loco.MirrorStrafeRight)
            {
                children[4].mirror = true;
            }
            tree.children = children;
        }

        private static void AddActionState(AnimatorStateMachine sm, string name, AnimationClip clip, float speed, AnimatorState returnState)
        {
            var state = sm.AddState(name);
            state.motion = clip;
            state.speed = speed;
            var back = state.AddTransition(returnState);
            back.hasExitTime = true;
            back.exitTime = 0.92f;
            back.duration = 0.10f;
        }

        private static void AddLoopState(AnimatorStateMachine sm, string name, AnimationClip clip, float speed)
        {
            var state = sm.AddState(name);
            state.motion = clip;
            state.speed = speed;
        }

        private static void RecreateController(string path, out AnimatorController controller)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        private static AnimationClip LoadClip(string fileName)
        {
            var path = $"{MixamoDir}/{fileName}";
            var clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c != null && !c.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (clip == null)
            {
                throw new FileNotFoundException($"AnimationClip not found inside '{path}'.");
            }
            return clip;
        }
    }
}
