// ============================================================================
// PinwheelTerrainStudioWindow.cs — Unified Pinwheel Terrain Studio Hub
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// Stamps & Naturalize • Auto-Texture • Paths • Trees • Grass & Flowers • Erosion
// ============================================================================
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    public interface ITerrainStudioTab
    {
        string TabName { get; }
        void OnEnable(Terrain terrain);
        void OnDisable();
        void OnGUI(Terrain terrain, EditorWindow host, ref string status);
        void OnSceneGUI(Terrain terrain, SceneView sceneView, EditorWindow host);
    }

    public sealed class PinwheelTerrainStudioWindow : EditorWindow
    {
        private const float RaiseBaseMeters = 15f;

        [SerializeField] private Terrain targetTerrain;
        [SerializeField] private int activeTabIndex;

        [SerializeField] private TerrainStampTab stampTab = new TerrainStampTab();
        [SerializeField] private TerrainAutoTextureTab autoTextureTab = new TerrainAutoTextureTab();
        [SerializeField] private TerrainPathsTab pathsTab = new TerrainPathsTab();
        [SerializeField] private TerrainTreesTab treesTab = new TerrainTreesTab();
        [SerializeField] private TerrainGrassTab grassTab = new TerrainGrassTab();
        [SerializeField] private TerrainErosionTab erosionTab = new TerrainErosionTab();

        private ITerrainStudioTab[] _tabs;
        private string[] _tabNames;
        private Vector2 _scroll;
        private string _statusMessage;

        // In-memory snapshot backup for non-destructive stamp experimentation
        private TerrainData _snapshotTerrainData;
        private float[,] _snapshotHeights;
        private float[,,] _snapshotAlphamaps;
        private int _snapshotHeightRes;
        private int _snapshotAlphaWidth;
        private int _snapshotAlphaHeight;
        private int _snapshotAlphaLayers;

        private static readonly Color ObsidianBg = new Color(0.10f, 0.095f, 0.115f, 1f);
        private static readonly Color ObsidianBar = new Color(0.13f, 0.125f, 0.145f, 1f);
        private static readonly Color ObsidianQuickBar = new Color(0.115f, 0.11f, 0.13f, 1f);
        private static readonly Color WarmGold = new Color(0.78f, 0.63f, 0.35f, 1f);
        private static readonly Color WarmGoldBright = new Color(0.95f, 0.78f, 0.42f, 1f);
        private static readonly Color IvoryText = new Color(0.95f, 0.92f, 0.86f, 1f);
        private static readonly Color MutedText = new Color(0.68f, 0.63f, 0.57f, 1f);

        [MenuItem("Tools/Pinwheel Studios/Pinwheel Terrain Studio")]
        public static void OpenWindow()
        {
            var win = GetWindow<PinwheelTerrainStudioWindow>("Pinwheel Terrain Studio");
            win.minSize = new Vector2(410f, 620f);
            win.Show();
        }

        private void EnsureTabsInitialized()
        {
            if (stampTab == null) stampTab = new TerrainStampTab();
            if (autoTextureTab == null) autoTextureTab = new TerrainAutoTextureTab();
            if (pathsTab == null) pathsTab = new TerrainPathsTab();
            if (treesTab == null) treesTab = new TerrainTreesTab();
            if (grassTab == null) grassTab = new TerrainGrassTab();
            if (erosionTab == null) erosionTab = new TerrainErosionTab();

            if (_tabs == null || _tabs.Length != 6)
            {
                _tabs = new ITerrainStudioTab[]
                {
                    stampTab,
                    autoTextureTab,
                    pathsTab,
                    treesTab,
                    grassTab,
                    erosionTab
                };

                _tabNames = new string[_tabs.Length];
                for (int i = 0; i < _tabs.Length; i++)
                    _tabNames[i] = _tabs[i].TabName;
            }

            activeTabIndex = Mathf.Clamp(activeTabIndex, 0, _tabs.Length - 1);
        }

        private void OnEnable()
        {
            if (targetTerrain == null)
                targetTerrain = Terrain.activeTerrain;

            EnsureTabsInitialized();
            for (int i = 0; i < _tabs.Length; i++)
                _tabs[i].OnEnable(targetTerrain);

            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;

            if (_tabs != null)
            {
                for (int i = 0; i < _tabs.Length; i++)
                    _tabs[i]?.OnDisable();
            }
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            EnsureTabsInitialized();
            if (targetTerrain == null || targetTerrain.terrainData == null)
                return;

            int idx = Mathf.Clamp(activeTabIndex, 0, _tabs.Length - 1);
            _tabs[idx].OnSceneGUI(targetTerrain, sceneView, this);
        }

        private void OnGUI()
        {
            EnsureTabsInitialized();

            DrawHeaderBanner();
            DrawTerrainSelector();
            DrawQuickActionsBar();
            DrawTabBar();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(4f);

            if (targetTerrain == null || targetTerrain.terrainData == null)
            {
                EditorGUILayout.HelpBox("Assign a Terrain (or open a scene with an active Terrain).", MessageType.Warning);
            }
            else
            {
                int idx = Mathf.Clamp(activeTabIndex, 0, _tabs.Length - 1);
                _tabs[idx].OnGUI(targetTerrain, this, ref _statusMessage);
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.EndScrollView();

            DrawStatusBar();

            if (GUI.changed)
                SceneView.RepaintAll();
        }

        private static void DrawHeaderBanner()
        {
            Rect rect = GUILayoutUtility.GetRect(0f, 48f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, ObsidianBg);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), WarmGold);

            GUIStyle title = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                normal = { textColor = IvoryText }
            };
            GUIStyle sub = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = MutedText }
            };

            GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 24f, 20f), "PINWHEEL TERRAIN STUDIO", title);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 26f, rect.width - 24f, 16f), "Stamps & Naturalize • Auto-Texture • Paths • Trees • Grass & Flowers • Erosion", sub);
        }

        private void DrawTerrainSelector()
        {
            Rect barRect = EditorGUILayout.BeginHorizontal(GUILayout.Height(26f));
            EditorGUI.DrawRect(barRect, ObsidianBar);

            GUILayout.Space(6f);
            EditorGUI.BeginChangeCheck();
            targetTerrain = (Terrain)EditorGUILayout.ObjectField("Target Terrain", targetTerrain, typeof(Terrain), true);
            if (EditorGUI.EndChangeCheck())
            {
                for (int i = 0; i < _tabs.Length; i++)
                    _tabs[i].OnEnable(targetTerrain);
                SceneView.RepaintAll();
            }

            if (targetTerrain == null && Terrain.activeTerrain != null)
            {
                if (GUILayout.Button("Use Active", GUILayout.Width(76f)))
                {
                    targetTerrain = Terrain.activeTerrain;
                    for (int i = 0; i < _tabs.Length; i++)
                        _tabs[i].OnEnable(targetTerrain);
                    SceneView.RepaintAll();
                }
            }

            GUILayout.Space(6f);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawQuickActionsBar()
        {
            Rect barRect = EditorGUILayout.BeginHorizontal(GUILayout.Height(26f));
            EditorGUI.DrawRect(barRect, ObsidianQuickBar);

            TerrainData data = targetTerrain != null ? targetTerrain.terrainData : null;
            bool hasTerrain = data != null;
            bool hasSnapshot = hasTerrain
                && _snapshotTerrainData == data
                && _snapshotHeights != null
                && _snapshotHeightRes == data.heightmapResolution;

            GUILayout.Space(6f);
            using (new EditorGUI.DisabledScope(!hasTerrain))
            {
                Color prevBg = GUI.backgroundColor;

                GUI.backgroundColor = new Color(0.82f, 0.67f, 0.38f, 1f);
                if (GUILayout.Button(new GUIContent("Raise Base +15m", "Raises the entire terrain heightmap by +15m so you can carve deep rivers, lakes, and pits even on a flat y=0 terrain."), EditorStyles.miniButtonLeft, GUILayout.Height(20f)))
                {
                    RaiseTerrainBase(data, RaiseBaseMeters);
                }

                GUI.backgroundColor = new Color(0.38f, 0.56f, 0.72f, 1f);
                if (GUILayout.Button(new GUIContent("Save Snapshot", "Captures an in-memory backup of the active terrain's heightmap and alphamaps so you can experiment freely."), EditorStyles.miniButtonMid, GUILayout.Height(20f)))
                {
                    SaveTerrainSnapshot(data);
                }

                using (new EditorGUI.DisabledScope(!hasSnapshot))
                {
                    GUI.backgroundColor = hasSnapshot ? new Color(0.76f, 0.50f, 0.36f, 1f) : new Color(0.32f, 0.31f, 0.34f, 1f);
                    if (GUILayout.Button(new GUIContent("Restore Snapshot", "Restores the saved heightmap and alphamap snapshot for this terrain (supports Ctrl+Z Undo)."), EditorStyles.miniButtonMid, GUILayout.Height(20f)))
                    {
                        RestoreTerrainSnapshot(data);
                    }
                }

                GUI.backgroundColor = new Color(0.36f, 0.35f, 0.40f, 1f);
                if (GUILayout.Button(new GUIContent("Flush", "Flushes terrain rendering caches and syncs the heightmap."), EditorStyles.miniButtonRight, GUILayout.Height(20f), GUILayout.Width(54f)))
                {
                    data.SyncHeightmap();
                    targetTerrain.Flush();
                    _statusMessage = $"Flushed terrain '{targetTerrain.name}' and synced heightmap.";
                    SceneView.RepaintAll();
                }

                GUI.backgroundColor = prevBg;
            }
            GUILayout.Space(6f);
            EditorGUILayout.EndHorizontal();
        }

        private void RaiseTerrainBase(TerrainData data, float meters)
        {
            if (data == null || data.size.y <= 0.0001f)
            {
                _statusMessage = "Cannot raise terrain base: invalid TerrainData height scale.";
                return;
            }

            int res = data.heightmapResolution;
            float[,] heights = data.GetHeights(0, 0, res, res);
            float delta = meters / data.size.y;

            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    heights[y, x] = Mathf.Clamp01(heights[y, x] + delta);
                }
            }

            Undo.RegisterCompleteObjectUndo(data, "Raise Terrain Base +15m");
            data.SetHeightsDelayLOD(0, 0, heights);
            data.SyncHeightmap();
            targetTerrain.Flush();
            EditorUtility.SetDirty(data);

            _statusMessage = $"Raised '{targetTerrain.name}' base by +{meters:0}m (Ctrl+Z to Undo).";
            SceneView.RepaintAll();
        }

        private void SaveTerrainSnapshot(TerrainData data)
        {
            if (data == null)
                return;

            int res = data.heightmapResolution;
            _snapshotTerrainData = data;
            _snapshotHeightRes = res;
            _snapshotHeights = data.GetHeights(0, 0, res, res);

            _snapshotAlphaWidth = data.alphamapWidth;
            _snapshotAlphaHeight = data.alphamapHeight;
            _snapshotAlphaLayers = data.alphamapLayers;
            if (_snapshotAlphaWidth > 0 && _snapshotAlphaHeight > 0 && _snapshotAlphaLayers > 0)
                _snapshotAlphamaps = data.GetAlphamaps(0, 0, _snapshotAlphaWidth, _snapshotAlphaHeight);
            else
                _snapshotAlphamaps = null;

            string alphaInfo = _snapshotAlphamaps != null
                ? $" + {_snapshotAlphaLayers} splat layer(s)"
                : string.Empty;
            _statusMessage = $"Saved in-memory snapshot for '{targetTerrain.name}' ({res}x{res} heights{alphaInfo}).";
        }

        private void RestoreTerrainSnapshot(TerrainData data)
        {
            if (data == null || _snapshotTerrainData != data || _snapshotHeights == null)
            {
                _statusMessage = "No matching snapshot available for the active terrain.";
                return;
            }

            if (data.heightmapResolution != _snapshotHeightRes)
            {
                _statusMessage = "Snapshot heightmap resolution no longer matches this terrain.";
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Restore Terrain Snapshot");

            Undo.RegisterCompleteObjectUndo(data, "Restore Terrain Snapshot");
            data.SetHeightsDelayLOD(0, 0, _snapshotHeights);
            data.SyncHeightmap();

            bool restoredAlpha = false;
            if (_snapshotAlphamaps != null
                && data.alphamapWidth == _snapshotAlphaWidth
                && data.alphamapHeight == _snapshotAlphaHeight
                && data.alphamapLayers == _snapshotAlphaLayers)
            {
                Texture2D[] alphaTextures = data.alphamapTextures;
                if (alphaTextures != null)
                {
                    for (int i = 0; i < alphaTextures.Length; i++)
                    {
                        if (alphaTextures[i] != null)
                            Undo.RegisterCompleteObjectUndo(alphaTextures[i], "Restore Terrain Snapshot");
                    }
                }

                data.SetAlphamaps(0, 0, _snapshotAlphamaps);
                restoredAlpha = true;
            }

            Undo.CollapseUndoOperations(undoGroup);
            targetTerrain.Flush();
            EditorUtility.SetDirty(data);

            _statusMessage = restoredAlpha
                ? $"Restored heightmap + alphamap snapshot for '{targetTerrain.name}' (Ctrl+Z to Undo)."
                : $"Restored heightmap snapshot for '{targetTerrain.name}' (Ctrl+Z to Undo).";
            SceneView.RepaintAll();
        }

        private void DrawTabBar()
        {
            Rect barRect = EditorGUILayout.BeginHorizontal(GUILayout.Height(30f));
            EditorGUI.DrawRect(barRect, ObsidianBg);

            GUILayout.Space(4f);
            Color prevBg = GUI.backgroundColor;
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool isActive = i == activeTabIndex;
                GUI.backgroundColor = isActive ? WarmGoldBright : new Color(0.28f, 0.27f, 0.30f, 1f);
                GUIStyle baseStyle = i == 0 ? EditorStyles.miniButtonLeft :
                                     i == _tabs.Length - 1 ? EditorStyles.miniButtonRight :
                                     EditorStyles.miniButtonMid;
                GUIStyle btnStyle = isActive
                    ? new GUIStyle(baseStyle) { fontStyle = FontStyle.Bold }
                    : baseStyle;
                if (GUILayout.Button(_tabNames[i], btnStyle, GUILayout.Height(24f)))
                {
                    if (activeTabIndex != i)
                    {
                        activeTabIndex = i;
                        GUI.FocusControl(null);
                        SceneView.RepaintAll();
                    }
                }
            }
            GUI.backgroundColor = prevBg;
            GUILayout.Space(4f);

            EditorGUILayout.EndHorizontal();

            Rect divider = GUILayoutUtility.GetRect(0f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(divider, WarmGold);
        }

        private void DrawStatusBar()
        {
            Rect divider = GUILayoutUtility.GetRect(0f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(divider, new Color(0.25f, 0.23f, 0.27f, 1f));

            Rect rect = GUILayoutUtility.GetRect(0f, 24f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, ObsidianBg);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3f, rect.height), WarmGold);

            GUIStyle statusStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                normal = { textColor = string.IsNullOrEmpty(_statusMessage) ? MutedText : IvoryText }
            };

            string text = string.IsNullOrEmpty(_statusMessage)
                ? "Ready — All terrain operations support Ctrl+Z Undo."
                : _statusMessage;

            GUI.Label(new Rect(rect.x + 10f, rect.y, rect.width - 16f, rect.height), text, statusStyle);
        }
    }
}
