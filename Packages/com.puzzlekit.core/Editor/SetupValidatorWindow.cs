using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PuzzleKit.Core.Editor
{
    public sealed class SetupValidatorWindow : EditorWindow
    {
        private List<ValidationIssue> _issues = new List<ValidationIssue>();
        private Vector2 _scrollPosition;

        [MenuItem("Window/PuzzleKit/Setup & Dependency Validator")]
        public static void Open()
        {
            GetWindow<SetupValidatorWindow>("PuzzleKit Validator");
        }

        private void OnEnable()
        {
            RunValidation();
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("PuzzleKit Setup & Dependency Validator", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Re-Validate", EditorStyles.toolbarButton, GUILayout.Width(90f)))
                {
                    RunValidation();
                }
            }

            int errorCount = 0;
            int warningCount = 0;
            for (int i = 0; i < _issues.Count; i++)
            {
                if (_issues[i].IsError)
                {
                    errorCount++;
                }
                else
                {
                    warningCount++;
                }
            }

            if (_issues.Count == 0)
            {
                EditorGUILayout.HelpBox("All setup, dependency, boundary, and config checks passed.", MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox($"Found {errorCount} error(s) and {warningCount} warning(s).", errorCount > 0 ? MessageType.Error : MessageType.Warning);

            using (EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(_scrollPosition))
            {
                _scrollPosition = scroll.scrollPosition;
                for (int i = 0; i < _issues.Count; i++)
                {
                    ValidationIssue issue = _issues[i];
                    EditorGUILayout.HelpBox($"[{issue.Category}] {issue.Message}", issue.IsError ? MessageType.Error : MessageType.Warning);
                }
            }
        }

        private void RunValidation()
        {
            _issues = SetupDependencyValidator.ValidateProject();
            Repaint();
        }
    }
}
