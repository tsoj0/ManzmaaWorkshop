# Task: Put the needle-felted living ger and its furniture into the Unity project (Manzmaa's Workshop, Meta Quest 3)

The living ger and its furniture were built in Blender to look like a **needle-felted doll / felted wool diorama**, and exported as two FBX files that share one origin: the ger centre at ground level. Your job:
- import both,
- set up the felt shader, materials and colliders,
- place them in the scene,
- make every furniture piece clickable with an info pop-up.

Don't change the layout. The FBX files already hold every position and rotation, so you only position the roots.

## This package

Every file you need is in this package folder, next to this instruction file. Paths below are relative to this folder.

```
Models/LivingGer_Ger.fbx              the ger (walls, roof, door, floor)
Models/LivingGer_Furniture.fbx        22 furniture pieces
Textures/T_Ger_Atlas_Felt.png         2048, colour
Textures/T_Ger_Canvas_Felt.png        2048, colour
Textures/T_Furniture_Atlas_Felt.png   2048, colour
Textures/T_Props_Atlas_Felt.png       1024, colour
Textures/T_Felt_Detail.png            1024, DATA (not colour, not a normal map, see Step 2)
Shaders/LivingGer_Felt.shader         URP shader "LivingGer/Felt" that makes the wool look
Reference/Felt_FromDoor.png           what the result should look like, seen from the door
Reference/Felt_Altar.png              close-up: altar and chests
Reference/Felt_Bed.png                close-up: a bed
Reference/Layout_TopDown.png          layout from above, roof hidden, door at the bottom (older, non-felt
                                      look: use it for positions only)
```

The Reference images are Blender renders of exactly these files, with a material that imitates the shader. The scene's own lighting will change the colours a little; the shapes and the wool texture should match.

Don't import the `Reference` images. Don't modify anything in this package. If this folder is inside the Unity project's `Assets`, tell me: it should sit outside `Assets` (for example next to it), so Unity doesn't import it with default settings.

## The look (read this before "fixing" anything)

These are deliberate. Don't smooth them away:
- **Rounded, pillowy edges** on all furniture, and round-looking poles and lattice. The meshes are bevelled and smooth-shaded on purpose.
- **Fuzzy, slightly wandering edges** on the painted ornaments, like patterns laid in coloured wool. The textures were made that way.
- **No shine.** Felt has no specular highlights. Don't raise smoothness or add metallic.
- A **soft glow at grazing angles** ("fuzz"): stray fibres catching the light. The shader does this.
- A fine **fibre texture** and gentle colour mottling. The shader adds it from `T_Felt_Detail` in object space, so the meshes need no extra UVs.

Use the `LivingGer/Felt` shader for everything except the toono glass. Don't swap it for URP/Lit or Simple Lit, and don't add normal maps.

## What is inside the two FBX files

Both files:
- 1 unit = 1 m.
- The origin is the ger centre at ground level.
- The ger's floor top is at y = 0.14.
- The door is at +Z and the khoimor/altar at −Z.
- Every object has scale 1 and rotates around Y only.

**LivingGer_Ger.fbx**
- In Unity the model root is `LivingGer_Ger`, with 30 `GER_*` meshes directly under it: khana, liner, felt walls and roof, canvas, orkh, straps, ropes, uni, toono, toono glass, bagana, floor, step, skirt, stones, and door parts.
- About 66k triangles.
- 15 materials named `M_Ger_*`.
- The door parts are `GER_Door_Frame`, `GER_Door_Hardware` and `GER_Door_Leaf`, with `GER_Door_Knob` as a child of the leaf. The leaf's origin is on its hinge, so it can be swung open by rotating it around Y.
- Ger size:
  - Khana (wall) inner radius 2.90 m; wall top at y 1.80.
  - Bagana (centre posts) at x ±0.68, z 0.
  - Door opening at z +2.90, x ±0.60.
  - Toono (roof ring) glass at y 2.72–2.83.

