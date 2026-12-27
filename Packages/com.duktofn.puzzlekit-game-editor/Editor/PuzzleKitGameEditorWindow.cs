using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PuzzleKit.Core;
using UnityEditor;
using UnityEngine;

namespace PuzzleKit.GameEditor
{
    public sealed class PuzzleKitGameEditorWindow : EditorWindow
    {
        public const string PlaytestLevelIdPrefKey = "PuzzleKit.PlaytestLevelId";
        private const string WorkspacePathPrefKey = "PuzzleKit.GameEditor.WorkspacePath";
        private const string DefaultConfigsFolder = "Assets/Starter/Configs";
        private static readonly TimeSpan DefaultSolverTimeout = TimeSpan.FromSeconds(5);

        private static readonly string[] BuiltInTabNames =
        {
            "Levels",
            "Economy & Shop",
            "Rewards",
            "Events & Deals",
            "Ads & IAP",
            "Localization",
            "Remote Config"
        };

        private readonly GameEditorWorkspace _workspace = new GameEditorWorkspace();
        private readonly List<IGameLevelEditorModule> _modules = new List<IGameLevelEditorModule>();
        private readonly List<ILevelSolver> _solvers = new List<ILevelSolver>();
        private readonly List<IGameConfigTab> _customTabs = new List<IGameConfigTab>();
        private readonly List<ILevelPublisher> _publishers = new List<ILevelPublisher>();
        private readonly Dictionary<UnityEngine.Object, UnityEditor.Editor> _cachedEditors = new Dictionary<UnityEngine.Object, UnityEditor.Editor>();
        private readonly Dictionary<string, SolverResult> _solverResults = new Dictionary<string, SolverResult>(StringComparer.Ordinal);
        private readonly Dictionary<Type, string> _selectedConfigPaths = new Dictionary<Type, string>();

        private string[] _allTabNames = BuiltInTabNames;
        private int _selectedTab;
        private int _selectedModuleIndex;
        private int _selectedSolverIndex;
        private int _selectedPublisherIndex;
        private int _selectedLevelIndex = -1;

        private string _workspacePathInput;
        private string _remoteConfigJsonBuffer;
        private string _statusMessage;
        private MessageType _statusType = MessageType.Info;

        private Vector2 _levelListScroll;
        private Vector2 _levelInspectorScroll;
        private Vector2 _configScroll;
        private Vector2 _remoteConfigScroll;
        private Vector2 _csvPreviewScroll;

        private CancellationTokenSource _asyncCts;
        private bool _isBusy;

