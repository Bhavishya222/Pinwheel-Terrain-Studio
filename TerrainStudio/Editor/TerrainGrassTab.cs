// ============================================================================
// TerrainGrassTab.cs — Natural Grass & Wildflower Scattering Tab
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// Multi-Octave FBM • Domain-Warped Flower Colonies • Splatmap Path/Rock Avoid
// Slope & Altitude Falloff • Tree Canopy Shade & Trunk Keep-Out • Unity 6 URP
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    [Serializable]
    public sealed class TerrainGrassTab : ITerrainStudioTab
    {
        public enum DetailRole
        {
            TurfGrass = 0,
            TallGrass = 1,
            WildflowerCluster = 2,
            ShadeUnderstory = 3
        }

        private enum BiomePreset
        {
            LushMeadowWildflowers,
            HighlandMoor,
            ForestUnderstory
        }

        [Header("Scatter & Detail Resolution")]
        [SerializeField] private int globalSeed = 1337;
        [SerializeField, Range(256, 2048)] private int targetDetailResolution = 512;
        [SerializeField, Range(8, 64)] private int resolutionPerPatch = 16;
        [SerializeField, Range(30f, 250f)] private float detailDistance = 120f;
        [SerializeField, Range(0.1f, 1f)] private float detailDensityScale = 0.85f;

        [Header("Natural Patching & Wildflower Colonies")]
        [SerializeField, Range(0.005f, 0.08f)] private float grassNoiseScale = 0.022f;
        [SerializeField, Range(0f, 0.8f)] private float barePatchAmount = 0.28f;
        [SerializeField, Range(0.01f, 0.12f)] private float flowerNoiseScale = 0.048f;
        [SerializeField, Range(0.2f, 0.8f)] private float flowerClumpThreshold = 0.54f;
        [SerializeField, Range(0f, 25f)] private float flowerDomainWarp = 8.5f;

        [Header("Slope & Elevation Falloff")]
        [SerializeField, Range(5f, 60f)] private float grassMaxSlopeDeg = 34f;
        [SerializeField, Range(5f, 50f)] private float flowerMaxSlopeDeg = 24f;
        [SerializeField, Range(5f, 55f)] private float shadeMaxSlopeDeg = 30f;
        [SerializeField, Range(2f, 18f)] private float slopeFeatherDeg = 8f;
        [SerializeField, Range(0f, 1f)] private float minHeight01 = 0.02f;
        [SerializeField, Range(0f, 1f)] private float maxHeight01 = 0.88f;
        [SerializeField, Range(0.01f, 0.25f)] private float heightFeather01 = 0.08f;

        [Header("Splatmap Layer Filtering")]
        [SerializeField] private bool filterBySplatmap = true;
        [SerializeField, Range(0.02f, 0.5f)] private float excludeStartWeight = 0.06f;
        [SerializeField, Range(0.10f, 0.8f)] private float excludeFullWeight = 0.26f;
        [SerializeField] private bool[] allowedSplatLayers = Array.Empty<bool>();

        [Header("Tree Canopy Shade & Trunk Clearance")]
        [SerializeField] private bool useTreeShadeRules = true;
        [SerializeField, Range(1.5f, 12f)] private float baseCanopyRadiusM = 4.6f;
        [SerializeField, Range(0f, 3f)] private float trunkClearRadiusM = 0.85f;
        [SerializeField, Range(0f, 1f)] private float flowerShadeAvoidance = 0.85f;
        [SerializeField, Range(0f, 1f)] private float understoryShadeAffinity = 0.85f;

        [Header("Per-Prototype Ecological Rules")]
        [SerializeField] private bool[] protoEnabled = Array.Empty<bool>();
        [SerializeField] private DetailRole[] protoRoles = Array.Empty<DetailRole>();
        [SerializeField] private float[] protoDensity = Array.Empty<float>();
        [SerializeField] private float[] protoMinScale = Array.Empty<float>();
        [SerializeField] private float[] protoMaxScale = Array.Empty<float>();

        [Header("Quick-Add Detail Prototype")]
        [SerializeField] private GameObject quickAddPrefab;
        [SerializeField] private Texture2D quickAddTexture;
        [SerializeField] private DetailRole quickAddRole = DetailRole.TurfGrass;

        private TerrainData _cachedData;

        public string TabName => "Grass & Flowers";

        public void OnEnable(Terrain terrain)
        {
            SyncArrays(terrain);
        }

        public void OnDisable()
        {
        }

        public void OnSceneGUI(Terrain terrain, SceneView sceneView, EditorWindow host)
        {
        }

        public void OnGUI(Terrain terrain, EditorWindow host, ref string status)
        {
            TerrainData data = terrain.terrainData;
            if (data != _cachedData)
                SyncArrays(terrain);

            int protoCount = data.detailPrototypes != null ? data.detailPrototypes.Length : 0;

            DrawPresetsSection(host, ref status);
            EditorGUILayout.Space(6f);
            DrawActionButtons(terrain, data, protoCount, ref status);

            if (protoCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "No Detail Prototypes on this Terrain yet. Drag a grass/flower Prefab or Texture2D into Quick-Add below (or add them under Terrain → Paint Details).",
                    MessageType.Warning);
            }

            EditorGUILayout.Space(6f);
            DrawQuickAddSection(terrain, data, ref status);

            EditorGUILayout.Space(6f);
            DrawPrototypeRulesSection(data, protoCount, ref status);

            EditorGUILayout.Space(6f);
            DrawNoiseAndColonySection();

            EditorGUILayout.Space(6f);
            DrawSlopeAndHeightSection();

            EditorGUILayout.Space(6f);
            DrawSplatmapFilterSection(data);

            EditorGUILayout.Space(6f);
            DrawTreeShadeSection();

            EditorGUILayout.Space(6f);
            DrawPerformanceSection(terrain, data, ref status);
        }

        private void DrawPresetsSection(EditorWindow host, ref string status)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("1-Click Biome Presets", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Lush Meadow", GUILayout.Height(24f)))
                        ApplyPreset(BiomePreset.LushMeadowWildflowers, host, ref status);
                    if (GUILayout.Button("Highland Moor", GUILayout.Height(24f)))
                        ApplyPreset(BiomePreset.HighlandMoor, host, ref status);
                    if (GUILayout.Button("Forest Understory", GUILayout.Height(24f)))
                        ApplyPreset(BiomePreset.ForestUnderstory, host, ref status);
                }
            }
        }

        private void DrawActionButtons(Terrain terrain, TerrainData data, int protoCount, ref string status)
        {
            using (new EditorGUI.DisabledScope(protoCount == 0))
            {
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.95f, 0.78f, 0.42f);
                if (GUILayout.Button("1-Click Scatter Grass & Flowers (Replace)", GUILayout.Height(34f)))
                    ScatterDetails(terrain, data, additiveBlend: false, ref status);

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUI.backgroundColor = new Color(0.55f, 0.85f, 0.58f);
                    if (GUILayout.Button("Add / Blend (Keep Existing)", GUILayout.Height(26f)))
                        ScatterDetails(terrain, data, additiveBlend: true, ref status);

                    GUI.backgroundColor = new Color(0.92f, 0.48f, 0.45f);
                    if (GUILayout.Button("Clear All Details", GUILayout.Height(26f)))
                        ClearAllDetails(terrain, data, ref status);
                }
                GUI.backgroundColor = prevBg;
            }
        }

        private void DrawQuickAddSection(Terrain terrain, TerrainData data, ref string status)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Quick-Add Grass / Flower Prototype", EditorStyles.boldLabel);
                quickAddPrefab = (GameObject)EditorGUILayout.ObjectField("Mesh Prefab (URP Instanced)", quickAddPrefab, typeof(GameObject), false);
                quickAddTexture = (Texture2D)EditorGUILayout.ObjectField("OR Billboard Texture", quickAddTexture, typeof(Texture2D), false);
                quickAddRole = (DetailRole)EditorGUILayout.EnumPopup("Ecological Role", quickAddRole);

                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(quickAddPrefab == null && quickAddTexture == null))
                    {
                        if (GUILayout.Button("+ Add Detail Prototype", GUILayout.Height(22f)))
                        {
                            AddQuickDetailPrototype(terrain, data, ref status);
                        }
                    }

                    using (new EditorGUI.DisabledScope(data.detailPrototypes == null || data.detailPrototypes.Length == 0))
                    {
                        if (GUILayout.Button("Optimize Prototypes (URP)", GUILayout.Height(22f)))
                        {
                            OptimizePrototypesForUrp(data, ref status);
                        }
                    }
                }
            }
        }

        private void DrawPrototypeRulesSection(TerrainData data, int protoCount, ref string status)
        {
            if (protoCount == 0)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"Detail Prototypes & Roles ({protoCount})", EditorStyles.boldLabel);
                    if (GUILayout.Button("Auto-Detect Roles", EditorStyles.miniButton, GUILayout.Width(115f)))
                    {
                        AutoDetectPrototypeRoles(data);
                        status = "Auto-detected ecological roles from prototype names.";
                    }
                }

                var protos = data.detailPrototypes;
                bool protosDirty = false;
                for (int i = 0; i < protos.Length; i++)
                {
                    var dp = protos[i];
                    string label = dp.usePrototypeMesh && dp.prototype != null
                        ? dp.prototype.name
                        : (dp.prototypeTexture != null ? dp.prototypeTexture.name : $"Detail {i}");
                    string modeTag = dp.usePrototypeMesh
                        ? (dp.useInstancing ? "Instanced" : "Mesh")
                        : "Billboard";

                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        // Row 1: Enable | Name | Ecological Role
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            protoEnabled[i] = EditorGUILayout.Toggle(protoEnabled[i], GUILayout.Width(18f));
                            EditorGUILayout.LabelField($"{label} ({modeTag})", EditorStyles.boldLabel, GUILayout.MinWidth(100f));
                            protoRoles[i] = (DetailRole)EditorGUILayout.EnumPopup(protoRoles[i], GUILayout.Width(128f));
                        }

                        // Row 2: Live per-object Scale Range (Min – Max)
                        using (new EditorGUI.DisabledScope(!protoEnabled[i]))
                        {
                            using (new EditorGUILayout.HorizontalScope())
                            {
                                float minS = protoMinScale[i];
                                float maxS = protoMaxScale[i];

                                EditorGUILayout.LabelField("Scale", EditorStyles.miniLabel, GUILayout.Width(48f));
                                EditorGUI.BeginChangeCheck();
                                minS = EditorGUILayout.FloatField(minS, GUILayout.Width(42f));
                                EditorGUILayout.MinMaxSlider(ref minS, ref maxS, 0.10f, 3.00f);
                                maxS = EditorGUILayout.FloatField(maxS, GUILayout.Width(42f));
                                if (EditorGUI.EndChangeCheck())
                                {
                                    minS = Mathf.Clamp(minS, 0.05f, 4.00f);
                                    maxS = Mathf.Clamp(Mathf.Max(minS, maxS), 0.05f, 4.00f);
                                    protoMinScale[i] = minS;
                                    protoMaxScale[i] = maxS;

                                    dp.minWidth = minS;
                                    dp.minHeight = minS;
                                    dp.maxWidth = maxS;
                                    dp.maxHeight = maxS;
                                    protos[i] = dp;
                                    protosDirty = true;
                                }
                            }

                            // Row 3: Live per-object Density slider (0.05 – 5.00)
                            using (new EditorGUILayout.HorizontalScope())
                            {
                                EditorGUILayout.LabelField("Density", EditorStyles.miniLabel, GUILayout.Width(48f));
                                EditorGUI.BeginChangeCheck();
                                float newDensity = EditorGUILayout.Slider(protoDensity[i], 0.05f, 5.00f);
                                if (EditorGUI.EndChangeCheck())
                                {
                                    newDensity = Mathf.Clamp(newDensity, 0.05f, 5.00f);
                                    protoDensity[i] = newDensity;
                                    dp.density = newDensity;
                                    protos[i] = dp;
                                    protosDirty = true;
                                }
                            }
                        }
                    }
                }

                if (protosDirty)
                {
                    Undo.RecordObject(data, "Change Detail Scale Range");
                    data.detailPrototypes = protos;
                    SceneView.RepaintAll();
                }
            }
        }

        private void DrawNoiseAndColonySection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Natural Patching & Wildflower Colonies", EditorStyles.boldLabel);
                globalSeed = EditorGUILayout.IntField("Global Seed", globalSeed);
                grassNoiseScale = EditorGUILayout.Slider("Grass Drift Noise Scale", grassNoiseScale, 0.005f, 0.08f);
                barePatchAmount = EditorGUILayout.Slider("Natural Bare-Soil Breaks", barePatchAmount, 0f, 0.8f);
                flowerNoiseScale = EditorGUILayout.Slider("Flower Colony Scale", flowerNoiseScale, 0.01f, 0.12f);
                flowerClumpThreshold = EditorGUILayout.Slider("Flower Colony Tightness", flowerClumpThreshold, 0.2f, 0.8f);
                flowerDomainWarp = EditorGUILayout.Slider("Colony Domain Warp (m)", flowerDomainWarp, 0f, 25f);
            }
        }

        private void DrawSlopeAndHeightSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Slope & Elevation Falloff", EditorStyles.boldLabel);
                grassMaxSlopeDeg = EditorGUILayout.Slider("Grass Max Slope (°)", grassMaxSlopeDeg, 5f, 60f);
                flowerMaxSlopeDeg = EditorGUILayout.Slider("Wildflower Max Slope (°)", flowerMaxSlopeDeg, 5f, 50f);
                shadeMaxSlopeDeg = EditorGUILayout.Slider("Understory Max Slope (°)", shadeMaxSlopeDeg, 5f, 55f);
                slopeFeatherDeg = EditorGUILayout.Slider("Slope Soft Feather (°)", slopeFeatherDeg, 2f, 18f);
                EditorGUILayout.MinMaxSlider($"Height Range ({minHeight01:F2} – {maxHeight01:F2})", ref minHeight01, ref maxHeight01, 0f, 1f);
                heightFeather01 = EditorGUILayout.Slider("Height Soft Feather", heightFeather01, 0.01f, 0.25f);
            }
        }

        private void DrawSplatmapFilterSection(TerrainData data)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Splatmap Filter (Avoid Paths, Rock & Cliffs)", EditorStyles.boldLabel);
                filterBySplatmap = EditorGUILayout.Toggle("Filter by Terrain Layers", filterBySplatmap);
                if (!filterBySplatmap)
                    return;

                excludeStartWeight = EditorGUILayout.Slider("Path-Edge Fade Start", excludeStartWeight, 0.02f, 0.5f);
                excludeFullWeight = EditorGUILayout.Slider("Hard Clear Threshold", Mathf.Max(excludeStartWeight + 0.05f, excludeFullWeight), 0.10f, 0.8f);

                var layers = data.terrainLayers;
                if (layers == null || layers.Length == 0)
                {
                    EditorGUILayout.LabelField("No TerrainLayers assigned.", EditorStyles.miniLabel);
                    return;
                }

                EditorGUILayout.LabelField("Allowed Layers (Unchecked = Excluded / Path / Rock):", EditorStyles.miniLabel);
                for (int i = 0; i < layers.Length; i++)
                {
                    string name = layers[i] != null ? layers[i].name : $"Layer {i}";
                    allowedSplatLayers[i] = EditorGUILayout.ToggleLeft($"[{i}] {name}", allowedSplatLayers[i]);
                }
            }
        }

        private void DrawTreeShadeSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Tree Canopy Shade & Trunk Clearance", EditorStyles.boldLabel);
                useTreeShadeRules = EditorGUILayout.Toggle("Use Tree Shade Ecology", useTreeShadeRules);
                if (!useTreeShadeRules)
                    return;

                baseCanopyRadiusM = EditorGUILayout.Slider("Canopy Shade Radius (m)", baseCanopyRadiusM, 1.5f, 12f);
                trunkClearRadiusM = EditorGUILayout.Slider("Trunk Keep-Out Radius (m)", trunkClearRadiusM, 0f, 3f);
                flowerShadeAvoidance = EditorGUILayout.Slider("Flowers Avoid Shade", flowerShadeAvoidance, 0f, 1f);
                understoryShadeAffinity = EditorGUILayout.Slider("Understory Prefers Shade", understoryShadeAffinity, 0f, 1f);
            }
        }

        private void DrawPerformanceSection(Terrain terrain, TerrainData data, ref string status)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Unity 6 URP Performance & Resolution", EditorStyles.boldLabel);
                targetDetailResolution = Mathf.ClosestPowerOfTwo(EditorGUILayout.IntSlider("Detail Resolution", targetDetailResolution, 256, 2048));
                resolutionPerPatch = Mathf.Clamp(EditorGUILayout.IntSlider("Resolution Per Patch", resolutionPerPatch, 8, 64), 8, 64);
                detailDistance = EditorGUILayout.Slider("Detail Distance (m)", detailDistance, 30f, 250f);
                detailDensityScale = EditorGUILayout.Slider("Detail Density Scale", detailDensityScale, 0.1f, 1f);

                int patchGrid = Mathf.Max(1, targetDetailResolution / Mathf.Max(8, resolutionPerPatch));
                EditorGUILayout.LabelField(
                    $"Active Mode: {data.detailScatterMode}  •  Current Res: {data.detailResolution}  •  Patch Grid: {patchGrid}×{patchGrid}",
                    EditorStyles.miniLabel);

                if (data.detailScatterMode != DetailScatterMode.CoverageMode)
                {
                    if (GUILayout.Button("Switch to CoverageMode (Recommended for Unity 6)", GUILayout.Height(22f)))
                    {
                        Undo.RegisterCompleteObjectUndo(data, "Switch Detail Scatter Mode");
                        data.SetDetailScatterMode(DetailScatterMode.CoverageMode);
                        status = "Switched TerrainData to DetailScatterMode.CoverageMode.";
                    }
                }

                if (GUILayout.Button("Apply Terrain Detail Settings Now", GUILayout.Height(20f)))
                {
                    Undo.RegisterCompleteObjectUndo(terrain, "Apply Terrain Detail Settings");
                    Undo.RegisterCompleteObjectUndo(data, "Apply Terrain Detail Resolution");
                    data.SetDetailResolution(targetDetailResolution, resolutionPerPatch);
                    terrain.detailObjectDistance = detailDistance;
                    terrain.detailObjectDensity = detailDensityScale;
                    terrain.Flush();
                    status = $"Applied detail resolution {targetDetailResolution} (patch {resolutionPerPatch}), distance {detailDistance:F0}m.";
                }

                if (targetDetailResolution > 1024)
                {
                    EditorGUILayout.HelpBox(
                        "Detail Resolution > 1024 significantly increases memory and CPU scatter time. 512–1024 is ideal for most 500–1000m terrains.",
                        MessageType.Info);
                }
            }
        }

        private void ApplyPreset(BiomePreset preset, EditorWindow host, ref string status)
        {
            switch (preset)
            {
                case BiomePreset.LushMeadowWildflowers:
                    grassNoiseScale = 0.022f;
                    barePatchAmount = 0.24f;
                    flowerNoiseScale = 0.045f;
                    flowerClumpThreshold = 0.54f;
                    flowerDomainWarp = 8.5f;
                    grassMaxSlopeDeg = 34f;
                    flowerMaxSlopeDeg = 24f;
                    shadeMaxSlopeDeg = 30f;
                    minHeight01 = 0.02f;
                    maxHeight01 = 0.85f;
                    flowerShadeAvoidance = 0.85f;
                    understoryShadeAffinity = 0.80f;
                    detailDistance = 120f;
                    detailDensityScale = 0.90f;
                    status = "Applied 'Lush Meadow + Wildflowers' preset.";
                    break;

                case BiomePreset.HighlandMoor:
                    grassNoiseScale = 0.018f;
                    barePatchAmount = 0.42f;
                    flowerNoiseScale = 0.038f;
                    flowerClumpThreshold = 0.62f;
                    flowerDomainWarp = 12f;
                    grassMaxSlopeDeg = 38f;
                    flowerMaxSlopeDeg = 26f;
                    shadeMaxSlopeDeg = 34f;
                    minHeight01 = 0.05f;
                    maxHeight01 = 0.96f;
                    flowerShadeAvoidance = 0.70f;
                    understoryShadeAffinity = 0.65f;
                    detailDistance = 135f;
                    detailDensityScale = 0.75f;
                    status = "Applied 'Highland Moor' preset.";
                    break;

                case BiomePreset.ForestUnderstory:
                    grassNoiseScale = 0.028f;
                    barePatchAmount = 0.36f;
                    flowerNoiseScale = 0.058f;
                    flowerClumpThreshold = 0.58f;
                    flowerDomainWarp = 7.0f;
                    grassMaxSlopeDeg = 30f;
                    flowerMaxSlopeDeg = 20f;
                    shadeMaxSlopeDeg = 32f;
                    minHeight01 = 0.02f;
                    maxHeight01 = 0.78f;
                    flowerShadeAvoidance = 0.92f;
                    understoryShadeAffinity = 0.95f;
                    detailDistance = 100f;
                    detailDensityScale = 0.85f;
                    status = "Applied 'Forest Understory' preset.";
                    break;
            }
            host.Repaint();
        }

        private void SyncArrays(Terrain terrain)
        {
            if (terrain == null || terrain.terrainData == null)
            {
                _cachedData = null;
                return;
            }

            TerrainData data = terrain.terrainData;
            _cachedData = data;

            // Sync splatmap allowed layers
            int layerCount = data.terrainLayers != null ? data.terrainLayers.Length : 0;
            if (allowedSplatLayers == null || allowedSplatLayers.Length != layerCount)
            {
                var next = new bool[layerCount];
                for (int i = 0; i < layerCount; i++)
                {
                    if (allowedSplatLayers != null && i < allowedSplatLayers.Length)
                    {
                        next[i] = allowedSplatLayers[i];
                    }
                    else
                    {
                        string name = data.terrainLayers[i] != null ? data.terrainLayers[i].name.ToLowerInvariant() : string.Empty;
                        bool exclude = name.Contains("road") || name.Contains("path") || name.Contains("dirt")
                            || name.Contains("rock") || name.Contains("cliff") || name.Contains("stone")
                            || name.Contains("cobble") || name.Contains("sand") || name.Contains("mud") || name.Contains("gravel");
                        next[i] = !exclude;
                    }
                }
                allowedSplatLayers = next;
            }

            // Sync detail prototype rules
            int protoCount = data.detailPrototypes != null ? data.detailPrototypes.Length : 0;
            if (protoEnabled == null || protoEnabled.Length != protoCount
                || protoMinScale == null || protoMinScale.Length != protoCount
                || protoMaxScale == null || protoMaxScale.Length != protoCount)
            {
                var nextEn = new bool[protoCount];
                var nextRole = new DetailRole[protoCount];
                var nextDen = new float[protoCount];
                var nextMin = new float[protoCount];
                var nextMax = new float[protoCount];
                for (int i = 0; i < protoCount; i++)
                {
                    var dp = data.detailPrototypes[i];
                    nextEn[i] = (protoEnabled != null && i < protoEnabled.Length) ? protoEnabled[i] : true;
                    nextRole[i] = (protoRoles != null && i < protoRoles.Length)
                        ? protoRoles[i]
                        : GuessRoleFromName(GetPrototypeName(dp));
                    float defDen = dp != null ? Mathf.Clamp(dp.density, 0.05f, 5.0f) : 1.0f;
                    nextDen[i] = (protoDensity != null && i < protoDensity.Length) ? protoDensity[i] : defDen;

                    float defMin = dp != null ? Mathf.Clamp(dp.minHeight, 0.1f, 3.0f) : 0.75f;
                    float defMax = dp != null ? Mathf.Clamp(Mathf.Max(defMin, dp.maxHeight), 0.1f, 3.0f) : 1.25f;
                    nextMin[i] = (protoMinScale != null && i < protoMinScale.Length) ? protoMinScale[i] : defMin;
                    nextMax[i] = (protoMaxScale != null && i < protoMaxScale.Length) ? Mathf.Max(nextMin[i], protoMaxScale[i]) : defMax;
                }
                protoEnabled = nextEn;
                protoRoles = nextRole;
                protoDensity = nextDen;
                protoMinScale = nextMin;
                protoMaxScale = nextMax;
            }
        }

        private void AutoDetectPrototypeRoles(TerrainData data)
        {
            var protos = data.detailPrototypes;
            if (protos == null) return;
            for (int i = 0; i < protos.Length; i++)
            {
                protoRoles[i] = GuessRoleFromName(GetPrototypeName(protos[i]));
            }
        }

        private static string GetPrototypeName(DetailPrototype dp)
        {
            if (dp == null) return string.Empty;
            if (dp.usePrototypeMesh && dp.prototype != null) return dp.prototype.name;
            if (dp.prototypeTexture != null) return dp.prototypeTexture.name;
            return string.Empty;
        }

        private static DetailRole GuessRoleFromName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return DetailRole.TurfGrass;
            string n = rawName.ToLowerInvariant();
            if (n.Contains("flower") || n.Contains("daisy") || n.Contains("poppy") || n.Contains("lavender")
                || n.Contains("heather") || n.Contains("blossom") || n.Contains("buttercup") || n.Contains("tulip")
                || n.Contains("rose") || n.Contains("wild"))
                return DetailRole.WildflowerCluster;
            if (n.Contains("fern") || n.Contains("mushroom") || n.Contains("clover") || n.Contains("moss") || n.Contains("shade"))
                return DetailRole.ShadeUnderstory;
            if (n.Contains("tall") || n.Contains("reed") || n.Contains("wheat") || n.Contains("meadow"))
                return DetailRole.TallGrass;
            return DetailRole.TurfGrass;
        }

        private void AddQuickDetailPrototype(Terrain terrain, TerrainData data, ref string status)
        {
            var list = new List<DetailPrototype>(data.detailPrototypes ?? Array.Empty<DetailPrototype>());
            int newIdx = list.Count;

            var dp = new DetailPrototype();
            if (quickAddPrefab != null)
            {
                dp.usePrototypeMesh = true;
                dp.prototype = quickAddPrefab;
                dp.renderMode = DetailRenderMode.VertexLit;
                dp.useInstancing = true;
            }
            else
            {
                dp.usePrototypeMesh = false;
                dp.prototypeTexture = quickAddTexture;
                dp.renderMode = DetailRenderMode.GrassBillboard;
                dp.useInstancing = false;
                dp.healthyColor = new Color(0.54f, 0.72f, 0.34f, 1f);
                dp.dryColor = new Color(0.76f, 0.68f, 0.36f, 1f);
            }

            ApplyDefaultPrototypeParams(dp, quickAddRole, globalSeed + newIdx * 7919);

            string err;
            if (!dp.Validate(out err))
            {
                status = $"Could not add prototype: {err}";
                return;
            }

            Undo.RegisterCompleteObjectUndo(data, "Add Detail Prototype");
            list.Add(dp);
            data.detailPrototypes = list.ToArray();

            Array.Resize(ref protoEnabled, list.Count);
            Array.Resize(ref protoRoles, list.Count);
            Array.Resize(ref protoDensity, list.Count);
            Array.Resize(ref protoMinScale, list.Count);
            Array.Resize(ref protoMaxScale, list.Count);
            protoEnabled[newIdx] = true;
            protoRoles[newIdx] = quickAddRole;
            protoDensity[newIdx] = dp.density;
            protoMinScale[newIdx] = dp.minHeight;
            protoMaxScale[newIdx] = dp.maxHeight;

            quickAddPrefab = null;
            quickAddTexture = null;
            terrain.Flush();
            status = $"Added detail prototype '{GetPrototypeName(dp)}' ({quickAddRole}).";
        }

        private void OptimizePrototypesForUrp(TerrainData data, ref string status)
        {
            var protos = data.detailPrototypes;
            if (protos == null || protos.Length == 0) return;

            Undo.RegisterCompleteObjectUndo(data, "Optimize Detail Prototypes for URP");
            for (int i = 0; i < protos.Length; i++)
            {
                var dp = protos[i];
                if (dp.usePrototypeMesh)
                {
                    dp.useInstancing = true;
                    dp.renderMode = DetailRenderMode.VertexLit;
                }
                DetailRole role = (protoRoles != null && i < protoRoles.Length) ? protoRoles[i] : GuessRoleFromName(GetPrototypeName(dp));
                ApplyDefaultPrototypeParams(dp, role, globalSeed + i * 7919);

                // Preserve user's custom per-object scale range and density
                if (protoMinScale != null && protoMaxScale != null && i < protoMinScale.Length && i < protoMaxScale.Length)
                {
                    float minS = Mathf.Clamp(protoMinScale[i], 0.05f, 4.0f);
                    float maxS = Mathf.Clamp(Mathf.Max(minS, protoMaxScale[i]), 0.05f, 4.0f);
                    dp.minWidth = minS;
                    dp.minHeight = minS;
                    dp.maxWidth = maxS;
                    dp.maxHeight = maxS;
                }
                if (protoDensity != null && i < protoDensity.Length)
                {
                    dp.density = Mathf.Clamp(protoDensity[i], 0.05f, 5.0f);
                }
            }
            data.detailPrototypes = protos;
            status = $"Optimized {protos.Length} detail prototype(s) for Unity 6 URP (instancing, seeds, jitter & ground alignment).";
        }

        private static void ApplyDefaultPrototypeParams(DetailPrototype dp, DetailRole role, int seed)
        {
            dp.noiseSeed = seed;
            dp.useDensityScaling = true;
            dp.holeEdgePadding = 0.5f;
            dp.positionJitter = 62f;

            switch (role)
            {
                case DetailRole.TurfGrass:
                    dp.minWidth = 0.85f; dp.maxWidth = 1.25f;
                    dp.minHeight = 0.65f; dp.maxHeight = 1.15f;
                    dp.density = 1.25f;
                    dp.alignToGround = 0.42f;
                    dp.noiseSpread = 0.14f;
                    break;

                case DetailRole.TallGrass:
                    dp.minWidth = 0.80f; dp.maxWidth = 1.20f;
                    dp.minHeight = 0.90f; dp.maxHeight = 1.45f;
                    dp.density = 0.95f;
                    dp.alignToGround = 0.30f;
                    dp.noiseSpread = 0.18f;
                    break;

                case DetailRole.WildflowerCluster:
                    dp.minWidth = 0.75f; dp.maxWidth = 1.25f;
                    dp.minHeight = 0.75f; dp.maxHeight = 1.30f;
                    dp.density = 0.85f;
                    dp.alignToGround = 0.35f;
                    dp.noiseSpread = 0.22f;
                    break;

                case DetailRole.ShadeUnderstory:
                    dp.minWidth = 0.85f; dp.maxWidth = 1.35f;
                    dp.minHeight = 0.75f; dp.maxHeight = 1.25f;
                    dp.density = 0.90f;
                    dp.alignToGround = 0.38f;
                    dp.noiseSpread = 0.16f;
                    break;
            }
        }

        private void ClearAllDetails(Terrain terrain, TerrainData data, ref string status)
        {
            int protoCount = data.detailPrototypes != null ? data.detailPrototypes.Length : 0;
            if (protoCount == 0) return;

            Undo.RegisterCompleteObjectUndo(data, "Clear All Terrain Details");
            int w = data.detailWidth;
            int h = data.detailHeight;
            var empty = new int[h, w];
            for (int i = 0; i < protoCount; i++)
            {
                data.SetDetailLayer(0, 0, i, empty);
            }
            terrain.Flush();
            status = $"Cleared all detail instances across {protoCount} layer(s).";
        }

        private void ScatterDetails(Terrain terrain, TerrainData data, bool additiveBlend, ref string status)
        {
            SyncArrays(terrain);
            var protos = data.detailPrototypes;
            if (protos == null || protos.Length == 0)
            {
                status = "No detail prototypes to scatter.";
                return;
            }

            Undo.RegisterCompleteObjectUndo(terrain, "Scatter Grass & Flowers (Settings)");
            Undo.RegisterCompleteObjectUndo(data, "Scatter Grass & Flowers");

            // Ensure every enabled prototype's scale range and density match the UI sliders before scattering
            bool protosModified = false;
            for (int i = 0; i < protos.Length; i++)
            {
                if (!protoEnabled[i]) continue;
                float minS = Mathf.Clamp(protoMinScale[i], 0.05f, 4.0f);
                float maxS = Mathf.Clamp(Mathf.Max(minS, protoMaxScale[i]), 0.05f, 4.0f);
                float den = Mathf.Clamp(protoDensity[i], 0.05f, 5.0f);
                if (!Mathf.Approximately(protos[i].minWidth, minS) || !Mathf.Approximately(protos[i].minHeight, minS)
                    || !Mathf.Approximately(protos[i].maxWidth, maxS) || !Mathf.Approximately(protos[i].maxHeight, maxS)
                    || !Mathf.Approximately(protos[i].density, den))
                {
                    protos[i].minWidth = minS;
                    protos[i].minHeight = minS;
                    protos[i].maxWidth = maxS;
                    protos[i].maxHeight = maxS;
                    protos[i].density = den;
                    protosModified = true;
                }
            }
            if (protosModified)
                data.detailPrototypes = protos;

            if (data.detailResolution != targetDetailResolution)
                data.SetDetailResolution(targetDetailResolution, resolutionPerPatch);

            terrain.detailObjectDistance = detailDistance;
            terrain.detailObjectDensity = detailDensityScale;

            int detailW = data.detailWidth;
            int detailH = data.detailHeight;
            Vector3 tSize = data.size;
            bool isCoverage = data.detailScatterMode == DetailScatterMode.CoverageMode;
            int maxVal = isCoverage ? 255 : 16;

            // Precompute alphamaps once
            int alphaW = data.alphamapWidth;
            int alphaH = data.alphamapHeight;
            int alphaLayers = data.alphamapLayers;
            float[,,] alphamaps = (filterBySplatmap && alphaLayers > 0)
                ? data.GetAlphamaps(0, 0, alphaW, alphaH)
                : null;

            // Precompute tree canopy shade & trunk clearance grid once:
            //   -1f = hard trunk keep-out, 0..1 = canopy shade density
            float[,] shadeGrid = useTreeShadeRules ? BuildTreeShadeGrid(data, detailW, detailH, tSize) : null;

            // Precompute slope, normalized height, splatmap filter & concavity once
            float[,] slopeMap = new float[detailH, detailW];
            float[,] heightMap = new float[detailH, detailW];
            float[,] splatMap = new float[detailH, detailW];
            float[,] concavityMap = new float[detailH, detailW];

            int hmRes = data.heightmapResolution;
            float[,] heights = data.GetHeights(0, 0, hmRes, hmRes);

            for (int y = 0; y < detailH; y++)
            {
                float v = detailH > 1 ? (float)y / (detailH - 1) : 0f;
                int hy = Mathf.Clamp(Mathf.RoundToInt(v * (hmRes - 1)), 1, hmRes - 2);
                for (int x = 0; x < detailW; x++)
                {
                    float u = detailW > 1 ? (float)x / (detailW - 1) : 0f;
                    int hx = Mathf.Clamp(Mathf.RoundToInt(u * (hmRes - 1)), 1, hmRes - 2);

                    slopeMap[y, x] = data.GetSteepness(u, v);
                    heightMap[y, x] = heights[hy, hx];

                    // Local Laplacian concavity (>0 = hollow/depression that holds moisture for taller grass)
                    float avgNb = 0.25f * (heights[hy, hx - 1] + heights[hy, hx + 1] + heights[hy - 1, hx] + heights[hy + 1, hx]);
                    concavityMap[y, x] = Mathf.Clamp01((avgNb - heights[hy, hx]) * 45f + 0.5f);

                    splatMap[y, x] = alphamaps != null
                        ? EvaluateSplatMask(alphamaps, alphaW, alphaH, alphaLayers, u, v)
                        : 1f;
                }
            }

            int scatteredLayers = 0;
            long totalActiveCells = 0;

            for (int pIdx = 0; pIdx < protos.Length; pIdx++)
            {
                if (!protoEnabled[pIdx]) continue;

                DetailRole role = protoRoles[pIdx];
                float maskDensityMul = Mathf.Clamp(protoDensity[pIdx], 0.05f, 1.5f);
                int[,] layerBuf = additiveBlend ? data.GetDetailLayer(0, 0, detailW, detailH, pIdx) : new int[detailH, detailW];

                float seedOffX = ((globalSeed + pIdx * 1973) & 0xFFFF) * 0.137f;
                float seedOffZ = ((globalSeed + pIdx * 4099) & 0xFFFF) * 0.211f;
                float warpOffX = seedOffX + 73.1f;
                float warpOffZ = seedOffZ + 191.7f;

                float maxSlope = role == DetailRole.WildflowerCluster ? flowerMaxSlopeDeg
                               : (role == DetailRole.ShadeUnderstory ? shadeMaxSlopeDeg : grassMaxSlopeDeg);

                long activeCells = 0;

                for (int y = 0; y < detailH; y++)
                {
                    float v = detailH > 1 ? (float)y / (detailH - 1) : 0f;
                    float wz = v * tSize.z;

                    for (int x = 0; x < detailW; x++)
                    {
                        float u = detailW > 1 ? (float)x / (detailW - 1) : 0f;
                        float wx = u * tSize.x;

                        float splat = splatMap[y, x];
                        if (splat <= 0.005f) continue;

                        float shade = shadeGrid != null ? shadeGrid[y, x] : 0f;
                        if (shade < -0.5f)
                        {
                            // Inside trunk collision core: always clear
                            if (!additiveBlend) layerBuf[y, x] = 0;
                            continue;
                        }

                        float slope = slopeMap[y, x];
                        float slopeMask = 1f - SmoothStep(Mathf.Max(0f, maxSlope - slopeFeatherDeg), maxSlope, slope);
                        if (slopeMask <= 0.005f) continue;

                        float h01 = heightMap[y, x];
                        float lowFade = SmoothStep(minHeight01, minHeight01 + heightFeather01, h01);
                        float highFade = 1f - SmoothStep(Mathf.Max(minHeight01, maxHeight01 - heightFeather01), maxHeight01, h01);
                        float altMask = lowFade * highFade;
                        if (altMask <= 0.005f) continue;

                        float shadeMask = 1f;
                        if (shadeGrid != null)
                        {
                            if (role == DetailRole.WildflowerCluster)
                                shadeMask = Mathf.Lerp(1f, 1f - SmoothStep(0.18f, 0.78f, shade), flowerShadeAvoidance);
                            else if (role == DetailRole.ShadeUnderstory)
                                shadeMask = Mathf.Lerp(0.12f, 0.15f + 0.85f * SmoothStep(0.15f, 0.75f, shade), understoryShadeAffinity);
                            else if (role == DetailRole.TurfGrass)
                                shadeMask = Mathf.Lerp(1f, 0.55f, shade);
                        }
                        if (shadeMask <= 0.005f) continue;

                        float patchMask = EvaluateRoleNoise(role, wx, wz, seedOffX, seedOffZ, warpOffX, warpOffZ, concavityMap[y, x]);
                        float finalMask = Mathf.Clamp01(splat * slopeMask * altMask * shadeMask * patchMask * maskDensityMul);

                        int value = Mathf.Clamp(Mathf.RoundToInt(finalMask * maxVal), 0, maxVal);
                        if (additiveBlend)
                            layerBuf[y, x] = Mathf.Max(layerBuf[y, x], value);
                        else
                            layerBuf[y, x] = value;

                        if (value > 0) activeCells++;
                    }
                }

                data.SetDetailLayer(0, 0, pIdx, layerBuf);
                scatteredLayers++;
                totalActiveCells += activeCells;
            }

            terrain.Flush();
            status = $"Scattered {scatteredLayers} grass/flower layer(s) ({totalActiveCells:N0} active cells, {data.detailScatterMode}, res {detailW}×{detailH}).";
        }

        private float EvaluateRoleNoise(
            DetailRole role,
            float wx, float wz,
            float offX, float offZ,
            float warpX, float warpZ,
            float concavity01)
        {
            switch (role)
            {
                case DetailRole.TurfGrass:
                {
                    float n = Fbm3(wx * grassNoiseScale + offX, wz * grassNoiseScale + offZ);
                    float lowCut = barePatchAmount * 0.55f;
                    return SmoothStep(lowCut, Mathf.Min(0.95f, lowCut + 0.52f), n);
                }

                case DetailRole.TallGrass:
                {
                    float s = grassNoiseScale * 1.45f;
                    float n = Fbm3(wx * s + offX, wz * s + offZ);
                    float moistureBoost = Mathf.Lerp(0.75f, 1.30f, concavity01);
                    return Mathf.Clamp01(SmoothStep(0.32f, 0.78f, n) * moistureBoost);
                }

                case DetailRole.WildflowerCluster:
                {
                    float wqx = (Mathf.PerlinNoise(wx * 0.025f + warpX, wz * 0.025f + warpZ) - 0.5f) * 2f * flowerDomainWarp;
                    float wqz = (Mathf.PerlinNoise(wx * 0.025f + warpZ + 17.3f, wz * 0.025f + warpX + 31.7f) - 0.5f) * 2f * flowerDomainWarp;
                    float n = Fbm3((wx + wqx) * flowerNoiseScale + offX, (wz + wqz) * flowerNoiseScale + offZ);
                    float colony = SmoothStep(flowerClumpThreshold, Mathf.Min(0.98f, flowerClumpThreshold + 0.28f), n);
                    return colony * colony * 1.15f;
                }

                case DetailRole.ShadeUnderstory:
                default:
                {
                    float s = grassNoiseScale * 1.75f;
                    float n = Fbm3(wx * s + offX, wz * s + offZ);
                    return SmoothStep(0.28f, 0.74f, n);
                }
            }
        }

        private float EvaluateSplatMask(float[,,] alphamaps, int alphaW, int alphaH, int layerCount, float u, float v)
        {
            int ax = Mathf.Clamp(Mathf.RoundToInt(u * (alphaW - 1)), 0, alphaW - 1);
            int ay = Mathf.Clamp(Mathf.RoundToInt(v * (alphaH - 1)), 0, alphaH - 1);

            float allowedSum = 0f;
            float excludedSum = 0f;
            for (int l = 0; l < layerCount; l++)
            {
                float w = alphamaps[ay, ax, l];
                if (l < allowedSplatLayers.Length && allowedSplatLayers[l])
                    allowedSum += w;
                else
                    excludedSum += w;
            }

            float exclFade = 1f - SmoothStep(excludeStartWeight, excludeFullWeight, excludedSum);
            return Mathf.Clamp01(allowedSum) * exclFade;
        }

        private float[,] BuildTreeShadeGrid(TerrainData data, int detailW, int detailH, Vector3 tSize)
        {
            var grid = new float[detailH, detailW];
            var trees = data.treeInstances;
            if (trees == null || trees.Length == 0)
                return grid;

            float invWorldX = detailW / Mathf.Max(1f, tSize.x);
            float invWorldZ = detailH / Mathf.Max(1f, tSize.z);
            float trunkR = Mathf.Max(0f, trunkClearRadiusM);

            for (int i = 0; i < trees.Length; i++)
            {
                TreeInstance ti = trees[i];
                float cx = ti.position.x * tSize.x;
                float cz = ti.position.z * tSize.z;
                float canopyR = Mathf.Max(1.2f, baseCanopyRadiusM * Mathf.Clamp(ti.widthScale, 0.5f, 2.2f));
                float maxR = Mathf.Max(canopyR, trunkR);

                int x0 = Mathf.Clamp(Mathf.FloorToInt((cx - maxR) * invWorldX), 0, detailW - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((cx + maxR) * invWorldX), 0, detailW - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((cz - maxR) * invWorldZ), 0, detailH - 1);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((cz + maxR) * invWorldZ), 0, detailH - 1);

                for (int y = y0; y <= y1; y++)
                {
                    float wz = ((float)y / Mathf.Max(1, detailH - 1)) * tSize.z;
                    float dz = wz - cz;
                    for (int x = x0; x <= x1; x++)
                    {
                        float wx = ((float)x / Mathf.Max(1, detailW - 1)) * tSize.x;
                        float dx = wx - cx;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);

                        if (dist < trunkR)
                        {
                            grid[y, x] = -1f; // Hard clear right inside trunk
                        }
                        else if (dist < canopyR && grid[y, x] >= 0f)
                        {
                            float s = 1f - SmoothStep(canopyR * 0.2f, canopyR, dist);
                            if (s > grid[y, x]) grid[y, x] = s;
                        }
                    }
                }
            }

            return grid;
        }

        private static float Fbm3(float x, float z)
        {
            float sum = 0f;
            float amp = 0.55f;
            float freq = 1f;
            float norm = 0f;
            for (int o = 0; o < 3; o++)
            {
                sum += Mathf.PerlinNoise(x * freq, z * freq) * amp;
                norm += amp;
                amp *= 0.48f;
                freq *= 2.07f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            if (Mathf.Abs(edge1 - edge0) < 1e-5f)
                return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
