# Voxel Destruction Game — Development Plan

## Project Summary

A single-player Unity game with Half-Life 1 / PS1 aesthetic, featuring a fully destructible voxel world where the player can explore, build, and destroy. The world has persistent edits, structural integrity simulation, and physical consequences (collapses, rubble, route changes).

**Engine**: Unity (2022.3 LTS or newer)  
**Multiplayer**: None  
**Target voxel density**: ~20cm per voxel (PS1 / HL1 fidelity)  
**Chunk size**: 16³ voxels (3.2m per chunk side)  
**Coordinate system**: Y-up, 1 Unity unit = 1 voxel = 0.2m

---

## Part 1 — Test Scene: Suburban House on a Road

This scene is the sole development target until all systems are online. Every phase ends with a testable result in this scene. Do not build a second level until this one works end to end.

### Scene Layout (top-down, voxel grid coordinates)

The playable area is 80×40×32 voxels (16m × 8m × 6.4m real-world), fitting inside a 5×3×2 chunk volume.

```
+--------+--------+--------+--------+--------+
|        |        |        |        |        |
| YARD   | HOUSE  | HOUSE  | HOUSE  | YARD   |
| (grass)| (left) | (center)| (right)| (grass)|
|        |        |        |        |        |
+--------+--------+--------+--------+--------+
|        |        |        |        |        |
| SIDE-  | FRONT  | FRONT  | FRONT  | SIDE-  |
| WALK   | WALK   | PATH   | WALK   | WALK   |
|        |        |        |        |        |
+--------+--------+--------+--------+--------+
|        |        |        |        |        |
| ROAD   | ROAD   | ROAD   | ROAD   | ROAD   |
|        |        |        |        |        |
+--------+--------+--------+--------+--------+

X →  (chunks 0-4)
Z ↑  (chunks 0-2)
Y is vertical (chunks 0-1, ground level is Y=0 of chunk row 0)
```

Total chunks: 5 wide × 3 deep × 2 tall = 30 chunks.

### House Structure (voxel-level description)

The house occupies the three center-top chunks. All coordinates below are local to the house origin at chunk (1,0,1).

**Foundation** (Y 0–1): Concrete. 2 voxels thick slab under entire house footprint (48×1×16 voxels). Anchored — always acts as structural support.

**Exterior walls** (Y 2–18): Brick outer layer (1 voxel thick), wood frame inner layer (1 voxel thick), with air gap between on thicker walls. Total wall thickness: 2–3 voxels. Walls rise 16 voxels (3.2m floor-to-ceiling equivalent).

**Interior walls** (Y 2–18): Wood frame, 1 voxel thick. These define:
- Living room (left third, ~14×14 interior)
- Kitchen (right-rear, ~10×10 interior)
- Hallway (center strip, 3 voxels wide)
- Small bathroom (right-front, ~6×6 interior)

**Floor** (Y 1–2, second story at Y 18–19): Wood plank. 1–2 voxels thick. The second floor is a partial attic/upper room spanning the center chunk only.

**Roof** (Y 18–24): Wood truss frame with shingle surface. Pitched: voxels step inward by 1 every 2 voxels of height, forming a triangular cross-section. Ridge runs along X axis.

**Door openings**: 2 voxels wide × 8 voxels tall gaps in walls, no door entity needed yet.

**Window openings**: 4 voxels wide × 4 voxels tall gaps, positioned at Y 6–10 on exterior walls. At least one per room.

**Chimney**: Brick column, 2×2 voxels, rises from Y 2 to Y 28 (above roofline). Attached to right side of house.

**Front porch**: Concrete slab (Y 1–2) extending 4 voxels out from front wall, supported by two wood pillar columns (1×1×16 voxels) with a wood beam across the top.

### Road and Surroundings

**Road surface** (bottom chunk row, Y 1–2): Asphalt, 2 voxels thick, spanning full width.

**Road base** (Y 0–1): Gravel/aggregate under asphalt.

**Sidewalk** (middle chunk row edges, Y 1–2): Concrete, 2 voxels thick, 4 voxels wide strips.

**Yard** (side chunks, Y 0–1): Dirt base with 1-voxel grass top layer.

**Mailbox**: Metal post (1×1×6 voxels) with metal box (2×2×2) on top, front-left yard. Not anchored — should topple when base is destroyed.

**Fence**: Wood posts (1×1×5 voxels) every 4 voxels along yard boundaries, with wood rail voxels connecting them at Y 3 and Y 5. Not anchored to ground with high strength — can be knocked over.

### Anchor Definitions for This Scene

