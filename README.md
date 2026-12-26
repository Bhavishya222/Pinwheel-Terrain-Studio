<p align="center">
  <img src="docs/banner.svg" alt="Pinwheel Terrain Studio Banner" width="100%" />
</p>

<h1 align="center">Pinwheel Terrain Studio</h1>

<p align="center">
  <strong>All-in-one Procedural Terrain Stamp, Cliff Naturalizer, Auto-Texturer, Switchback Path Carver, Tree Placer & Hydraulic/Thermal Erosion Studio for Unity 6 (URP).</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6000.3%2B-black?style=for-the-badge&logo=unity" alt="Unity 6" />
  <img src="https://img.shields.io/badge/Pipeline-URP-0ea5e9?style=for-the-badge" alt="URP" />
  <img src="https://img.shields.io/badge/Runtime%20Overhead-Zero%20(Editor--Only)-22c55e?style=for-the-badge" alt="Editor-Only" />
  <img src="https://img.shields.io/badge/License-MIT-eab308?style=for-the-badge" alt="MIT License" />
</p>

---

## ✨ Overview

**Pinwheel Terrain Studio** turns Unity's built-in Terrain into a fast, stamp-driven world-building studio — with **zero runtime scripts**, **zero external dependencies**, and full **`Ctrl+Z` Undo** on every operation.

<p align="center">
  <img src="docs/studio_ui.svg" alt="Pinwheel Terrain Studio UI and 3D Stamp Preview" width="100%" />
</p>

### What's Included (5 Unified Tabs)
| Tab | What It Does |
| :--- | :--- |
| **1. Stamps & Naturalize** | **18 procedural stamps** across 5 categories, **7 blend modes**, **live 3D color-coded wireframe ghost preview**, **Cursor-Armed Click-to-Stamp Brush**, floating Scene View HUD, and elevated flat-top cliff naturalization. |
| **2. Auto-Texture** | 1-click URP 4-layer Highland terrain setup + procedural slope, height, curvature & FBM biome splatmap painting. |
| **3. Paths & Flow** | Scene-View Walkable Slope Overlay, Shift+Click dirt road carver, **A\* Auto-Generate Zig-Zag Switchbacks**, and Flat Buildable Terrace Stamper. |
| **4. Trees** | Mass forest placement with biome presets, Replace/Add/Clear modes, slope/height/FBM clearings, splatmap awareness, and castle keep-out rings. |
| **5. Erosion** | 7 geological erosion profiles (including *Pit Valley Crag*), circular hydraulic droplet brush, thermal scree slumping, and localized region/castle protection. |

### Header Quick-Actions Bar
- **`Raise Base +15m`** — Raises the entire terrain heightmap cleanly (with Undo) so you can carve deep rivers, lakes, and pits even on a fresh flat `y = 0` terrain.
- **`Save Snapshot` / `Restore Snapshot`** — Instant 1-click heightmap + splatmap backup while experimenting.
- **`Flush`** — Forces immediate heightmap & LOD synchronization.

---

## 🗺️ 18 Procedural Stamp Profiles

| Category | Profiles | Best For |
| :--- | :--- | :--- |
| **Mountains & Castles** | `Castle Crag Plateau`, `Highland Granite Peak`, `Serrated Ridge Wall`, `Stepped Limestone Cliff`, `Rocky Outcrop & Scree` | Flat-topped buildable castle crags, jagged peaks, natural map borders, stratified cliffs |
| **Valleys & Pits** | `Sunken Pit / Crater`, `Jagged Ravine / Gorge`, `Mountain Pass / Saddle` | Pit arenas, chasms, traversable mountain passes |
| **Water & Rivers** | `Meandering Highland River`, `Rocky Mountain Stream`, `Highland Tarn / Pond`, `Waterfall Cliff & Pool` | S-curve riverbeds, rocky mountain brooks, alpine lakes, plunge pools |
| **Plains & Hills** | `Rolling Highland Meadow`, `Forest Glade & Hollows`, `Moorland Ridges & Swales`, `Terraced Hillside` | Natural walkable valleys, forest floors, wind-swept moors, stepped hillsides |
| **Naturalize Existing** | `Naturalize Steep Cliff`, `Smooth & Erode Blend` | Breaking up smooth/cylindrical mountains with buttresses & talus **while keeping the flat castle top untouched** |

### Live 3D Ghost Preview Color Key
- **🟡 Gold / Emerald** — Raising terrain (`+Δ height`)
- **🔵 Cyan / Blue** — Carving terrain (`-Δ height` — rivers, pits, ponds, gorges)
- **⚪ Bright White / Ivory** — Flat buildable platform top (`slope < 8°`) so you can immediately see where a castle or village fits

### 7 Blend Modes
`MaxRaise` • `MinCarve` • `Add` • `Subtract` • `BlendLerp` • `MixHeight` • `Naturalize`

---

## 📦 Installation

### Option A — UnityPackage (Recommended)
1. Download the latest **`PinwheelTerrainStudio.unitypackage`** from [Releases](../../releases).
2. In Unity, go to **`Assets → Import Package → Custom Package...`** and select the file.
3. Open the studio via **`Tools → Pinwheel Studios → Pinwheel Terrain Studio`**.

### Option B — Manual Copy
Copy the `Assets/PinwheelStudios/TerrainStudio/` folder directly into your Unity project's `Assets/` directory. All scripts live inside an `Editor/` folder so nothing is ever compiled into your game builds.

---

## 🚀 Step-by-Step Tutorial

