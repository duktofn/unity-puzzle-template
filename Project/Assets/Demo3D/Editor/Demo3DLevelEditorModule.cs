using System;
using System.Collections.Generic;
using PuzzleKit.GameEditor;
using UnityEditor;
using UnityEngine;

namespace PuzzleKit.Demo3D.Editor
{
    public sealed class Demo3DLevelEditorModule : IGameLevelEditorModule
    {
        public string DisplayName => "Demo3D Stack Sort";

        public string CreateDefaultPayloadJson()
        {
            StackSortLevelData data = new StackSortLevelData
            {
                stackCapacity = 3,
                maxMoves = 8,
                stacks = new List<StackColumnData>
                {
                    new StackColumnData { blocks = new List<int> { 1, 2, 1 } },
                    new StackColumnData { blocks = new List<int> { 2, 1, 2 } },
                    new StackColumnData { blocks = new List<int>() }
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

            StackSortLevelData data;
            try
            {
                data = JsonUtility.FromJson<StackSortLevelData>(json);
            }
            catch (Exception ex)
            {
                error = $"JSON parse error: {ex.Message}";
                return false;
            }

            if (data == null)
            {
                error = "Failed to deserialize StackSortLevelData.";
                return false;
            }

            if (data.stackCapacity < 2)
            {
                error = "stackCapacity must be at least 2.";
                return false;
            }

            if (data.maxMoves <= 0)
            {
                error = "maxMoves must be greater than 0.";
                return false;
            }

            if (data.stacks == null || data.stacks.Count < 2)
            {
                error = "At least 2 stacks are required.";
                return false;
            }

            Dictionary<int, int> colorCounts = new Dictionary<int, int>();
            int totalBlocks = 0;

            for (int i = 0; i < data.stacks.Count; i++)
            {
                List<int> blocks = data.stacks[i]?.blocks;
                if (blocks == null)
                {
                    continue;
                }

                if (blocks.Count > data.stackCapacity)
                {
                    error = $"Stack {i} has {blocks.Count} blocks, exceeding stackCapacity {data.stackCapacity}.";
                    return false;
                }

                for (int j = 0; j < blocks.Count; j++)
                {
                    int color = blocks[j];
                    if (color <= 0)
                    {
                        error = $"Stack {i} block {j} has invalid color ID {color} (must be > 0).";
                        return false;
                    }

                    colorCounts.TryGetValue(color, out int count);
                    colorCounts[color] = count + 1;
                    totalBlocks++;
                }
            }

            if (totalBlocks == 0)
            {
                error = "Level must contain at least one block.";
                return false;
            }

            foreach (KeyValuePair<int, int> kvp in colorCounts)
            {
                if (kvp.Value % data.stackCapacity != 0)
                {
                    error = $"Color {kvp.Key} count ({kvp.Value}) must be a multiple of stackCapacity ({data.stackCapacity}).";
                    return false;
                }
            }

            if (new StackSortBoardLogic(data).IsWon)
            {
                error = "Level is already solved.";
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

            StackSortLevelData data;
            try
            {
                data = string.IsNullOrWhiteSpace(doc.PayloadJson)
                    ? null
                    : JsonUtility.FromJson<StackSortLevelData>(doc.PayloadJson);
            }
            catch (Exception ex)
            {
                EditorGUILayout.HelpBox($"Invalid Stack Sort JSON: {ex.Message}", MessageType.Error);
                return;
            }

            if (data == null || data.stacks == null || data.stacks.Count < 2)
            {
                EditorGUILayout.HelpBox(
                    "Payload is not a valid Stack Sort level. Click below to initialize default stacks.",
                    MessageType.Warning);
                if (GUILayout.Button("Initialize Stack Sort Level"))
                {
                    doc.PayloadJson = CreateDefaultPayloadJson();
                    doc.IsDirty = true;
                }

                return;
            }

            bool changed = false;

            int newCapacity = Mathf.Clamp(EditorGUILayout.IntField("Stack Capacity", data.stackCapacity), 2, 8);
            int newMaxMoves = Mathf.Max(1, EditorGUILayout.IntField("Max Moves", data.maxMoves));
            if (newCapacity != data.stackCapacity)
            {
                data.stackCapacity = newCapacity;
                changed = true;
            }

            if (newMaxMoves != data.maxMoves)
            {
                data.maxMoves = newMaxMoves;
                changed = true;
            }

            EditorGUILayout.Space(4f);
            for (int i = 0; i < data.stacks.Count; i++)
            {
                StackColumnData column = data.stacks[i] ?? new StackColumnData();
                data.stacks[i] = column;
                column.blocks ??= new List<int>();

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"Stack {i}", GUILayout.Width(64f));

                for (int b = 0; b < column.blocks.Count; b++)
                {
                    int updated = Mathf.Max(1, EditorGUILayout.IntField(column.blocks[b], GUILayout.Width(28f)));
                    if (updated != column.blocks[b])
                    {
                        column.blocks[b] = updated;
                        changed = true;
                    }
                }

                if (column.blocks.Count < data.stackCapacity && GUILayout.Button("+", GUILayout.Width(24f)))
                {
                    column.blocks.Add(1);
                    changed = true;
                }

                if (column.blocks.Count > 0 && GUILayout.Button("-", GUILayout.Width(24f)))
                {
                    column.blocks.RemoveAt(column.blocks.Count - 1);
                    changed = true;
                }

                if (data.stacks.Count > 2 && GUILayout.Button("X", GUILayout.Width(24f)))
                {
                    data.stacks.RemoveAt(i);
                    changed = true;
                    EditorGUILayout.EndHorizontal();
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("Add Stack"))
            {
                data.stacks.Add(new StackColumnData());
                changed = true;
            }

            if (changed)
            {
                doc.PayloadJson = JsonUtility.ToJson(data, true);
                doc.IsDirty = true;
            }
        }
    }
}
