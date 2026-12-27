using System.Collections.Generic;
using NUnit.Framework;
using PuzzleKit.Core.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

namespace PuzzleKit.Core.Tests.EditMode
{
    public sealed class EditorToolsTests
    {
        [Test]
        public void ValidateReleaseMonetizationGuard_RequiresBothAdaptersAndRejectsFakeAllow()
        {
            Assert.IsTrue(BuildPipelineScripts.ValidateReleaseMonetizationGuard("PUZZLEKIT_LEVELPLAY;PUZZLEKIT_UNITYIAP"));
            Assert.IsFalse(BuildPipelineScripts.ValidateReleaseMonetizationGuard("PUZZLEKIT_LEVELPLAY"));
            Assert.IsFalse(BuildPipelineScripts.ValidateReleaseMonetizationGuard("PUZZLEKIT_UNITYIAP"));
            Assert.IsFalse(BuildPipelineScripts.ValidateReleaseMonetizationGuard("PUZZLEKIT_LEVELPLAY;PUZZLEKIT_UNITYIAP;PUZZLEKIT_ALLOW_FAKE_MONETIZATION"));
            Assert.IsFalse(BuildPipelineScripts.ValidateReleaseMonetizationGuard(string.Empty));
        }

        [Test]
        public void IncrementIosBuildNumber_HandlesIntegersDottedVersionsAndInvalidInput()
        {
            Assert.AreEqual("1", BuildPipelineScripts.IncrementIosBuildNumber("0"));
            Assert.AreEqual("43", BuildPipelineScripts.IncrementIosBuildNumber("42"));
            Assert.AreEqual("1.2.5", BuildPipelineScripts.IncrementIosBuildNumber("1.2.4"));
            Assert.AreEqual("1.0.10", BuildPipelineScripts.IncrementIosBuildNumber("1.0.9"));

            Assert.Throws<BuildFailedException>(() => BuildPipelineScripts.IncrementIosBuildNumber(string.Empty));
            Assert.Throws<BuildFailedException>(() => BuildPipelineScripts.IncrementIosBuildNumber("   "));
            Assert.Throws<BuildFailedException>(() => BuildPipelineScripts.IncrementIosBuildNumber("abc"));
            Assert.Throws<BuildFailedException>(() => BuildPipelineScripts.IncrementIosBuildNumber("1.2.beta"));
            Assert.Throws<BuildFailedException>(() => BuildPipelineScripts.IncrementIosBuildNumber("1..2"));
            Assert.Throws<BuildFailedException>(() => BuildPipelineScripts.IncrementIosBuildNumber("1.-2"));
        }

        [Test]
        public void IsValidReleaseRootScopeType_RequiresSubclassOverridingConfigureMonetizationServices()
        {
            Assert.IsFalse(ReleaseMonetizationBuildGuard.IsValidReleaseRootScopeType(typeof(RootLifetimeScope)));
            Assert.IsFalse(ReleaseMonetizationBuildGuard.IsValidReleaseRootScopeType(typeof(MissingOverrideRootScope)));
            Assert.IsTrue(ReleaseMonetizationBuildGuard.IsValidReleaseRootScopeType(typeof(ValidOverrideRootScope)));
        }

        [Test]
        public void ValidateCoreAsmdefJson_EnforcesAllowlistGuidResolutionAndPrecompiledReferences()
        {
            const string validJson = @"{
                ""name"": ""PuzzleKit.Core.Runtime"",
                ""references"": [""UniTask"", ""VContainer"", ""Unity.TextMeshPro"", ""Unity.InputSystem""],
                ""precompiledReferences"": []
            }";
            Assert.IsEmpty(SetupDependencyValidator.ValidateCoreAsmdefJson(validJson));

            const string levelPlayJson = @"{
                ""name"": ""PuzzleKit.Core.Runtime"",
                ""references"": [""UniTask"", ""Unity.LevelPlay""],
                ""precompiledReferences"": []
            }";
            List<ValidationIssue> levelPlayIssues = SetupDependencyValidator.ValidateCoreAsmdefJson(levelPlayJson);
            Assert.AreEqual(1, levelPlayIssues.Count);
            Assert.IsTrue(levelPlayIssues[0].IsError);

