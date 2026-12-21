// ============================================================================
// TerrainStampTab.cs — Interactive Stamp & Naturalize Tab for Pinwheel Terrain Studio
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// Cursor-Armed Click-to-Stamp • Precision Gizmo • Live 3D Ghost Preview • Scene HUD
// ============================================================================
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    [System.Serializable]
    public sealed class TerrainStampTab : ITerrainStudioTab
    {
        private const int PreviewGridRes = 22;
        private const float PreviewLiftM = 0.22f;

        [SerializeField] private StampParams stampParams = new StampParams();
        [SerializeField] private StampCategory activeCategory = StampCategory.MountainsAndCastles;
        [SerializeField] private bool hasInitRegion;
        [SerializeField] private bool stampBrushActive;
        [SerializeField] private bool show3DPreview = true;
        [SerializeField] private bool showAdvanced;

        // Cached batched 3D wireframe ghost preview (max 4 draw calls on Repaint — DX12 safe)
        private Vector3[] _linesFlatPad;
        private Vector3[] _linesRaise;
        private Vector3[] _linesCarve;
        private Vector3[] _linesNeutral;
        private Color _cachedNeutralColor;
        private int _cachedPreviewHash;
        private bool _previewForceDirty = true;

        // Scene View HUD & status bridge
        private Rect _lastHudRect;
        private string _pendingSceneStatus;
        private bool _undoHooked;

        // Obsidian & Warm Gold Palette (matches PinwheelTerrainStudioWindow)
        private static readonly Color CardBg = new Color(0.145f, 0.140f, 0.160f, 1f);
        private static readonly Color HudBg = new Color(0.09f, 0.088f, 0.108f, 0.88f);
        private static readonly Color WarmGold = new Color(0.78f, 0.63f, 0.35f, 1f);
        private static readonly Color WarmGoldBright = new Color(0.95f, 0.78f, 0.42f, 1f);
        private static readonly Color IvoryText = new Color(0.95f, 0.92f, 0.86f, 1f);
        private static readonly Color MutedText = new Color(0.70f, 0.66f, 0.60f, 1f);
        private static readonly Color BrushActiveColor = new Color(0.24f, 0.78f, 0.50f, 1f);
        private static readonly Color PillInactiveBg = new Color(0.26f, 0.25f, 0.29f, 1f);

        private static readonly string[] CategoryLabels =
        {
            "Mountains",
            "Valleys & Pits",
            "Water & Rivers",
            "Plains & Hills",
            "Naturalize"
        };

        public string TabName => "Stamps & Naturalize";

        private void EnsureParams()
        {
            if (stampParams == null)
            {
                stampParams = new StampParams();
                TerrainStampLibrary.ApplyPresetDefaults(stampParams, StampPresetId.CastleCragPlateau);
            }
        }

        public void OnEnable(Terrain terrain)
        {
            EnsureParams();
            activeCategory = TerrainStampLibrary.GetCategory(stampParams.preset);

            if (!hasInitRegion)
            {
                if (SceneView.lastActiveSceneView != null)
                {
                    stampParams.centerWS = SceneView.lastActiveSceneView.pivot;
                }
                else if (terrain != null && terrain.terrainData != null)
                {
                    Vector3 size = terrain.terrainData.size;
                    stampParams.centerWS = terrain.transform.position + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
                }

                if (terrain != null && terrain.terrainData != null)
                    stampParams.centerWS.y = terrain.SampleHeight(stampParams.centerWS) + terrain.transform.position.y;

                hasInitRegion = true;
            }

            if (!_undoHooked)
            {
                Undo.undoRedoPerformed += OnUndoRedo;
                _undoHooked = true;
            }

            _previewForceDirty = true;
        }

        public void OnDisable()
        {
            if (_undoHooked)
            {
                Undo.undoRedoPerformed -= OnUndoRedo;
                _undoHooked = false;
            }
        }

        private void OnUndoRedo()
        {
            _previewForceDirty = true;
            SceneView.RepaintAll();
        }

        // ====================================================================
        // Inspector GUI
        // ====================================================================

        public void OnGUI(Terrain terrain, EditorWindow host, ref string status)
        {
            EnsureParams();

            if (!string.IsNullOrEmpty(_pendingSceneStatus))
            {
                status = _pendingSceneStatus;
                _pendingSceneStatus = null;
            }

            StampPresetMeta meta = TerrainStampLibrary.GetMeta(stampParams.preset);
            activeCategory = meta.Category;

            DrawCategoryAndPresetSelector(meta);
            EditorGUILayout.Space(5f);

            DrawPlacementAndModeCard(terrain, meta, host);
            EditorGUILayout.Space(5f);

            DrawContextAwareShapeCard(meta);
            EditorGUILayout.Space(5f);

            DrawFlatPlatformSafetyCard(meta);
            EditorGUILayout.Space(5f);

            DrawAdvancedFoldout(meta);
            EditorGUILayout.Space(8f);

            DrawPrimaryStampButton(terrain, meta, ref status);
        }

        private void DrawCategoryAndPresetSelector(StampPresetMeta activeMeta)
        {
            BeginCard("1. Stamp Category & Preset");

            // 5 Category Pills
            Color prevBg = GUI.backgroundColor;
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < CategoryLabels.Length; i++)
            {
                StampCategory cat = (StampCategory)i;
                bool isCatActive = activeCategory == cat;
                GUI.backgroundColor = isCatActive ? WarmGoldBright : PillInactiveBg;

                GUIStyle baseStyle = i == 0 ? EditorStyles.miniButtonLeft :
                                     i == CategoryLabels.Length - 1 ? EditorStyles.miniButtonRight :
                                     EditorStyles.miniButtonMid;
                GUIStyle style = isCatActive
                    ? new GUIStyle(baseStyle) { fontStyle = FontStyle.Bold }
                    : baseStyle;

                if (GUILayout.Button(CategoryLabels[i], style, GUILayout.Height(22f)))
                {
                    if (activeCategory != cat)
                    {
                        activeCategory = cat;
                        StampPresetId firstId = GetFirstPresetInCategory(cat);
                        TerrainStampLibrary.ApplyPresetDefaults(stampParams, firstId);
                        _previewForceDirty = true;
                        GUI.FocusControl(null);
                    }
                }
            }
            EditorGUILayout.EndHorizontal();
            GUI.backgroundColor = prevBg;

            EditorGUILayout.Space(5f);

            // 2-Column Preset Grid for active category
            StampPresetMeta[] all = TerrainStampLibrary.AllPresets;
            int col = 0;
            bool rowOpen = false;

            for (int i = 0; i < all.Length; i++)
            {
                StampPresetMeta item = all[i];
                if (item.Category != activeCategory)
                    continue;

                if (col == 0)
                {
                    EditorGUILayout.BeginHorizontal();
                    rowOpen = true;
                }

                bool selected = item.Id == stampParams.preset;
                GUI.backgroundColor = selected ? item.AccentColor : new Color(0.32f, 0.31f, 0.35f, 1f);
                GUIStyle btnStyle = new GUIStyle(GUI.skin.button)
                {
                    fontStyle = selected ? FontStyle.Bold : FontStyle.Normal,
                    alignment = TextAnchor.MiddleCenter
                };

                if (GUILayout.Button(item.DisplayName, btnStyle, GUILayout.Height(26f)))
                {
                    if (stampParams.preset != item.Id)
                    {
                        TerrainStampLibrary.ApplyPresetDefaults(stampParams, item.Id);
                        _previewForceDirty = true;
                        GUI.FocusControl(null);
                    }
                }

                col++;
                if (col == 2)
                {
                    EditorGUILayout.EndHorizontal();
                    rowOpen = false;
                    col = 0;
                }
            }

            if (rowOpen)
            {
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }

            GUI.backgroundColor = prevBg;

            // Active preset 1-line description
            StampPresetMeta currentMeta = TerrainStampLibrary.GetMeta(stampParams.preset);
            EditorGUILayout.Space(3f);
            GUIStyle descStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                wordWrap = true,
                normal = { textColor = MutedText }
            };
            EditorGUILayout.LabelField(currentMeta.ShortDesc, descStyle);

            EndCard();
        }

        private void DrawPlacementAndModeCard(Terrain terrain, StampPresetMeta meta, EditorWindow host)
        {
            BeginCard("2. Placement & Stamp Mode");

            // Big Toggle for Cursor Stamp Brush vs Precision Gizmo Mode
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = stampBrushActive ? BrushActiveColor : new Color(0.34f, 0.32f, 0.38f, 1f);
            GUIStyle modeBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            string modeLabel = stampBrushActive
                ? "Cursor Stamp Brush: ACTIVE  (Click Terrain to Stamp • Esc to Exit)"
                : "Cursor Stamp Brush: OFF  (Precision Gizmo Mode — Click to Arm)";
            if (GUILayout.Button(modeLabel, modeBtnStyle, GUILayout.Height(30f)))
            {
                stampBrushActive = !stampBrushActive;
                SceneView.RepaintAll();
            }
            GUI.backgroundColor = prevBg;

            if (stampBrushActive)
            {
                EditorGUILayout.HelpBox(
                    "LMB: Stamp • Shift+Scroll: Radius • Ctrl+Scroll: Height • Q/E: Rotate ±15° • R: Randomize Seed • Esc: Exit Brush",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Snap to Scene View Pivot", GUILayout.Height(22f)))
                {
                    if (SceneView.lastActiveSceneView != null)
                    {
                        stampParams.centerWS = SceneView.lastActiveSceneView.pivot;
                        if (terrain != null && terrain.terrainData != null)
                            stampParams.centerWS.y = terrain.SampleHeight(stampParams.centerWS) + terrain.transform.position.y;
                        _previewForceDirty = true;
                        SceneView.RepaintAll();
                    }
                }
                if (GUILayout.Button("Use Selected Object", GUILayout.Height(22f)))
                {
                    if (Selection.activeTransform != null)
                    {
                        stampParams.centerWS = Selection.activeTransform.position;
                        if (terrain != null && terrain.terrainData != null)
                            stampParams.centerWS.y = terrain.SampleHeight(stampParams.centerWS) + terrain.transform.position.y;
                        _previewForceDirty = true;
                        SceneView.RepaintAll();
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(4f);

            stampParams.blendMode = (StampBlendMode)EditorGUILayout.EnumPopup("Blend Mode", stampParams.blendMode);
            stampParams.radiusM = EditorGUILayout.Slider("Selection Radius (m)", stampParams.radiusM, 8f, 260f);
            stampParams.heightM = EditorGUILayout.Slider("Stamp Height / Depth (m)", stampParams.heightM, 1f, 120f);
            stampParams.strength = EditorGUILayout.Slider("Strength", stampParams.strength, 0.05f, 2.0f);

            if (meta.UsesDirection)
            {
                stampParams.rotationDeg = EditorGUILayout.Slider("Rotation (°)", stampParams.rotationDeg, 0f, 360f);
            }

            show3DPreview = EditorGUILayout.Toggle("Show 3D Ghost Preview", show3DPreview);

            EndCard();
        }

        private void DrawContextAwareShapeCard(StampPresetMeta meta)
        {
            BeginCard("3. Shape & Surface");

            switch (meta.Category)
            {
                case StampCategory.MountainsAndCastles:
                    stampParams.flatTopRatio = EditorGUILayout.Slider("Flat Top Ratio", stampParams.flatTopRatio, 0f, 0.75f);
                    stampParams.buttressExpansion = EditorGUILayout.Slider("Buttress Expansion", stampParams.buttressExpansion, 0f, 2.0f);
                    stampParams.buttressSlopeDeg = EditorGUILayout.Slider("Buttress Slope (°)", stampParams.buttressSlopeDeg, 22f, 62f);
                    stampParams.horizontalWarpM = EditorGUILayout.Slider("Horizontal Warp (m)", stampParams.horizontalWarpM, 0f, 24f);
                    stampParams.cragStrength = EditorGUILayout.Slider("Crag Depth", stampParams.cragStrength, 0f, 10f);
                    stampParams.cragScale = EditorGUILayout.Slider("Crag Scale", stampParams.cragScale, 0.015f, 0.14f);
                    stampParams.strataStrength = EditorGUILayout.Slider("Strata Strength", stampParams.strataStrength, 0f, 3f);
                    stampParams.strataSpacingM = EditorGUILayout.Slider("Strata Spacing (m)", stampParams.strataSpacingM, 1.2f, 10f);
                    break;

                case StampCategory.ValleysAndPits:
                    stampParams.flatTopRatio = EditorGUILayout.Slider("Floor Flatness", stampParams.flatTopRatio, 0f, 0.70f);
                    if (stampParams.preset == StampPresetId.JaggedRavineGorge ||
                        stampParams.preset == StampPresetId.MountainPassSaddle)
                    {
                        stampParams.riverWidthM = EditorGUILayout.Slider("Channel Width (m)", stampParams.riverWidthM, 3f, 40f);
                    }
                    if (stampParams.preset == StampPresetId.JaggedRavineGorge)
                    {
                        stampParams.riverMeanderM = EditorGUILayout.Slider("Gorge Meander (m)", stampParams.riverMeanderM, 0f, 30f);
                    }
                    stampParams.horizontalWarpM = EditorGUILayout.Slider("Horizontal Warp (m)", stampParams.horizontalWarpM, 0f, 24f);
                    stampParams.cragStrength = EditorGUILayout.Slider("Crag Depth", stampParams.cragStrength, 0f, 10f);
                    stampParams.strataStrength = EditorGUILayout.Slider("Strata Strength", stampParams.strataStrength, 0f, 3f);
                    break;

                case StampCategory.WaterAndRivers:
                    if (stampParams.preset == StampPresetId.MeanderingHighlandRiver ||
                        stampParams.preset == StampPresetId.RockyMountainStream)
                    {
                        stampParams.riverWidthM = EditorGUILayout.Slider("River Width (m)", stampParams.riverWidthM, 2f, 40f);
                        stampParams.riverBankWidthM = EditorGUILayout.Slider("Bank Width (m)", stampParams.riverBankWidthM, 2f, 35f);
                        stampParams.riverMeanderM = EditorGUILayout.Slider("Meander (m)", stampParams.riverMeanderM, 0f, 35f);
                        stampParams.riverMeanderFreq = EditorGUILayout.Slider("Meander Frequency", stampParams.riverMeanderFreq, 0.4f, 3.5f);
                        stampParams.cragStrength = EditorGUILayout.Slider("Bank Crag Depth", stampParams.cragStrength, 0f, 6f);
                    }
                    else if (stampParams.preset == StampPresetId.HighlandTarnPond)
                    {
                        stampParams.flatTopRatio = EditorGUILayout.Slider("Basin Floor Ratio", stampParams.flatTopRatio, 0.05f, 0.75f);
                        stampParams.horizontalWarpM = EditorGUILayout.Slider("Shoreline Warp (m)", stampParams.horizontalWarpM, 0f, 20f);
                        stampParams.cragStrength = EditorGUILayout.Slider("Shore Crag Depth", stampParams.cragStrength, 0f, 6f);
                    }
                    else // WaterfallCliffAndPool
                    {
                        stampParams.flatTopRatio = EditorGUILayout.Slider("Upper Shelf Ratio", stampParams.flatTopRatio, 0.1f, 0.7f);
                        stampParams.riverWidthM = EditorGUILayout.Slider("Channel Width (m)", stampParams.riverWidthM, 3f, 30f);
                        stampParams.cragStrength = EditorGUILayout.Slider("Cliff Crag Depth", stampParams.cragStrength, 0f, 8f);
                        stampParams.strataStrength = EditorGUILayout.Slider("Cliff Strata", stampParams.strataStrength, 0f, 3f);
                        stampParams.strataSpacingM = EditorGUILayout.Slider("Strata Spacing (m)", stampParams.strataSpacingM, 1.2f, 8f);
                    }
                    break;

                case StampCategory.PlainsAndHills:
                    stampParams.landFrequency = EditorGUILayout.Slider("Feature Scale", stampParams.landFrequency, 0.008f, 0.09f);
                    stampParams.landRoughness = EditorGUILayout.Slider("Roughness", stampParams.landRoughness, 0f, 2.0f);
                    stampParams.horizontalWarpM = EditorGUILayout.Slider("Horizontal Warp (m)", stampParams.horizontalWarpM, 0f, 18f);
                    if (stampParams.preset == StampPresetId.TerracedHillside)
                    {
                        stampParams.terraceStepM = EditorGUILayout.Slider("Terrace Step (m)", stampParams.terraceStepM, 1.0f, 8.0f);
                    }
                    break;

                case StampCategory.NaturalizeExisting:
                    if (stampParams.preset == StampPresetId.NaturalizeSteepCliff)
                    {
                        stampParams.buttressExpansion = EditorGUILayout.Slider("Buttress Expansion", stampParams.buttressExpansion, 0f, 2.0f);
                        stampParams.buttressSlopeDeg = EditorGUILayout.Slider("Buttress Slope (°)", stampParams.buttressSlopeDeg, 22f, 62f);
                        stampParams.horizontalWarpM = EditorGUILayout.Slider("Horizontal Warp (m)", stampParams.horizontalWarpM, 0f, 24f);
                        stampParams.cragStrength = EditorGUILayout.Slider("Crag Depth", stampParams.cragStrength, 0f, 10f);
                        stampParams.cragScale = EditorGUILayout.Slider("Crag Scale", stampParams.cragScale, 0.015f, 0.14f);
                        stampParams.strataStrength = EditorGUILayout.Slider("Strata Strength", stampParams.strataStrength, 0f, 3f);
                        stampParams.strataSpacingM = EditorGUILayout.Slider("Strata Spacing (m)", stampParams.strataSpacingM, 1.2f, 10f);
                    }
                    else // SmoothAndErodeBlend
                    {
                        stampParams.landFrequency = EditorGUILayout.Slider("Micro-Detail Scale", stampParams.landFrequency, 0.01f, 0.09f);
                        stampParams.landRoughness = EditorGUILayout.Slider("Micro-Detail Roughness", stampParams.landRoughness, 0f, 1.5f);
                    }
                    break;
            }

            EditorGUILayout.Space(2f);
            stampParams.autoRepaintSplatmap = EditorGUILayout.Toggle("Auto-Repaint Textures", stampParams.autoRepaintSplatmap);

            EndCard();
        }

        private void DrawFlatPlatformSafetyCard(StampPresetMeta meta)
        {
            BeginCard("4. Flat-Platform Safety");

            if (stampParams.preset == StampPresetId.NaturalizeSteepCliff)
            {
                stampParams.autoDetectFlatTops = EditorGUILayout.Toggle("Auto-Protect Flat Tops", stampParams.autoDetectFlatTops);
                if (stampParams.autoDetectFlatTops)
                {
                    stampParams.flatSlopeThresholdDeg = EditorGUILayout.Slider(
                        "Flat Slope Threshold (°)", stampParams.flatSlopeThresholdDeg, 4f, 32f);
                }
            }

            stampParams.useManualSafePlatform = EditorGUILayout.Toggle("Manual Safe Platform Ring", stampParams.useManualSafePlatform);
            if (stampParams.useManualSafePlatform)
            {
                stampParams.safePlatformRadius = EditorGUILayout.Slider(
                    "Safe Platform Radius (m)", stampParams.safePlatformRadius, 4f, Mathf.Max(8f, stampParams.radiusM * 0.9f));

                bool isMountainOrNaturalize =
                    meta.Category == StampCategory.MountainsAndCastles ||
                    meta.Category == StampCategory.NaturalizeExisting;

                if (!isMountainOrNaturalize)
                {
                    EditorGUILayout.HelpBox(
                        "Manual Safe Platform Ring masks out the center of this stamp. Disable it for Rivers, Valleys, or Plains unless you intentionally want an untouched island in the middle.",
                        MessageType.Warning);
                }
            }

            EndCard();
        }

        private void DrawAdvancedFoldout(StampPresetMeta meta)
        {
            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "Advanced Settings (Falloff, Tilt, Erosion, Seed)", true, EditorStyles.foldoutHeader);
            if (!showAdvanced)
                return;

            BeginCard(null);

            stampParams.falloffInner = EditorGUILayout.Slider("Falloff Inner", stampParams.falloffInner, 0.10f, 0.95f);
            stampParams.tiltX = EditorGUILayout.Slider("Tilt X", stampParams.tiltX, -0.5f, 0.5f);
            stampParams.tiltZ = EditorGUILayout.Slider("Tilt Z", stampParams.tiltZ, -0.5f, 0.5f);
            stampParams.invert = EditorGUILayout.Toggle("Invert", stampParams.invert);

            EditorGUILayout.Space(4f);
            stampParams.screePasses = EditorGUILayout.IntSlider("Thermal Scree Passes", stampParams.screePasses, 0, 45);
            if (stampParams.screePasses > 0)
            {
                stampParams.talusAngleDeg = EditorGUILayout.Slider("Talus Angle (°)", stampParams.talusAngleDeg, 22f, 54f);
            }
            stampParams.miniDroplets = EditorGUILayout.IntSlider("Rain Droplets", stampParams.miniDroplets, 0, 8000);

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            stampParams.seed = EditorGUILayout.IntField("Variation Seed", stampParams.seed);
            if (GUILayout.Button("Randomize", GUILayout.Width(86f)))
            {
                stampParams.seed = Random.Range(1, 99999);
                _previewForceDirty = true;
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Reset Preset Defaults", GUILayout.Height(22f)))
            {
                TerrainStampLibrary.ApplyPresetDefaults(stampParams, stampParams.preset);
                _previewForceDirty = true;
                SceneView.RepaintAll();
            }

            EndCard();
        }

        private void DrawPrimaryStampButton(Terrain terrain, StampPresetMeta meta, ref string status)
        {
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = WarmGoldBright;
            GUIStyle btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };

            if (GUILayout.Button($"Stamp {meta.DisplayName} Now (Ctrl+Z Undo)", btnStyle, GUILayout.Height(36f)))
            {
                if (TerrainStampEngine.ApplyStamp(terrain, stampParams, out string applyStatus))
                {
                    _previewForceDirty = true;
                    SceneView.RepaintAll();
                }
                status = applyStatus;
            }

            GUI.backgroundColor = prevBg;
        }

        // ====================================================================
        // Scene View GUI (Cursor Brush, Precision Gizmo, 3D Ghost Preview, HUD)
        // ====================================================================

        public void OnSceneGUI(Terrain terrain, SceneView sceneView, EditorWindow host)
        {
            if (terrain == null || terrain.terrainData == null)
                return;

            EnsureParams();
            StampPresetMeta meta = TerrainStampLibrary.GetMeta(stampParams.preset);
            Event e = Event.current;

            // 1. Handle Cursor-Armed Brush Input or Precision Gizmo Handles
            if (stampBrushActive)
            {
                HandleCursorBrushEvents(terrain, sceneView, host, e);
            }
            else
            {
                DrawPrecisionGizmoHandles(terrain, meta);
            }

            // 2. Render 3D Heightfield Ghost Preview & Falloff / River Overlays (Repaint ONLY — prevents DX12 buffer exhaustion)
            if (e.type == EventType.Repaint)
            {
                if (show3DPreview)
                {
                    UpdatePreviewCacheIfDirty(terrain);
                    DrawCached3DGhostGrid();
                }

                DrawFalloffAndFeatureOverlays(terrain, meta);
            }

            // 3. Draw Bottom-Left Floating Scene View HUD
            DrawSceneViewHUD(terrain, sceneView, host, meta);
        }

        private void HandleCursorBrushEvents(Terrain terrain, SceneView sceneView, EditorWindow host, Event e)
        {
            bool overHud = _lastHudRect.width > 0f && _lastHudRect.Contains(e.mousePosition);

            // Hotkeys while cursor-armed
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    stampBrushActive = false;
                    e.Use();
                    host?.Repaint();
                    sceneView.Repaint();
                    return;
                }
                if (e.keyCode == KeyCode.Q)
                {
                    stampParams.rotationDeg = Mathf.Repeat(stampParams.rotationDeg - 15f, 360f);
                    _previewForceDirty = true;
                    e.Use();
                    host?.Repaint();
                    sceneView.Repaint();
                    return;
                }
                if (e.keyCode == KeyCode.E)
                {
                    stampParams.rotationDeg = Mathf.Repeat(stampParams.rotationDeg + 15f, 360f);
                    _previewForceDirty = true;
                    e.Use();
                    host?.Repaint();
                    sceneView.Repaint();
                    return;
                }
                if (e.keyCode == KeyCode.R)
                {
                    stampParams.seed = Random.Range(1, 99999);
                    _previewForceDirty = true;
                    e.Use();
                    host?.Repaint();
                    sceneView.Repaint();
                    return;
                }
            }

            // Ctrl+Scroll adjusts heightM; Shift+Scroll adjusts radiusM
            if (e.type == EventType.ScrollWheel && !overHud)
            {
                if (e.control || e.command)
                {
                    float step = Mathf.Max(0.5f, stampParams.heightM * 0.08f);
                    stampParams.heightM = Mathf.Clamp(stampParams.heightM - Mathf.Sign(e.delta.y) * step, 1f, 120f);
                    _previewForceDirty = true;
                    e.Use();
                    host?.Repaint();
                    sceneView.Repaint();
                    return;
                }
                if (e.shift)
                {
                    float step = Mathf.Max(2f, stampParams.radiusM * 0.08f);
                    stampParams.radiusM = Mathf.Clamp(stampParams.radiusM - Mathf.Sign(e.delta.y) * step, 8f, 260f);
                    _previewForceDirty = true;
                    e.Use();
                    host?.Repaint();
                    sceneView.Repaint();
                    return;
                }
            }

            // Consume default Scene View selection control so LMB stamps instead of selecting objects
            if (!e.alt && !overHud)
            {
                int controlId = GUIUtility.GetControlID(FocusType.Passive);
                if (e.type == EventType.Layout)
                {
                    HandleUtility.AddDefaultControl(controlId);
                }
            }

            // Live TerrainCollider raycast under mouse cursor
            if ((e.type == EventType.MouseMove || e.type == EventType.MouseDrag || e.type == EventType.MouseDown) && !e.alt && !overHud)
            {
                if (TryRaycastTerrain(terrain, e.mousePosition, out Vector3 hitWS))
                {
                    stampParams.centerWS = hitWS;

                    if (e.type == EventType.MouseDown && e.button == 0)
                    {
                        if (TerrainStampEngine.ApplyStamp(terrain, stampParams, out string applyStatus))
                        {
                            _previewForceDirty = true;
                        }
                        _pendingSceneStatus = applyStatus;
                        e.Use();
                        host?.Repaint();
                        sceneView.Repaint();
                        return;
                    }

                    if (e.type == EventType.MouseMove)
                    {
                        sceneView.Repaint();
                    }
                }
            }
        }

        private static bool TryRaycastTerrain(Terrain terrain, Vector2 guiMousePos, out Vector3 hitWS)
        {
            hitWS = Vector3.zero;
            Ray ray = HandleUtility.GUIPointToWorldRay(guiMousePos);

            TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
            if (tc != null && tc.Raycast(ray, out RaycastHit hit, 10000f))
            {
                hitWS = hit.point;
                hitWS.y = terrain.SampleHeight(hitWS) + terrain.transform.position.y;
                return true;
            }

            // Fallback plane intersection if TerrainCollider is missing
            Plane plane = new Plane(Vector3.up, new Vector3(0f, terrain.transform.position.y, 0f));
            if (plane.Raycast(ray, out float enter) && enter > 0f && enter < 10000f)
            {
                Vector3 pt = ray.GetPoint(enter);
                pt.y = terrain.SampleHeight(pt) + terrain.transform.position.y;
                hitWS = pt;
                return true;
            }

            return false;
        }

        private void DrawPrecisionGizmoHandles(Terrain terrain, StampPresetMeta meta)
        {
            EditorGUI.BeginChangeCheck();
            Vector3 newCenter = Handles.PositionHandle(stampParams.centerWS, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                newCenter.y = terrain.SampleHeight(newCenter) + terrain.transform.position.y;
                stampParams.centerWS = newCenter;
                _previewForceDirty = true;
            }

            if (meta.UsesDirection)
            {
                float rotRad = stampParams.rotationDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rotRad), 0f, Mathf.Sin(rotRad));
                float handleDist = stampParams.radiusM * 0.72f;
                Vector3 handlePos = stampParams.centerWS + dir * handleDist;
                handlePos.y = terrain.SampleHeight(handlePos) + terrain.transform.position.y + 1.2f;

                Vector3 centerLifted = stampParams.centerWS;
                centerLifted.y = terrain.SampleHeight(centerLifted) + terrain.transform.position.y + 1.2f;

                Handles.color = WarmGoldBright;
                Handles.DrawLine(centerLifted, handlePos);

                float handleSize = HandleUtility.GetHandleSize(handlePos) * 0.14f;
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.FreeMoveHandle(handlePos, handleSize, Vector3.zero, Handles.SphereHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    Vector3 flatDelta = new Vector3(moved.x - stampParams.centerWS.x, 0f, moved.z - stampParams.centerWS.z);
                    if (flatDelta.sqrMagnitude > 0.01f)
                    {
                        float angle = Mathf.Atan2(flatDelta.z, flatDelta.x) * Mathf.Rad2Deg;
                        stampParams.rotationDeg = Mathf.Repeat(angle, 360f);
                        _previewForceDirty = true;
                    }
                }
            }
        }

        private void UpdatePreviewCacheIfDirty(Terrain terrain)
        {
            int hash = ComputePreviewHash(terrain, stampParams);
            if (!_previewForceDirty && hash == _cachedPreviewHash && _linesNeutral != null)
                return;

            _cachedPreviewHash = hash;
            _previewForceDirty = false;

            if (!TerrainStampEngine.EvaluatePreviewGrid(
                    terrain,
                    stampParams,
                    PreviewGridRes,
                    out Vector3[,] points,
                    out float[,] deltaM,
                    out float[,] slopeDeg,
                    out float[,] mask))
            {
                _linesFlatPad = null;
                _linesRaise = null;
                _linesCarve = null;
                _linesNeutral = null;
                return;
            }

            int rows = points.GetLength(0);
            int cols = points.GetLength(1);
            byte[,] bucket = new byte[rows, cols];

            Color accent = TerrainStampLibrary.GetMeta(stampParams.preset).AccentColor;
            _cachedNeutralColor = new Color(
                accent.r * 0.55f + 0.25f,
                accent.g * 0.55f + 0.25f,
                accent.b * 0.55f + 0.25f,
                0.28f);

            // Bucket priority: 0 = neutral, 1 = raise, 2 = carve, 3 = flatPad
            for (int gz = 0; gz < rows; gz++)
            {
                for (int gx = 0; gx < cols; gx++)
                {
                    points[gz, gx].y += PreviewLiftM;

                    float d = deltaM[gz, gx];
                    float sl = slopeDeg[gz, gx];

                    if (d > 0.25f && sl < 8f)
                        bucket[gz, gx] = 3;
                    else if (d < -0.08f)
                        bucket[gz, gx] = 2;
                    else if (d > 0.08f)
                        bucket[gz, gx] = 1;
                    else
                        bucket[gz, gx] = 0;
                }
            }

            var flatPadList = new System.Collections.Generic.List<Vector3>(rows * cols);
            var raiseList = new System.Collections.Generic.List<Vector3>(rows * cols);
            var carveList = new System.Collections.Generic.List<Vector3>(rows * cols);
            var neutralList = new System.Collections.Generic.List<Vector3>(rows * cols);

            for (int gz = 0; gz < rows; gz++)
            {
                for (int gx = 0; gx < cols; gx++)
                {
                    float m0 = mask[gz, gx];
                    Vector3 p0 = points[gz, gx];
                    byte b0 = bucket[gz, gx];

                    if (gx + 1 < cols)
                    {
                        float m1 = mask[gz, gx + 1];
                        if (m0 > 0.02f || m1 > 0.02f)
                        {
                            byte b = b0 >= bucket[gz, gx + 1] ? b0 : bucket[gz, gx + 1];
                            AddLineToBucket(b, p0, points[gz, gx + 1], neutralList, raiseList, carveList, flatPadList);
                        }
                    }

                    if (gz + 1 < rows)
                    {
                        float m2 = mask[gz + 1, gx];
                        if (m0 > 0.02f || m2 > 0.02f)
                        {
                            byte b = b0 >= bucket[gz + 1, gx] ? b0 : bucket[gz + 1, gx];
                            AddLineToBucket(b, p0, points[gz + 1, gx], neutralList, raiseList, carveList, flatPadList);
                        }
                    }
                }
            }

            _linesNeutral = neutralList.Count > 0 ? neutralList.ToArray() : System.Array.Empty<Vector3>();
            _linesRaise = raiseList.Count > 0 ? raiseList.ToArray() : null;
            _linesCarve = carveList.Count > 0 ? carveList.ToArray() : null;
            _linesFlatPad = flatPadList.Count > 0 ? flatPadList.ToArray() : null;
        }

        private static void AddLineToBucket(
            byte b,
            Vector3 p0,
            Vector3 p1,
            System.Collections.Generic.List<Vector3> neutralList,
            System.Collections.Generic.List<Vector3> raiseList,
            System.Collections.Generic.List<Vector3> carveList,
            System.Collections.Generic.List<Vector3> flatPadList)
        {
            switch (b)
            {
                case 3:
                    flatPadList.Add(p0);
                    flatPadList.Add(p1);
                    break;
                case 2:
                    carveList.Add(p0);
                    carveList.Add(p1);
                    break;
                case 1:
                    raiseList.Add(p0);
                    raiseList.Add(p1);
                    break;
                default:
                    neutralList.Add(p0);
                    neutralList.Add(p1);
                    break;
            }
        }

        private void DrawCached3DGhostGrid()
        {
            Color prevColor = Handles.color;

            if (_linesNeutral != null && _linesNeutral.Length >= 2)
            {
                Handles.color = _cachedNeutralColor;
                Handles.DrawLines(_linesNeutral);
            }

            if (_linesRaise != null && _linesRaise.Length >= 2)
            {
                Handles.color = new Color(0.98f, 0.78f, 0.26f, 0.88f);
                Handles.DrawLines(_linesRaise);
            }

            if (_linesCarve != null && _linesCarve.Length >= 2)
            {
                Handles.color = new Color(0.16f, 0.78f, 1.00f, 0.90f);
                Handles.DrawLines(_linesCarve);
            }

            if (_linesFlatPad != null && _linesFlatPad.Length >= 2)
            {
                Handles.color = new Color(0.98f, 0.96f, 0.90f, 0.94f);
                Handles.DrawLines(_linesFlatPad);
            }

            Handles.color = prevColor;
        }

        private void DrawFalloffAndFeatureOverlays(Terrain terrain, StampPresetMeta meta)
        {
            float rOuter = Mathf.Max(2f, stampParams.radiusM);
            float rInner = rOuter * Mathf.Clamp(stampParams.falloffInner, 0.1f, 0.95f);

            // Outer falloff ring (solid accent)
            Color outerCol = stampBrushActive ? BrushActiveColor : meta.AccentColor;
            outerCol.a = 0.92f;
            DrawTerrainCircle(terrain, stampParams.centerWS, rOuter, outerCol, 64, 0.28f);

            // Inner falloff ring (faint)
            Color innerCol = outerCol;
            innerCol.a = 0.34f;
            DrawTerrainCircle(terrain, stampParams.centerWS, rInner, innerCol, 48, 0.26f);

            // Optional green Safe Platform Ring
            if (stampParams.useManualSafePlatform)
            {
                Color safeCol = new Color(0.24f, 0.92f, 0.44f, 0.92f);
                DrawTerrainCircle(terrain, stampParams.centerWS, Mathf.Max(2f, stampParams.safePlatformRadius), safeCol, 48, 0.32f);
            }

            // Vivid blue river centerline + downstream chevrons for rivers/streams
            if (stampParams.preset == StampPresetId.MeanderingHighlandRiver ||
                stampParams.preset == StampPresetId.RockyMountainStream)
            {
                DrawRiverCenterlineAndChevrons(terrain, rOuter);
            }
        }

        private static void DrawTerrainCircle(Terrain terrain, Vector3 centerWS, float radius, Color color, int segments, float liftM)
        {
            Vector3[] pts = new Vector3[segments + 1];
            float terrainY = terrain.transform.position.y;
            float step = (Mathf.PI * 2f) / segments;

            for (int i = 0; i <= segments; i++)
            {
                float a = i * step;
                Vector3 pt = new Vector3(
                    centerWS.x + Mathf.Cos(a) * radius,
                    0f,
                    centerWS.z + Mathf.Sin(a) * radius);
                pt.y = terrain.SampleHeight(pt) + terrainY + liftM;
                pts[i] = pt;
            }

            Color prev = Handles.color;
            Handles.color = color;
            Handles.DrawAAPolyLine(2.5f, pts);
            Handles.color = prev;
        }

        private void DrawRiverCenterlineAndChevrons(Terrain terrain, float radius)
        {
            float rotRad = stampParams.rotationDeg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rotRad), 0f, Mathf.Sin(rotRad));
            Vector3 perp = new Vector3(-Mathf.Sin(rotRad), 0f, Mathf.Cos(rotRad));
            float terrainY = terrain.transform.position.y;

            const int samples = 36;
            Vector3[] centerPts = new Vector3[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)(samples - 1);
                float alongM = Mathf.Lerp(-radius * 0.95f, radius * 0.95f, t);
                float acrossM = TerrainStampEngine.EvaluateRiverOffsetM(stampParams, alongM);
                Vector3 pt = stampParams.centerWS + dir * alongM + perp * acrossM;
                pt.y = terrain.SampleHeight(pt) + terrainY + 0.42f;
                centerPts[i] = pt;
            }

            Color prev = Handles.color;
            Handles.color = new Color(0.18f, 0.78f, 1.00f, 0.98f);
            Handles.DrawAAPolyLine(3.5f, centerPts);

            // Downstream chevrons (>)
            float chevronSize = Mathf.Clamp(stampParams.riverWidthM * 0.45f, 2.0f, 8.0f);
            for (int i = 5; i < samples - 4; i += 6)
            {
                Vector3 tip = centerPts[i];
                Vector3 tangent = (centerPts[i + 1] - centerPts[i - 1]);
                tangent.y = 0f;
                if (tangent.sqrMagnitude < 0.0001f)
                    tangent = dir;
                else
                    tangent.Normalize();

                Vector3 side = new Vector3(-tangent.z, 0f, tangent.x);

                Vector3 leftWing = tip - tangent * chevronSize + side * (chevronSize * 0.65f);
                leftWing.y = terrain.SampleHeight(leftWing) + terrainY + 0.42f;

                Vector3 rightWing = tip - tangent * chevronSize - side * (chevronSize * 0.65f);
                rightWing.y = terrain.SampleHeight(rightWing) + terrainY + 0.42f;

                Handles.DrawAAPolyLine(2.8f, new[] { leftWing, tip, rightWing });
            }

            Handles.color = prev;
        }

        private void DrawSceneViewHUD(Terrain terrain, SceneView sceneView, EditorWindow host, StampPresetMeta meta)
        {
            Handles.BeginGUI();

            float viewH = sceneView.position.height - 22f;
            float cardW = 352f;
            float cardH = stampBrushActive ? 88f : 72f;
            Rect cardRect = new Rect(12f, Mathf.Max(12f, viewH - cardH - 12f), cardW, cardH);
            _lastHudRect = cardRect;

            // Dark translucent Obsidian card with Warm Gold accent bar
            EditorGUI.DrawRect(cardRect, HudBg);
            EditorGUI.DrawRect(new Rect(cardRect.x, cardRect.y, cardRect.width, 2f), WarmGold);
            EditorGUI.DrawRect(new Rect(cardRect.x, cardRect.y, 3f, cardRect.height), stampBrushActive ? BrushActiveColor : meta.AccentColor);

            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                normal = { textColor = IvoryText }
            };
            GUIStyle subStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = MutedText }
            };

            GUI.Label(
                new Rect(cardRect.x + 10f, cardRect.y + 6f, cardRect.width - 20f, 16f),
                $"{meta.DisplayName}  •  {stampParams.blendMode}",
                titleStyle);

            GUI.Label(
                new Rect(cardRect.x + 10f, cardRect.y + 22f, cardRect.width - 20f, 15f),
                $"Radius: {stampParams.radiusM:F0}m   •   Height/Depth: {stampParams.heightM:F1}m   •   Seed: {stampParams.seed}",
                subStyle);

            float btnY = cardRect.y + 41f;
            float btnH = 22f;
            float pad = 4f;
            float x = cardRect.x + 10f;

            Color prevBg = GUI.backgroundColor;

            // [Brush Mode: ON/OFF]
            GUI.backgroundColor = stampBrushActive ? BrushActiveColor : PillInactiveBg;
            if (GUI.Button(new Rect(x, btnY, 108f, btnH), stampBrushActive ? "Brush Mode: ON" : "Brush Mode: OFF", EditorStyles.miniButton))
            {
                stampBrushActive = !stampBrushActive;
                host?.Repaint();
                sceneView.Repaint();
            }
            x += 108f + pad;

            // [Stamp Now]
            GUI.backgroundColor = WarmGoldBright;
            if (GUI.Button(new Rect(x, btnY, 78f, btnH), "Stamp Now", EditorStyles.miniButton))
            {
                if (TerrainStampEngine.ApplyStamp(terrain, stampParams, out string applyStatus))
                {
                    _previewForceDirty = true;
                }
                _pendingSceneStatus = applyStatus;
                host?.Repaint();
                sceneView.Repaint();
            }
            x += 78f + pad;

            // [Randomize Seed]
            GUI.backgroundColor = PillInactiveBg;
            if (GUI.Button(new Rect(x, btnY, 92f, btnH), "Randomize Seed", EditorStyles.miniButton))
            {
                stampParams.seed = Random.Range(1, 99999);
                _previewForceDirty = true;
                host?.Repaint();
                sceneView.Repaint();
            }
            x += 92f + pad;

            // [Undo]
            if (GUI.Button(new Rect(x, btnY, 44f, btnH), "Undo", EditorStyles.miniButton))
            {
                Undo.PerformUndo();
                _previewForceDirty = true;
                host?.Repaint();
                sceneView.Repaint();
            }

            GUI.backgroundColor = prevBg;

            if (stampBrushActive)
            {
                GUIStyle hintStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    fontSize = 9,
                    normal = { textColor = new Color(0.62f, 0.88f, 0.72f, 0.95f) }
                };
                GUI.Label(
                    new Rect(cardRect.x + 10f, cardRect.y + 67f, cardRect.width - 16f, 15f),
                    "LMB: Stamp • Shift+Scroll: Radius • Ctrl+Scroll: Height • Q/E: Rot • R: Seed • Esc",
                    hintStyle);
            }

            Handles.EndGUI();
        }

        // ====================================================================
        // Helpers
        // ====================================================================

        private static StampPresetId GetFirstPresetInCategory(StampCategory category)
        {
            StampPresetMeta[] all = TerrainStampLibrary.AllPresets;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Category == category)
                    return all[i].Id;
            }
            return StampPresetId.CastleCragPlateau;
        }

        private static int ComputePreviewHash(Terrain terrain, StampParams p)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + (terrain != null ? terrain.GetInstanceID() : 0);
                h = h * 31 + (int)p.preset;
                h = h * 31 + (int)p.blendMode;
                h = h * 31 + Mathf.RoundToInt(p.centerWS.x * 20f);
                h = h * 31 + Mathf.RoundToInt(p.centerWS.z * 20f);
                h = h * 31 + Mathf.RoundToInt(p.radiusM * 20f);
                h = h * 31 + Mathf.RoundToInt(p.heightM * 20f);
                h = h * 31 + Mathf.RoundToInt(p.rotationDeg * 10f);
                h = h * 31 + Mathf.RoundToInt(p.strength * 100f);
                h = h * 31 + Mathf.RoundToInt(p.falloffInner * 100f);
                h = h * 31 + Mathf.RoundToInt(p.flatTopRatio * 100f);
                h = h * 31 + Mathf.RoundToInt(p.buttressExpansion * 100f);
                h = h * 31 + Mathf.RoundToInt(p.buttressSlopeDeg * 10f);
                h = h * 31 + Mathf.RoundToInt(p.horizontalWarpM * 20f);
                h = h * 31 + Mathf.RoundToInt(p.cragStrength * 20f);
                h = h * 31 + Mathf.RoundToInt(p.cragScale * 1000f);
                h = h * 31 + Mathf.RoundToInt(p.strataStrength * 100f);
                h = h * 31 + Mathf.RoundToInt(p.strataSpacingM * 20f);
                h = h * 31 + Mathf.RoundToInt(p.landFrequency * 1000f);
                h = h * 31 + Mathf.RoundToInt(p.landRoughness * 100f);
                h = h * 31 + Mathf.RoundToInt(p.terraceStepM * 20f);
                h = h * 31 + Mathf.RoundToInt(p.riverWidthM * 20f);
                h = h * 31 + Mathf.RoundToInt(p.riverBankWidthM * 20f);
                h = h * 31 + Mathf.RoundToInt(p.riverMeanderM * 20f);
                h = h * 31 + Mathf.RoundToInt(p.riverMeanderFreq * 100f);
                h = h * 31 + (p.autoDetectFlatTops ? 1 : 0);
                h = h * 31 + Mathf.RoundToInt(p.flatSlopeThresholdDeg * 10f);
                h = h * 31 + (p.useManualSafePlatform ? 1 : 0);
                h = h * 31 + Mathf.RoundToInt(p.safePlatformRadius * 20f);
                h = h * 31 + (p.invert ? 1 : 0);
                h = h * 31 + Mathf.RoundToInt(p.tiltX * 100f);
                h = h * 31 + Mathf.RoundToInt(p.tiltZ * 100f);
                h = h * 31 + p.seed;
                return h;
            }
        }

        private static void BeginCard(string title)
        {
            Rect r = EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.DrawRect(r, CardBg);
            if (!string.IsNullOrEmpty(title))
            {
                GUIStyle headerStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    normal = { textColor = WarmGold }
                };
                EditorGUILayout.LabelField(title, headerStyle);
                EditorGUILayout.Space(2f);
            }
        }

        private static void EndCard()
        {
            EditorGUILayout.Space(2f);
            EditorGUILayout.EndVertical();
        }
    }
}
