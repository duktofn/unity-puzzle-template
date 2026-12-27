using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PuzzleKit.Core.Editor
{
    public static class BuildPipelineScripts
    {
        public const string DebugSymbol = "PUZZLEKIT_DEBUG";
        public const string AllowFakeMonetizationSymbol = "PUZZLEKIT_ALLOW_FAKE_MONETIZATION";
        public const string LevelPlaySymbol = "PUZZLEKIT_LEVELPLAY";
        public const string UnityIapSymbol = "PUZZLEKIT_UNITYIAP";

        [MenuItem("Tools/PuzzleKit/Build/Android Dev (.apk)")]
        public static void BuildAndroidDev()
        {
            ExecuteBuild(BuildTarget.Android, NamedBuildTarget.Android, false);
        }

        [MenuItem("Tools/PuzzleKit/Build/Android Release (.aab)")]
        public static void BuildAndroidRelease()
        {
            ExecuteBuild(BuildTarget.Android, NamedBuildTarget.Android, true);
        }

        [MenuItem("Tools/PuzzleKit/Build/iOS Dev")]
        public static void BuildIosDev()
        {
            ExecuteBuild(BuildTarget.iOS, NamedBuildTarget.iOS, false);
        }

        [MenuItem("Tools/PuzzleKit/Build/iOS Release")]
        public static void BuildIosRelease()
        {
            ExecuteBuild(BuildTarget.iOS, NamedBuildTarget.iOS, true);
        }

        public static bool ValidateReleaseMonetizationGuard(string defines)
        {
            HashSet<string> symbols = ParseDefines(defines);
            if (symbols.Contains(AllowFakeMonetizationSymbol))
            {
                return false;
            }

            return symbols.Contains(LevelPlaySymbol) && symbols.Contains(UnityIapSymbol);
        }

        public static string IncrementIosBuildNumber(string current)
        {
            string trimmed = current?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                throw new BuildFailedException($"Unable to increment iOS buildNumber '{current}'.");
            }

            string[] segments = trimmed.Split('.');
            int lastValue = 0;
            for (int i = 0; i < segments.Length; i++)
            {
                if (!int.TryParse(segments[i], NumberStyles.None, CultureInfo.InvariantCulture, out int parsed))
                {
                    throw new BuildFailedException($"Unable to increment iOS buildNumber '{current}'.");
                }

                lastValue = parsed;
            }

            if (lastValue == int.MaxValue)
            {
                throw new BuildFailedException($"iOS buildNumber '{current}' overflowed.");
            }

            segments[segments.Length - 1] = (lastValue + 1).ToString(CultureInfo.InvariantCulture);
            return string.Join(".", segments);
        }

        public static string AddDefine(string defines, string symbol)
        {
            HashSet<string> symbols = ParseDefines(defines);
            symbols.Add(symbol);
            return string.Join(";", symbols);
        }

        public static string RemoveDefine(string defines, string symbol)
        {
            HashSet<string> symbols = ParseDefines(defines);
            symbols.Remove(symbol);
            return string.Join(";", symbols);
        }

        internal static HashSet<string> ParseDefines(string defines)
        {
            HashSet<string> result = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(defines))
            {
                return result;
            }

            string[] parts = defines.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (trimmed.Length > 0)
                {
                    result.Add(trimmed);
                }
            }

            return result;
        }

        private static void ExecuteBuild(BuildTarget target, NamedBuildTarget namedTarget, bool isRelease)
        {
            string[] scenes = CollectEnabledScenes();
            if (scenes.Length == 0)
            {
                throw new BuildFailedException("No enabled scenes found in EditorBuildSettings.");
            }

            if (isRelease)
            {
                string currentDefines = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
                HashSet<string> symbols = ParseDefines(currentDefines);
                if (symbols.Contains(AllowFakeMonetizationSymbol))
                {
                    throw new BuildFailedException($"Release build blocked: remove '{AllowFakeMonetizationSymbol}'.");
                }

                if (symbols.Contains(DebugSymbol))
                {
                    throw new BuildFailedException($"Release build blocked: remove '{DebugSymbol}'.");
                }
            }

            string locationPath = ResolveOutputPath(target, isRelease);
            string outputDirectory = target == BuildTarget.Android ? Path.GetDirectoryName(locationPath) : locationPath;
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            bool previousBuildAppBundle = EditorUserBuildSettings.buildAppBundle;
            int previousAndroidVersionCode = PlayerSettings.Android.bundleVersionCode;
            string previousIosBuildNumber = PlayerSettings.iOS.buildNumber;
            bool succeeded = false;

            try
            {
                IncrementBuildVersion(target);

                if (target == BuildTarget.Android)
                {
                    EditorUserBuildSettings.buildAppBundle = isRelease;
                }

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = locationPath,
                    target = target,
                    options = isRelease ? BuildOptions.None : BuildOptions.Development,
                    extraScriptingDefines = isRelease ? Array.Empty<string>() : new[] { DebugSymbol }
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new BuildFailedException($"Build failed with result: {report.summary.result}");
                }

                succeeded = true;
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = previousBuildAppBundle;

                if (!succeeded)
                {
                    if (target == BuildTarget.Android)
                    {
                        PlayerSettings.Android.bundleVersionCode = previousAndroidVersionCode;
                    }
                    else if (target == BuildTarget.iOS)
                    {
                        PlayerSettings.iOS.buildNumber = previousIosBuildNumber;
                    }
                }
            }

            Debug.Log($"PuzzleKit build succeeded: {locationPath}");
        }

        private static void IncrementBuildVersion(BuildTarget target)
        {
            if (target == BuildTarget.Android)
            {
                PlayerSettings.Android.bundleVersionCode++;
                return;
            }

            if (target == BuildTarget.iOS)
            {
                PlayerSettings.iOS.buildNumber = IncrementIosBuildNumber(PlayerSettings.iOS.buildNumber);
            }
        }

        private static string ResolveOutputPath(BuildTarget target, bool isRelease)
        {
            string mode = isRelease ? "Release" : "Dev";
            string safeName = SanitizeFileName(Application.productName);

            if (target == BuildTarget.Android)
            {
                string ext = isRelease ? ".aab" : ".apk";
                return Path.Combine("Builds", "Android", mode, safeName + ext);
            }

            return Path.Combine("Builds", "iOS", mode);
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "PuzzleKitApp";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0)
                {
                    chars[i] = '_';
                }
            }

            return new string(chars);
        }

        private static string[] CollectEnabledScenes()
        {
            List<string> scenes = new List<string>();
            EditorBuildSettingsScene[] configured = EditorBuildSettings.scenes;
            for (int i = 0; i < configured.Length; i++)
            {
                if (configured[i].enabled && !string.IsNullOrEmpty(configured[i].path))
                {
                    scenes.Add(configured[i].path);
                }
            }

            return scenes.ToArray();
        }
    }

    public sealed class ReleaseMonetizationBuildGuard : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if ((report.summary.options & BuildOptions.Development) != 0)
            {
                return;
            }

            NamedBuildTarget namedTarget = NamedBuildTarget.FromBuildTargetGroup(report.summary.platformGroup);
            HashSet<string> symbols = BuildPipelineScripts.ParseDefines(PlayerSettings.GetScriptingDefineSymbols(namedTarget));
            if (symbols.Contains(BuildPipelineScripts.AllowFakeMonetizationSymbol))
            {
                throw new BuildFailedException(
                    $"Release build blocked: '{BuildPipelineScripts.AllowFakeMonetizationSymbol}' must not be defined.");
            }

            if (symbols.Contains(BuildPipelineScripts.DebugSymbol))
            {
                throw new BuildFailedException(
                    $"Release build blocked: '{BuildPipelineScripts.DebugSymbol}' must not be defined.");
            }

            if (!HasCompiledRealMonetizationAdapters())
            {
                throw new BuildFailedException(
                    "Release build blocked: compiled non-Fake IAdService and IIapService implementations are required.");
            }
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || (report.summary.options & BuildOptions.Development) != 0)
            {
                return;
            }

            ValidateSceneRootScopes(scene);
        }

        public static bool IsValidReleaseRootScopeType(Type scopeType)
        {
            if (scopeType == null || scopeType == typeof(RootLifetimeScope) || !typeof(RootLifetimeScope).IsAssignableFrom(scopeType))
            {
                return false;
            }

            MethodInfo method = scopeType.GetMethod(
                "ConfigureMonetizationServices",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return method != null && method.DeclaringType != typeof(RootLifetimeScope);
        }

        public static bool HasCompiledRealMonetizationAdapters()
        {
            HashSet<string> playerAssemblies = GetPlayerAssemblyNames();
            return HasCompiledRealImplementation<IAdService>(typeof(FakeAdService), playerAssemblies)
                && HasCompiledRealImplementation<IIapService>(typeof(FakeIapService), playerAssemblies);
        }

        private static bool HasCompiledRealImplementation<TInterface>(Type fakeType, HashSet<string> playerAssemblies)
        {
            TypeCache.TypeCollection types = TypeCache.GetTypesDerivedFrom<TInterface>();
            for (int i = 0; i < types.Count; i++)
            {
                Type type = types[i];
                if (type.IsAbstract || type.IsInterface || type == fakeType)
                {
                    continue;
                }

                string assemblyName = type.Assembly.GetName().Name;
                if (playerAssemblies.Contains(assemblyName))
                {
                    return true;
                }
            }

            return false;
        }

        private static HashSet<string> GetPlayerAssemblyNames()
        {
            UnityEditor.Compilation.Assembly[] assemblies = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies);
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < assemblies.Length; i++)
            {
                names.Add(assemblies[i].name);
            }

            return names;
        }

        public static void ValidateSceneRootScopes(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                RootLifetimeScope[] scopes = roots[i].GetComponentsInChildren<RootLifetimeScope>(true);
                for (int j = 0; j < scopes.Length; j++)
                {
                    Type scopeType = scopes[j].GetType();
                    if (!IsValidReleaseRootScopeType(scopeType))
                    {
                        throw new BuildFailedException(
                            $"Release build blocked: '{scopeType.FullName}' in scene '{scene.path}' must subclass RootLifetimeScope and override ConfigureMonetizationServices.");
                    }
                }
            }
        }
    }
}
