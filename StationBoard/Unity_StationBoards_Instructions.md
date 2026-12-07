# Task: Place the 8 tutorial station boards in the ger (Manzmaa's Workshop, Unity / Meta Quest 3)

You are working in the Unity project for Manzmaa's Workshop (Meta Quest 3, Meta XR / Interaction SDK).
The ger interior is Manzmaa's felt-making workshop. The felt-making phases already work and are run by
the existing phase-based scene manager. Your job is to bring in the finished station-board model, build
the station system around it, and place 8 boards on an inner ring inside the ger.

Work in this order, and **stop at the checkpoint in Step 2** to report before you change the scene.

**Where the files are:** this document sits inside a folder called **`StationBoard`**. Every file it mentions is given relative to that folder (for example `Textures/T_Ornament_Atlas.png`). The living-ger furniture comes in a sibling folder called **`LivingGer`**. If you can't find either folder on this computer, ask me where they are. Don't search the whole disk.

---

## Hard rules
- Do **not** duplicate or rewrite the existing phase logic. The station system hooks into it.
- Do **not** move, delete or edit the ger model or the living-ger furniture (`F_*` objects). Boards fit around them.
- Do **not** duplicate gameplay tools that phase scripts reference. Re-home the existing scene objects.
- Do **not** download anything (fonts, packages) without asking me first.
- Do **not** build or deploy to the headset. Stop when it works in the Editor (Play mode).
- If something in the project doesn't match this document, stop and tell me rather than guessing.

---

## Step 1: Read before writing anything
1. Find and read:
   - the existing phase / scene manager,
   - the sheep scripts,
   - every script on the hair cutter, stick, wool and canvas.

   Write a short summary covering:
   - how phases start and end,
   - what event or method marks a phase complete,
   - the phase order and ids (enum or strings),
   - how grabbing is set up now: which `Grabbable`, `HandGrabInteractable`, `GrabInteractable`, `InteractableUnityEventWrapper` and `PointableElement` components are used, and on which objects,
   - which render pipeline the project uses (URP or Built-in).
2. Find the ger in the scene and measure it from its renderers and mesh. Measure:
   - ger centre (horizontal),
   - floor top height,
   - khana inner radius,
   - door direction.

   Reference values from the Blender source are below. The Unity import may differ, so trust what you measure.
   - floor top: 0.14 m above the ger origin
   - khana inner radius: 2.90 m
   - khana top: 1.80 m
   - door centred on the wall, 1.2 m wide (±0.6 m)
   - bagana posts 0.68 m either side of the centre
3. Check whether the living-ger furniture (`F_Altar`, `F_Bed_W`, `F_Bed_E`, `F_Avdar_L`/`R`, `F_Stove`, `F_Table`, `F_Stool_1..3`, …) is in the scene, and where. Its source is `LivingGer_Furniture.fbx` in the `LivingGer` folder. If it isn't in the scene, don't import it; just tell me. The board layout below was planned around it either way. Furniture has click/info pop-ups (`Info_F_*`). Don't break them.
4. Find the existing work areas the phases use (where the canvas is laid out, rolled, and so on), so boards and tools don't block them.

---

## Step 2: CHECKPOINT. Report, then wait for my OK
Report:
- the Step 1 summary,
- the ger measurements you got,
- the computed Unity world position and Y rotation of all 8 boards (from the layout table in Step 6),
- the result of the clash check (Step 6.4) for that layout,
- any mismatch with this document.

Do not change the scene until I reply.

---

## Step 3: Import the board model