These voxels are structurally immovable (infinite bond strength to ground):
- All voxels at Y=0 (bedrock/ground plane)
- Foundation concrete slab (Y 0–1 under house)
- Road base layer (Y 0–1)

Everything else derives structural support by connectivity to anchors through the bond strength graph.

### Playtest Objectives

When all phases are complete, the following must work in this scene:

1. **Carve a hole in the exterior wall** → interior is accessible, wall edges look correct, no floating voxels remain unless structurally supported.
2. **Destroy the porch pillars** → porch roof beam detaches and falls, becomes a dynamic cluster, settles as rubble.
3. **Destroy the base of the chimney** → upper chimney detaches and falls (as one or few clusters depending on brittleness), impacts roof, potentially punches through if roof is weak enough.
4. **Remove a section of interior wall** → ceiling/second floor above remains if other walls still support it. Remove too much → ceiling section collapses.
5. **Dig a trench across the road** → asphalt and gravel removed, player can walk down into it, edges are clean.
6. **Knock over the mailbox** → metal post detaches at base, tips over as rigid body, settles.
7. **Destroy fence sections** → individual spans between posts detach and fall independently.
8. **Place voxels to build a ramp** from road up to the roof → player can walk up it, it bears load.
9. **Collapsed rubble freezes into world** → after settling, rubble clusters bake back into the voxel grid and become static, buildable, carvable terrain.

---

## Part 2 — Material Palette

Eight material types for the test scene. Each has gameplay-relevant physical properties.

| ID | Name     | Density | Bond Strength | Brittleness | Friction | Restitution | Color (RGB approx) |
|----|----------|---------|---------------|-------------|----------|-------------|---------------------|
| 0  | Air      | —       | —             | —           | —        | —           | —                   |
| 1  | Dirt     | 1.2     | 0.2           | 0.8         | 0.7      | 0.1         | (120, 85, 50)       |
| 2  | Grass    | 1.0     | 0.15          | 0.9         | 0.6      | 0.1         | (60, 130, 40)       |
| 3  | Concrete | 2.4     | 0.8           | 0.7         | 0.6      | 0.2         | (160, 160, 155)     |
| 4  | Brick    | 2.0     | 0.6           | 0.8         | 0.65     | 0.15        | (160, 70, 50)       |
| 5  | Wood     | 0.6     | 0.5           | 0.3         | 0.5      | 0.2         | (140, 100, 55)      |
| 6  | Metal    | 7.8     | 0.95          | 0.1         | 0.4      | 0.3         | (180, 185, 190)     |
| 7  | Asphalt  | 2.3     | 0.4           | 0.6         | 0.8      | 0.1         | (50, 50, 55)        |
| 8  | Gravel   | 1.5     | 0.1           | 1.0         | 0.7      | 0.05        | (140, 135, 125)     |
| 9  | Shingle  | 1.1     | 0.3           | 0.5         | 0.7      | 0.1         | (80, 60, 50)        |

**Property definitions**:
- **Density**: multiplier for mass calculation (mass = density × voxel count).
- **Bond strength** (0–1): force threshold to sever connection between two adjacent voxels of this type. Cross-material bonds use the minimum of the two materials.
- **Brittleness** (0–1): controls fracture behavior. High brittleness = shatters into more, smaller clusters. Low = detaches as large slabs.
- **Friction / Restitution**: applied to colliders on dynamic clusters of this material.

---

## Part 3 — Architecture

### 3.1 Core Data Structures

```
ChunkCoord: int3 (x, y, z)

ChunkData:
    voxels: NativeArray<byte>  // length = 18³ = 5832 (16³ + 1-voxel padding border)
    // Index convention: padded[x+1, y+1, z+1] where x,y,z in [0,15]
    // Border voxels are copied from neighbor chunks before meshing
    isDirtyMesh: bool
    isDirtyCollider: bool
    isDirtyStructure: bool

VoxelWorld:
    chunks: Dictionary<ChunkCoord, ChunkData>
    materialTable: MaterialProperties[10]  // indexed by material ID

MaterialProperties:
    density: float
    bondStrength: float
    brittleness: float
    friction: float
    restitution: float
    color: Color32

ClusterBody:
    voxelData: NativeArray<byte>  // sparse, local coords
    localOrigin: int3            // where this cluster was in the world grid
    gameObject: GameObject       // with Rigidbody + compound BoxColliders
    age: float                   // seconds since spawn
    isSleeping: bool
```

### 3.2 System Overview

