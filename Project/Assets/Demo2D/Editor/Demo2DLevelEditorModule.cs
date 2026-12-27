using System;
using PuzzleKit.GameEditor;
using UnityEditor;
using UnityEngine;

namespace PuzzleKit.Demo2D.Editor
{
    public sealed class Demo2DLevelEditorModule : IGameLevelEditorModule
    {
        public string DisplayName => "Demo2D Lights-Out";

        public string CreateDefaultPayloadJson()
        {
            LightsOutLevelData data = new LightsOutLevelData
            {
                width = 3,
                height = 3,
                maxMoves = 3,
                cells = new[]
                {
                    0, 1, 0,
                    1, 1, 1,
                    0, 1, 0
                }
            };
            return JsonUtility.ToJson(data, true);
        }

        public bool ValidatePayload(string json, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Level JSON is empty.";
                return false;
            }

            LightsOutLevelData data;
            try
            {
                data = JsonUtility.FromJson<LightsOutLevelData>(json);
            }
            catch (Exception ex)
            {
                error = $"JSON parse error: {ex.Message}";
                return false;
            }

            if (data == null)
            {
                error = "Failed to deserialize LightsOutLevelData.";
                return false;
            }

            if (data.width < 2 || data.width > 5 || data.height < 2 || data.height > 5)
            {
                error = "Grid width and height must be between 2 and 5.";
                return false;
            }

            if (data.maxMoves <= 0)
            {
                error = "maxMoves must be greater than 0.";
                return false;
            }

            int expected = data.width * data.height;
            if (data.cells == null || data.cells.Length != expected)
            {
                error = $"cells length must equal width * height ({expected}).";
                return false;
            }

            int litCount = 0;
            for (int i = 0; i < data.cells.Length; i++)
            {
                int cell = data.cells[i];
                if (cell != 0 && cell != 1)
                {
                    error = $"Cell index {i} must be 0 or 1.";
                    return false;
                }

                if (cell == 1)
                {
                    litCount++;
                }
            }

            if (litCount == 0)
            {
                error = "Level is already solved (no lit cells).";
                return false;
            }

            return true;
        }

        public void OnDrawLevelInspector(LevelDocument doc)
        {
            if (doc == null)
            {
                return;
            }

            LightsOutLevelData data;
            try
            {
                data = string.IsNullOrWhiteSpace(doc.PayloadJson)
                    ? null
                    : JsonUtility.FromJson<LightsOutLevelData>(doc.PayloadJson);
            }
            catch (Exception ex)
            {
                EditorGUILayout.HelpBox($"Invalid Lights-Out JSON: {ex.Message}", MessageType.Error);
                return;
            }

            if (data == null
                || data.width < 2
                || data.width > 5
                || data.height < 2
                || data.height > 5
                || data.cells == null
                || data.cells.Length != data.width * data.height)
            {
                EditorGUILayout.HelpBox(
                    "Payload is not a valid Lights-Out grid. Click below to initialize a default grid.",
                    MessageType.Warning);
                if (GUILayout.Button("Initialize Lights-Out Grid"))
                {
                    doc.PayloadJson = CreateDefaultPayloadJson();
                    doc.IsDirty = true;
                }

                return;
            }

            bool changed = false;
            int newWidth = Mathf.Clamp(EditorGUILayout.IntField("Width", data.width), 2, 5);
            int newHeight = Mathf.Clamp(EditorGUILayout.IntField("Height", data.height), 2, 5);
            int newMaxMoves = Mathf.Max(1, EditorGUILayout.IntField("Max Moves", data.maxMoves));

            if (newWidth != data.width || newHeight != data.height)
            {
                data.width = newWidth;
                data.height = newHeight;
                data.cells = new int[newWidth * newHeight];
                changed = true;
            }

            if (newMaxMoves != data.maxMoves)
            {
                data.maxMoves = newMaxMoves;
                changed = true;
            }

            EditorGUILayout.Space(4f);
            for (int y = 0; y < data.height; y++)
            {
                EditorGUILayout.BeginHorizontal();
                for (int x = 0; x < data.width; x++)
                {
                    int index = y * data.width + x;
                    bool isLit = data.cells[index] != 0;
                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = isLit ? Color.yellow : Color.gray;
                    if (GUILayout.Button(isLit ? "1" : "0", GUILayout.Width(32f), GUILayout.Height(32f)))
                    {
                        data.cells[index] = isLit ? 0 : 1;
                        changed = true;
                    }

                    GUI.backgroundColor = prevBg;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (changed)
            {
                doc.PayloadJson = JsonUtility.ToJson(data, true);
                doc.IsDirty = true;
            }
        }
    }
}
