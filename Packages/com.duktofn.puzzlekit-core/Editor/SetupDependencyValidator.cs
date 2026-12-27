using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace PuzzleKit.Core.Editor
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SetupDependencyValidator
    {
        private const string GuidPrefix = "GUID:";

        private static readonly string[] RequiredPackages =
        {
            "com.cysharp.unitask",
            "jp.hadashikick.vcontainer",
            "com.unity.ugui",
            "com.unity.inputsystem"
        };

        private static readonly HashSet<string> AllowedCoreRuntimeReferences = new HashSet<string>(StringComparer.Ordinal)
        {
            "UniTask",
            "VContainer",
            "Unity.TextMeshPro",
            "Unity.InputSystem"
        };

        private static readonly HashSet<string> AllowedCoreEditorReferences = new HashSet<string>(StringComparer.Ordinal)
        {
            "PuzzleKit.Core.Runtime",
            "VContainer"
        };

        public static List<ValidationIssue> ValidateManifestJson(string manifestJson)
        {
            List<ValidationIssue> issues = new List<ValidationIssue>();
            if (string.IsNullOrWhiteSpace(manifestJson))
            {
                issues.Add(new ValidationIssue(true, "Dependencies", "manifest.json is empty."));
                return issues;
            }

            JObject root;
            try
            {
                root = JObject.Parse(manifestJson);
            }
            catch (JsonException ex)
            {
                issues.Add(new ValidationIssue(true, "Dependencies", $"manifest.json is invalid JSON: {ex.Message}"));
                return issues;
            }

            JObject dependencies = root["dependencies"] as JObject;
            if (dependencies == null)
            {
                issues.Add(new ValidationIssue(true, "Dependencies", "manifest.json is missing a 'dependencies' object."));
            }
            else
            {
                for (int i = 0; i < RequiredPackages.Length; i++)
                {
                    string packageName = RequiredPackages[i];
                    if (dependencies[packageName] == null)
                    {
                        issues.Add(new ValidationIssue(true, "Dependencies", $"Missing required package '{packageName}' in manifest.json."));
                    }
                }
            }

            return issues;
        }

        public static List<ValidationIssue> ValidateCoreAsmdefJson(
            string coreAsmdefJson,
            Func<string, string> guidToAssemblyNameResolver = null)
        {
            return ValidateAsmdefJson(
                coreAsmdefJson,
                AllowedCoreRuntimeReferences,
                "PuzzleKit.Core.Runtime",
                guidToAssemblyNameResolver);
        }

        public static List<ValidationIssue> ValidateCoreEditorAsmdefJson(
            string editorAsmdefJson,
            Func<string, string> guidToAssemblyNameResolver = null)
        {
            return ValidateAsmdefJson(
                editorAsmdefJson,
                AllowedCoreEditorReferences,
                "PuzzleKit.Core.Editor",
                guidToAssemblyNameResolver);
        }

        public static List<ValidationIssue> ValidateProject()
        {
            List<ValidationIssue> issues = new List<ValidationIssue>();

            string manifestPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Packages", "manifest.json"));
            if (File.Exists(manifestPath))
            {
                issues.AddRange(ValidateManifestJson(File.ReadAllText(manifestPath)));
            }
            else
            {
                issues.Add(new ValidationIssue(true, "Dependencies", $"manifest.json not found at '{manifestPath}'."));
            }

            string coreRuntimeAsmdefPath = ResolveCorePackageFilePath("Runtime", "PuzzleKit.Core.Runtime.asmdef");
            if (!string.IsNullOrEmpty(coreRuntimeAsmdefPath) && File.Exists(coreRuntimeAsmdefPath))
            {
                issues.AddRange(ValidateCoreAsmdefJson(File.ReadAllText(coreRuntimeAsmdefPath), ResolveAsmdefNameByGuid));
            }
            else
            {
                issues.Add(new ValidationIssue(true, "CoreBoundary", "PuzzleKit.Core.Runtime.asmdef could not be located."));
            }

            string coreEditorAsmdefPath = ResolveCorePackageFilePath("Editor", "PuzzleKit.Core.Editor.asmdef");
            if (!string.IsNullOrEmpty(coreEditorAsmdefPath) && File.Exists(coreEditorAsmdefPath))
            {
                issues.AddRange(ValidateCoreEditorAsmdefJson(File.ReadAllText(coreEditorAsmdefPath), ResolveAsmdefNameByGuid));
            }
            else
            {
                issues.Add(new ValidationIssue(true, "CoreBoundary", "PuzzleKit.Core.Editor.asmdef could not be located."));
            }

            CheckDuplicateIds<CurrencyConfig>("CurrencyConfig", c => ExtractIds(c.Currencies, x => x.id), issues);
            CheckDuplicateIds<ShopConfig>("ShopConfig", c => ExtractIds(c.Bundles, x => x.id), issues);
            CheckDuplicateIds<InventoryConfig>("InventoryConfig", c => ExtractIds(c.Items, x => x.id), issues);
            CheckDuplicateIds<IapConfig>("IapConfig", c => ExtractIds(c.products, x => x.productId), issues);
            CheckDuplicateIds<AdsConfig>("AdsConfig", c => ExtractIds(c.rewardedPlacements, x => x.placementId), issues);
            CheckDuplicateIds<EventDealConfig>("EventDealConfig", c => ExtractIds(c.Deals, x => x.id), issues);
            CheckLocalizationConfigs(issues);

            return issues;
        }

        private static List<ValidationIssue> ValidateAsmdefJson(
            string asmdefJson,
            HashSet<string> allowedReferences,
            string assemblyLabel,
            Func<string, string> guidToAssemblyNameResolver)
        {
            List<ValidationIssue> issues = new List<ValidationIssue>();
            if (string.IsNullOrWhiteSpace(asmdefJson))
            {
                issues.Add(new ValidationIssue(true, "CoreBoundary", $"{assemblyLabel} asmdef JSON is empty."));
                return issues;
            }

            JObject root;
            try
            {
                root = JObject.Parse(asmdefJson);
            }
            catch (JsonException ex)
            {
                issues.Add(new ValidationIssue(true, "CoreBoundary", $"{assemblyLabel} asmdef is invalid JSON: {ex.Message}"));
                return issues;
            }

            JArray references = root["references"] as JArray;
            if (references != null)
            {
                for (int i = 0; i < references.Count; i++)
                {
                    string referenceName = references[i]?.Value<string>();
                    if (string.IsNullOrEmpty(referenceName))
                    {
                        continue;
                    }

                    if (referenceName.StartsWith(GuidPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string guid = referenceName.Substring(GuidPrefix.Length).Trim();
                        string resolvedName = guidToAssemblyNameResolver != null && guid.Length > 0
                            ? guidToAssemblyNameResolver(guid)
                            : null;
                        if (string.IsNullOrEmpty(resolvedName))
                        {
                            issues.Add(new ValidationIssue(true, "CoreBoundary", $"{assemblyLabel} must not use unresolved GUID reference '{referenceName}'."));
                        }
                        else if (!allowedReferences.Contains(resolvedName))
                        {
                            issues.Add(new ValidationIssue(true, "CoreBoundary", $"{assemblyLabel} must not reference '{resolvedName}' ({referenceName})."));
                        }

                        continue;
                    }

                    if (!allowedReferences.Contains(referenceName))
                    {
                        issues.Add(new ValidationIssue(true, "CoreBoundary", $"{assemblyLabel} must not reference '{referenceName}'."));
                    }
                }
            }

            JArray precompiledReferences = root["precompiledReferences"] as JArray;
            if (precompiledReferences != null)
            {
                for (int i = 0; i < precompiledReferences.Count; i++)
                {
                    string precompiled = precompiledReferences[i]?.Value<string>();
                    if (!string.IsNullOrWhiteSpace(precompiled))
                    {
                        issues.Add(new ValidationIssue(true, "CoreBoundary", $"{assemblyLabel} must not declare unexpected precompiledReference '{precompiled}'."));
                    }
                }
            }

            return issues;
        }

        public static string ResolveAsmdefNameByGuid(string guid)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(assetPath))
            {
                return null;
            }

            UnityEditorInternal.AssemblyDefinitionAsset asset =
                AssetDatabase.LoadAssetAtPath<UnityEditorInternal.AssemblyDefinitionAsset>(assetPath);
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                return null;
            }

            try
            {
                JObject root = JObject.Parse(asset.text);
                return root["name"]?.Value<string>();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string ResolveCorePackageFilePath(string folder, string fileName)
        {
            UnityEditor.PackageManager.PackageInfo packageInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(LevelManifest).Assembly);
            if (packageInfo != null && !string.IsNullOrEmpty(packageInfo.resolvedPath))
            {
                string resolved = Path.Combine(packageInfo.resolvedPath, folder, fileName);
                if (File.Exists(resolved))
                {
                    return resolved;
                }
            }

            string[] fallbackCandidates =
            {
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Packages", "com.duktofn.puzzlekit-core", folder, fileName)),
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Packages", "com.duktofn.puzzlekit-core", folder, fileName))
            };

            for (int i = 0; i < fallbackCandidates.Length; i++)
            {
                if (File.Exists(fallbackCandidates[i]))
                {
                    return fallbackCandidates[i];
                }
            }

            return null;
        }

        private static IEnumerable<string> ExtractIds<TItem>(IReadOnlyList<TItem> items, Func<TItem, string> idSelector)
        {
            if (items == null)
            {
                yield break;
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                {
                    yield return idSelector(items[i]);
                }
            }
        }

        private static void CheckDuplicateIds<TConfig>(
            string category,
            Func<TConfig, IEnumerable<string>> idExtractor,
            List<ValidationIssue> issues) where TConfig : ScriptableObject
        {
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(TConfig).Name}");

            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                TConfig config = AssetDatabase.LoadAssetAtPath<TConfig>(assetPath);
                if (config == null)
                {
                    continue;
                }

                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in idExtractor(config))
                {
                    if (string.IsNullOrWhiteSpace(id))
                    {
                        issues.Add(new ValidationIssue(false, category, $"Empty ID entry in '{assetPath}'."));
                        continue;
                    }

                    if (!seen.Add(id))
                    {
                        issues.Add(new ValidationIssue(true, category, $"Duplicate ID '{id}' detected in '{assetPath}'."));
                    }
                }
            }
        }

        private static void CheckLocalizationConfigs(List<ValidationIssue> issues)
        {
            string[] guids = AssetDatabase.FindAssets($"t:{nameof(LocalizationConfig)}");
            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                LocalizationConfig config = AssetDatabase.LoadAssetAtPath<LocalizationConfig>(assetPath);
                if (config != null && config.CsvAsset == null)
                {
                    issues.Add(new ValidationIssue(false, "LocalizationConfig", $"Missing CSV TextAsset in '{assetPath}'."));
                }
            }
        }
    }
}