```
┌─────────────────────────────────────────────────────┐
│                    MAIN THREAD                       │
│                                                      │
│  Input → EditSystem → DirtyFlags                     │
│                         │                            │
│            ┌────────────┼────────────┐               │
│            ▼            ▼            ▼               │
│     ┌──────────┐ ┌───────────┐ ┌──────────────┐     │
│     │ MeshJob  │ │ColliderJob│ │StructureJob  │     │
│     │ (Burst)  │ │ (Burst)   │ │  (Burst)     │     │
│     └────┬─────┘ └─────┬─────┘ └──────┬───────┘     │
│          ▼             ▼              ▼              │
│     ApplyMesh    ApplyCollider   SpawnClusters       │
│                                      │               │
│                              ClusterManager          │
│                        (budget, sleep, freeze)       │
└─────────────────────────────────────────────────────┘
```

All heavy computation runs in Jobs with Burst compilation. Main thread only applies results (Mesh upload, Collider creation, GameObject instantiation).

### 3.3 Key Algorithms

#### Greedy Meshing (per chunk)

Input: PaddedChunkData (18³ for a 16³ chunk)
Output: NativeList<Vertex>, NativeList<int> (triangle indices)

For each of 6 face directions:
1. Iterate slices perpendicular to that direction.
2. For each slice, build a 2D mask: cell is "face visible" if voxel is solid and neighbor in face direction is air.
3. Greedy merge the mask into maximal rectangles.
4. Emit one quad per rectangle (4 vertices, 2 triangles).

Vertex format: position (float3), normal (float3), color (Color32 from material). No UVs needed for PS1 aesthetic unless you add textures later.

#### Structural Connectivity (per dirty region)

This runs asynchronously, 1–2 frames after an edit.

```
Input:
    affectedChunks: list of ChunkCoord that were edited or neighbor edited
    anchorMask: which voxels are anchors (Y=0, foundation, etc.)

Algorithm:
    1. Collect all solid voxels in affected region into a flat array with local indices.
    2. Build adjacency: each voxel connects to its 6 face-neighbors if both are solid.
    3. Run Union-Find:
        a. Initialize each voxel as its own set.
        b. For each adjacent pair, union them (weighted by bond strength — 
           skip union if a random check vs bond strength fails, simulating 
           weak joints. This is ONLY done for damaged/edited voxels, not 
           the full region).
        c. Actually: for normal structural checks, union ALL adjacent pairs.
           Bond strength only matters during the fracture pass (see below).
    4. Identify anchor roots: for each set, check if any member is an anchor.
    5. Any set with no anchor member is DETACHED → output as a cluster candidate.
    6. For each detached set, collect its voxel positions and material IDs.

Output: List<DetachedComponent> each containing voxel data and world position.
```

#### Fracture Pass (on detached components)

When a component detaches, optionally split it further based on material brittleness.

```
Input: DetachedComponent (voxel positions + materials)

Algorithm:
    1. Compute average brittleness of the component.
    2. Determine split count: lerp(1, 6, avgBrittleness). Round to int.
       If split count <= 1, no fracture — emit as single cluster.
    3. Generate N random planes through the component's bounding box center,
       with random normals. N = split count - 1.
    4. Assign each voxel to a partition based on which side of each plane it falls.
    5. Run connectivity within each partition — if a partition is itself
       disconnected, split further.
    6. Emit each final connected piece as a separate cluster.
```

#### Cluster Freeze-to-World

When a cluster has been sleeping for >2 seconds:

```
1. Read the cluster's current world transform (position + rotation).
2. For each voxel in the cluster's local data:
    a. Transform local voxel coord to world space using the rigidbody transform.
    b. Round to nearest world voxel coord.
    c. If that world voxel is Air, write the cluster's material there.
       If occupied, skip (don't overwrite existing world geometry).
3. Mark all affected chunks as dirty (mesh + collider).
4. Destroy the cluster GameObject.
```

---

## Part 4 — Phase-by-Phase Build Plan

Each phase has explicit **entry criteria**, **tasks**, **acceptance tests**, and **files to create/modify**. A coding agent should execute phases sequentially, completing all acceptance tests before moving on.

---

### Phase 1: Voxel Storage and Meshing

**Goal**: Render the test scene as a static voxel world with correct greedy meshing and no visual seams.

**Entry criteria**: Fresh Unity project, Unity 2022.3+, Burst and Collections packages installed.

**Tasks**:

1. **Create `MaterialProperties` scriptable object or static table.**
   - Define the 10-entry material table from Part 2.
   - Store as a static array accessible by material ID.