        [InitializeOnLoadMethod]
        private static void RegisterPlayModeStateReset()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode && EditorPrefs.HasKey(PlaytestLevelIdPrefKey))
            {
                EditorPrefs.DeleteKey(PlaytestLevelIdPrefKey);
            }
        }

        [MenuItem("Window/PuzzleKit/Game Editor")]
        public static void Open()
        {
            GetWindow<PuzzleKitGameEditorWindow>("PuzzleKit Game Editor");
        }

        private void OnEnable()
        {
            DiscoverExtensions();
            _workspacePathInput = EditorPrefs.GetString(WorkspacePathPrefKey, GameEditorWorkspace.DefaultWorkspaceAssetPath);
            if (!GameEditorWorkspace.IsValidAssetsRelativePath(_workspacePathInput))
            {
                _workspacePathInput = GameEditorWorkspace.DefaultWorkspaceAssetPath;
            }

            _workspace.SetWorkspacePath(_workspacePathInput);
            TryLoadWorkspace(null);
        }

        private void OnDisable()
        {
            CancelRunningOperation();
            ClearCachedEditors();
        }

        private void OnGUI()
        {
            _selectedTab = GUILayout.Toolbar(_selectedTab, _allTabNames);

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                EditorGUILayout.HelpBox(_statusMessage, _statusType);
            }

            if (_isBusy)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox("Running async operation...", MessageType.Info);
                    if (GUILayout.Button("Cancel", GUILayout.Width(80f), GUILayout.Height(36f)))
                    {
                        CancelRunningOperation();
                    }
                }
            }

            switch (_selectedTab)
            {
                case 0:
                    DrawLevelsTab();
                    break;
                case 1:
                    DrawConfigScroll(() =>
                    {
                        DrawConfigAssetSection<CurrencyConfig>("CurrencyConfig.asset");
                        DrawConfigAssetSection<ShopConfig>("ShopConfig.asset");
                        DrawConfigAssetSection<InventoryConfig>("InventoryConfig.asset");
                    });
                    break;
                case 2:
                    DrawConfigScroll(() => DrawConfigAssetSection<RewardConfig>("RewardConfig.asset"));
                    break;
                case 3:
                    DrawConfigScroll(() => DrawConfigAssetSection<EventDealConfig>("EventDealConfig.asset"));
                    break;
                case 4:
                    DrawConfigScroll(() =>
                    {
                        DrawConfigAssetSection<AdsConfig>("AdsConfig.asset");
                        DrawConfigAssetSection<IapConfig>("IapConfig.asset");
                    });
                    break;
                case 5:
                    DrawLocalizationTab();
                    break;
                case 6:
                    DrawRemoteConfigTab();
                    break;
                default:
                    int customIndex = _selectedTab - BuiltInTabNames.Length;
                    if (customIndex >= 0 && customIndex < _customTabs.Count)
                    {
                        _customTabs[customIndex].OnGUI();
                    }

                    break;
            }
        }

        private void DiscoverExtensions()
        {
            _modules.Clear();
            _solvers.Clear();
            _customTabs.Clear();
            _publishers.Clear();

            InstantiateDerived(_modules);
            InstantiateDerived(_solvers);
            InstantiateDerived(_customTabs);
            InstantiateDerived(_publishers);

            _customTabs.Sort((a, b) => a.Order.CompareTo(b.Order));

            _allTabNames = new string[BuiltInTabNames.Length + _customTabs.Count];
            Array.Copy(BuiltInTabNames, _allTabNames, BuiltInTabNames.Length);
            for (int i = 0; i < _customTabs.Count; i++)
            {
                _allTabNames[BuiltInTabNames.Length + i] = _customTabs[i].TabName;
            }
        }

        private static void InstantiateDerived<T>(List<T> target) where T : class
        {
            TypeCache.TypeCollection types = TypeCache.GetTypesDerivedFrom<T>();
            for (int i = 0; i < types.Count; i++)
            {
                Type type = types[i];
                if (type.IsAbstract || type.IsInterface || type.GetConstructor(Type.EmptyTypes) == null)
                {
                    continue;
                }

                if (Activator.CreateInstance(type) is T instance)
                {
                    target.Add(instance);
                }
            }
        }

        private void DrawLevelsTab()
        {
            DrawWorkspaceToolbar();

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawLevelListPane();
                DrawLevelInspectorPane();
            }
        }

        private void DrawWorkspaceToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Workspace:", GUILayout.Width(72f));
                _workspacePathInput = EditorGUILayout.TextField(_workspacePathInput, GUILayout.MinWidth(180f));

                using (new EditorGUI.DisabledScope(_isBusy))
                {
                    if (GUILayout.Button("Load", EditorStyles.toolbarButton, GUILayout.Width(50f)))
                    {
                        LoadWorkspaceFromInput();
                    }

                    if (GUILayout.Button("Save All", EditorStyles.toolbarButton, GUILayout.Width(64f)))
                    {
                        SaveWorkspace();
                    }
                }

                if (_modules.Count > 0)
                {
                    string[] moduleNames = new string[_modules.Count];
                    for (int i = 0; i < _modules.Count; i++)
                    {
                        moduleNames[i] = _modules[i].DisplayName;
                    }

                    _selectedModuleIndex = EditorGUILayout.Popup(_selectedModuleIndex, moduleNames, EditorStyles.toolbarPopup, GUILayout.Width(150f));
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Bulk Export", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                {
                    RunBulkExport();
                }

                using (new EditorGUI.DisabledScope(_isBusy))
                {
                    if (GUILayout.Button("Bulk Import", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                    {
                        RunBulkImport();
                    }
                }

                if (_publishers.Count > 1)
                {
                    string[] publisherNames = new string[_publishers.Count];
                    for (int i = 0; i < _publishers.Count; i++)
                    {
                        publisherNames[i] = _publishers[i].DisplayName;
                    }

                    _selectedPublisherIndex = EditorGUILayout.Popup(_selectedPublisherIndex, publisherNames, EditorStyles.toolbarPopup, GUILayout.Width(150f));
                }

                using (new EditorGUI.DisabledScope(_isBusy || _publishers.Count == 0))
                {
                    if (GUILayout.Button("Publish CDN Bundle", EditorStyles.toolbarButton, GUILayout.Width(125f)))
                    {
                        PublishBundleAsync().Forget();
                    }
                }
            }
        }

        private void DrawLevelListPane()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(250f)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(_isBusy))
                    {
                        if (GUILayout.Button("Add"))
                        {
                            IGameLevelEditorModule module = GetSelectedModule();
                            string defaultJson = module != null ? module.CreateDefaultPayloadJson() : "{}";
                            _workspace.AddLevel(defaultJson);
                            _selectedLevelIndex = _workspace.Documents.Count - 1;
                        }
                    }

                    using (new EditorGUI.DisabledScope(_isBusy || _selectedLevelIndex < 0 || _selectedLevelIndex >= _workspace.Documents.Count))
                    {
                        if (GUILayout.Button("Dup"))
                        {
                            _workspace.DuplicateLevel(_selectedLevelIndex);
                            _selectedLevelIndex++;
                        }

                        if (GUILayout.Button("Del"))
                        {
                            _workspace.DeleteLevel(_selectedLevelIndex);
                            _selectedLevelIndex = Mathf.Clamp(_selectedLevelIndex, -1, _workspace.Documents.Count - 1);
                        }

                        if (GUILayout.Button("Up") && _selectedLevelIndex > 0)
                        {
                            _workspace.MoveLevel(_selectedLevelIndex, _selectedLevelIndex - 1);
                            _selectedLevelIndex--;
                        }

                        if (GUILayout.Button("Dn") && _selectedLevelIndex < _workspace.Documents.Count - 1)
                        {
                            _workspace.MoveLevel(_selectedLevelIndex, _selectedLevelIndex + 1);
                            _selectedLevelIndex++;
                        }
                    }
                }

                using (EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(_levelListScroll, EditorStyles.helpBox))
                {
                    _levelListScroll = scroll.scrollPosition;
                    for (int i = 0; i < _workspace.Documents.Count; i++)
                    {
                        LevelDocument doc = _workspace.Documents[i];
                        string dirtyTag = doc.IsDirty ? "*" : string.Empty;
                        string solverTag = GetSolverTag(doc.Descriptor.id);
                        string label = $"{i + 1:00}. {doc.Descriptor.id}{dirtyTag} [D{doc.Descriptor.difficulty}]{solverTag}";

                        bool isSelected = i == _selectedLevelIndex;
                        GUIStyle style = isSelected ? EditorStyles.whiteBoldLabel : EditorStyles.label;
                        if (GUILayout.Button(label, style))
                        {
                            _selectedLevelIndex = i;
                        }
                    }
                }
            }
        }

        private void DrawLevelInspectorPane()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                if (_selectedLevelIndex < 0 || _selectedLevelIndex >= _workspace.Documents.Count)
                {
                    EditorGUILayout.HelpBox("Select or add a level to inspect.", MessageType.Info);
                    return;
                }

                LevelDocument doc = _workspace.Documents[_selectedLevelIndex];
                using (EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(_levelInspectorScroll))
                {
                    _levelInspectorScroll = scroll.scrollPosition;

                    EditorGUI.BeginChangeCheck();
                    doc.Descriptor.id = EditorGUILayout.TextField("Level ID", doc.Descriptor.id);
                    doc.Descriptor.difficulty = EditorGUILayout.IntField("Difficulty", doc.Descriptor.difficulty);
                    if (EditorGUI.EndChangeCheck())
                    {
                        doc.IsDirty = true;
                    }

                    EditorGUILayout.LabelField("File", doc.Descriptor.file ?? string.Empty);
                    EditorGUILayout.LabelField("SHA-256", doc.Descriptor.hash ?? string.Empty);

                    EditorGUILayout.Space(6f);

                    IGameLevelEditorModule module = GetSelectedModule();
                    if (module != null)
                    {
                        module.OnDrawLevelInspector(doc);
                    }
                    else
                    {
                        EditorGUILayout.LabelField("Raw Level JSON", EditorStyles.boldLabel);
                        EditorGUI.BeginChangeCheck();
                        string updated = EditorGUILayout.TextArea(doc.PayloadJson ?? "{}", GUILayout.MinHeight(240f));
                        if (EditorGUI.EndChangeCheck())
                        {
                            doc.PayloadJson = updated;
                            doc.IsDirty = true;
                        }
                    }

                    EditorGUILayout.Space(8f);
                    DrawLevelActionButtons(doc, module);
                }
            }
        }

        private void DrawLevelActionButtons(LevelDocument doc, IGameLevelEditorModule module)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate"))
                {
                    ValidateLevel(doc, module);
                }

                using (new EditorGUI.DisabledScope(_isBusy))
                {
                    if (GUILayout.Button("Playtest Level"))
                    {
                        PlaytestLevel(doc);
                    }
                }
            }

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (_solvers.Count > 1)
                {
                    string[] solverNames = new string[_solvers.Count];
                    for (int i = 0; i < _solvers.Count; i++)
                    {
                        solverNames[i] = _solvers[i].SolverName;
                    }

                    _selectedSolverIndex = EditorGUILayout.Popup(_selectedSolverIndex, solverNames, GUILayout.Width(160f));
                }

                using (new EditorGUI.DisabledScope(_isBusy || _solvers.Count == 0))
                {
                    if (GUILayout.Button("Check Solvable"))
                    {
                        SolveSingleLevelAsync(doc).Forget();
                    }

                    if (GUILayout.Button("Batch Solve All"))
                    {
                        BatchSolveAllAsync().Forget();
                    }
                }
            }
        }

        private void DrawLocalizationTab()
        {
            DrawConfigScroll(() =>
            {
                LocalizationConfig config = DrawConfigAssetSection<LocalizationConfig>("LocalizationConfig.asset");
                if (config == null)
                {
                    return;
                }

                EditorGUILayout.Space(8f);
                EditorGUILayout.LabelField("CSV Preview", EditorStyles.boldLabel);

                if (config.CsvAsset == null)
                {
                    EditorGUILayout.HelpBox("Assign a CSV TextAsset on LocalizationConfig to preview localization keys.", MessageType.Warning);
                    return;
                }

                if (GUILayout.Button("Ping CSV Asset", GUILayout.Width(120f)))
                {
                    EditorGUIUtility.PingObject(config.CsvAsset);
                }

                string preview = config.CsvAsset.text ?? string.Empty;
                if (preview.Length > 4000)
                {
                    preview = preview.Substring(0, 4000) + "\n... (truncated)";
                }

                using (EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(_csvPreviewScroll, GUILayout.Height(220f)))
                {
                    _csvPreviewScroll = scroll.scrollPosition;
                    EditorGUILayout.SelectableLabel(preview, EditorStyles.textArea, GUILayout.ExpandHeight(true));
                }
            });
        }

        private void DrawRemoteConfigTab()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label($"remote_config.json ({_workspace.WorkspaceAssetPath})", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_isBusy))
                {
                    if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(64f)))
                    {
                        ReloadRemoteConfig();
                    }

                    if (GUILayout.Button("Validate & Save", EditorStyles.toolbarButton, GUILayout.Width(110f)))
                    {
                        if (SaveWorkspace())
                        {
                            SetStatus("Saved remote_config.json.", MessageType.Info);
                        }
                    }
                }
            }

            using (EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(_remoteConfigScroll))
            {
                _remoteConfigScroll = scroll.scrollPosition;
                _remoteConfigJsonBuffer = EditorGUILayout.TextArea(_remoteConfigJsonBuffer ?? "{}", GUILayout.ExpandHeight(true));
            }
        }

        private void DrawConfigScroll(Action body)
        {
            using (EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(_configScroll))
            {
                _configScroll = scroll.scrollPosition;
                body();
            }
        }

        private T DrawConfigAssetSection<T>(string defaultFileName) where T : ScriptableObject
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(typeof(T).Name, EditorStyles.boldLabel);

            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
            if (guids.Length == 0)
            {
                EditorGUILayout.HelpBox($"No {typeof(T).Name} asset found in project.", MessageType.Warning);
                if (GUILayout.Button($"Create {typeof(T).Name} in {DefaultConfigsFolder}/", GUILayout.Width(280f)))
                {
                    return CreateConfigAsset<T>(defaultFileName);
                }

                return null;
            }

            string[] paths = new string[guids.Length];
            for (int i = 0; i < guids.Length; i++)
            {
                paths[i] = AssetDatabase.GUIDToAssetPath(guids[i]);
            }

            Array.Sort(paths, StringComparer.OrdinalIgnoreCase);

            int selectedIndex = 0;
            if (_selectedConfigPaths.TryGetValue(typeof(T), out string savedPath))
            {
                int foundIndex = Array.IndexOf(paths, savedPath);
                if (foundIndex >= 0)
                {
                    selectedIndex = foundIndex;
                }
            }

            if (paths.Length > 1)
            {
                selectedIndex = EditorGUILayout.Popup("Select Asset", selectedIndex, paths);
            }

            _selectedConfigPaths[typeof(T)] = paths[selectedIndex];
            T asset = AssetDatabase.LoadAssetAtPath<T>(paths[selectedIndex]);
            if (asset == null)
            {
                return null;
            }

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField("Asset", asset, typeof(T), false);
            }

            UnityEditor.Editor editor = GetOrCreateEditor(asset);
            editor.OnInspectorGUI();
            return asset;
        }

        private static T CreateConfigAsset<T>(string fileName) where T : ScriptableObject
        {
            string fullDir = Path.GetFullPath(Path.Combine(Application.dataPath, DefaultConfigsFolder.Substring("Assets/".Length)));
            Directory.CreateDirectory(fullDir);

            string assetPath = $"{DefaultConfigsFolder}/{fileName}";
            T instance = CreateInstance<T>();
            AssetDatabase.CreateAsset(instance, assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return instance;
        }

        private UnityEditor.Editor GetOrCreateEditor(UnityEngine.Object target)
        {
            if (_cachedEditors.TryGetValue(target, out UnityEditor.Editor existing) && existing != null)
            {
                return existing;
            }

            UnityEditor.Editor created = UnityEditor.Editor.CreateEditor(target);
            _cachedEditors[target] = created;
            return created;
        }

        private void ClearCachedEditors()
        {
            foreach (KeyValuePair<UnityEngine.Object, UnityEditor.Editor> pair in _cachedEditors)
            {
                if (pair.Value != null)
                {
                    DestroyImmediate(pair.Value);
                }
            }

            _cachedEditors.Clear();
        }

        private IGameLevelEditorModule GetSelectedModule()
        {
            return _modules.Count > 0 && _selectedModuleIndex >= 0 && _selectedModuleIndex < _modules.Count
                ? _modules[_selectedModuleIndex]
                : null;
        }

        private bool TryLoadWorkspace(string successMessage)
        {
            try
            {
                _workspace.Load();
                _remoteConfigJsonBuffer = _workspace.SerializeRemoteConfigJson();
                _selectedLevelIndex = _workspace.Documents.Count > 0 ? 0 : -1;
                if (!string.IsNullOrEmpty(successMessage))
                {
                    SetStatus(successMessage, MessageType.Info);
                }

                return true;
            }
            catch (Exception ex)
            {
                _remoteConfigJsonBuffer = _workspace.SerializeRemoteConfigJson();
                _selectedLevelIndex = -1;
                SetStatus($"Load failed: {ex.Message}", MessageType.Error);
                return false;
            }
        }

        private void ReloadRemoteConfig()
        {
            try
            {
                _workspace.ReloadRemoteConfig();
                _remoteConfigJsonBuffer = _workspace.SerializeRemoteConfigJson();
                SetStatus("Reloaded remote_config.json.", MessageType.Info);
            }
            catch (Exception ex)
            {
                SetStatus($"Reload failed: {ex.Message}", MessageType.Error);
            }
        }

        private bool TryApplyPendingRemoteConfig()
        {
            if (_remoteConfigJsonBuffer == null)
            {
                return true;
            }

            if (!_workspace.TryApplyRemoteConfigJson(_remoteConfigJsonBuffer, out string error))
            {
                SetStatus($"Invalid Remote Config JSON: {error}", MessageType.Error);
                return false;
            }

            return true;
        }

        private void LoadWorkspaceFromInput()
        {
            if (!GameEditorWorkspace.IsValidAssetsRelativePath(_workspacePathInput))
            {
                SetStatus("Workspace path must start with 'Assets/' and never point to 'Packages/'.", MessageType.Error);
                return;
            }

            _workspace.SetWorkspacePath(_workspacePathInput);
            EditorPrefs.SetString(WorkspacePathPrefKey, _workspace.WorkspaceAssetPath);
            _solverResults.Clear();
            if (TryLoadWorkspace(null))
            {
                SetStatus($"Loaded {_workspace.Documents.Count} level(s) from {_workspace.WorkspaceAssetPath}.", MessageType.Info);
            }
        }

        private bool SaveWorkspace()
        {
            if (!TryApplyPendingRemoteConfig())
            {
                return false;
            }

            try
            {
                _workspace.SaveAll();
                _remoteConfigJsonBuffer = _workspace.SerializeRemoteConfigJson();
                SetStatus($"Saved {_workspace.Documents.Count} level(s) to {_workspace.WorkspaceAssetPath}.", MessageType.Info);
                return true;
            }
            catch (Exception ex)
            {
                SetStatus($"Save failed: {ex.Message}", MessageType.Error);
                return false;
            }
        }

        private void ValidateLevel(LevelDocument doc, IGameLevelEditorModule module)
        {
            if (module != null)
            {
                bool valid = module.ValidatePayload(doc.PayloadJson, out string error);
                SetStatus(valid ? $"Level '{doc.Descriptor.id}' is valid." : $"Validation failed: {error}", valid ? MessageType.Info : MessageType.Error);
                return;
            }

            try
            {
                JToken.Parse(doc.PayloadJson ?? string.Empty);
                SetStatus($"Level '{doc.Descriptor.id}' JSON syntax is valid.", MessageType.Info);
            }
            catch (JsonException ex)
            {
                SetStatus($"Invalid JSON in '{doc.Descriptor.id}': {ex.Message}", MessageType.Error);
            }
        }

        private void PlaytestLevel(LevelDocument doc)
        {
            if (!SaveWorkspace())
            {
                return;
            }

            EditorPrefs.SetString(PlaytestLevelIdPrefKey, doc.Descriptor.id);
            EditorApplication.isPlaying = true;
        }

        private void RunBulkExport()
        {
            string folder = EditorUtility.OpenFolderPanel("Bulk Export Levels JSON", string.Empty, string.Empty);
            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            try
            {
                int count = _workspace.BulkExportJson(folder);
                SetStatus($"Exported {count} level(s) to '{folder}'.", MessageType.Info);
            }
            catch (Exception ex)
            {
                SetStatus($"Bulk export failed: {ex.Message}", MessageType.Error);
            }
        }

        private void RunBulkImport()
        {
            string folder = EditorUtility.OpenFolderPanel("Bulk Import Levels JSON", string.Empty, string.Empty);
            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            try
            {
                int count = _workspace.BulkImportJson(folder);
                if (_selectedLevelIndex < 0 && _workspace.Documents.Count > 0)
                {
                    _selectedLevelIndex = 0;
                }

                SetStatus($"Imported {count} level(s) from '{folder}'. Click Save All to persist.", MessageType.Info);
            }
            catch (Exception ex)
            {
                SetStatus($"Bulk import failed: {ex.Message}", MessageType.Error);
            }
        }

        private async UniTaskVoid SolveSingleLevelAsync(LevelDocument doc)
        {
            ILevelSolver solver = _solvers[_selectedSolverIndex];
            BeginAsyncOperation();
            CancellationToken outerCt = _asyncCts.Token;
            try
            {
                SolverResult result;
                using (CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(outerCt))
                {
                    linkedCts.CancelAfter(DefaultSolverTimeout);
                    try
                    {
                        result = await solver.SolveAsync(doc.PayloadJson ?? string.Empty, DefaultSolverTimeout, linkedCts.Token);
                    }
                    catch (OperationCanceledException) when (!outerCt.IsCancellationRequested)
                    {
                        result = new SolverResult(false, -1, true, "Timed out.");
                    }
                }

                string levelId = doc.Descriptor != null ? doc.Descriptor.id : string.Empty;
                if (!string.IsNullOrEmpty(levelId))
                {
                    _solverResults[levelId] = result;
                }

                string status = result.TimedOut
                    ? $"'{levelId}' timed out: {result.Summary}"
                    : result.IsSolvable
                        ? $"'{levelId}' solvable in {result.MinMoves} moves. {result.Summary}"
                        : $"'{levelId}' UNSOLVABLE. {result.Summary}";
                SetStatus(status, result.IsSolvable ? MessageType.Info : MessageType.Warning);
            }
            catch (OperationCanceledException)
            {
                SetStatus("Solver cancelled.", MessageType.Warning);
            }
            catch (Exception ex)
            {
                SetStatus($"Solver error: {ex.Message}", MessageType.Error);
            }
            finally
            {
                EndAsyncOperation();
            }
        }

        private async UniTaskVoid BatchSolveAllAsync()
        {
            ILevelSolver solver = _solvers[_selectedSolverIndex];
            BeginAsyncOperation();
            try
            {
                BatchSolverReport report = await BatchSolverRunner.RunAsync(
                    solver,
                    _workspace.Documents,
                    DefaultSolverTimeout,
                    _asyncCts.Token,
                    (completed, total, doc, result) =>
                    {
                        string levelId = doc.Descriptor != null ? doc.Descriptor.id : string.Empty;
                        if (!string.IsNullOrEmpty(levelId))
                        {
                            _solverResults[levelId] = result;
                        }

                        SetStatus($"Solving {completed}/{total}: {levelId}...", MessageType.Info);
                    });

                SetStatus(
                    $"Batch solve complete: {report.SolvableCount}/{report.TotalCount} solvable, {report.UnsolvableCount} unsolvable, {report.TimedOutCount} timed out.",
                    report.UnsolvableCount == 0 && report.TimedOutCount == 0 ? MessageType.Info : MessageType.Warning);
            }
            catch (OperationCanceledException)
            {
                SetStatus("Batch solve cancelled.", MessageType.Warning);
            }
            catch (Exception ex)
            {
                SetStatus($"Batch solve error: {ex.Message}", MessageType.Error);
            }
            finally
            {
                EndAsyncOperation();
            }
        }

        private async UniTaskVoid PublishBundleAsync()
        {
            if (!TryApplyPendingRemoteConfig())
            {
                return;
            }

            ILevelPublisher publisher = _publishers[_selectedPublisherIndex];
            BeginAsyncOperation();
            try
            {
                PublishBundle bundle = _workspace.BuildPublishBundle();
                PublishResult result = await publisher.PublishAsync(bundle, _asyncCts.Token);
                SetStatus(
                    result.Succeeded ? $"Published CDN bundle to '{result.OutputLocation}'." : $"Publish failed: {result.Error}",
                    result.Succeeded ? MessageType.Info : MessageType.Error);
            }
            catch (OperationCanceledException)
            {
                SetStatus("Publish cancelled.", MessageType.Warning);
            }
            catch (Exception ex)
            {
                SetStatus($"Publish failed: {ex.Message}", MessageType.Error);
            }
            finally
            {
                EndAsyncOperation();
            }
        }

        private string GetSolverTag(string levelId)
        {
            if (string.IsNullOrEmpty(levelId) || !_solverResults.TryGetValue(levelId, out SolverResult result))
            {
                return string.Empty;
            }

            if (result.TimedOut)
            {
                return " [TIMEOUT]";
            }

            return result.IsSolvable ? $" [OK:{result.MinMoves}]" : " [FAIL]";
        }

        private void BeginAsyncOperation()
        {
            CancelRunningOperation();
            _asyncCts = new CancellationTokenSource();
            _isBusy = true;
            Repaint();
        }

        private void EndAsyncOperation()
        {
            _isBusy = false;
            CancelRunningOperation();
            Repaint();
        }

        private void CancelRunningOperation()
        {
            if (_asyncCts == null)
            {
                return;
            }

            if (!_asyncCts.IsCancellationRequested)
            {
                _asyncCts.Cancel();
            }

            _asyncCts.Dispose();
            _asyncCts = null;
        }

        private void SetStatus(string message, MessageType type)
        {
            _statusMessage = message;
            _statusType = type;
            Repaint();
        }
    }
}