### 1. Prepare a Fresh Terrain
1. Create a Unity Terrain (`GameObject → 3D Object → Terrain`).
2. Open **`Tools → Pinwheel Studios → Pinwheel Terrain Studio`**.
3. If your terrain is completely flat at `y = 0`, click **`Raise Base +15m`** in the Quick-Actions Bar so rivers, lakes, and pits have room to carve downward.
4. Click **`Save Snapshot`** before big experiments so you can revert anytime.

### 2. Stamp a Buildable Castle Crag
1. In **`Stamps & Naturalize`**, click the **`Mountains`** category pill and pick **`Castle Crag Plateau`**.
2. Toggle **`Cursor Stamp Brush`** ON and glide your mouse over the terrain — watch the **3D wireframe ghost** show the **white flat castle top** and **gold rocky buttresses**.
3. Use **`Shift + Scroll`** to size the radius and **`Ctrl + Scroll`** to dial in the cliff height, then **Left-Click** to stamp.

### 3. Naturalize an Existing Smooth Mountain (Keep the Flat Top)
1. Switch to the **`Naturalize`** category pill and select **`Naturalize Steep Cliff`**.
2. Center the cyan ring over your mountain (make sure the ring extends `15–30m` past the base onto the valley floor so buttresses and talus scree can spread naturally).
3. Keep **`Auto-Protect Flat Tops`** enabled — it locks *only* the elevated flat plateau while unlocking the valley floor.
4. Click **`Stamp Naturalize Steep Cliff Now`**. Hit **`Ctrl+Z`** anytime to tweak `Buttress & Talus Expansion` or `Horizontal Cliff Warp (m)`.

### 4. Carve a Meandering River
1. Click the **`Water & Rivers`** pill and select **`Meandering Highland River`** (or **`Rocky Mountain Stream`**).
2. In **Precision Gizmo Mode**, drag the blue **`Flow Dir`** sphere handle in the Scene View to aim the river — the cyan centerline & flow chevrons (`>`) match the carved riverbed 1:1.
3. Click **`Stamp Meandering Highland River Now`** — it carves a smooth, continuous U-channel and auto-paints pebbles/mud on the riverbed and rock on steep cut-banks.

### 5. Finish the Map in 3 Clicks
- **Auto-Texture Tab:** Click **`1-Click Setup Highland Layers + Auto-Texture`** to paint cliffs, grass, heather, and damp crevices automatically.
- **Paths & Flow Tab:** Toggle the **Walkable Slope Overlay**, place a Start & End point, and click **`Auto-Generate Zig-Zag Switchbacks`** to carve a walkable path up your steep mountain.
- **Trees Tab:** Pick a forest preset and click **`Place Trees`** (automatically avoids steep rock cliffs and keeps your castle clear).
- **Erosion Tab:** Run a light **`Pit Valley Crag`** or **`Highland Polish`** pass to tie everything together.

---

## ⌨️ Scene View Hotkeys (Cursor Stamp Brush)

| Shortcut | Action |
| :--- | :--- |
| **`Left-Click`** | Stamp active profile at cursor |
| **`Ctrl + Scroll`** | Adjust Stamp Height / Depth |
| **`Shift + Scroll`** | Adjust Selection Radius |
| **`Q` / `E`** | Rotate directional stamp (`±15°`) |
| **`R`** | Randomize Variation Seed |
| **`Esc`** | Exit Cursor Stamp Brush mode |
| **`Ctrl + Z`** | Full Undo (Heightmap + Textures) |

---

## 📄 License

Released under the **MIT License** — free to use in personal and commercial Unity projects. Built by **Pinwheel Studios**.

### Grass & Flowers Tab (New in v1.1.0)
Natural botanical grass & wildflower scattering powered by Unity 6 `TerrainData.SetDetailLayer` and `DetailPrototype`:
- **1-Click Biome Presets:** *Lush Meadow*, *Highland Moor*, and *Forest Understory*.
- **Ecological Roles:** Auto-detects *Turf Grass*, *Tall Grass* (boosted in concave moisture hollows), *Wildflower Cluster* (domain-warped meadow colonies), and *Shade Understory* (prefers tree canopy shade).
- **Smart Exclusion Rules:** Smoothly fades off dirt roads/paths/rock/cliffs via splatmap filtering, slope & altitude falloff, and hard trunk keep-out rings.
- **Unity 6 URP Ready:** Supports `CoverageMode` & `InstanceCountMode`, quick-add mesh prefabs (`useInstancing = true`) or billboards, 1-click **Optimize Prototypes (URP)**, unique per-layer `noiseSeed`, `alignToGround`, `positionJitter`, `holeEdgePadding`, and full Undo support.

### Keeping roads when repainting terrain

In Paths & Flow, choose a saved Terrain Layer, place waypoints and inspect the centreline. Red sections exceed the target angle after grade smoothing. Move points or lengthen switchbacks before carving. The target is a guide, not a hard limit.

New painted strokes on a saved TerrainData asset store an 8-bit mask per road layer inside the asset. Leave **Preserve road strokes** enabled in Auto Texture to reapply them over the new biome, including feathered edges. Highland setup keeps protected layers even when this adds an extra terrain pass.

For older roads, select **Existing road layer** and click **Capture existing road layer** once before repainting. Use this only on a dedicated road layer. It captures all uses of that texture, including unrelated paint. Older roads sharing a biome layer must be retraced for isolated protection. To remove protected roads permanently, clear saved masks before repainting. Clearing masks leaves current paint in place.
