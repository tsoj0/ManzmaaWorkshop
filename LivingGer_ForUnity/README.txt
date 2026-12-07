LIVING GER FOR UNITY (needle-felt look)

This folder holds everything Unity needs for the living ger, made to look like a needle-felted
wool diorama:
  Models/     the ger and the furniture (FBX), with rounded, pillowy shapes
  Textures/   5 textures: 4 felted colour atlases + 1 wool-fibre detail map
  Shaders/    the "LivingGer/Felt" shader (fibres, soft wool shading, fuzzy edge glow)
  Reference/  pictures of how it should look
  CLAUDE_INSTRUCTIONS.md   the step-by-step task for Claude Code

To use it on another computer:
1. Copy this whole folder into your Unity project folder, next to the Assets folder (not inside Assets).
2. Open Claude Code in the Unity project folder.
3. Paste this:

   Follow LivingGer_ForUnity/CLAUDE_INSTRUCTIONS.md. Do Step 0 first and report what you find before changing anything.

Claude Code will ask you which scene the ger goes in and where to put it.
It will also check that the felt shader compiles before it builds the materials.
