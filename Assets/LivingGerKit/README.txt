LIVING GER KIT - needle-felt ger, stove, furniture, camp, tools, animals and wind

Needs: a Unity project that uses URP (made for Unity 6 / URP 17, Meta Quest 3).

1. Had an older LivingGerKit in Assets? Delete that folder first, and delete Ger_Living from your scene.
   (Keep a copy of anything you changed in them yourself.)
2. Drag this whole "LivingGerKit" folder into your project's Assets folder. Wait until Unity finishes importing.
3. Open your scene.
4. Click  Tools > Living Ger > Build Ger.
   This sets up the textures and materials, places "Ger_Living" in the scene, and saves a prefab in Prefabs/.
   The Console should say: "Ger built: 162 removable parts, 76 other pieces, 2 hands ready, ..."
5. Move Ger_Living where you want it. Don't scale it, and don't mark it Static.
6. Press Play. The ger is built step by step (86 seconds). After that the ropes and the cloth move in the wind.
   Don't want that at every start? Select Ger_Living > Building and turn off Play On Start.

WHAT IS IN Ger_Living
  LivingGer_GerKit   the ger, in removable parts
  LivingGer_Stove    the stove, in removable parts
  Furniture          20 pieces: beds, altar, chests, table and stools, rugs, saddle, deel, fiddle, airag sack ...
                     and the tea pot, which can be picked up and opened
  Camp               7 pieces: UAZ van, motorcycle, ox cart, argal
  Tools              49 pieces: everything else around the ger, from the corral to the shagai
  Wind               makes the ropes and cloth move
  Building           plays the building of the ger

  If the older versions of these pieces are in the scene (Household_Layout, LivingGer_Furniture), the menu turns them off.
  It doesn't turn off an older ger (LivingGer_Ger). Do that yourself.

BUILDING THE GER (animation)
  Select Ger_Living > Building.
    Play On Start         build as soon as the scene starts
    Step By Step          stop after every step and wait for Next
    Speed                 0.25 to 4
    Show Piles            show the parts lying beside and behind the ger from the beginning
    Controller Buttons    right controller: A = play / pause / next step, B = start again (off at first)
  In Play mode the same place has buttons: Previous, Play, Next, Start again, Finish, and a time slider.
  From a script or a UI button: Play, Pause, NextStep, PreviousStep, GoToStep, Restart, Finish (component Ger Build).
  Events: On Step (number of the step, 0 = floor) and On Finished. StepName(number) gives the name for a sign or a voice.

   1 Floor                   Shal                   6 Lining                Dotor burees
   2 Lattice walls and door  Khana, khaalga         7 Felt                  Tuurga, deever
   3 Pillars and crown       Bagana, toono          8 White canvas          Tsagaan burees
   4 Roof poles              Uni                    9 Outer ropes           Khayaavch, busluur
   5 Rope around the wall    Dotood oosor          10 Crown cover           Urkh
                                                   11 Stove and furniture   Zuukh, tavilga

  Nothing can be picked up while the ger is being built. Afterwards all parts work as before.
  The piles lie to the right of the door and behind the ger. Something of yours stands there? Move it, or turn off Show Piles.

WIND
  Two materials move in the wind: LG_Rope (all ropes) and LG_Fabric (all cloth).
  To change the wind, select Ger_Living > Wind: Strength, Gusts, Speed. Turn the object to change the direction.
  WIND_GUIDE.md lists every rope and cloth and how far each one moves.

IN VR
  Grip            pick up a part, or open a door / the ash drawer
  Grip + trigger  take a door or drawer off completely
  Let go near its place and a part snaps back.

STOVE
  Lift the lid off, then let go of the pot over the hole: it drops in.
  Open the fire door, then let go of argal at the opening: it stays inside (up to 3).
  To light a fire or start cooking, use the events on LivingGer_Stove > Stove Interaction.
  The cooking pot's lid goes along when you carry the pot. You can also lift it off.

TEA POT
  It is the red flask on the table. Grip the white lid and lift it off: there is milk tea inside.
  Let go of the lid near the top and it closes. Grip the flask lower down to carry it with its lid.

TAKING THE GER APART
  Parts come off in the real order: ropes, urkh, canvas, felts, lining, rope around the wall, roof poles, toono, walls, floor.
  To let people take anything at any time, clear the "Blocked By" list on the parts.


ANIMALS
  After Build Ger, click  Tools > Living Ger > Add Animals.  (The first run takes a while: 18 models to import.)
  The Console should say: "Animals added: 23, ..."
  It places 23 animals around Ger_Living, and turns off (doesn't delete) older versions of the same animals in the scene.

  Tied at the post   Horse (saddled)
  Left of the ger    Horse_Grey, Horse_Black, Horse_Dun, Foal
  Corral             Cow, Cow_Brown, Calf, Yak, YakCalf
  Right, behind      Camel, CamelCalf
  Meadow in front    3 Sheep, 2 Lamb, 2 Goat, 2 GoatKid
  By the door        Dog, Puppy

  The sheep is your own Sheep.fbx, joined into one mesh and scaled to 0.9 m. The other animals follow its style
  and are coloured from photos. All of them have a lying pose: the clip <Name>_LieDown_Idle.
  Every animal except the tied horse strolls, grazes, looks around and lies down inside its home circle.
  Young ones also hop, kick, bow and run.
  To change this, select an animal and look at Animal Roam: Home, Home Radius, Roams, Playful, Playfulness.
  The orange circle in the Scene view is its home.
  Moved a camp piece? Move its box too: Animals_Felt > Animal Field > Obstacles.
  Animals walk at ground height 0, or on the active Terrain if the scene has one.