2. **Create `ChunkData` struct.**
   - `NativeArray<byte>` of length 18³ (padded).
   - Accessor methods: `GetVoxel(int x, int y, int z)` and `SetVoxel(int x, int y, int z, byte materialId)` that handle the +1 padding offset.
   - Method: `CopyBorderFrom(ChunkData neighbor, Direction dir)` — copies the 1-voxel-thick face from the neighbor into this chunk's padding.

3. **Create `VoxelWorld` MonoBehaviour.**
   - `Dictionary<Vector3Int, ChunkData>` for storage.
   - Method: `Initialize()` — allocates all 30 chunks for the test scene.
   - Method: `PopulateTestScene()` — fills voxels according to the scene layout in Part 1. Write this as explicit code, not a loading system. Loop through voxel coordinates and assign materials based on the spatial rules (road at Z row 0, sidewalk at Z row 1, house structure at Z row 2, etc.). Refer to the exact voxel-level house description.
   - Method: `SetVoxel(int worldX, int worldY, int worldZ, byte mat)` — computes chunk coord and local coord, sets the voxel, marks chunk dirty.
   - Method: `GetVoxel(int worldX, int worldY, int worldZ) → byte`.
   - Method: `UpdateDirtyBorders()` — for each dirty chunk, re-copy border data from neighbors.

4. **Create `GreedyMeshJob` as an IJob (Burst-compiled).**
   - Input: `NativeArray<byte>` paddedVoxels (18³), `NativeArray<Color32>` materialColors (10 entries).
   - Output: `NativeList<Vector3>` vertices, `NativeList<int>` triangles, `NativeList<Color32>` colors.
   - Implement the 6-direction greedy merge algorithm described in Part 3.
   - Each quad's 4 vertices get the material's color.

5. **Create `ChunkRenderer` MonoBehaviour.**
   - Attached to a GameObject per chunk.
   - Holds a `MeshFilter` and `MeshRenderer`.
   - Method: `Rebuild(ChunkData data, NativeArray<Color32> materialColors)` — schedules `GreedyMeshJob`, completes it (synchronous is fine for Phase 1), uploads resulting mesh.
   - Material: a single unlit vertex-color shader. Use Unity's built-in `Unlit/VertexColor` or write a minimal one. This gives the PS1 look.

6. **Create `WorldRenderer` system.**
   - On `Start()`, call `VoxelWorld.Initialize()`, `PopulateTestScene()`, then create a `ChunkRenderer` for each chunk.
   - Each frame, check dirty flags, rebuild only dirty chunks (after border update).

**Acceptance tests** (manual, in Play Mode):

- [ ] The scene displays a recognizable house with brick walls, wood interior walls, a pitched roof, chimney, porch with pillars, windows, and doors.
- [ ] The road, sidewalk, yard, mailbox post, and fence are visible.
- [ ] No seams or holes at chunk boundaries. Walk the camera around every chunk edge and verify faces stitch correctly.
- [ ] Material colors are visually distinct and match the table.
- [ ] Frame rate is stable above 60fps with all 30 chunks rendered.

---

### Phase 2: Static Collision and Player Movement

**Goal**: Player can walk around and through the scene. World has solid collision.

**Tasks**:

1. **Generate MeshColliders per chunk.**
   - After mesh rebuild, assign the same mesh to a `MeshCollider` component on the chunk GameObject.
   - Mark collider as non-convex (required for concave static geometry).
   - Only regenerate collider when `isDirtyCollider` is true.

2. **Create a basic first-person player controller.**
   - Capsule collider + Rigidbody (kinematic=false, freeze rotation).
   - WASD movement, mouse look, jump.
   - No weapons or tools yet — just movement.
   - Spawn point: on the road in front of the house.

3. **Verify collision everywhere.**
   - Player stands on road, sidewalk, yard, interior floors, porch, second floor, roof.
   - Player cannot walk through walls, falls off edges correctly.

**Acceptance tests**:

- [ ] Player can walk from the road, up the porch, through the front door, through all rooms.
- [ ] Player can reach the second floor (place a temporary ramp or staircase in voxels during `PopulateTestScene`).
- [ ] Player cannot clip through any surface.
- [ ] Player can walk along the entire road and fence line.

---

### Phase 3: Edit Operations

**Goal**: Player can destroy and place voxels in real time with proper remeshing and collision updates.

**Tasks**:

