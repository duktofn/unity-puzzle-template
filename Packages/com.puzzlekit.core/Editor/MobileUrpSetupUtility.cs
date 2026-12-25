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
                assets.Add(GraphicsSettings.defaultRenderPipeline);
            }

            string[] guids = AssetDatabase.FindAssets("t:RenderPipelineAsset");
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

            QualitySettings.vSyncCount = 0;
            if (updatedCount > 0)
            {
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"Applied Mobile URP defaults to {updatedCount} RenderPipelineAsset(s) (HDR off, SRP Batcher on, vSyncCount = 0). Set Application.targetFrameRate = 60 (or 30) at boot for mobile frame pacing.");
        }

        public static bool ApplyToRenderPipelineAsset(RenderPipelineAsset asset)
        {
            if (asset == null)
            {
                return false;
            }

            SerializedObject serialized = new SerializedObject(asset);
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
}
