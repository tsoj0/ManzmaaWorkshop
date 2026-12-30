SHEEP FOR BLENDER

Open Blender, File > Import > FBX (.fbx), and choose Sheep.fbx.
Keep the Textures folder next to it.

Sheep.fbx
- Cube: the sheep's body, with its skeleton (Armature)
- WoolPatch_001 to WoolPatch_180: every wool patch is its own object, attached to a bone,
  so it moves with the sheep
- Two animations, 4 seconds each at 60 frames per second: Walk and Idle.
  Choose them in the Action Editor (or the list of actions) on the Armature.
  They play on the spot; the sheep doesn't move forward by itself.
  Set the scene to 60 fps for the right speed.

Materials
- Sheep_Body: colour from Textures/Sheep_Body.png (also packed inside the FBX), roughness 0.95
- Sheep_Wool: plain light grey, sRGB 186 188 189 (hex BABCBD), roughness 0.95

Textures
- Sheep_Body.png: the body colour
- Felt_Detail.png: optional, for a felt look. Load it as Non-Color. Red and green are the bumps
  (normal X and Y), blue is the lightness of the fibres, alpha is large soft spots.
  In the workshop it is laid over the model from all sides (box projection), not with the UVs.