1. **Create `EditTool` system.**
   - Raycast from camera center to find the voxel the player is looking at.
   - Voxel identification from raycast: take `hit.point - hit.normal * 0.01f`, convert to voxel coord. This gives the solid voxel that was hit.
   - For placement: take `hit.point + hit.normal * 0.01f`, convert to voxel coord. This gives the air voxel adjacent to the surface.
   - Left click: destroy mode (set voxel to Air). Support sphere brush with configurable radius (default 2 voxels).
   - Right click: place mode (set voxel to selected material). Single voxel placement.

2. **Edit preview.**
   - Render a wireframe sphere (destroy) or ghost cube (place) at the target location.
   - Use `GL.Lines` or a transparent unlit material on a preview mesh.

3. **Edit batching and rate limiting.**
   - Edits are queued and applied at most once every 3 frames (at 60fps this is 50ms intervals).
   - Each edit application: modify voxels → mark affected chunks dirty (the edited chunk + any neighbor chunk within 1 voxel of the edit) → trigger border update → schedule mesh and collider rebuild jobs.

4. **Async mesh rebuilds.**
   - Schedule `GreedyMeshJob` for all dirty chunks as parallel jobs.
   - Complete and apply on the following frame.
   - This means edits have a 1-frame visual delay, which is imperceptible.

5. **Material selector.**
   - Number keys 1–9 select placement material.
   - Display current material name in a basic UI text element.

**Acceptance tests**:

- [ ] Carve a hole in the house exterior wall — hole appears within 1 frame, edges are clean, interior is visible.
- [ ] Carve at a chunk boundary — no seams or missing faces appear.
- [ ] Place a column of voxels from ground to roof — column is solid, player can collide with it.
- [ ] Rapid clicking does not cause frame drops below 30fps.
- [ ] Destroy the entire front wall of the house — mesh and collider update correctly, player can walk through.

---

### Phase 4: Save/Load and Scene Reset

**Goal**: Persistent edits that survive play session restart, plus ability to reset to original scene.

**Tasks**:

1. **Create `ChunkSerializer`.**
   - For each chunk, compute delta from original template: store only voxels where `current[i] != original[i]`.
   - Format: list of `(index, newMaterialId)` pairs, then RLE-compressed.
   - Save all chunk deltas to a single binary file.

2. **Store original template.**
   - After `PopulateTestScene()`, deep-copy all chunk data into a `Dictionary<Vector3Int, byte[]> originalData`.
   - This is the reference for delta computation and scene reset.

3. **Save trigger**: press F5 to save, F9 to load, F12 to reset to original.

4. **Load**: read delta file, apply deltas to original template copies, mark all chunks dirty.

5. **Reset**: copy original template back into active chunk data, mark all dirty.

**Acceptance tests**:

- [ ] Destroy several walls, save, exit play mode, enter play mode, load — damage is preserved.
- [ ] Reset restores the scene perfectly to its original state.
- [ ] Save file for a heavily damaged scene is under 500KB.

---

### Phase 5: Structural Integrity

**Goal**: Disconnected geometry detects and flags itself. No dynamic simulation yet — just detection and visualization.

**Tasks**:

1. **Define anchor voxels.**
   - Any voxel at Y=0 is an anchor.
   - Foundation slab (Y 0–1, concrete under house) is anchor.
   - Road base (Y 0–1) is anchor.
   - Store anchor status as a bitmask or separate `NativeArray<bool>` per chunk, computed once on scene load.

2. **Create `StructuralIntegrityJob` (Burst-compiled IJob).**
   - Input: all solid voxel positions and material IDs in the affected region (collect from dirty chunks + their neighbors up to 2 chunks away). Flatten into `NativeArray<int3>` positions and `NativeArray<byte>` materials.
   - Input: anchor mask for the region.
   - Algorithm: Union-Find as described in Part 3.3.
     - Initialize parent array, size array.
     - For each voxel, check 6 neighbors. If both solid and adjacent, union them.
     - After all unions, find root for each voxel. Group by root.
     - For each group, check if any member is an anchor.
     - Output groups that have no anchor as `DetachedComponent` structs.
   - Output: `NativeList<int>` detachedVoxelIndices, `NativeList<int2>` componentRanges (start, count pairs into the index list).

3. **Create `StructureCheckScheduler` MonoBehaviour.**
   - When any chunk's `isDirtyStructure` flag is set, wait 1 frame, then collect the region and schedule the job.
   - On job completion (polled via `JobHandle.IsCompleted`), read results.
   - For now: tint detached voxels red in the mesh (add a "detached" flag to chunk data, modify greedy mesh job to use red color for flagged voxels).