### Source files
The board is **`StationBoard_v3_Felt`**: the Mongolian painted-furniture board remade to look like a needle-felted wool toy, matching the felt storybook style of the game. (`StationBoard_v2` in the same folder is the older painted-wood version with the same size and mount points. Don't import it unless I ask.)

**The board shares its felt shader with the living-ger furniture.** It uses the `LivingGer/Felt` shader and its `T_Felt_Detail` texture, which the living-ger package (`LivingGer_ForUnity`) puts in `Assets/LivingGer/Shaders/` and `Assets/LivingGer/Textures/`.
- Use those. Don't make a second copy.
- If they aren't in the project yet, set up the living-ger package first (it checks that the shader compiles), or ask me.

Copy only these into Unity:

| Copy from (inside the `StationBoard` folder) | Into |
|---|---|
| `StationBoard_v3_Felt.fbx` | `Assets/Manzmaa/Art/StationBoard/StationBoard_v3_Felt.fbx` |
| `Textures/T_Felt_Ornament_Atlas.png` | `Assets/Manzmaa/Art/StationBoard/Textures/` |
| `Textures/T_Medallion_Placeholder.png` | same folder |
| `Textures/T_Felt_Fuzz.png` | same folder (only for the optional fuzz shell) |
| `Unity/FeltFuzz.shader` | `Assets/Manzmaa/Art/StationBoard/Shaders/` (only for the optional fuzz shell) |

Leave everything else out of `Assets/`. That includes the other PNGs in that Textures folder (`T_Felt_Fibers*` are for the Blender previews only, plus the v2 painted textures, single motifs and height maps) and `Textures/SVG/`.

Visual reference for how it should look:
- `Previews/StationBoard_v3_Felt_preview_front.png`
- `Previews/StationBoard_v3_Felt_preview_34.png`
- `Previews/StationBoard_v3_Felt_preview_toolzone.png`

The previews are Blender renders with storybook lighting (low golden back light, bloom) and the optional fuzz shell switched on. In the game, expect the same shapes, colours and appliqué, with the fibre texture and edge glow of the furniture's felt shader.

### Model import settings
- Scale Factor 1, Convert Units on.
- Read/Write off.
- Generate Colliders off (you add box colliders yourself).
- After import, check:
  - the root has rotation (0,0,0) and scale 1,
  - the board is ~1.71 m tall, ~0.72 m wide (0.80 m including the eave curls and side ring) and 0.36 m deep,
  - its front faces local **+Z**.

  If the root comes in rotated −90° on X, enable **Bake Axis Conversion** and re-check.

### Material settings
Extract materials to `Assets/Manzmaa/Art/StationBoard/Materials/`. Remap every slot explicitly to a material in that folder. Don't use project-wide "Search and Remap", so nothing picks up a furniture `LG_*` material.

Every board material except M_Screen and M_Felt_Fuzz uses **`LivingGer/Felt`** with:
- Felt Detail = `T_Felt_Detail` (the furniture's texture),
- Wool Colour and Tint from the table below,
- every other property at the shader's default, like the furniture.

| FBX slot | Wool Colour texture | Tint (sRGB hex) |
|---|---|---|
| M_Felt_Orange | none | `#D47A2C` |
| M_Felt_Green | none | `#2E7A5A` |
| M_Felt_Yellow | none | `#E9B44C` |
| M_Felt_Cream | none | `#F2E8D6` |
| M_Felt_Red | none | `#C23B40` |
| M_Felt_Blue | none | `#4C8CC4` |
| M_Felt_Ornament | `T_Felt_Ornament_Atlas` | white |
| M_Medallion | `T_Medallion_Placeholder` (I will replace the artwork) | white |
| M_Screen | replaced by the screen material in Step 4 | |

The board meshes keep their own UVs for the atlas and the medallion. The plain wool parts need none, because the shader projects its fibres in object space.

**Optional fuzz shell (off by default).** `Board_Fuzz` is a thin transparent shell of loose fibres, 3 mm out from the felt surfaces. It gives the soft halo in the previews.
- **Disable its MeshRenderer in the prefab.** The furniture has no shell, and the board should match it.
- Only try it if I ask for a fuzzier look. Then use material M_Felt_Fuzz with the **Manzmaa/FeltFuzz** shader (`Unity/FeltFuzz.shader`):
  - Fuzz Map `T_Felt_Fuzz`, tiling (1, 1),
  - Tint white, Strength 1, Edge Power 1.2, Face-on Fuzz 0.12, Back-light Glow 1.
- That shader hasn't been compiled yet. Check it with `ShaderUtil.ShaderHasError`, and fix only what the error needs.
- It costs ~9.7k extra triangles of alpha-blended overdraw per board, so show it only on boards within ~3 m of the player, and measure the frame rate with OVR Metrics.

### Texture import settings
| Texture | Type | sRGB | Wrap | Max size | Quest override |
|---|---|---|---|---|---|
| T_Felt_Ornament_Atlas | Default | on | Clamp | 2048 | ASTC 6x6 |
| T_Medallion_Placeholder | Default | on | Clamp | 1024 | ASTC 6x6 |
| T_Felt_Fuzz (optional) | Default | **off** | **Repeat** | 1024 | ASTC 6x6 |

Mipmaps on, trilinear filtering, Aniso 2.

### Model facts
Unity local coordinates, board root = floor, bottom centre of the panel, front = +Z. A Blender position (x, y, z) maps to Unity local (−x, z, −y).

**Children:**
- Board_Frame
- Board_Columns
- Board_Cornice
- Board_Stand (green plinth)
- Screen
- TitlePlate
- ToolShelf
- Board_Fuzz: the optional fuzz shell (renderer disabled by default; see Material settings). Its wool colour is stored as **linear** vertex colours, so keep vertex colours on import.
- the empties: Mount_Shelf_Center, Mount_Peg_L, Mount_Peg_R, Mount_Cradle, Mount_Ring

Cost: ~10k triangles per board without the fuzz shell, in one opaque pass with the shared felt shader.

**Screen:** a separate quad, 0.60 × 0.34 m (16:9), with its pivot at its centre. Its centre is at local (0, 1.35, 0.04), facing +Z, and its UVs fill 0–1. Check with a test image containing text that it isn't mirrored.

**Title field:** the yellow centre of the drawer band (TitlePlate) is 0.47 × 0.072 m. Its centre is at local (0, 1.10, 0.064), facing +Z. The red appliqué end panels with felt-ball knobs sit either side of it. Put no text there.

**Mount empties:** their position is the holding point. Ignore their rotation and orient tools yourself.

| Empty | Unity local pos | Holds |
|---|---|---|
| Mount_Shelf_Center | (0, 0.600, 0.0985) | items standing on the shelf (0.55 × 0.15 m, 3.5 cm front lip) |
| Mount_Peg_L | (0.13, 0.7956, 0.0994) | hanging items; turned peg tilted 12° up, viewer's left |
| Mount_Peg_R | (−0.13, 0.7956, 0.0994) | hanging items; viewer's right |
| Mount_Cradle | (0, 0.9245, 0.0765) | centre of a ~3 cm-diameter long stick lying along local X in the two green hooks |
| Mount_Ring | (−0.4063, 0.7565, −0.02) | bottom of the wool-wrapped ring handle on the board's right side |

---

## Step 4: The StationBoard prefab
Create `Assets/Manzmaa/Prefabs/StationBoard.prefab` from the model. Add under the root:

- **TitleMN**: TextMeshPro (world space), top line of the title field. Font size to fit 0.47 m wide.
  - It needs a font with Mongolian Cyrillic, including **Ө ө Ү ү** (U+04E8/9, U+04AE/F).
  - Search the project for one (e.g. Noto Sans, Roboto) and build a TMP font asset with ranges 0020–007E and 0400–04FF.
  - If no suitable font exists, ask me for a .ttf. Don't download one.
- **TitleEN**: smaller TMP line under TitleMN.
- **StepNumber**: small TMP at the left end of the title field (for example "1"). Titles are centred in the remaining width.
- **TMP orientation:** TMP text reads correctly when viewed from −Z, and the board faces +Z. Rotate the text objects 180° on Y and place them 2 mm in front of the field (local z ≈ 0.066). Check from the front in the Scene view.
- **Screen material:** unlit. URP: Universal Render Pipeline/Unlit. Built-in: Unlit/Texture. Each board sets its texture (poster or video RenderTexture) and brightness through a MaterialPropertyBlock, so all boards share one material.
- **LockCover**: a cream felt cloth that hides the screen and the front tool zone. Give it M_Felt_Cream (the felt shader projects its fibres, so the quad needs no special UVs).
  - Parent pivot at the top edge, local (0, 1.62, 0.215).
  - Child: a quad 0.74 m wide covering y 0.42 → 1.62, 0.215 m in front, which clears the shelf and the eave.
  - Reveal: lerp the parent's Y scale to 0 over ~0.8 s (rolling up toward the cornice), then disable it.
  - The side ring (Mount_Ring) isn't covered; tools there are just not grabbable while locked.
- **Glow**: an unlit, additive, transparent ring quad with a pulsing alpha. Reparent it to the mount used by that board's tool (Step 5). Quest has no bloom, so don't rely on emission.
- **AudioSource**: on a child at the screen centre. Spatial Blend 1 (3D), Logarithmic rolloff, max distance ~6 m.
- **Colliders:** a few BoxColliders, no MeshColliders:
  - body: x ±0.36, y 0.14–1.575, z −0.07…0.03,
  - plinth: x ±0.38, y 0–0.14, z −0.16…0.19,
  - shelf: x ±0.275, y 0.575–0.635, z 0.03…0.18.

  Put them on a layer that doesn't block the interaction rays used for tools or furniture pop-ups.
- **StationBoard** component (Step 7) on the root.

---

## Step 5: Stations, titles and tools
Keep titles as data in a `StationData` asset per station, so I can edit them.
- Order is clockwise from the door as seen from above (the Mongolian sun-wise direction).
- Where a model is missing, use a simple primitive placeholder and list it in the final report.
- **Use the existing tool objects from the scene.** If a phase script references a tool, move or re-home that object. Don't spawn a copy.

| # | id | Title MN / EN | Tool | Mount and pose |
|---|---|---|---|---|
| 0 | intro | Манзмаагийн урлан / Manzmaa's Workshop | none (welcome video) | none |
| 1 | shearing | Ноос хяргах / Shearing | hair cutter | hang on **Mount_Peg_L** by its handle/loop; if it can't hang, lay it on Mount_Shelf_Center |
| 2 | beating | Ноос савах / Beating the wool | stick | **Mount_Cradle**, long axis along local X, centred |
| 3 | laying | Ноос дэвсэх / Laying wool on canvas | wool | bundle on **Mount_Shelf_Center** |
| 4 | water | Ус цацах / Sprinkling water | PLACEHOLDER water bottle (cylinder Ø7 cm × 22 cm) | **Mount_Shelf_Center** |
| 5 | rolling | Өнхрүүлэх / Rolling | canvas, rolled | **Mount_Cradle**, along local X. If the canvas model is flat, make a rolled placeholder (cylinder Ø8 cm × 60 cm) |
| 6 | horsedrag | Мориор чирэх / Horse dragging | PLACEHOLDER rope coil (torus Ø16 cm) | hang from **Mount_Ring** on the board's side |
| 7 | ready | Эсгий бэлэн / Felt is ready | PLACEHOLDER folded felt (box 30 × 4 × 20 cm) | **Mount_Shelf_Center** |

Each tool's resting pose must not intersect the board, and must leave **at least 8 cm of clear space** for a hand. Check with bounds and report the gaps.

---

## Step 6: Layout (inner ring). These numbers are already checked against the furniture
The khana wall is full of furniture. The only free wall stretch fits one board, and the khoimor has the altar. So the boards are **freestanding on an inner ring**, in front of the furniture:
- 4 boards face the ger centre.
- 4 boards stand parallel in front of the two beds, 5 cm off the bed edge.

The sequence runs from the door clockwise round the west side, skips the north (table, stools, altar), continues down the east side, and ends near the door. This replaces the old idea of station 7 at the khoimor.

### 6.1 Definitions
- **C** = ger centre at floor-top height.
- **K** = horizontal unit vector from C toward the khoimor, opposite the door.
- **θ** = angle in degrees, **clockwise seen from above**, from K. The door is at ±180, west is −90, east is +90. In Unity, clockwise from above is a positive rotation about +Y, so `dir(θ) = Quaternion.Euler(0, θ, 0) * K`.
- Board origin position = `C + R · dir(θ)`.
- Board rotation: its back points toward `dir(θ_face)`, so `rotation = Quaternion.LookRotation(-dir(θ_face), Vector3.up)`. Its front (+Z) then faces the room.

### 6.2 Default layout

| # | id | θ (°) | R (m) | θ_face (°) | Notes |
|---|---|---|---|---|---|
| 0 | intro | −134.0 | 1.950 | −134.0 | faces centre, west of door |
| 1 | shearing | −104.6 | 1.744 | −90 | parallel, in front of west bed |
| 2 | beating | −75.4 | 1.744 | −90 | parallel, in front of west bed |
| 3 | laying | −49.0 | 1.970 | −49.0 | faces centre |
| 4 | water | +49.0 | 1.970 | +49.0 | faces centre |
| 5 | rolling | +75.4 | 1.744 | +90 | parallel, in front of east bed |
| 6 | horsedrag | +104.6 | 1.744 | +90 | parallel, in front of east bed |
| 7 | ready | +136.0 | 1.950 | +136.0 | faces centre, east of door |

**Cross-check in Blender coordinates.** Ger origin at the centre, x = east, y = north, door at −y. Board origins:

| id | position (x, y) |
|---|---|
| intro | (−1.403, −1.355) |
| shearing | (−1.688, −0.440) |
| beating | (−1.688, 0.440) |
| laying | (−1.487, 1.292) |
| water | (1.487, 1.292) |
| rolling | (1.688, 0.440) |
| horsedrag | (1.688, −0.440) |
| ready | (1.355, −1.403) |

If the ger was imported with the same FBX axis settings as the board, Unity = (−x, floor, −y) relative to the ger centre.

**Clearances measured in Blender for this layout:**
- board to furniture: ≥ 5 cm (the bed boards are 5 cm off the bed edge),
- board to board: ≥ 6 cm,
- door corridor: ≥ 35 cm,
- player standing zone (0.70 × 0.55 m in front of each board) clear of furniture taller than 20 cm. Laying and water are the tightest: 2 cm to the stools.

### 6.3 StationLayout component and editor builder
1. Add a `StationLayout` component with:
   - ger centre, khoimor direction and floor height (auto-detected from the ger, overridable),
   - one row per station: θ, R, θ_face, plus a "face centre" toggle that sets θ_face = θ.

   Preload the table above.
2. Add a menu item **Tools/Manzmaa/Build Stations**. It must:
   - delete and rebuild a parent object `Stations` under the ger, so it can be run again safely,
   - instance the prefab 8 times, named `Station_0_intro` … `Station_7_ready`,
   - place and rotate each instance with 6.1, snap it to the floor height, and assign its StationData,
   - move each existing tool to its mount pose and set that pose as its ToolHome (Step 7),
   - run the clash check (6.4) and log the results.

### 6.4 Clash check
Run it in the builder and log a table. Use oriented boxes in the XZ plane from renderer bounds, and ignore rugs and floor (anything under 5 cm tall). Check:
- board footprint (local x ±0.38, z −0.16…0.19) vs furniture, ger posts (bagana), door frame and khana: **≥ 5 cm**,
- board vs board: **≥ 5 cm**,
- standing zone (local x ±0.35, z 0.19…0.74) vs furniture taller than 20 cm: **no overlap**; vs stove: **≥ 25 cm**,
- door corridor (1.2 m wide, from the door to 1.7 m inside): no board within **30 cm**,
- board top vs roof poles (uni): the board is 1.70 m tall; the roof is ~2.0 m at R ≈ 2 m,
- each board's standing zone vs the phase work areas you found in Step 1.

If a check fails:
- nudge θ in ±1° steps and R in ±0.02 m steps, up to ±5° and ±0.10 m,
- for the bed boards, nudge only R (along the bed normal) and keep them parallel,
- report every nudge. If it still fails, stop and tell me.

---

## Step 7: Station system scripts
Put them in `Assets/Manzmaa/Scripts/Stations/`.

1. **`StationData`** (ScriptableObject), one per station in `Assets/Manzmaa/Data/Stations/`. Fields:
   - `id`, `order`, `titleMN`, `titleEN`,
   - tool reference: the scene tool, or a prefab for placeholders, plus the mount name,
   - `VideoClip`, poster `Texture2D` (still frame), optional voice-over `AudioClip`,
   - a reference to the existing phase id/enum.
2. **`StationBoard`** (MonoBehaviour on each instance). States: **Locked → Available → Active → Completed**.
   - **Locked:** tool interactables disabled, LockCover visible, screen shows the poster dimmed (~35%).
   - **Available:** LockCover rolls up (lerp, no extra packages), Glow on at the tool, poster at full brightness.
   - **Active** (tool is held): the screen plays the tutorial video on loop, audio from this board's AudioSource.
   - **Completed:** video stops (show the poster), a small ulzii/check mark appears on the title field, the tool stays usable, no glow.
   - Log every state change exactly as: `[Station] shearing: Available → Active`.
3. **`WorkshopSequence`** (one manager) holds the ordered boards, sets station 0 Available at start, and exposes `CompleteStep(string id)`. That call marks the station Completed and sets the next one Available.
   - Hook it into the existing phase manager: when a phase completes, call `CompleteStep`.
   - If the existing code has no completion event, add one C# event / UnityEvent to it with the smallest possible change, and report the exact diff.
   - The intro completes after its video has played once, or on a button press on the board.
4. **Video (Quest-friendly):**
   - **ONE** shared `VideoPlayer` renders into one RenderTexture (1280×720, no depth, no mips) shown only on the active board's screen. Every other screen shows its poster.
   - Route the audio to the active board's AudioSource.
   - Create the empty folder `Assets/Manzmaa/Video/` with a `README.md` listing the expected files `00_intro.mp4` … `07_ready.mp4`: H.264 MP4, 1280×720, short loops, AAC audio. I fill them in later.
   - Until then, generate flat-colour placeholder posters (one colour per station) so screens aren't black.
5. **`ToolHome`** (on each tool):
   - Stores the mount pose.
   - On release, waits 1.5 s, then lerps back to the mount (and keeps the rigidbody kinematic while at home).
   - Pauses the return while the tool is inside a phase work area, if the existing interaction needs the tool left there.
6. **Grab gating:** lock and unlock by enabling or disabling the existing Interaction SDK interactable components. Detect grab and release with `InteractableUnityEventWrapper` (WhenSelect / WhenUnselect) or `PointableElement` events, whichever the project already uses.
7. **Debug:**
   - `[ContextMenu] Complete Current Step` on WorkshopSequence,
   - a key **N** in the Editor that does the same, so the unlock chain can be tested without a headset.

---

## Step 8: Verify in the Editor
- Run **Tools/Manzmaa/Build Stations** twice. The result must be identical, with no duplicates.
- In Play mode:
  - press N through all 8 stations and check the log shows each state change in order,
  - check the cover rolls up, the glow moves along, only one screen ever plays video, and the tools return home after release.
- Take screenshots (top-down of the whole ger, plus one board from the player's standing spot) and compare with the preview images.

---

## Final report
- Files created and changed, with the **exact edits** to existing scripts.
- The ger measurements you used, and the final Unity position, rotation and nudges for each board.
- The clash-check table.
- Placeholders still to replace:
  - models: water bottle, rope coil, folded felt, rolled canvas if made,
  - all 8 videos and posters,
  - the medallion artwork (`T_Medallion_Placeholder`),
  - the font, if missing.
- That the board materials use the shared `LivingGer/Felt` shader. If you tried the fuzz shell: whether `FeltFuzz.shader` compiled, what you changed, and what it cost in frame rate.
- Anything in the existing phase code that didn't fit this plan.
