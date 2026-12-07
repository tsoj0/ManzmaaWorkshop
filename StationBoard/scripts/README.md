# StationBoard build scripts

These scripts rebuild everything in the `StationBoard` folder from scratch (v1, v2 and the felt v3). They find their files relative to this `scripts` folder, so the whole `StationBoard` folder can be moved to another computer.

Tested with Blender 5.3. In the commands below:
- `<blender>` is the path to your Blender executable. On macOS it's `Blender.app/Contents/MacOS/Blender`.
- Run them from inside this `scripts` folder.

## 1. Ornament textures
```bash
python3 ornament_svg.py ../Textures/SVG
```
```bash
<blender> -b --factory-startup --python raster_svg.py -- ../Textures/SVG ../Textures
```
- `ornament_svg.py` draws the motifs as SVG. These are original designs based on ugalz, ulzii, alkhan khee, the tile, the drawer panel and the column vine.
- `raster_svg.py` turns them into 2048 px PNGs, plus `_Height` and `_Normal` (OpenGL, +Y up) maps. It runs inside Blender because it needs numpy.
- It writes `T_Ornament_Atlas` (the one the board uses), the single-motif textures and `T_Medallion_Placeholder`.

## 2. Board model
```bash
<blender> -b --factory-startup --python run.py -- build_station_board_v2.py
```
- Writes `StationBoard_v2.blend`, `StationBoard_v2.fbx` and `Previews/StationBoard_v2_preview_*.png`.
- It overwrites the existing files. To write somewhere else, set `STATIONBOARD_OUT=/some/folder` before the command.
- `build_station_board_v1.py` rebuilds the old plain version into `v1/` the same way.
- `run.py` runs a build script and prints its stats (triangles, empties, dimensions) as `RESULT_JSON`.

## 2b. Felt version (v3, needle-felted wool look)
```bash
<blender> -b --factory-startup --python felt_textures.py -- ../Textures
```
```bash
<blender> -b --factory-startup --python run.py -- build_station_board_v3_felt.py
```
- `felt_textures.py` makes the wool textures (about 1 minute). It imports the motif shapes from `ornament_svg.py`, so keep the two scripts together.
  - `T_Felt_Fibers` and `T_Felt_Fibers_Normal`: a tileable matted-fibre tile.
  - `T_Felt_Fuzz`: the loose-fibre mask for the fuzz shell.
  - `T_Felt_Ornament_Atlas` (+ `_Height`, `_Normal`): the ornaments as wool appliqué, in the same atlas layout as v2.
- `build_station_board_v3_felt.py` writes `StationBoard_v3_Felt.blend`, `StationBoard_v3_Felt.fbx` and `Previews/StationBoard_v3_Felt_preview_*.png`.
  - Same size, screen, title field and mount empties as v2.
  - It adds `Board_Fuzz`, the transparent fuzz shell.
  - Previews render in Cycles. They use the GPU and fall back to the CPU if it runs out of memory, about 2–3 min per image on the CPU.
  - Optional settings:
    - `STATIONBOARD_CPU=1`: force the CPU.
    - `STATIONBOARD_SAMPLES=48`: quicker, noisier.
    - `STATIONBOARD_SHOTS=34`: render only some previews (`front`, `34`, `toolzone`).
    - `STATIONBOARD_FUZZ=0`: render without the fuzz shell.
- In Unity the board uses the living-ger furniture's shared `LivingGer/Felt` shader. The `T_Felt_Fibers*` textures are for these Blender previews only.
  - `../Unity/FeltFuzz.shader` is for the optional fuzz shell.
  - `../Unity_StationBoards_Instructions.md` (Step 3) has the material settings.

## 3. Layout checks against the living-ger furniture
```bash
<blender> -b ../../LivingGer/LivingGer.blend --python ring_search.py
```
- `ring_search.py` finds clash-free positions for the 8 boards around the furniture. It uses `ring_geom.py`.
- `ring_check.py` checks a fixed list of positions.
- `furn_extents.py` prints where each furniture piece sits around the wall.

The final layout is in `../Unity_StationBoards_Instructions.md`, Step 6.