4. **Async pipeline.**
   - Structure checks must not block the main thread.
   - Schedule the job, poll for completion each frame, apply results when done.
   - If a new edit occurs while a structure check is in flight, cancel (or let it finish and immediately schedule another).

**Acceptance tests**:

- [ ] Destroy the base of the chimney — upper chimney voxels turn red (flagged detached).
- [ ] Destroy both porch pillars — porch roof beam turns red.
- [ ] Destroy a section of interior wall — ceiling remains white (still connected to other supports). Destroy ALL interior walls and exterior walls on one side — ceiling section turns red.
- [ ] Destroy the base of a fence post — the fence span connected only to that post turns red.
- [ ] Digging a hole in the road does NOT flag the road surface as detached (it's anchored at Y=0).
- [ ] Structure check completes within 2 frames for a typical single-wall edit.

---

### Phase 6: Dynamic Clusters

**Goal**: Detached geometry spawns as physics objects that fall, collide, and settle.

**Tasks**:

1. **Create `ClusterSpawner`.**
   - When `StructureCheckScheduler` identifies detached components, for each one:
     a. Copy the detached voxels into a new `NativeArray<byte>` with local coordinates.
     b. Remove those voxels from the world grid (set to Air).
     c. Mark affected world chunks dirty for mesh/collider rebuild.
     d. Call `ClusterFactory.Create()`.

2. **Create `ClusterFactory`.**
   - Input: voxel data (positions + materials), world origin offset.
   - Creates a new GameObject at the correct world position.
   - Generates a render mesh using the same greedy meshing job (reuse `GreedyMeshJob` — the input is just a smaller padded voxel array).
   - Generates compound BoxColliders:
     a. Run a 3D greedy box merge on occupied voxels: iterate through the voxel volume, find maximal rectangular prisms of contiguous solid voxels, emit one BoxCollider per prism.
     b. Add all BoxColliders as children of the cluster GameObject or directly on it.
   - Adds a Rigidbody:
     a. Mass = sum of (density × voxelCount) for each material in the cluster.
     b. Compute center of mass from weighted average of voxel positions × density.
     c. Set `rb.centerOfMass` explicitly.
     d. Drag = 0.1, angular drag = 0.5 (prevents infinite spinning).
   - Sets collider physics materials per material type (friction, restitution from table).

3. **Run fracture pass before spawning (if applicable).**
   - If the detached component exceeds 100 voxels, run the fracture pass from Part 3.3.
   - Each sub-piece becomes a separate cluster.
   - Components under 100 voxels spawn as a single cluster.
   - Components under 4 voxels are discarded (spawn a small particle effect instead).

4. **Create `ClusterManager` MonoBehaviour.**
   - Maintains a list of all active cluster GameObjects.
   - Each frame:
     a. Check budget: if active clusters > 200, destroy the oldest clusters that are sleeping.
     b. Check sleep: if a cluster's Rigidbody has been sleeping for > 2 seconds, call freeze-to-world.
     c. Check age: clusters older than 30 seconds that are still moving get force-slept.
     d. Track total active collider count. If > 2000, aggressively merge nearby small clusters.

5. **Implement freeze-to-world.**
   - As described in Part 3.3.
   - After rasterizing cluster voxels back to the world grid, mark affected chunks dirty.
   - Destroy the cluster GameObject.

6. **Collision layer setup.**
   - World chunks: Default layer.
   - Clusters: "DynamicVoxel" layer.
   - Player: "Player" layer.
   - Collision matrix: all three interact with each other. Clusters interact with clusters.

**Acceptance tests**:

- [ ] Destroy porch pillars → porch roof beam falls, bounces on the ground, settles, then after 2 seconds freezes into the world as static voxels.
- [ ] Destroy chimney base → upper chimney falls as one or more clusters, hits the roof, may break through (if roof bond strength is lower than impact force — acceptable if it just sits on top for now).
- [ ] Destroy all supports on one side of the house → that section of wall/ceiling collapses as multiple clusters.
- [ ] Knock over mailbox → topples and settles.
- [ ] Break fence → spans fall individually.
- [ ] Spawn 50+ clusters rapidly (destroy lots of structure) → frame rate stays above 30fps, budget system kicks in and starts freezing/destroying excess clusters.
- [ ] Frozen rubble is carvable and buildable, same as any world voxel.

---

### Phase 7: Material Tuning and Effects

**Goal**: Destruction feels distinct per material. Audio and visual feedback.

**Tasks**:

1. **Material-specific fracture behavior.**
   - Brick: high brittleness → shatters into 3–6 pieces.
   - Wood: low brittleness → detaches as long slabs. Add anisotropic bias: fracture planes prefer to be perpendicular to the shortest axis of the component (simulating grain).
   - Metal: very low brittleness → detaches as single large chunk.
   - Concrete: medium brittleness, medium-large pieces.
   - Gravel: maximum brittleness → individual tiny clusters (or just particle effects, skip rigid bodies for pieces < 4 voxels).

2. **Destruction VFX.**
   - On voxel removal: spawn a burst of small cube particles (0.5× voxel size) colored to match the material. Use Unity's ParticleSystem with cube mesh. 10–30 particles per edit, short lifetime (1–2 seconds), no collision needed.
   - On cluster impact (collision callback): spawn a smaller particle burst + dust puff (billboard quad with alpha fade).

3. **Audio.**
   - Per-material destruction sound: play on voxel removal. Short, punchy clips.
     - Brick/concrete: crumbling crack.
     - Wood: splintering snap.
     - Metal: metallic clang.
     - Dirt/gravel: soft thud.
   - Cluster impact sounds: play on `OnCollisionEnter` if relative velocity > threshold. Volume scales with impact force.
   - Use `AudioSource.PlayClipAtPoint` for positional audio.

4. **Edit tool improvements.**
   - Larger brush sizes (radius 1–5, scroll wheel to adjust).
   - Line/beam cut tool: hold shift + click two points, remove all voxels in a cylinder between them. Useful for precision cuts.

**Acceptance tests**:

- [ ] Destroying brick wall produces multiple small fragments. Destroying wood wall produces fewer, longer pieces.
- [ ] Particle effects appear on every destruction action.
- [ ] Each material sounds different when destroyed.
- [ ] Cluster impacts produce audible thuds proportional to impact force.

---

### Phase 8: LOD, Streaming, and Optimization

**Goal**: System is efficient enough for a larger world. Test scene runs at 60fps+ with heavy destruction.

**Tasks**:

1. **Mesh LOD for distant chunks.**
   - Chunks beyond 5 chunk-lengths from the player: use a simplified mesh (skip internal greedy merge, just render the 6 outer faces of occupied bounding box regions). Or simply reduce greedy merge aggressiveness.
   - Chunks beyond 10 chunk-lengths: don't render, only keep voxel data in memory.

2. **Chunk streaming stubs.**
   - Create `ChunkLoader` that can serialize/deserialize individual chunks to disk.
   - Load chunks within a radius of the player, unload those outside.
   - For the 30-chunk test scene this won't activate, but the infrastructure should exist.

3. **Job batching optimization.**
   - Profile meshing jobs. Ensure all dirty chunks mesh in parallel, not sequentially.
   - Target: full remesh of 6 chunks (worst case edit) completes within 4ms on a mid-range CPU.

4. **Memory optimization.**
   - Chunks that are all-air: don't allocate the NativeArray, just store a flag.
   - Chunks that are all-one-material: store as a single byte + flag.

5. **Collider optimization for clusters.**
   - Clusters with > 50 box colliders: downsample to 2× coarser grid and re-merge boxes.
   - Profile compound collider creation time. Target: < 1ms per cluster spawn.

**Acceptance tests**:

- [ ] Destroy the entire house (every wall, floor, roof) in a 30-second rampage → frame rate never drops below 30fps.
- [ ] After destruction settles and rubble freezes, frame rate returns to 60fps+.
- [ ] Memory usage stays under 512MB for the test scene under all conditions.

---

## Part 5 — File Structure

Recommended Unity project layout:

```
Assets/
├── Scripts/
│   ├── Voxel/
│   │   ├── ChunkData.cs              // Voxel storage struct
│   │   ├── VoxelWorld.cs             // World management, voxel access
│   │   ├── MaterialProperties.cs     // Material table definition
│   │   ├── TestSceneBuilder.cs       // Builds the house/road scene in code
│   │   ├── GreedyMeshJob.cs          // Burst meshing job
│   │   ├── ChunkRenderer.cs          // Per-chunk mesh management
│   │   ├── WorldRenderer.cs          // Orchestrates chunk rendering
│   │   └── ChunkSerializer.cs        // Save/load with delta compression
│   ├── Physics/
│   │   ├── StructuralIntegrityJob.cs // Union-Find connectivity check
│   │   ├── StructureCheckScheduler.cs// Async scheduling of integrity checks
│   │   ├── FracturePass.cs           // Splits detached components by brittleness
│   │   ├── ClusterFactory.cs         // Creates dynamic cluster GameObjects
│   │   ├── ClusterManager.cs         // Budget, sleep, freeze-to-world
│   │   └── BoxMergeJob.cs            // 3D greedy box merge for compound colliders
│   ├── Player/
│   │   ├── FirstPersonController.cs  // Movement
│   │   ├── EditTool.cs               // Destroy/place interface
│   │   └── EditPreview.cs            // Visual preview of edits
│   ├── Effects/
│   │   ├── DestructionVFX.cs         // Particle spawning on edits/impacts
│   │   └── DestructionAudio.cs       // Material-based audio
│   └── Utility/
│       ├── UnionFind.cs              // Generic Union-Find for NativeArrays
│       └── VoxelMath.cs              // Coord conversion helpers
├── Materials/
│   └── VoxelVertexColor.mat          // Unlit vertex color material
├── Prefabs/
│   ├── Chunk.prefab                  // MeshFilter + MeshRenderer + MeshCollider
│   ├── Cluster.prefab                // Rigidbody, configured for dynamic voxel debris
│   └── Player.prefab                 // FPS controller
└── Audio/
    └── (placeholder clips per material)
```

---

## Part 6 — Constants and Configuration

Keep all tunable values in a single `GameConfig` static class or ScriptableObject:

```csharp
public static class GameConfig
{
    // World
    public const int ChunkSize = 16;
    public const int PaddedChunkSize = 18;
    public const float VoxelWorldSize = 0.2f; // meters per voxel

    // Editing
    public const int MaxEditsPerBatch = 1;         // batches per N frames
    public const int EditBatchFrameInterval = 3;
    public const int DefaultBrushRadius = 2;
    public const int MaxBrushRadius = 5;

    // Structure
    public const int StructureCheckRadiusChunks = 2;
    public const int MinClusterVoxels = 4;            // smaller = particle only
    public const int FractureThresholdVoxels = 100;   // above this, run fracture pass
    public const int MaxFracturePieces = 6;

    // Cluster budget
    public const int MaxActiveClusters = 200;
    public const int MaxTotalClusterColliders = 2000;
    public const float ClusterSleepFreezeDelay = 2f;  // seconds
    public const float ClusterMaxAge = 30f;            // force sleep

    // Physics
    public const float ClusterDrag = 0.1f;
    public const float ClusterAngularDrag = 0.5f;
}
```

---

## Part 7 — Critical Implementation Notes

These are gotchas that will waste significant time if not handled from the start.

1. **NativeArray disposal**: Every `NativeArray` allocated in jobs or chunk data MUST be disposed when the chunk is unloaded or the application exits. Use `OnDestroy` in MonoBehaviours that own them. Forgetting this will cause memory leaks and Unity safety errors.

2. **Mesh upload size limits**: Unity `Mesh` supports 32-bit index buffers if enabled (`mesh.indexFormat = IndexFormat.UInt32`). For greedy-meshed chunks this is unlikely to matter, but set it anyway to avoid the 65k vertex limit on complex chunks.

3. **MeshCollider requires read/write mesh**: When assigning a runtime mesh to a `MeshCollider`, the mesh must have been created with `Mesh.MarkDynamic()` or simply freshly generated at runtime. This works by default for runtime-created meshes. Do NOT mark the collider as convex — house interiors need concave collision.

4. **Chunk border race condition**: When scheduling mesh jobs for multiple dirty chunks in parallel, ensure ALL border copies are completed BEFORE any mesh job starts. Otherwise a chunk may read stale neighbor data. Sequence: (1) copy all borders, (2) schedule all mesh jobs, (3) complete.

5. **Cluster compound collider limits**: PhysX performs poorly with more than ~64 colliders on a single Rigidbody. If the greedy box merge produces more than 64 boxes, downsample the voxel grid 2× and re-merge.

6. **Structural check scope creep**: The biggest risk is the structural integrity system becoming a global computation. ALWAYS bound it to the local region around the edit. If the player destroys a truly massive area (like an entire wall), it's acceptable for the structural check to take 2–3 frames rather than trying to make it instant. The player will not notice the brief delay before things start falling.

7. **Gravity on clusters**: When spawning a cluster from detached voxels, give it an initial velocity of zero and let gravity do the work. Do NOT try to "throw" clusters or add force. It looks wrong. Gravity plus collisions is sufficient for convincing physics.

8. **PS1 aesthetic helpers**: For the vertex-color unlit shader, consider adding slight per-vertex color variation (±5% brightness noise based on voxel position hash). This breaks up flat surfaces and sells the retro look cheaply. Also consider affine texture warping as a post-process if you want deeper PS1 vibes later.