**LivingGer_Furniture.fbx**
- In Unity the model root is `LivingGer_Furniture`, with 22 `F_*` meshes directly under it.
- Under each `F_*` is one `Info_F_*` empty. It marks where the piece's pop-up goes, about 0.3 m above the piece.
- Each piece's origin is at its bottom centre.
- Each piece's `transform.forward` (+Z) is its front:
  - Wall pieces face the stove.
  - The stove faces the door.
- The deel hangs on the wall, but its origin is on the floor below it.
- 4 material slots: `M_Furniture_Painted`, `M_Props`, `M_Felt`, `M_Metal`.
- About 29k triangles.

There is deliberately no "Furniture" empty inside the FBX. Blender's "Apply Transform" option writes children of an empty with a 90° tilt, so the model root takes that role.

## Step 0: Look before changing anything

1. Find the Unity project. If you weren't started inside it, ask me where it is. Then report:
   - the Unity version, render pipeline and XR packages (this was set up for Unity 6 with URP 17 and the Meta XR SDK / OVR),
   - whether the URP renderer uses Forward, Forward+ or Deferred (the shader is written for Forward and Forward+),
   - whether TextMeshPro is present.
2. Look for the project's existing pointer scripts:
   - `OVRUIPointer`: controller laser plus OVRInputModule for world-space UI.
   - `BookInteraction`: `Physics.Raycast` from the controller anchors against a layer mask, with an emission glow on hover.

   Reuse their patterns; don't add the XR Interaction Toolkit or the Interaction SDK interactors for this. If they're missing, tell me before choosing another approach.
3. Ask me which scene the living ger goes in, and where in that scene: the world position and facing of the door.
4. Check whether that scene already contains a ger: objects named `Ger_Living` or `GER_*`. If it does, **stop and ask** whether to replace it with `LivingGer_Ger.fbx` or keep it. Don't end up with two gers.
5. Note whether the scene uses baked lightmaps, and whether light probes are present.
6. If the project is not under version control, copy the scene file to a backup **outside** `Assets` before editing it.

## Step 1: Copy the files into the project

Inside the project, create one self-contained folder `Assets/LivingGer/` with these subfolders:
- `Models/`: both FBXs from this package.
- `Textures/`: the 5 PNGs from this package.
- `Shaders/`: `LivingGer_Felt.shader` from this package.
- `Materials/`, `Prefabs/`, `Scripts/`, `Editor/`.

Do the import setup with editor code, so that re-importing a new FBX later gives the same result:
- An `AssetPostprocessor` for `Assets/LivingGer/`. Ideally write it before copying the FBXs and textures in, so the first import already uses the right settings.
- Menu items under `Tools/Living Ger/...`.

If you can drive the Unity Editor (Unity MCP/CLI), run the menu items yourself. If you can't, tell me which ones to click and ask me to paste the Console output. If you use `-batchmode -executeMethod`, only do it while the Editor does not have the project open.

**Check the shader first.** As soon as `LivingGer_Felt.shader` is imported, check that it compiles: `ShaderUtil.ShaderHasError` must be false and the Console must show no errors for `LivingGer/Felt`. If you can, also compile its `ForwardLit` pass for Android (Vulkan and GLES3) with `ShaderData.Pass.CompileVariant`, including a variant with `STEREO_MULTIVIEW_ON`, `LIGHTMAP_ON` and `_MAIN_LIGHT_SHADOWS_CASCADE`. The shader could not be compiled where it was written (no Unity licence there), so this is its first real compile. If it fails, **stop and send me the exact error**. Don't replace it with URP/Lit, and don't rewrite it beyond the smallest fix for the reported error; tell me what you changed.

## Step 2: Texture import settings