            const string guidJson = @"{
                ""name"": ""PuzzleKit.Core.Runtime"",
                ""references"": [""GUID:0123456789abcdef0123456789abcdef""],
                ""precompiledReferences"": []
            }";
            Assert.AreEqual(1, SetupDependencyValidator.ValidateCoreAsmdefJson(guidJson).Count);
            Assert.IsEmpty(SetupDependencyValidator.ValidateCoreAsmdefJson(guidJson, _ => "UniTask"));
            Assert.AreEqual(1, SetupDependencyValidator.ValidateCoreAsmdefJson(guidJson, _ => "Unity.LevelPlay").Count);

            const string precompiledJson = @"{
                ""name"": ""PuzzleKit.Core.Runtime"",
                ""references"": [""UniTask""],
                ""precompiledReferences"": [""UnexpectedSdk.dll""]
            }";
            List<ValidationIssue> precompiledIssues = SetupDependencyValidator.ValidateCoreAsmdefJson(precompiledJson);
            Assert.AreEqual(1, precompiledIssues.Count);
            Assert.IsTrue(precompiledIssues[0].IsError);
        }

        [Test]
        public void ValidateManifestJson_ChecksRequiredPackagesIncludingUguiAndInputSystem()
        {
            const string completeManifest = @"{
                ""dependencies"": {
                    ""com.cysharp.unitask"": ""2.5.12"",
                    ""jp.hadashikick.vcontainer"": ""1.20.0"",
                    ""com.unity.ugui"": ""2.7.0"",
                    ""com.unity.inputsystem"": ""6.7.0""
                }
            }";
            Assert.IsEmpty(SetupDependencyValidator.ValidateManifestJson(completeManifest));

            const string missingUiAndInputManifest = @"{
                ""dependencies"": {
                    ""com.cysharp.unitask"": ""2.5.12"",
                    ""jp.hadashikick.vcontainer"": ""1.20.0""
                }
            }";
            List<ValidationIssue> issues = SetupDependencyValidator.ValidateManifestJson(missingUiAndInputManifest);
            Assert.AreEqual(2, issues.Count);
            Assert.IsTrue(issues.Exists(i => i.Message.Contains("com.unity.ugui")));
            Assert.IsTrue(issues.Exists(i => i.Message.Contains("com.unity.inputsystem")));
        }

        [Test]
        public void ResolveAsmdefNameByGuid_ResolvesUpmPackageAsmdef()
        {
            string guid = AssetDatabase.AssetPathToGUID("Packages/com.duktofn.puzzlekit-core/Runtime/PuzzleKit.Core.Runtime.asmdef");
            Assert.IsFalse(string.IsNullOrEmpty(guid));
            Assert.AreEqual("PuzzleKit.Core.Runtime", SetupDependencyValidator.ResolveAsmdefNameByGuid(guid));
        }

        [Test]
        public void ReleaseMonetizationBuildGuard_OnProcessScene_IgnoresNullReportAndValidatesRootScopes()
        {
            ReleaseMonetizationBuildGuard guard = new ReleaseMonetizationBuildGuard();
            Assert.IsInstanceOf<IProcessSceneWithReport>(guard);

            Scene activeScene = SceneManager.GetActiveScene();
            GameObject invalidRoot = null;
            GameObject validRoot = null;
            try
            {
                invalidRoot = new GameObject("InvalidRootScope");
                SceneManager.MoveGameObjectToScene(invalidRoot, activeScene);
                invalidRoot.AddComponent<RootLifetimeScope>();

                Assert.DoesNotThrow(() => guard.OnProcessScene(activeScene, null));
                Assert.Throws<BuildFailedException>(() => ReleaseMonetizationBuildGuard.ValidateSceneRootScopes(activeScene));

                Object.DestroyImmediate(invalidRoot);
                invalidRoot = null;

                validRoot = new GameObject("ValidRootScope");
                SceneManager.MoveGameObjectToScene(validRoot, activeScene);
                validRoot.AddComponent<ValidOverrideRootScope>();

                Assert.DoesNotThrow(() => ReleaseMonetizationBuildGuard.ValidateSceneRootScopes(activeScene));
            }
            finally
            {
                if (invalidRoot != null)
                {
                    Object.DestroyImmediate(invalidRoot);
                }

                if (validRoot != null)
                {
                    Object.DestroyImmediate(validRoot);
                }
            }
        }

        private sealed class MissingOverrideRootScope : RootLifetimeScope
        {
        }

        private sealed class ValidOverrideRootScope : RootLifetimeScope
        {
            protected override void ConfigureMonetizationServices(IContainerBuilder builder)
            {
            }
        }
    }
}
