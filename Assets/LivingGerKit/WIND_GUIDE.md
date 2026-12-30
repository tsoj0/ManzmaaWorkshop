# Wind: the ropes and fabrics

Two materials hold everything that moves in the wind.

| Material in Unity | Its slot in the model files | What is in it |
|---|---|---|
| `LG_Rope` | `M_Rope` | ropes, straps, bridle, horsehair |
| `LG_Fabric` | `M_Fabric` | canvas, felt covers, flag, blue scarves (khadag), clothes, curtain, drying meat |

Both use the shader `LivingGer/Felt Wind`. Everything else uses `LivingGer/Felt` and stays still.

## Turn it on

1. Click **Tools > Living Ger > Build Ger** (see `README.txt`). It makes both materials and adds an object called `Wind` inside `Ger_Living`.
2. Press **Play**. The wind blows only in Play mode.

## Change it

Select `Ger_Living > Wind`.

| Setting | What it does |
|---|---|
| Strength | 0 = calm, 0.5 = fresh breeze (the start value), 1 = steppe storm |
| Gusts | 0 = steady wind, 1 = strong waves of wind |
| Speed | how fast things swing |
| The blue arrow | the way the wind blows: turn the `Wind` object to change it |
| Wind Zone | optional: put a Unity Wind Zone here and the ropes and cloth follow it |

To move only the ropes or only the fabrics more, select the material `LG_Rope` or `LG_Fabric` and change **Wind: Sway** (ropes, hanging cloth, flag) or **Wind: Lift** (stretched cloth). 0 = still, 1 = as made, 3 = three times as much.

From a script:

```csharp
FindAnyObjectByType<LivingGerWind>().strength = 1f;   // storm
```

## What moves

The last two columns are the furthest any point moves, in cm, at Strength 0.5 and at Strength 1.

### Ropes: `LG_Rope`

| Object | What it is | Held at | 0.5 | 1 |
|---|---|---|---|---|
| `GER_Chagtaga` | rope hanging from the crown, inside | both ends | 1.6 | 3.3 |
| `GER_UrkhRope_1` to `_4` | ropes of the crown cover | crown cover, roof edge, bottom | 0.8 | 1.5 |
| `SM_AntennaPole_Rope` | guy ropes | pole and pegs | 2.2 | 4.4 |
| `SM_BortsLine_Rope` | line for drying meat | both stands | 2.1 | 4.2 |
| `SM_Bridle_Halter` | bridle on the tether line | the line | 6.7 | 13.5 |
| `SM_Clothesline_Rope` | washing line | both posts | 2.7 | 5.3 |
| `SM_HitchingPost_Rope` | tether line for horses | both posts | 3.4 | 6.8 |
| `SM_KhiimoriFlag_Hair` | horsehair on the flag pole | pole | 3.3 | 6.6 |
| `SM_LassoPole_Rope` | loop of the uurga | pole | 1.0 | 1.9 |
| `SM_Saddle_Straps` | stirrup straps | saddle | 3.5 | 7.0 |
| `SM_Whip_Lash` | lash | whip handle | 1.1 | 2.1 |
| `SM_WindTurbine_Rope` | guy ropes | mast and pegs | 0.7 | 1.5 |
| `SM_Zel_Rope`, `SM_Zel_FoalLine_Rope` | tether lines with loops | pegs | 3.8 | 7.6 |
| `GER_Belt_1` to `_3`, `GER_InnerBelt`, `GER_KhanaTie_1` to `_6` | belts, inner band and wall ties | tight all round | 0 | 0 |

### Fabrics: `LG_Fabric`

