using System;
using System.Collections.Generic;
using InkBlade.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace InkBlade.Tests.EditMode
{
    [TestFixture]
    public class Stage5VisualContractsTests
    {
        [Test]
        public void InkWashPostProcessFeature_DefaultSettingsAndCameraFilter_MatchContract()
        {
            var feature = ScriptableObject.CreateInstance<InkWashPostProcessFeature>();
            try
            {
                Assert.AreEqual(RenderPassEvent.BeforeRenderingPostProcessing, feature.PassEvent);
                Assert.IsTrue(InkWashPostProcessFeature.ShouldRenderCamera(CameraType.Game, false));
                Assert.IsTrue(InkWashPostProcessFeature.ShouldRenderCamera(CameraType.SceneView, false));
                Assert.IsFalse(InkWashPostProcessFeature.ShouldRenderCamera(CameraType.Preview, false));
                Assert.IsFalse(InkWashPostProcessFeature.ShouldRenderCamera(CameraType.Reflection, false));
                Assert.IsFalse(InkWashPostProcessFeature.ShouldRenderCamera(CameraType.Game, true));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void CustomInkShaders_AllThreeExistAndCompileWithoutErrors()
        {
            var names = new[]
            {
                "InkBlade/InkWashLit",
                "InkBlade/InkBladeTrail",
                "InkBlade/InkWashPostProcess"
            };

            foreach (var name in names)
            {
                var shader = Shader.Find(name);
                Assert.IsNotNull(shader, $"Expected shader '{name}' to exist.");
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), $"Shader '{name}' reported compilation errors.");
            }
        }

        [Test]
        public void InkWashLit_HasRequiredFourPassesAndCoreProperties()
        {
            var shader = Shader.Find("InkBlade/InkWashLit");
            Assert.IsNotNull(shader);

            var lightModeTag = new ShaderTagId("LightMode");
            var foundLightModes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Assert.GreaterOrEqual(shader.subshaderCount, 1);
            var passCount = shader.GetPassCountInSubshader(0);
            var debugPasses = new List<string>();
            for (var i = 0; i < passCount; i++)
            {
                var tag = shader.FindPassTagValue(0, i, lightModeTag).name;
                foundLightModes.Add(tag);
                debugPasses.Add($"{i}:{tag}");
            }

            var passInfo = string.Join(", ", debugPasses);
            Assert.AreEqual(4, passCount, $"Expected 4 passes on InkBlade/InkWashLit (found: [{passInfo}]).");
            Assert.IsTrue(foundLightModes.Contains("UniversalForward"), $"Missing UniversalForward ({passInfo}).");
            Assert.IsTrue(foundLightModes.Contains("ShadowCaster"), $"Missing ShadowCaster ({passInfo}).");
            Assert.IsTrue(foundLightModes.Contains("DepthOnly"), $"Missing DepthOnly ({passInfo}).");
            Assert.IsTrue(foundLightModes.Contains("DepthNormals"), $"Missing DepthNormals ({passInfo}).");

            var mat = new Material(shader);
            try
            {
                Assert.IsTrue(mat.HasProperty("_Cull"));
                Assert.IsTrue(mat.HasProperty("_BaseColor"));
                Assert.IsTrue(mat.HasProperty("_ShadowColor"));
                Assert.IsTrue(mat.HasProperty("_EmissionColor"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mat);
            }
        }
    }
}
