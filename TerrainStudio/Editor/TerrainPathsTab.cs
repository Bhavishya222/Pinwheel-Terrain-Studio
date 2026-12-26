// ============================================================================
// TerrainPathsTab.cs — Map Flow, Switchback Path & Terrace Tool Tab
// Pinwheel Studios | Editor-Only Tool (Never Ships in Builds)
// Walkable Slope Overlay • Auto Zig-Zag Switchbacks • Flat Terrace • Road Carve
// ============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Pinwheel.EditorTools
{
    [System.Serializable]
    public sealed class TerrainPathsTab : ITerrainStudioTab
    {
        [SerializeField] private List<Vector3> waypoints = new List<Vector3>();

        [Header("Road Shape")]
        [SerializeField, Range(1f, 12f)] private float roadHalfWidth = 3.0f;
        [SerializeField, Range(1f, 15f)] private float shoulderWidth = 4.5f;
        [SerializeField] private bool carveHeight = true;
        [SerializeField, Range(0, 20)] private int gradeSmoothPasses = 6;
        [SerializeField, Range(10f, 38f)] private float maxSwitchbackGradeDeg = 22f;

        [Header("Path Painting")]
        [SerializeField] private bool paintPathLayer = true;
        [SerializeField] private int pathLayerIndex = 3;
        [SerializeField, Range(0f, 1f)] private float edgeNoiseStrength = 0.45f;
        [SerializeField, Range(0.02f, 0.4f)] private float edgeNoiseScale = 0.14f;

        [Header("Foliage Clearing")]
        [SerializeField] private bool clearTrees = true;
        [SerializeField, Range(0f, 8f)] private float treeClearMargin = 2.0f;
        [SerializeField] private bool clearGrassDetails = true;

        [Header("Walkable Slope Overlay (Scene View)")]
        [SerializeField] private bool showSlopeHeatmap = false;
        [SerializeField, Range(20f, 140f)] private float slopeOverlayRadius = 65f;
        [SerializeField, Range(2f, 10f)] private float slopeOverlayStep = 4f;
        [SerializeField, Range(10f, 40f)] private float walkableSlopeDeg = 26f;
        [SerializeField, Range(25f, 70f)] private float cliffSlopeDeg = 42f;

        [Header("Flat Buildable Terrace Stamper")]
        [SerializeField] private bool showTerracePreview = false;
        [SerializeField] private Vector3 terraceCenterWS;
        [SerializeField] private bool hasInitTerrace;
        [SerializeField, Range(4f, 40f)] private float terraceRadius = 14f;
        [SerializeField, Range(1f, 20f)] private float terraceShoulder = 6f;
        [SerializeField] private bool terraceClearTrees = true;
        [SerializeField] private bool terracePaintFlatLayer = false;
        [SerializeField] private int terraceLayerIndex = 0;

        [SerializeField] private bool enableShiftClickAdd = true;
        [SerializeField] private bool showPreview = true;

        [SerializeField] private bool foldSlope = true;
        [SerializeField] private bool foldTerrace = false;

        private readonly List<Vector3> _sampledPoints = new List<Vector3>(128);

        public string TabName => "Paths & Flow";

        public void OnEnable(Terrain terrain)
        {
            if (!hasInitTerrace && SceneView.lastActiveSceneView != null)
            {
                terraceCenterWS = SceneView.lastActiveSceneView.pivot;
                hasInitTerrace = true;
            }
        }

        public void OnDisable()
        {
        }

        public void OnSceneGUI(Terrain terrain, SceneView sceneView, EditorWindow host)
        {
            if (terrain == null || terrain.terrainData == null)
                return;

            // 1. Optional Scene View Walkable Slope Heatmap Overlay
            if (showSlopeHeatmap && sceneView != null)
                DrawSlopeOverlay(terrain, sceneView);

            // 2. Optional Flat Terrace Preview & Drag Handle
            if (showTerracePreview)
                DrawTerracePreview(host);

            // 3. Shift+Click directly on the terrain to drop new road waypoints
            Event e = Event.current;
            if (enableShiftClickAdd && e.type == EventType.MouseDown && e.button == 0 && e.shift && !e.alt)
            {
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
                if (tc != null && tc.Raycast(ray, out RaycastHit hit, 5000f))
                {
                    Undo.RecordObject(host, "Add Path Waypoint");
                    waypoints.Add(hit.point);
                    e.Use();
                    host.Repaint();
                    SceneView.RepaintAll();
                }
            }

            if (!showPreview)
                return;

            // Draggable handles for every waypoint
            for (int i = 0; i < waypoints.Count; i++)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.PositionHandle(waypoints[i], Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(host, "Move Path Waypoint");
                    moved.y = terrain.SampleHeight(moved) + terrain.transform.position.y;
                    waypoints[i] = moved;
                    host.Repaint();
                }

                Handles.color = i == 0 ? new Color(0.25f, 0.95f, 0.4f) :
                                i == waypoints.Count - 1 ? new Color(1f, 0.4f, 0.25f) :
                                new Color(1f, 0.82f, 0.3f);
                Handles.SphereHandleCap(0, waypoints[i] + Vector3.up * 0.4f, Quaternion.identity, 0.9f, EventType.Repaint);
                Handles.Label(waypoints[i] + Vector3.up * 1.6f, $"P{i + 1}");
            }

            // Smooth Catmull-Rom ribbon preview
            if (waypoints.Count >= 2)
            {
                SamplePathPoints(terrain, waypoints, _sampledPoints);
                for (int i = 0; i < _sampledPoints.Count - 1; i++)
                {
                    Vector3 leg = _sampledPoints[i + 1] - _sampledPoints[i];
                    float run = new Vector2(leg.x, leg.z).magnitude;
                    float grade = Mathf.Atan2(Mathf.Abs(leg.y), run) * Mathf.Rad2Deg;
                    Handles.color = grade > maxSwitchbackGradeDeg ? Color.red : new Color(1f, 0.78f, 0.25f);
                    Handles.DrawLine(_sampledPoints[i] + Vector3.up * 0.35f, _sampledPoints[i + 1] + Vector3.up * 0.35f);
                }

                Handles.color = new Color(0.95f, 0.55f, 0.22f, 0.55f);
                for (int i = 0; i < _sampledPoints.Count - 1; i++)
                {
                    Vector3 a = _sampledPoints[i];
                    Vector3 b = _sampledPoints[i + 1];
                    Vector3 dir = b - a;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.0001f) continue;
                    Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * roadHalfWidth;
                    Handles.DrawLine(a + side + Vector3.up * 0.25f, b + side + Vector3.up * 0.25f);
                    Handles.DrawLine(a - side + Vector3.up * 0.25f, b - side + Vector3.up * 0.25f);
                }
            }
        }

        private void DrawSlopeOverlay(Terrain terrain, SceneView sceneView)
        {
            TerrainData data = terrain.terrainData;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;
            Vector3 center = sceneView.pivot;
            float step = Mathf.Max(2f, slopeOverlayStep);
            float radius = slopeOverlayRadius;
            float radiusSq = radius * radius;
            float discR = step * 0.28f;

            float startX = Mathf.Max(tPos.x, Mathf.Floor((center.x - radius) / step) * step);
            float endX = Mathf.Min(tPos.x + tSize.x, center.x + radius);
            float startZ = Mathf.Max(tPos.z, Mathf.Floor((center.z - radius) / step) * step);
            float endZ = Mathf.Min(tPos.z + tSize.z, center.z + radius);

            Color green = new Color(0.20f, 0.90f, 0.35f, 0.42f);
            Color yellow = new Color(1.00f, 0.80f, 0.20f, 0.48f);
            Color red = new Color(0.95f, 0.25f, 0.20f, 0.52f);

            for (float wz = startZ; wz <= endZ; wz += step)
            {
                float dz = wz - center.z;
                for (float wx = startX; wx <= endX; wx += step)
                {
                    float dx = wx - center.x;
                    if (dx * dx + dz * dz > radiusSq) continue;

                    float nx = Mathf.Clamp01((wx - tPos.x) / tSize.x);
                    float nz = Mathf.Clamp01((wz - tPos.z) / tSize.z);
                    float slope = data.GetSteepness(nx, nz);
                    float wy = data.GetInterpolatedHeight(nx, nz) + tPos.y + 0.18f;
                    Vector3 n = data.GetInterpolatedNormal(nx, nz);

                    Handles.color = slope <= walkableSlopeDeg ? green :
                                    slope <= cliffSlopeDeg ? yellow : red;
                    Handles.DrawSolidDisc(new Vector3(wx, wy, wz), n, discR);
                }
            }
        }

        private void DrawTerracePreview(EditorWindow host)
        {
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(terraceCenterWS, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(host, "Move Terrace Preview");
                terraceCenterWS = moved;
                host.Repaint();
            }

            Handles.color = new Color(0.25f, 0.90f, 1.0f, 0.95f);
            Handles.DrawWireDisc(terraceCenterWS, Vector3.up, terraceRadius);
            Handles.color = new Color(0.85f, 0.85f, 0.90f, 0.55f);
            Handles.DrawWireDisc(terraceCenterWS, Vector3.up, terraceRadius + terraceShoulder);
            Handles.Label(terraceCenterWS + Vector3.up * 2.0f, $"Flat Terrace ({terraceRadius:F0}m)");
        }

        public void OnGUI(Terrain terrain, EditorWindow host, ref string status)
        {
            TerrainData data = terrain.terrainData;

            // --- Walkable Slope Heatmap Section ---
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                foldSlope = EditorGUILayout.Foldout(foldSlope, "Walkable Slope Overlay (Scene View)", true, EditorStyles.foldoutHeader);
                if (foldSlope)
                {
                    showSlopeHeatmap = EditorGUILayout.Toggle("Show Green / Yellow / Red Slope", showSlopeHeatmap);
                    if (showSlopeHeatmap)
                    {
                        EditorGUI.indentLevel++;
                        slopeOverlayRadius = EditorGUILayout.Slider("View Radius (m)", slopeOverlayRadius, 20f, 140f);
                        slopeOverlayStep = EditorGUILayout.Slider("Dot Spacing (m)", slopeOverlayStep, 2f, 10f);
                        walkableSlopeDeg = EditorGUILayout.Slider("Walkable Max (°)", walkableSlopeDeg, 10f, 40f);
                        cliffSlopeDeg = EditorGUILayout.Slider("Cliff Min (°)", Mathf.Max(walkableSlopeDeg + 2f, cliffSlopeDeg), 25f, 70f);
                        EditorGUI.indentLevel--;
                        EditorGUILayout.HelpBox("Green = easy walk/slide • Yellow = steep • Red = cliff (grapple/stone)", MessageType.None);
                    }
                }
            }

            // --- Waypoints & Auto Zig-Zag Switchback Section ---
            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"Waypoints ({waypoints.Count})", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("Shift + Left-Click terrain to drop Start & End (or full route). Then use Auto-Generate Zig-Zag for steep hills!", MessageType.Info);
                enableShiftClickAdd = EditorGUILayout.Toggle("Shift + Click Adds Waypoint", enableShiftClickAdd);
                showPreview = EditorGUILayout.Toggle("Show Road Ribbon Preview", showPreview);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add at View Pivot") && SceneView.lastActiveSceneView != null)
                    {
                        Undo.RecordObject(host, "Add Path Waypoint");
                        Vector3 p = SceneView.lastActiveSceneView.pivot;
                        p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
                        waypoints.Add(p);
                        SceneView.RepaintAll();
                    }
                    if (GUILayout.Button("Remove Last") && waypoints.Count > 0)
                    {
                        Undo.RecordObject(host, "Remove Path Waypoint");
                        waypoints.RemoveAt(waypoints.Count - 1);
                        SceneView.RepaintAll();
                    }
                    if (GUILayout.Button("Clear All") && waypoints.Count > 0)
                    {
                        Undo.RecordObject(host, "Clear Path Waypoints");
                        waypoints.Clear();
                        SceneView.RepaintAll();
                    }
                }

                EditorGUILayout.Space(4f);
                maxSwitchbackGradeDeg = EditorGUILayout.Slider("Max Switchback Grade (°)", maxSwitchbackGradeDeg, 10f, 38f);
                using (new EditorGUI.DisabledScope(waypoints.Count < 2))
                {
                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.55f, 0.85f, 0.96f);
                    if (GUILayout.Button("Auto-Generate Zig-Zag (Start → End)", GUILayout.Height(26f)))
                        AutoGenerateSwitchback(terrain, host, ref status);
                    GUI.backgroundColor = prevBg;
                }
            }

            // --- Road Shape, Painting & Clearing ---
            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Road Shape & Grading", EditorStyles.boldLabel);
                roadHalfWidth = EditorGUILayout.Slider("Road Half-Width (m)", roadHalfWidth, 1f, 12f);
                shoulderWidth = EditorGUILayout.Slider("Shoulder Blend (m)", shoulderWidth, 1f, 15f);
                carveHeight = EditorGUILayout.Toggle("Carve & Smooth Ramp Grade", carveHeight);
                if (carveHeight)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.HelpBox("Red segments exceed the target grade. Move a bend or increase smoothing before carving.", MessageType.Info);
                    gradeSmoothPasses = EditorGUILayout.IntSlider("Grade Smooth Passes", gradeSmoothPasses, 0, 20);
                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Path Painting", EditorStyles.boldLabel);
                paintPathLayer = EditorGUILayout.Toggle("Paint Dirt/Road Layer", paintPathLayer);
                if (paintPathLayer)
                {
                    DrawLayerPopup("Road Texture Layer", ref pathLayerIndex, data);
                    EditorGUILayout.HelpBox("New strokes on saved terrain survive Auto Texture. For older roads use Capture in Auto Texture.", MessageType.Info);
                    edgeNoiseStrength = EditorGUILayout.Slider("Organic Edge Noise", edgeNoiseStrength, 0f, 1f);
                    edgeNoiseScale = EditorGUILayout.Slider("Edge Noise Scale", edgeNoiseScale, 0.02f, 0.4f);
                }
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Foliage Clearing", EditorStyles.boldLabel);
                clearTrees = EditorGUILayout.Toggle("Clear Trees Along Path", clearTrees);
                if (clearTrees)
                {
                    EditorGUI.indentLevel++;
                    treeClearMargin = EditorGUILayout.Slider("Tree Extra Margin (m)", treeClearMargin, 0f, 8f);
                    EditorGUI.indentLevel--;
                }
                clearGrassDetails = EditorGUILayout.Toggle("Clear Grass Details on Path", clearGrassDetails);
            }

            EditorGUILayout.Space(8f);
            using (new EditorGUI.DisabledScope(waypoints.Count < 2))
            {
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.95f, 0.78f, 0.42f);
                if (GUILayout.Button("Carve, Paint & Clear Path", GUILayout.Height(36f)))
                    ApplyPath(terrain, data, ref status);
                GUI.backgroundColor = prevBg;
            }

            // --- Flat Buildable Terrace Stamper ---
            EditorGUILayout.Space(10f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                foldTerrace = EditorGUILayout.Foldout(foldTerrace, "Flat Buildable Terrace Stamper", true, EditorStyles.foldoutHeader);
                if (foldTerrace)
                {
                    showTerracePreview = EditorGUILayout.Toggle("Show Terrace Ring Handle", showTerracePreview);
                    terraceRadius = EditorGUILayout.Slider("Flat Pad Radius (m)", terraceRadius, 4f, 40f);
                    terraceShoulder = EditorGUILayout.Slider("Steep Shoulder Blend (m)", terraceShoulder, 1f, 20f);
                    terraceClearTrees = EditorGUILayout.Toggle("Clear Trees on Pad", terraceClearTrees);
                    terracePaintFlatLayer = EditorGUILayout.Toggle("Paint Pad Texture Layer", terracePaintFlatLayer);
                    if (terracePaintFlatLayer)
                        DrawLayerPopup("Pad Texture Layer", ref terraceLayerIndex, data);

                    if (GUILayout.Button("Snap Terrace to View Pivot") && SceneView.lastActiveSceneView != null)
                    {
                        Undo.RecordObject(host, "Snap Terrace Preview");
                        terraceCenterWS = SceneView.lastActiveSceneView.pivot;
                        terraceCenterWS.y = terrain.SampleHeight(terraceCenterWS) + terrain.transform.position.y;
                        showTerracePreview = true;
                        hasInitTerrace = true;
                        SceneView.RepaintAll();
                    }

                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.55f, 0.85f, 0.58f);
                    if (GUILayout.Button("Stamp Flat Terrace (Ctrl+Z Undo)", GUILayout.Height(28f)))
                        StampFlatTerrace(terrain, data, ref status);
                    GUI.backgroundColor = prevBg;
                }
            }
        }

        private static void DrawLayerPopup(string label, ref int index, TerrainData data)
        {
            if (data.terrainLayers == null || data.terrainLayers.Length == 0)
            {
                index = EditorGUILayout.IntField(label, index);
                return;
            }
            string[] names = new string[data.terrainLayers.Length];
            for (int i = 0; i < names.Length; i++)
                names[i] = data.terrainLayers[i] != null ? $"{i}: {data.terrainLayers[i].name}" : $"{i}: (Empty)";
            index = Mathf.Clamp(index, 0, names.Length - 1);
            index = EditorGUILayout.Popup(label, index, names);
        }

        // --------------------------------------------------------------------
        // Auto-Generate Slope-Constrained Zig-Zag (Switchback) Trail via A*
        // --------------------------------------------------------------------
        private void AutoGenerateSwitchback(Terrain terrain, EditorWindow host, ref string status)
        {
            if (waypoints.Count < 2 || terrain == null || terrain.terrainData == null)
                return;

            TerrainData data = terrain.terrainData;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;

            Vector3 startWS = waypoints[0];
            Vector3 endWS = waypoints[waypoints.Count - 1];
            float directDist = Vector2.Distance(new Vector2(startWS.x, startWS.z), new Vector2(endWS.x, endWS.z));
            if (directDist < 4f)
            {
                status = "Start and End waypoints are too close for a switchback.";
                return;
            }

            float pad = Mathf.Clamp(directDist * 0.6f, 28f, 95f);
            float minX = Mathf.Max(tPos.x, Mathf.Min(startWS.x, endWS.x) - pad);
            float maxX = Mathf.Min(tPos.x + tSize.x, Mathf.Max(startWS.x, endWS.x) + pad);
            float minZ = Mathf.Max(tPos.z, Mathf.Min(startWS.z, endWS.z) - pad);
            float maxZ = Mathf.Min(tPos.z + tSize.z, Mathf.Max(startWS.z, endWS.z) + pad);

            float spanX = maxX - minX;
            float spanZ = maxZ - minZ;
            float cell = Mathf.Clamp(Mathf.Max(spanX, spanZ) / 96f, 3.5f, 8.0f);
            int w = Mathf.Clamp(Mathf.CeilToInt(spanX / cell) + 1, 8, 110);
            int h = Mathf.Clamp(Mathf.CeilToInt(spanZ / cell) + 1, 8, 110);
            float cellX = spanX / (w - 1);
            float cellZ = spanZ / (h - 1);

            int sx = Mathf.Clamp(Mathf.RoundToInt((startWS.x - minX) / cellX), 0, w - 1);
            int sz = Mathf.Clamp(Mathf.RoundToInt((startWS.z - minZ) / cellZ), 0, h - 1);
            int ex = Mathf.Clamp(Mathf.RoundToInt((endWS.x - minX) / cellX), 0, w - 1);
            int ez = Mathf.Clamp(Mathf.RoundToInt((endWS.z - minZ) / cellZ), 0, h - 1);

            int total = w * h;
            float[] heights = new float[total];
            for (int z = 0; z < h; z++)
            {
                float wz = minZ + z * cellZ;
                for (int x = 0; x < w; x++)
                {
                    float wx = minX + x * cellX;
                    heights[z * w + x] = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + tPos.y;
                }
            }

            float[] gScore = new float[total];
            int[] cameFrom = new int[total];
            int[] prevDir = new int[total];
            bool[] closed = new bool[total];
            for (int i = 0; i < total; i++)
            {
                gScore[i] = float.PositiveInfinity;
                cameFrom[i] = -1;
                prevDir[i] = -1;
            }

            int startIdx = sz * w + sx;
            int endIdx = ez * w + ex;
            gScore[startIdx] = 0f;

            var heapNodes = new List<int>(256);
            var heapF = new List<float>(256);
            void HeapPush(int node, float f)
            {
                heapNodes.Add(node);
                heapF.Add(f);
                int c = heapNodes.Count - 1;
                while (c > 0)
                {
                    int p = (c - 1) >> 1;
                    if (heapF[p] <= heapF[c]) break;
                    (heapNodes[p], heapNodes[c]) = (heapNodes[c], heapNodes[p]);
                    (heapF[p], heapF[c]) = (heapF[c], heapF[p]);
                    c = p;
                }
            }
            int HeapPop()
            {
                int top = heapNodes[0];
                int last = heapNodes.Count - 1;
                heapNodes[0] = heapNodes[last];
                heapF[0] = heapF[last];
                heapNodes.RemoveAt(last);
                heapF.RemoveAt(last);
                int p = 0;
                while (true)
                {
                    int l = p * 2 + 1;
                    int r = l + 1;
                    int smallest = p;
                    if (l < heapNodes.Count && heapF[l] < heapF[smallest]) smallest = l;
                    if (r < heapNodes.Count && heapF[r] < heapF[smallest]) smallest = r;
                    if (smallest == p) break;
                    (heapNodes[p], heapNodes[smallest]) = (heapNodes[smallest], heapNodes[p]);
                    (heapF[p], heapF[smallest]) = (heapF[smallest], heapF[p]);
                    p = smallest;
                }
                return top;
            }

            int[] dxs = { -1, 0, 1, -1, 1, -1, 0, 1 };
            int[] dzs = { -1, -1, -1, 0, 0, 1, 1, 1 };

            float Heuristic(int x, int z)
            {
                float dx = (ex - x) * cellX;
                float dz = (ez - z) * cellZ;
                return Mathf.Sqrt(dx * dx + dz * dz);
            }

            HeapPush(startIdx, Heuristic(sx, sz));
            bool found = false;

            while (heapNodes.Count > 0)
            {
                int current = HeapPop();
                if (closed[current]) continue;
                closed[current] = true;

                if (current == endIdx)
                {
                    found = true;
                    break;
                }

                int cx = current % w;
                int cz = current / w;
                float ch = heights[current];
                float baseG = gScore[current];
                int pDir = prevDir[current];

                for (int dir = 0; dir < 8; dir++)
                {
                    int nx = cx + dxs[dir];
                    int nz = cz + dzs[dir];
                    if (nx < 0 || nx >= w || nz < 0 || nz >= h) continue;

                    int nextIdx = nz * w + nx;
                    if (closed[nextIdx]) continue;

                    float horiz = Mathf.Sqrt((dxs[dir] * cellX) * (dxs[dir] * cellX) + (dzs[dir] * cellZ) * (dzs[dir] * cellZ));
                    float dy = Mathf.Abs(heights[nextIdx] - ch);
                    float gradeDeg = Mathf.Atan2(dy, horiz) * Mathf.Rad2Deg;

                    // Strongly prefer gentle switchback traverse legs under maxSwitchbackGradeDeg
                    float slopePenalty = 0f;
                    if (gradeDeg > maxSwitchbackGradeDeg)
                    {
                        float over = gradeDeg - maxSwitchbackGradeDeg;
                        slopePenalty = over * 18f * (horiz * 0.25f);
                        if (gradeDeg > maxSwitchbackGradeDeg + 18f)
                            slopePenalty += 450f;
                    }

                    // Light turn penalty keeps switchback legs long and clean instead of jittery
                    float turnPenalty = (pDir >= 0 && pDir != dir) ? 4.5f : 0f;
                    float tentativeG = baseG + horiz + slopePenalty + turnPenalty;

                    if (tentativeG < gScore[nextIdx])
                    {
                        gScore[nextIdx] = tentativeG;
                        cameFrom[nextIdx] = current;
                        prevDir[nextIdx] = dir;
                        HeapPush(nextIdx, tentativeG + Heuristic(nx, nz));
                    }
                }
            }

            if (!found)
            {
                status = "No switchback path found — try raising Max Switchback Grade slightly.";
                return;
            }

            // Reconstruct dense path
            var raw = new List<Vector3>(128);
            int node = endIdx;
            while (node != -1)
            {
                int x = node % w;
                int z = node / w;
                raw.Add(new Vector3(minX + x * cellX, heights[node], minZ + z * cellZ));
                node = cameFrom[node];
            }
            raw.Reverse();

            // Simplify to ~6-16 clean draggable waypoints (keeps Start & End exact)
            var simplified = new List<Vector3>(18) { startWS };
            Vector3 lastKept = startWS;
            Vector3 lastDir = (raw.Count > 1 ? raw[1] - raw[0] : endWS - startWS);
            lastDir.y = 0f;
            float minKeepDist = Mathf.Clamp(directDist / 32f, 3f, 9f);

            for (int i = 1; i < raw.Count - 1; i++)
            {
                Vector3 pt = raw[i];
                Vector3 nextDir = raw[i + 1] - pt;
                nextDir.y = 0f;
                float distFromLast = Vector2.Distance(new Vector2(pt.x, pt.z), new Vector2(lastKept.x, lastKept.z));
                float angle = (lastDir.sqrMagnitude > 0.01f && nextDir.sqrMagnitude > 0.01f)
                    ? Vector3.Angle(lastDir, nextDir)
                    : 0f;

                if (angle >= 70f || (distFromLast >= minKeepDist && (angle >= 20f || distFromLast >= minKeepDist * 2.2f)))
                {
                    simplified.Add(pt);
                    lastKept = pt;
                    lastDir = nextDir;
                }
            }
            simplified.Add(endWS);

            Undo.RecordObject(host, "Auto-Generate Switchback");
            waypoints = simplified;
            SceneView.RepaintAll();
            status = $"Generated {waypoints.Count}-point zig-zag trail (target grade {maxSwitchbackGradeDeg:F0}°). Tweak any hairpin, then click 'Carve, Paint & Clear Path'.";
        }

        // --------------------------------------------------------------------
        // Quick Flat Buildable Terrace Stamper
        // --------------------------------------------------------------------
        private void StampFlatTerrace(Terrain terrain, TerrainData data, ref string status)
        {
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;
            float totalR = terraceRadius + terraceShoulder;

            Undo.RegisterCompleteObjectUndo(data, "Stamp Flat Terrace");

            int hmRes = data.heightmapResolution;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(((terraceCenterWS.x - totalR - tPos.x) / tSize.x) * (hmRes - 1)) - 1, 0, hmRes - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(((terraceCenterWS.x + totalR - tPos.x) / tSize.x) * (hmRes - 1)) + 1, 0, hmRes - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt(((terraceCenterWS.z - totalR - tPos.z) / tSize.z) * (hmRes - 1)) - 1, 0, hmRes - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt(((terraceCenterWS.z + totalR - tPos.z) / tSize.z) * (hmRes - 1)) + 1, 0, hmRes - 1);

            int width = x1 - x0 + 1;
            int height = z1 - z0 + 1;
            if (width <= 0 || height <= 0) return;

            float[,] hm = data.GetHeights(x0, z0, width, height);
            float targetNormY = Mathf.Clamp01((terraceCenterWS.y - tPos.y) / tSize.y);

            for (int iz = 0; iz < height; iz++)
            {
                float wz = tPos.z + ((z0 + iz) / (float)(hmRes - 1)) * tSize.z;
                for (int ix = 0; ix < width; ix++)
                {
                    float wx = tPos.x + ((x0 + ix) / (float)(hmRes - 1)) * tSize.x;
                    float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(terraceCenterWS.x, terraceCenterWS.z));
                    if (dist >= totalR) continue;

                    float blend = dist <= terraceRadius
                        ? 1f
                        : 1f - SmoothStep01(terraceRadius, totalR, dist);
                    hm[iz, ix] = Mathf.Lerp(hm[iz, ix], targetNormY, blend);
                }
            }

            data.SetHeightsDelayLOD(x0, z0, hm);
            data.SyncHeightmap();

            if (terracePaintFlatLayer && data.alphamapLayers > 0)
            {
                int layerIdx = Mathf.Clamp(terraceLayerIndex, 0, data.alphamapLayers - 1);
                int aw = data.alphamapWidth;
                int ah = data.alphamapHeight;
                int lc = data.alphamapLayers;
                int ax0 = Mathf.Clamp(Mathf.FloorToInt(((terraceCenterWS.x - totalR - tPos.x) / tSize.x) * (aw - 1)), 0, aw - 1);
                int ax1 = Mathf.Clamp(Mathf.CeilToInt(((terraceCenterWS.x + totalR - tPos.x) / tSize.x) * (aw - 1)), 0, aw - 1);
                int az0 = Mathf.Clamp(Mathf.FloorToInt(((terraceCenterWS.z - totalR - tPos.z) / tSize.z) * (ah - 1)), 0, ah - 1);
                int az1 = Mathf.Clamp(Mathf.CeilToInt(((terraceCenterWS.z + totalR - tPos.z) / tSize.z) * (ah - 1)), 0, ah - 1);

                int aW = ax1 - ax0 + 1;
                int aH = az1 - az0 + 1;
                if (aW > 0 && aH > 0)
                {
                    float[,,] alpha = data.GetAlphamaps(ax0, az0, aW, aH);
                    for (int iz = 0; iz < aH; iz++)
                    {
                        float wz = tPos.z + ((az0 + iz) / (float)Mathf.Max(1, ah - 1)) * tSize.z;
                        for (int ix = 0; ix < aW; ix++)
                        {
                            float wx = tPos.x + ((ax0 + ix) / (float)Mathf.Max(1, aw - 1)) * tSize.x;
                            float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(terraceCenterWS.x, terraceCenterWS.z));
                            if (dist >= terraceRadius + 2f) continue;

                            float blend = dist <= terraceRadius
                                ? 1f
                                : 1f - SmoothStep01(terraceRadius, terraceRadius + 2f, dist);
                            float sum = 0f;
                            for (int l = 0; l < lc; l++)
                            {
                                float target = (l == layerIdx) ? 1f : 0f;
                                float v = Mathf.Lerp(alpha[iz, ix, l], target, blend);
                                alpha[iz, ix, l] = v;
                                sum += v;
                            }
                            if (sum > 0.0001f)
                                for (int l = 0; l < lc; l++) alpha[iz, ix, l] /= sum;
                        }
                    }
                    data.SetAlphamaps(ax0, az0, alpha);
                }
            }

            int removed = 0;
            if (terraceClearTrees && data.treeInstanceCount > 0)
            {
                float rSq = (terraceRadius + 1.5f) * (terraceRadius + 1.5f);
                TreeInstance[] existing = data.treeInstances;
                var kept = new List<TreeInstance>(existing.Length);
                for (int i = 0; i < existing.Length; i++)
                {
                    float wx = tPos.x + existing[i].position.x * tSize.x;
                    float wz = tPos.z + existing[i].position.z * tSize.z;
                    float dx = wx - terraceCenterWS.x;
                    float dz = wz - terraceCenterWS.z;
                    if (dx * dx + dz * dz < rSq) removed++;
                    else kept.Add(existing[i]);
                }
                if (removed > 0)
                    data.SetTreeInstances(kept.ToArray(), true);
            }

            terrain.Flush();
            EditorUtility.SetDirty(data);
            status = $"Stamped flat terrace ({terraceRadius:F0}m), cleared {removed} trees. Use Ctrl+Z to undo.";
        }

        // --------------------------------------------------------------------
        // Path Sampling, Carving, Painting & Foliage Clearing
        // --------------------------------------------------------------------
        private void SamplePathPoints(Terrain terrain, List<Vector3> pts, List<Vector3> output)
        {
            output.Clear();
            if (pts.Count < 2)
                return;

            float baseY = terrain.transform.position.y;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 p0 = pts[Mathf.Max(0, i - 1)];
                Vector3 p1 = pts[i];
                Vector3 p2 = pts[i + 1];
                Vector3 p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];

                // Bound sampling distance on long legs without oversampling short bends.
                int count = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(p1, p2) / 1.5f), 4, 4096);
                int steps = i == pts.Count - 2 ? count : count - 1;
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)count;
                    float chord = Vector3.Distance(p1, p2);
                    Vector3 prev = p1 + Vector3.ClampMagnitude(p0 - p1, chord);
                    Vector3 next = p2 + Vector3.ClampMagnitude(p3 - p2, chord);
                    Vector3 p = CatmullRom(prev, p1, p2, next, t);
                    p.y = terrain.SampleHeight(p) + baseY;
                    output.Add(p);
                }
            }

            if (!carveHeight) return;
            // Read both neighbours from the same pass so reversing the path
            // doesn't change the longitudinal grade. Keep endpoints pinned.
            for (int pass = 0; pass < gradeSmoothPasses; pass++)
            {
                float previous = output[0].y;
                for (int i = 1; i < output.Count - 1; i++)
                {
                    Vector3 point = output[i];
                    float old = point.y;
                    point.y = (previous + old * 2f + output[i + 1].y) * 0.25f;
                    previous = old;
                    output[i] = point;
                }
            }
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) +
                           (-p0 + p2) * t +
                           (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                           (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private void ApplyPath(Terrain terrain, TerrainData data, ref string status)
        {
            if (waypoints.Count < 2)
                return;

            SamplePathPoints(terrain, waypoints, _sampledPoints);
            if (_sampledPoints.Count < 2)
                return;

            Undo.RegisterCompleteObjectUndo(data, "Carve & Paint Dirt Path");
            if (paintPathLayer) RoadPaint.RecordUndo(data);

            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;
            float totalRadius = roadHalfWidth + shoulderWidth;

            if (carveHeight)
            {
                int hmRes = data.heightmapResolution;
                float[,] hm = data.GetHeights(0, 0, hmRes, hmRes);
                float[,] nearest = new float[hmRes, hmRes];
                float[,] original = (float[,])hm.Clone();

                for (int s = 0; s < _sampledPoints.Count - 1; s++)
                {
                    Vector3 a = _sampledPoints[s];
                    Vector3 b = _sampledPoints[s + 1];
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(((Mathf.Min(a.x, b.x) - totalRadius - tPos.x) / tSize.x) * (hmRes - 1)), 0, hmRes - 1);
                    int x1 = Mathf.Clamp(Mathf.CeilToInt(((Mathf.Max(a.x, b.x) + totalRadius - tPos.x) / tSize.x) * (hmRes - 1)), 0, hmRes - 1);
                    int z0 = Mathf.Clamp(Mathf.FloorToInt(((Mathf.Min(a.z, b.z) - totalRadius - tPos.z) / tSize.z) * (hmRes - 1)), 0, hmRes - 1);
                    int z1 = Mathf.Clamp(Mathf.CeilToInt(((Mathf.Max(a.z, b.z) + totalRadius - tPos.z) / tSize.z) * (hmRes - 1)), 0, hmRes - 1);

                    for (int z = z0; z <= z1; z++)
                    {
                        float wz = tPos.z + (z / (float)(hmRes - 1)) * tSize.z;
                        for (int x = x0; x <= x1; x++)
                        {
                            float wx = tPos.x + (x / (float)(hmRes - 1)) * tSize.x;
                            float segT = ClosestPointT(a, b, wx, wz);
                            Vector3 closest = Vector3.Lerp(a, b, segT);
                            float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(closest.x, closest.z));
                            if (dist >= totalRadius) continue;

                            float blend = dist <= roadHalfWidth
                                ? 1f
                                : 1f - SmoothStep01(roadHalfWidth, totalRadius, dist);
                            float targetNormY = Mathf.Clamp01((closest.y - tPos.y) / tSize.y);
                            // Only the closest centreline owns this sample, even on steep bends.
                            float influence = totalRadius - dist;
                            if (influence > nearest[z, x])
                            {
                                nearest[z, x] = influence;
                                hm[z, x] = Mathf.Lerp(original[z, x], targetNormY, blend);
                            }
                        }
                    }
                }

                data.SetHeightsDelayLOD(0, 0, hm);
                data.SyncHeightmap();
            }

            if (paintPathLayer && data.alphamapLayers > 0)
            {
                int layerIdx = Mathf.Clamp(pathLayerIndex, 0, data.alphamapLayers - 1);
                int aw = data.alphamapWidth;
                int ah = data.alphamapHeight;
                int lc = data.alphamapLayers;
                float[,,] alpha = data.GetAlphamaps(0, 0, aw, ah);
                float paintRadius = totalRadius + edgeNoiseStrength * shoulderWidth * 0.65f;
                float[,] mask = new float[ah, aw];

                for (int s = 0; s < _sampledPoints.Count - 1; s++)
                {
                    Vector3 a = _sampledPoints[s];
                    Vector3 b = _sampledPoints[s + 1];
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(((Mathf.Min(a.x, b.x) - paintRadius - tPos.x) / tSize.x) * (aw - 1)), 0, aw - 1);
                    int x1 = Mathf.Clamp(Mathf.CeilToInt(((Mathf.Max(a.x, b.x) + paintRadius - tPos.x) / tSize.x) * (aw - 1)), 0, aw - 1);
                    int z0 = Mathf.Clamp(Mathf.FloorToInt(((Mathf.Min(a.z, b.z) - paintRadius - tPos.z) / tSize.z) * (ah - 1)), 0, ah - 1);
                    int z1 = Mathf.Clamp(Mathf.CeilToInt(((Mathf.Max(a.z, b.z) + paintRadius - tPos.z) / tSize.z) * (ah - 1)), 0, ah - 1);

                    for (int z = z0; z <= z1; z++)
                    {
                        float wz = tPos.z + (z / (float)Mathf.Max(1, ah - 1)) * tSize.z;
                        for (int x = x0; x <= x1; x++)
                        {
                            float wx = tPos.x + (x / (float)Mathf.Max(1, aw - 1)) * tSize.x;
                            float segT = ClosestPointT(a, b, wx, wz);
                            Vector3 closest = Vector3.Lerp(a, b, segT);
                            float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(closest.x, closest.z));
                            float edgeN = (Mathf.PerlinNoise(wx * edgeNoiseScale + 19.3f, wz * edgeNoiseScale - 7.1f) - 0.5f) * 2f;
                            if (dist > paintRadius) continue;
                            float noisyDist = dist + edgeN * edgeNoiseStrength * shoulderWidth * 0.65f
                                * SmoothStep01(roadHalfWidth * 0.72f, roadHalfWidth, dist);
                            if (noisyDist >= totalRadius) continue;

                            float w = noisyDist <= roadHalfWidth
                                ? 1f
                                : 1f - SmoothStep01(roadHalfWidth, totalRadius, noisyDist);
                            if (w > mask[z, x])
                                mask[z, x] = w;
                        }
                    }
                }

                for (int z = 0; z < ah; z++)
                {
                    for (int x = 0; x < aw; x++)
                    {
                        float m = mask[z, x];
                        if (m <= 0.001f) continue;

                        float sum = 0f;
                        for (int l = 0; l < lc; l++)
                        {
                            float target = (l == layerIdx) ? 1f : 0f;
                            float v = Mathf.Lerp(alpha[z, x, l], target, m);
                            alpha[z, x, l] = v;
                            sum += v;
                        }
                        if (sum > 0.0001f)
                        {
                            for (int l = 0; l < lc; l++)
                                alpha[z, x, l] /= sum;
                        }
                    }
                }

                RoadPaint.Remember(data, layerIdx, mask);
                data.SetAlphamaps(0, 0, alpha);
            }

            int removedTrees = 0;
            if (clearTrees && data.treeInstanceCount > 0)
            {
                float clearR = roadHalfWidth + treeClearMargin;
                float clearRSq = clearR * clearR;
                TreeInstance[] existing = data.treeInstances;
                var kept = new List<TreeInstance>(existing.Length);

                for (int i = 0; i < existing.Length; i++)
                {
                    float wx = tPos.x + existing[i].position.x * tSize.x;
                    float wz = tPos.z + existing[i].position.z * tSize.z;
                    bool blocked = false;

                    for (int s = 0; s < _sampledPoints.Count - 1; s++)
                    {
                        Vector3 a = _sampledPoints[s];
                        Vector3 b = _sampledPoints[s + 1];
                        float segT = ClosestPointT(a, b, wx, wz);
                        Vector3 c = Vector3.Lerp(a, b, segT);
                        float dx = wx - c.x;
                        float dz = wz - c.z;
                        if (dx * dx + dz * dz < clearRSq)
                        {
                            blocked = true;
                            break;
                        }
                    }

                    if (blocked) removedTrees++;
                    else kept.Add(existing[i]);
                }

                if (removedTrees > 0)
                    data.SetTreeInstances(kept.ToArray(), true);
            }

            if (clearGrassDetails && data.detailPrototypes != null && data.detailPrototypes.Length > 0)
            {
                int dw = data.detailWidth;
                int dh = data.detailHeight;
                for (int d = 0; d < data.detailPrototypes.Length; d++)
                {
                    int[,] layer = data.GetDetailLayer(0, 0, dw, dh, d);
                    for (int s = 0; s < _sampledPoints.Count - 1; s++)
                    {
                        Vector3 a = _sampledPoints[s];
                        Vector3 b = _sampledPoints[s + 1];
                        int x0 = Mathf.Clamp(Mathf.FloorToInt(((Mathf.Min(a.x, b.x) - roadHalfWidth - tPos.x) / tSize.x) * (dw - 1)), 0, dw - 1);
                        int x1 = Mathf.Clamp(Mathf.CeilToInt(((Mathf.Max(a.x, b.x) + roadHalfWidth - tPos.x) / tSize.x) * (dw - 1)), 0, dw - 1);
                        int z0 = Mathf.Clamp(Mathf.FloorToInt(((Mathf.Min(a.z, b.z) - roadHalfWidth - tPos.z) / tSize.z) * (dh - 1)), 0, dh - 1);
                        int z1 = Mathf.Clamp(Mathf.CeilToInt(((Mathf.Max(a.z, b.z) + roadHalfWidth - tPos.z) / tSize.z) * (dh - 1)), 0, dh - 1);

                        for (int z = z0; z <= z1; z++)
                        {
                            float wz = tPos.z + (z / (float)Mathf.Max(1, dh - 1)) * tSize.z;
                            for (int x = x0; x <= x1; x++)
                            {
                                float wx = tPos.x + (x / (float)Mathf.Max(1, dw - 1)) * tSize.x;
                                float segT = ClosestPointT(a, b, wx, wz);
                                Vector3 c = Vector3.Lerp(a, b, segT);
                                float dx = wx - c.x;
                                float dz = wz - c.z;
                                if (dx * dx + dz * dz < roadHalfWidth * roadHalfWidth)
                                    layer[z, x] = 0;
                            }
                        }
                    }
                    data.SetDetailLayer(0, 0, d, layer);
                }
            }

            terrain.Flush();
            EditorUtility.SetDirty(data);
            status = $"Carved path ({waypoints.Count} waypoints), cleared {removedTrees} trees. Use Ctrl+Z to undo.";
        }

        private static float ClosestPointT(Vector3 a, Vector3 b, float px, float pz)
        {
            float abx = b.x - a.x;
            float abz = b.z - a.z;
            float lenSq = abx * abx + abz * abz;
            if (lenSq < 0.0001f) return 0f;
            return Mathf.Clamp01(((px - a.x) * abx + (pz - a.z) * abz) / lenSq);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
