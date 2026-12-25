using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace PuzzleKit.Core.Editor
{
    public static class SetupDependencyValidator
    {
        private static readonly string[] RequiredPackages =
        {
            "com.cysharp.unitask",
            "jp.hadashikick.vcontainer",
            "com.kyrylokuzyk.primetween"
        };

        private const string RequiredScopedRegistryScope = "com.kyrylokuzyk";

        private static readonly string[] ForbiddenCoreReferenceTokens =
        {
            "Demo",
            "Game",
            "Adapters"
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

            bool hasScope = false;
            JArray scopedRegistries = root["scopedRegistries"] as JArray;
            if (scopedRegistries != null)
            {
                for (int i = 0; i < scopedRegistries.Count && !hasScope; i++)
                {
                    JArray scopes = scopedRegistries[i]?["scopes"] as JArray;
                    if (scopes == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < scopes.Count; j++)
                    {
                        if (string.Equals(scopes[j]?.Value<string>(), RequiredScopedRegistryScope, StringComparison.Ordinal))
                        {
                            hasScope = true;
                            break;
                        }
                    }
                }
            }

            if (!hasScope)
            {
                issues.Add(new ValidationIssue(true, "ScopedRegistries", $"Missing '{RequiredScopedRegistryScope}' scope in manifest.json scopedRegistries."));
            }

            return issues;
        }

        public static List<ValidationIssue> ValidateCoreAsmdefJson(string coreAsmdefJson)
        {
            List<ValidationIssue> issues = new List<ValidationIssue>();
            if (string.IsNullOrWhiteSpace(coreAsmdefJson))
            {
                issues.Add(new ValidationIssue(true, "CoreBoundary", "Core asmdef JSON is empty."));
                return issues;
            }

            JObject root;
            try
            {
                root = JObject.Parse(coreAsmdefJson);
            }
            catch (JsonException ex)
            {
                issues.Add(new ValidationIssue(true, "CoreBoundary", $"Core asmdef is invalid JSON: {ex.Message}"));
                return issues;
            }

            JArray references = root["references"] as JArray;
            if (references == null)
            {
                return issues;
            }

            for (int i = 0; i < references.Count; i++)
            {
                string referenceName = references[i]?.Value<string>();
                if (string.IsNullOrEmpty(referenceName))
                {
                    continue;
                }

                for (int j = 0; j < ForbiddenCoreReferenceTokens.Length; j++)
                {
                    if (referenceName.IndexOf(ForbiddenCoreReferenceTokens[j], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        issues.Add(new ValidationIssue(true, "CoreBoundary", $"PuzzleKit.Core must not reference '{referenceName}'."));
                        break;
                    }
                }
            }

            return issues;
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

            string coreAsmdefPath = ResolveCoreAsmdefPath();
            if (!string.IsNullOrEmpty(coreAsmdefPath) && File.Exists(coreAsmdefPath))
            {
                issues.AddRange(ValidateCoreAsmdefJson(File.ReadAllText(coreAsmdefPath)));
            }
            else
            {
                issues.Add(new ValidationIssue(true, "CoreBoundary", "PuzzleKit.Core.Runtime.asmdef could not be located."));
            }

            CheckDuplicateIds<CurrencyConfig>("CurrencyConfig", c => ExtractIds(c.Currencies, x => x.id), issues);
            CheckDuplicateIds<ShopConfig>("ShopConfig", c => ExtractIds(c.Bundles, x => x.id), issues);
            CheckDuplicateIds<IapConfig>("IapConfig", c => ExtractIds(c.products, x => x.productId), issues);
            CheckDuplicateIds<AdsConfig>("AdsConfig", c => ExtractIds(c.rewardedPlacements, x => x.placementId), issues);
            CheckDuplicateIds<EventDealConfig>("EventDealConfig", c => ExtractIds(c.Deals, x => x.id), issues);
            CheckLocalizationConfigs(issues);

            return issues;
        }

        private static string ResolveCoreAsmdefPath()
        {
            UnityEditor.PackageManager.PackageInfo packageInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(LevelManifest).Assembly);
            if (packageInfo != null && !string.IsNullOrEmpty(packageInfo.resolvedPath))
            {
                string resolved = Path.Combine(packageInfo.resolvedPath, "Runtime", "PuzzleKit.Core.Runtime.asmdef");
                if (File.Exists(resolved))
                {
                    return resolved;
                }
            }

            string[] fallbackCandidates =
            {
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Packages", "com.duktofn.puzzlekit-core", "Runtime", "PuzzleKit.Core.Runtime.asmdef")),
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Packages", "com.duktofn.puzzlekit-core", "Runtime", "PuzzleKit.Core.Runtime.asmdef"))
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
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                TConfig config = AssetDatabase.LoadAssetAtPath<TConfig>(assetPath);
                if (config == null)
                {
                    continue;
                }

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
