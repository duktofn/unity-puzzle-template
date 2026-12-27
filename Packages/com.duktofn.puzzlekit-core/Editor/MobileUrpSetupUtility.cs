using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PuzzleKit.Core.Editor
{
    public static class MobileUrpSetupUtility
    {
        [MenuItem("Tools/PuzzleKit/Apply Mobile URP Defaults")]
        public static void ApplyMobileUrpDefaults()
        {
            HashSet<RenderPipelineAsset> assets = new HashSet<RenderPipelineAsset>();
            if (GraphicsSettings.defaultRenderPipeline != null)
            {
                string defaultPath = AssetDatabase.GetAssetPath(GraphicsSettings.defaultRenderPipeline);
                if (!string.IsNullOrEmpty(defaultPath) && defaultPath.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    assets.Add(GraphicsSettings.defaultRenderPipeline);
                }
            }

            string[] guids = AssetDatabase.FindAssets("t:RenderPipelineAsset", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                RenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(path);
                if (asset != null)
                {
                    assets.Add(asset);
                }
            }

            int updatedCount = 0;
            foreach (RenderPipelineAsset asset in assets)
            {
                if (ApplyToRenderPipelineAsset(asset))
                {
                    updatedCount++;
                }
            }

            bool vSyncChanged = DisableVSyncAcrossAllQualityLevels();

            if (updatedCount > 0 || vSyncChanged)
            {
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"Applied Mobile URP defaults to {updatedCount} RenderPipelineAsset(s) (HDR off, SRP Batcher on, vSyncCount = 0 across all quality levels). Set Application.targetFrameRate = 60 (or 30) at boot for mobile frame pacing.");
        }

        public static bool ApplyToRenderPipelineAsset(RenderPipelineAsset asset)
        {
            if (asset == null)
            {
                return false;
            }

            using (SerializedObject serialized = new SerializedObject(asset))
            {
                SerializedProperty hdrProp = serialized.FindProperty("m_SupportsHDR");
                SerializedProperty srpBatcherProp = serialized.FindProperty("m_UseSRPBatcher");

                bool changed = false;
                if (hdrProp != null && hdrProp.propertyType == SerializedPropertyType.Boolean && hdrProp.boolValue)
                {
                    hdrProp.boolValue = false;
                    changed = true;
                }

                if (srpBatcherProp != null && srpBatcherProp.propertyType == SerializedPropertyType.Boolean && !srpBatcherProp.boolValue)
                {
                    srpBatcherProp.boolValue = true;
                    changed = true;
                }

                if (changed)
                {
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(asset);
                }

                return changed;
            }
        }

        private static bool DisableVSyncAcrossAllQualityLevels()
        {
            int originalQualityLevel = QualitySettings.GetQualityLevel();
            int qualityLevelCount = QualitySettings.names.Length;
            bool changed = false;
            try
            {
                for (int i = 0; i < qualityLevelCount; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    if (QualitySettings.vSyncCount != 0)
                    {
                        QualitySettings.vSyncCount = 0;
                        changed = true;
                    }
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(originalQualityLevel, false);
            }

            return changed;
        }
    }
}