| Object | What it is | Held at | 0.5 | 1 |
|---|---|---|---|---|
| `GER_Urkh` | crown cover, a square folded into a triangle | four corners | 2.6 | 5.3 |
| `GER_Uudevch` | door cover, lying on the roof | lower end | 1.7 | 3.4 |
| `GER_Canvas_Roof_Front`, `_Back` | roof canvas | crown, edge, under the ropes | 0.9 | 1.7 |
| `GER_Canvas_Wall_E`, `_W` | wall canvas | under the belts, at the door | 0.8 | 1.5 |
| `GER_Skirt_E`, `_W` | green band at the bottom | upper edge | 0.6 | 1.3 |
| `SM_KhiimoriFlag_Flag` | wind-horse flag and its scarf | pole | 19 | 40 |
| `SM_Clothesline_Clothes` | washing | the line | 13 | 25 |
| `SM_Shelter_Curtain` | curtain of the animal shelter | upper edge | 12 | 25 |
| `SM_HitchingPost_Khadag` | scarves on the posts | knots | 12 | 24 |
| `SM_BortsLine_Meat` | drying meat | the line | 6.3 | 13 |
| `SM_HorseSkull_Rocks_Khadag` | scarf on the skull | knot | 5.5 | 11 |
| `SM_Zel_Khadag`, `SM_Zel_FoalLine_Khadag` | scarves on the pegs | knots | 4.7 | 9.5 |
| `SM_AaruulRack_Cloth` | cloth under the curds | the rack | 2.9 | 5.9 |
| `SM_LambPen_Felt` | felt over the lamb pen | the boards | 2.9 | 5.8 |
| `F_Altar_Khadag` | scarf on the altar | altar | 3.4 | 6.7 |
| `F_MorinKhuur_Khadag` | scarf on the horse-head fiddle | its neck | 2.5 | 5.1 |
| `F_Washstand_Towel` | towel | rail | 2.4 | 4.9 |
| `F_Deel_Robe` | deel on the wall | shoulders | 2.0 | 3.9 |

The four `F_` pieces are inside the ger, so they only stir a little.

`Wind` also turns two parts into the wind: the flag (`SM_KhiimoriFlag_Flag`) and the wind turbine (`SM_WindTurbine_Head`), and it spins the blades (`SM_WindTurbine_Rotor`).

These ropes and cloths never move: the felt and the lining under the canvas, the lashings on the ox cart, and everything on the animals.

## If something is wrong

| You see | Do this |
|---|---|
| Nothing moves | Press Play. Check that `Ger_Living > Wind` is switched on and Strength is above 0. |
| One thing doesn't move | It must use `LG_Rope` or `LG_Fabric`, and must **not** be marked Static. |
| Pink ropes and cloth | The shader didn't compile. The project must use URP. Read the first red line in the Console. |
| The wind blows the wrong way | Turn the `Wind` object until its blue arrow is right. |

## For a programmer, or Claude in the Unity project

Each point of these meshes carries its own wind mark in the **vertex colour**. Alpha says how it moves:

| Alpha | Kind | Red | Green | Blue |
|---|---|---|---|---|
| 1 | hangs loose: leans with the wind and swings | how far (1 = 0.5 m) | rhythm | 0 |
| 0 | flag: waves run along it | how far (1 = 0.5 m) | way from the pole (0) to the tip (1) | 0 |
| 0.3 to 0.7 | stretched cloth: lifts and settles | compass direction of the lift (1 = 360°, object space) | rhythm | how far (1 = 8 cm) |

- Points that are held have the amount 0. Where a rope and a cloth touch, both carry the same mark, so they stay together.
- White (1, 1, 1, 1) means "no marks" and stays still. Unity gives this to meshes without vertex colours.
- `LivingGerWind.cs` sets one global shader vector per frame: `_LivingGerWind` = (direction x × strength, direction z × strength, clock, gusts).
- The movement is the function `MoveInWind` in `Shaders/LivingGer_FeltWind.shader`. To use another shader, copy that function, read the vertex colour (`COLOR`), and call it in **every** pass, shadows and depth too. Otherwise the shadows stand still.
- To make your own cloth move, give it `LG_Fabric` and paint its vertex colours like the table above.
- The marks are made in Blender by `GerKit_Source/scripts/wind_marks.py` (ger) and by the tool scripts (tools, furniture).
- Cost: a few sines per vertex, nothing extra per pixel. There is no cloth simulation and no work per object on the processor.