| Texture | Type | sRGB | Wrap | Max size | Android (Quest) override |
|---|---|---|---|---|---|
| T_Ger_Atlas_Felt | Default | on | Clamp | 2048 | ASTC 6x6 |
| T_Ger_Canvas_Felt | Default | on | Clamp | 1024 | ASTC 6x6 |
| T_Furniture_Atlas_Felt | Default | on | Clamp | 2048 | ASTC 6x6 |
| T_Props_Atlas_Felt | Default | on | Clamp | 1024 | ASTC 6x6 |
| T_Felt_Detail | Default | **off** | **Repeat** | 1024 | ASTC 4x4 |

Settings for all five:
- Mipmaps on, Trilinear filtering, Aniso 4 for T_Felt_Detail and 2 for the others.
- `T_Felt_Detail` is packed data: RG = fibre normal, B = fibre lightness, A = colour mottle. Keep its type **Default** with sRGB off and Alpha Source "Input Texture Alpha". Don't set it to Normal map (that would throw away the B and A channels).

If the project already uses different Android compression for comparable textures, match the project.

## Step 3: Model import settings (both FBXs)

**Model tab**
- Scale Factor 1, Convert Units on, **Bake Axis Conversion off**.
- Import Cameras, Lights, Visibility and BlendShapes off.
- Preserve Hierarchy on, Sort Hierarchy By Name on.
- Mesh Compression off, Read/Write off, Optimize Mesh on.
- **Generate Colliders off**.
- Normals: **Import** (the rounded look depends on the exported smooth normals; don't recalculate them).
- Tangents: None (the felt shader doesn't use them).
- Generate Lightmap UVs: see Step 4.

**Rig and Animation tabs**
- Rig: Animation Type None.
- Animation: Import Animation off.

**Materials tab**
- Import via MaterialDescription.
- Then explicitly remap every slot to a material in `Assets/LivingGer/Materials/`.
- **Don't** use project-wide "Search and Remap", so nothing picks up an unrelated project material with a similar name.

**Materials**

Every material except `LG_Ger_Glass` uses the shader **`LivingGer/Felt`** with:
- `Felt Detail` = `T_Felt_Detail`,
- `Wool Colour` = the texture in the table (or none, with `Tint` set to the colour),
- every other property left at the shader's default.

| FBX slot | Unity material | Wool Colour texture | Tint (sRGB hex) |
|---|---|---|---|
| M_Furniture_Painted | LG_Furniture_Painted | T_Furniture_Atlas_Felt | white |
| M_Props | LG_Props | T_Props_Atlas_Felt | white |
| M_Felt | LG_Felt | T_Props_Atlas_Felt | white |
| M_Metal | LG_Metal | T_Props_Atlas_Felt | white |
| M_Ger_PaintedWood | LG_Ger_PaintedWood | T_Ger_Atlas_Felt | white |
| M_Ger_Uni | LG_Ger_Uni | T_Ger_Atlas_Felt | white |
| M_Ger_WoodDark | LG_Ger_WoodDark | T_Ger_Atlas_Felt | white |
| M_Ger_WoodDoor | LG_Ger_WoodDoor | T_Ger_Atlas_Felt | white |
| M_Ger_WoodPanel | LG_Ger_WoodPanel | T_Ger_Atlas_Felt | white |
| M_Ger_Skirt | LG_Ger_Skirt | T_Ger_Atlas_Felt | white |
| M_Ger_Concrete | LG_Ger_Concrete | T_Ger_Atlas_Felt | white |
| M_Ger_Stone | LG_Ger_Stone | T_Ger_Atlas_Felt | white |
| M_Ger_Rope | LG_Ger_Rope | T_Ger_Atlas_Felt | white |
| M_Ger_Canvas | LG_Ger_Canvas | T_Ger_Canvas_Felt | white |
| M_Ger_Liner | LG_Ger_Liner | none | #CECDC8 |
| M_Ger_Felt | LG_Ger_Felt | none | #C5C2BA |
| M_Ger_Strap | LG_Ger_Strap | none | #353838 |
| M_Ger_Metal | LG_Ger_Metal | none | #999793 (wool too: no metallic) |

`LG_Ger_Glass` (slot `M_Ger_Glass`, the toono window): **URP/Lit**, Surface Transparent, Render Face Both, Base colour #C4CED7 with alpha 0.28, Smoothness 0.9, Metallic 0.

**Felt shader defaults** (for reference; only change them if I ask, or in Step 8):

| Property | Default | What it does |
|---|---|---|
| Fibre Tiles per Metre | 2 | size of the fibre texture; higher = finer fibres |
| Mottle Tiles per Metre | 0.35 | size of the slow colour blotches |
| Fibre Contrast | 0.3 | how much fibres lighten/darken the colour |
| Mottle Contrast | 0.14 | how strong the blotches are |
| Fibre Bumpiness | 1 | how much fibres bend the light |
| Soft Light Wrap | 0.4 | softer shading, like light scattering into wool |
| Smoothness | 0.05 | keep low |
| Fuzz (edge glow) | 0.6 | soft glow at grazing angles |
| Fuzz Width | 3 | higher = thinner glow band |
| Fuzz Whiteness | 0.35 | 0 = glow in the wool colour, 1 = white glow |
| Emission | black | used for the hover glow |

The shader is SRP Batcher compatible, supports baked lightmaps, light probes, APV, realtime shadows, fog, and Quest's single-pass stereo. It has no transparency and uses three texture samples per pixel.

## Step 4: Prefabs

Create a **Prefab Variant** of each model:
- `Assets/LivingGer/Prefabs/LivingGer_Ger.prefab`
- `Assets/LivingGer/Prefabs/LivingGer_Furniture.prefab`

Variants mean a re-exported FBX flows through and keeps the added components.

**Furniture variant.** On every `F_*` object:
- Add a `BoxCollider` fitted to the mesh bounds. Pieces only rotate around Y, so the box lines up with the mesh.
- Put it on a new layer **`Furniture`**. Add the layer to an empty user slot in Tags and Layers.
- Add the `FurnitureInfo` component from Step 6.

Leave the `Info_F_*` empties as they are: no collider, layer Default.

**Ger variant.** Add colliders only where the scene's locomotion or teleport needs them:
- A `MeshCollider` on `GER_Floor` (768 triangles).
- A `MeshCollider` on `GER_Liner`, so the player can't walk through the wall.
- A `BoxCollider` on `GER_Door_Leaf`.

Leave the roof, canvas and ropes without colliders.

**Static flags (both variants)**
- Set Batching Static and Occludee Static. (Static batching is fine with the felt shader: its fibre texture just ends up mapped in world space instead of object space, which looks the same.)
- **Don't** set Contribute GI. That needs "Generate Lightmap UVs" and a full lightmap re-bake, so ask me first. The shader has a Meta pass, so baking will work when we do it.
- Without baking, make sure a Light Probe Group covers the ger interior so it isn't lit flat. A probe grid at roughly 0.5 m and 1.5 m height inside the 2.9 m radius is enough.
- If the interior is too dark with the scene's lighting, tell me; don't add lights on your own.

Don't move, rotate, scale, rename or re-parent any object inside either model.

## Step 5: Place them in the scene

Create an empty `Ger_Living` at the spot I give you in Step 0. Its rotation must be Y only, with its +Z pointing out through the door. Its scale must be 1.

Add two instances as its children, both at localPosition (0,0,0), localRotation identity and localScale (1,1,1):
- `LivingGer_Ger` (ger variant)
- `Furniture` (furniture variant; rename the instance to "Furniture")

That gives `Ger_Living → Furniture → F_* → Info_F_*`, and the ger and furniture line up automatically.

If I tell you to keep an existing ger instead (Step 0), put `Furniture` at that ger's centre:
- XZ: the midpoint of its two bagana.
- Y: its floor top minus 0.14.
- +Z toward its door.
- First measure its khana's inner radius. If that isn't 2.90 m within ±5 cm, **stop and tell me**. Never scale the furniture.

The world scale of `Furniture` must be (1,1,1).

## Step 6: Click and info pop-up (runtime scripts in `Assets/LivingGer/Scripts/`)

**`FurnitureInfo` (MonoBehaviour on each `F_*`)**
- `string title`, `[TextArea] string body`.
- `Transform anchor`: auto-assigned to the child `Info_<name>`.
- Fill `title` with the placeholders below and set `body` to "TODO". I'll write the real text later.
- If Mongolian text is added later, the TMP font asset needs Cyrillic glyphs, including Ө and Ү.

**`FurniturePointer` (one instance in the scene)**
- Use the same controller anchors as the existing pointer scripts (RightControllerAnchor and LeftControllerAnchor of the OVR camera rig).
- Each frame, run `Physics.Raycast` (5 m, layer mask `Furniture`) from each anchor.
- On hover, glow the hit piece by setting `_EmissionColor` through a `MaterialPropertyBlock` (for example a warm (0.25, 0.18, 0.1)), so the shared materials are not instanced. The felt shader always adds `_EmissionColor`; no keyword is needed. Clear the block when the hover ends.
- On `OVRInput.GetDown(PrimaryIndexTrigger)` for RTouch or LTouch:
  - If a piece is hit, show the pop-up for that piece.
  - If the same piece is clicked again, or empty space is clicked, hide the pop-up.

**`FurniturePopup` (one shared prefab)**
- A world-space Canvas, about 0.45 × 0.28 m (canvas scale about 0.001), with a TMP title and body.
- Move it to the hit piece's `anchor.position`.
- Rotate it around Y only so it faces the head (CenterEyeAnchor) every frame.
- It needs no buttons, and it doesn't conflict with the trigger used by OVRInputModule.

**Placeholder titles**

| Pieces | Title |
|---|---|
| F_Stove | Stove |
| F_FuelBox | Fuel box (argal) |
| F_Altar | Altar |
| F_Avdar_L, F_Avdar_R | Chest (avdar) |
| F_PhotoFrame | Family photo |
| F_Bed_W, F_Bed_E | Bed |
| F_Table | Table |
| F_Stool_1..3 | Stool |
| F_Cupboard | Cupboard |
| F_WaterBarrel | Water barrel |
| F_Washstand | Washstand |
| F_Saddle | Saddle |
| F_AiragSack | Airag sack (khukhuur) |
| F_MorinKhuur | Morin khuur |
| F_Deel | Deel |
| F_Rug_Center, F_Rug_N | Felt rug |
| F_TeaSet | Tea set |

## Step 7: Verify

Add a `Tools/Living Ger/Verify` menu item that logs a report, and send me the report.

1. `Furniture` has 22 `F_*` children. Each has exactly one `Info_F_*` child, a MeshRenderer that uses only `LG_*` materials, a BoxCollider, layer Furniture, and a FurnitureInfo with an anchor.
2. `LivingGer_Ger` has 30 `GER_*` meshes, and every renderer uses only `LG_Ger_*` materials.
3. Every `LG_*` material except `LG_Ger_Glass` uses `LivingGer/Felt` with `T_Felt_Detail` assigned, and the shader has no errors.
4. Every `F_*` has localScale (1,1,1) and local X/Z rotation of 0. Its local position and Y rotation match the table below within 0.01 m and 0.5° (compare Y modulo 360).
   - If anything comes in tilted 90°, mirrored or swapped, **stop and report**. Don't "fix" child transforms; it means an import axis setting is wrong.
5. Alignment:
   - The bottom of F_Stove's renderer bounds is within 1 cm of the top of GER_Floor's renderer bounds.
   - The midpoint of GER_Bagana_W and GER_Bagana_E is within 2 cm of F_Stove in XZ.
   - GER_Door_Frame is on the +Z side of `Furniture`.
6. No two piece colliders overlap by more than 2 mm (use `Physics.ComputePenetration`). These pairs only touch, by design:
   - F_PhotoFrame / F_Avdar_L
   - F_TeaSet / F_Table
   - F_Table / F_Rug_N
   - F_Stool_1, F_Stool_2, F_Stool_3 / F_Rug_N
7. No piece collider intersects the ger's colliders, apart from resting on the floor. Every piece's renderer bounds stay within 2.90 m of the centre in XZ.
8. Triangle totals: about 29k for the furniture and about 66k for the ger.
9. In Play mode (or by simulating a ray in the Editor), a raycast from 1.6 m height at the ger centre toward each piece hits that piece, the piece glows, and the pop-up appears at its anchor.
10. Take a Game view screenshot from inside the door, looking at the altar, and one close to the altar. Compare them with `Reference/Felt_FromDoor.png` and `Reference/Felt_Altar.png`: rounded shapes, fuzzy ornament edges, a visible fibre texture up close, and no shiny highlights. Send me the screenshots.

**Expected local transforms under `Furniture` (Unity coordinates)**

| Piece | localPosition (x, y, z) | rot Y |
|---|---|---|
| F_Stove | 0.000, 0.140, 0.000 | 0 |
| F_FuelBox | 0.000, 0.140, 0.630 | 180 |
| F_Altar | 0.000, 0.140, −2.669 | 0 |
| F_Avdar_L | 0.868, 0.140, −2.450 | 340.5 |
| F_Avdar_R | −0.868, 0.140, −2.450 | 19.5 |
| F_PhotoFrame | 0.904, 0.840, −2.554 | 340.5 |
| F_MorinKhuur | 1.624, 0.140, −2.236 | 324 |
| F_Deel | 2.088, 0.140, −1.752 | 310 |
| F_Bed_W | 2.298, 0.140, 0.000 | 270 |
| F_Saddle | 1.899, 0.140, 1.771 | 227 |
| F_AiragSack | 0.982, 0.140, 2.430 | 202 |
| F_Bed_E | −2.298, 0.140, 0.000 | 90 |
| F_Cupboard | −2.155, 0.140, 1.509 | 125 |
| F_WaterBarrel | −1.568, 0.140, 2.158 | 144 |
| F_Washstand | −0.937, 0.140, 2.507 | 159.5 |
| F_Rug_N | 0.000, 0.140, −1.525 | 0 |
| F_Rug_Center | 0.000, 0.140, 1.550 | 0 |
| F_Table | 0.000, 0.150, −1.450 | 0 |
| F_Stool_1 | 0.720, 0.150, −1.400 | 270 |
| F_Stool_2 | −0.720, 0.150, −1.400 | 90 |
| F_Stool_3 | 0.000, 0.150, −1.930 | 180 |
| F_TeaSet | 0.000, 0.500, −1.450 | 0 |

"West" and "East" in the names refer to the Blender/ger layout: the door is south. In Unity, F_Bed_W ends up at +X and F_Bed_E at −X. That is correct, so don't swap them.

## Step 8 (only if I ask): tune the look

If I say it looks too flat, too fuzzy, or too plastic, adjust the shared `LG_*` materials, not the textures or meshes:
- Not woolly enough up close: raise `Fibre Bumpiness` (up to 1.5) or `Fibre Contrast` (up to 0.4).
- Fibres look too big or too small: change `Fibre Tiles per Metre` (2 = about 6–30 mm fibres; 3 = finer).
- Edges glow too much or too little: `Fuzz (edge glow)` between 0.3 and 1.0.
- The felt look comes alive with warm, soft light from the side or behind, like the light through the toono. Tell me if the scene's lighting is flat and frontal; don't change scene lighting yourself.

## Don't

- Modify the files in this package.
- Scale the ger or the furniture, or move anything inside them.
- Replace the felt shader with another shader, or add normal maps, specular or metallic.
- Re-bake lighting.
- Add post-processing or change scene lighting without asking.
- Change `OVRUIPointer`, `BookInteraction` or any other existing script.
- Touch scenes other than the one I name.
- Add packages without asking.

When you're done, report:
- what you changed: files, scene, layers, materials
- the shader compile result
- the Verify output and the two screenshots
- anything you skipped or couldn't check
