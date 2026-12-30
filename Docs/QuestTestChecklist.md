# Quest 3 test checklist: Manzmaa's Workshop (hook-flow)

For one full run on a Quest 3 build of `Scene1`, standing, in a clear play space of about 2 × 2 m.
Tick each box, and write down anything odd next to it (what you did, where you stood, what you saw).

Before you start:

- [ ] The build is the current `hook-flow` commit, with the light baked through
      **Tools > Manzmaa > Bake Light (Bare And Covered Ger)** (not the Lighting window).
- [ ] **OVR Metrics Tool** is on (frame rate, GPU and CPU level, and if you can, app GPU time), so the numbers
      can be written in the table at the end.
- [ ] Battery above 50 %, the headset not already warm (heat throttles the GPU and spoils the numbers).

---

## 1. Arrival (bare ger)

- [ ] It fades in from black, inside the ger frame. You can see the open sky through the lattice and roof poles.
- [ ] Manzmaa stands by the frame, looks worried and glances at the empty walls.
- [ ] After about 8 s she looks at you and the control tutorial starts (or press a trigger earlier to start it).
- [ ] The music fades in; no click or jump in volume.
- [ ] **Skip** at any moment ends both the arrival and the tutorial at once, and the HUD (Previous / Restart / Next) appears.

## 2. Tutorial and shearing

- [ ] The tutorial's pages and pointer work with both hands.
- [ ] Manzmaa moves to the sheep only while you are looking away (she never pops in front of you).
- [ ] Shearing works; the wool counter and stickers show.
- [ ] Every cut plays the clipper sound and a short buzz in the right controller.
- [ ] Once the tutorial ends, the instruction strip says to shear with the clippers in your right hand, and it is readable when looking down at the sheep.
- [ ] Leaving shearing: Manzmaa turns hopeful.
- [ ] Frame rate stays at the target the whole time, also when you face the sheep and the door (see "Heavy parts", item 1).

## 3. Beating

- [ ] Manzmaa is at the beating spot, hopeful.
- [ ] Beating works; the good sticker shows at the end.
- [ ] The instruction strip says to hit each clump with the sticks, and goes away once the last clump is beaten.
- [ ] The old "the work is over, open the book" message does **not** appear (it is hidden on purpose).

## 4. Felting: every step reached while standing at the table edge

Stand where the felting start puts you, at the near edge of the table. Don't step around the table or lean over it.
For each step, tick it if you could do it **without bending down to the floor, kneeling, or touching anything real**.

- [ ] The table is at a comfortable working height (0.8 m by default). If not, note the height that would suit you.
- [ ] 1 Lay wool: the felt is 1.8 × 1.35 m. All 9 squares fill up, also the far row: wool let go over the felt snaps to the nearest free square, so you never have to reach the far edge (stepping along the table is fine too). The wool stays dry and fluffy.
- [ ] 2 Wet the wool: the water bottle is in reach and pours over the wool; the wool flattens as the bar fills.
- [ ] 3 Roll: the rod is in reach and finishes rolling by itself part-way.
- [ ] 4 Water the roll: the bottle reaches the roll.
- [ ] 5 Wrap: the wrap handle is above the table edge, not on the surface.
- [ ] 6 Drag: the fade moves the roll onto the grass and you in front of it; the rope is at hand height; dragging works;
      the fade brings you back to the table afterwards.
- [ ] 7 Unroll: the handle is in reach.
- [ ] 8 First fold: the fold edge is easy to grab (it sits above the felt), and the fold finishes by itself part-way.
- [ ] 9 Second fold: same as the first.
- [ ] The instruction text for each step shows above the table, readable when looking down.
- [ ] The sky clouds over a little with each step: clear at step 1, dark grey by step 9, the clouds growing to 1.5x and coming down 20% lower (the lowest about 14 m up).
- [ ] Manzmaa stays out of the way (at least about 1 m from anything you need to grab).

Height note: the table height is **Height** on the `FeltingTable` component (0.8 m). **Fit To Player** sets it from your eye height instead.
Write down your height and what felt right: ______

## 5. Ending

- [ ] After the second fold Manzmaa turns happy, and the felt lifts off the table and fades.
- [ ] Fade to black; you reappear in front of the ger door, facing the ger, with Manzmaa by the door.
      The move is comfortable (no lurch, you're not facing away).
- [ ] The felt cover goes on in pieces: walls, then roof, then the toono cover (about 8 s).
- [ ] Rain starts everywhere around you, also when you look away from the ger. It looks light, not like a wall.
- [ ] The ger stays dry: drops stop on the roof, and nothing falls next to the felt walls or in the doorway (from outside and from inside).
- [ ] The rain sound fades in; it sounds like rain (a wash with small drops pattering), not like loud static. (It's a placeholder, to be replaced with a real clip.)
- [ ] Fade again; you're inside, facing the stove. The fire flickers at the stove's fire door, smoke rises from the chimney
      outside the roof, steam rises from the pot and the tea set.
- [ ] Inside, the rain sounds muffled, as if hitting the felt roof. Walk out of the door: it gets clearer again.
- [ ] Manzmaa is inside and happy.
- [ ] About 5 s later the big end **Restart** button appears, with "Press Restart to begin again." on the strip below it (not covering it).
- [ ] Pressing **Next** during the ending does nothing harmful.

## 6. Previous / Restart / Next everywhere

- [ ] After every Previous / Restart, the strip shows the right instruction for the part you land in (nothing during the intro tutorial).
- [ ] **Restart** after the end: back to the very start. The ger is bare, the sky clear, no rain or rain sound, no fire,
      Manzmaa worried at the frame, the felting table reset, you at the start spot, and the arrival plays again.
- [ ] **Restart** during the ending (for example while the cover goes on): back to the start of felting, clear sky, bare ger, no rain.
- [ ] **Previous** during the ending: back to beating, everything as above.
- [ ] **Previous** from shearing: back to the arrival.
- [ ] **Restart** in each phase restarts that phase only.
- [ ] **Next** skips one felting step at a time, and after the last fold it plays the ending.
- [ ] After any of these, Manzmaa is at the right place with the right mood (worried at the start, hopeful from shearing on, happy after felting).

## 7. Comfort

- [ ] Every fade is smooth: no flash of the old view before the new one, and no frame where you see through the floor.
- [ ] Nothing moves the camera while you look around (only fades move you).
- [ ] No flicker or shimmer on the lattice walls, the rain or the grass.
- [ ] No text, speech bubble or voice from the new story parts (they are only empty hooks for now).

---

## Heavy parts to watch on Quest

Measured in the editor on 2026-12-21, from where the player stands in each part, in 8 directions.
"Draws" counts each object and material separately; the real number on Quest can be lower (the SRP Batcher makes them cheaper, not fewer).
These are estimates. Quest numbers from OVR Metrics are the real test.

| Part | Worst view | Triangles | Draws (est.) |
|---|---|---|---|
| Arrival / shearing | facing the door and sheep | ~365k | **~1050** |
| Beating | facing the door | ~270k | ~160 |
| Felting (all steps) | facing the ger | ~175–195k | ~100–155 |
| Ending, rain outside | facing the ger | ~245k | ~165 |
| Ending, inside | facing the door | ~250k | ~160 |

What may be heavy, most likely first. Nothing has been changed; each is a suggestion to decide on after the Quest run:

1. **The sheep's wool patches: about 850 separate objects** (`Shear` > sheep `Armature/Baze`). They are what make the arrival and
   shearing views about 1050 draws, against about 160 once the wool is gone. If shearing runs below the target frame rate,
   this is the first place to look. Possible fixes: GPU instancing on the patch material, or fewer, larger patches.
2. **Bloom post-processing** (Global Volume, on `CenterEyeAnchor`). Post-processing on Quest adds a full-screen pass for each eye
   and costs GPU time all through the run. It's subtle here (intensity 0.35). Turning it off is the cheapest GPU win if the frame rate is tight.
3. **Real-time sun shadows** (Balanced quality: soft, 1024, up to 50 m), and **about 145 objects in `Environment` that are not
   marked Static**, so they cast real-time shadows instead of using the baked ones. Possible fixes: mark them static and re-bake, or shorten the shadow distance.
4. **The overcast sky dome** (see-through, covers the whole sky once felting starts) plus the clouds (about 47k triangles in view).
   It only draws where the sky shows, so it should be fine; watch the frame rate when looking up during felting and the ending.
5. **Rain, fire, smoke and steam**: up to about 250 particles at once, all small and unlit. Expected to be light. If the rain looks too heavy
   or costs too much, lower **Max Particles** on `GerEnding/Rain/RainAround`.
6. **Foveated rendering**: the Meta foveation feature is on in OpenXR, but nothing in the project sets a foveation level.
   Check in OVR Metrics whether foveation is active; if not, setting it to Medium saves GPU time at the edges.

Settings checked and fine for Quest 3: Android on Vulkan first, ARM64, IL2CPP, ASTC textures, linear colour, OpenXR single-pass
instanced rendering, MSAA 4×, no HDR, no depth or opaque texture, SSAO off, no real-time point lights (the inside fill light is baked),
one 2048 × 2048 lightmap, 8 audio sources.

## Numbers from the Quest run

| Part | FPS (target 72) | GPU level | App GPU time | Notes |
|---|---|---|---|---|
| Arrival | | | | |
| Shearing, facing the sheep | | | | |
| Beating | | | | |
| Felting, laying wool | | | | |
| Felting, looking up at the clouds | | | | |
| Ending, rain outside | | | | |
| Ending, inside by the fire | | | | |

## New since 2026-12-27: Manzmaa the guide, five sheep, milk tea

- [ ] Manzmaa's bubble is easy to read, inside and outside; it never sits behind a ger post or a barrel. Looking away: the HUD strip shows the line.
- [ ] She follows you outdoors and does not get in the way of shearing.
- [ ] Every sheep can be shorn. Walking up to a smooth sheep: is the change to loose tufts disturbing? Any stutter?
- [ ] A sheep counts with 10 or fewer tufts left; after the fifth sheep it goes on to beating.
- [ ] Frame rate with several half-shorn sheep in view.
- [ ] Argal: pick up near and from a distance, six into the basket; dropped pieces lie on the grass.
- [ ] Stove: three argal in the door, match, pot on top. Water, dry tea, milk, salt pour when tipped.
- [ ] Table: pot into the teapot, teapot into both bowls, lift your bowl to your mouth. Does drinking react at the right distance?
- [ ] Next, Previous and Restart in every part of the tea.
- [ ] Grip button: point at a sheep right before shearing ends, then in felting grab the wool, the rod and the rope handle (this used to block every grab).
- [ ] Wool in the basket, in the hand and on the felt is big enough; the bigger basket is within reach.
- [ ] Manzmaa sits well on her stool and drinks at the table.
- [ ] The stove opens to the right side of the ger; the argal door is easy to reach past the post.

## New since 2026-12-27: the Living Ger Kit models

The kit's models replace the old ger, furniture, stove and camp; new are the aaruul rack, khiimori flag, fuel canisters, horse skull,
bones, extra rocks, a saddle on the rack, 18 animals and the wind. Setup menus: Tools/Manzmaa/Living Ger Kit (1 to 4), then
Set Up Ger Cover, Build Milk Tea Ending, Build Outhouse Pits, and the light bake.

- [ ] Frame rate outside, looking at the camp from the ger's door (the new camp has about twice the triangles of the old one; the animals add about 80k).
      If it is too low, first switch off some of `Animals_Felt`, then the van and the motorcycle (28k and 20k triangles).
- [ ] Frame rate inside the ger, facing the beds and the cabinets.
- [ ] Both door leaves open and close together with one tap, and you can walk through.
- [ ] The felt, canvas, belts and ropes go up one after another at the end, with nothing popping or left hanging.
- [ ] Stove: the pot sits in the hole, the argal goes in at the open door, the door itself is not in the way of your hand.
- [ ] Ropes, clothes and flag move calmly in the wind; no flicker.
- [ ] Animals stay out of the ger, the pens' fences and the work places. The big ones can't be walked through.
- [ ] Tap the new things: each shows its card.

## New since 2026-12-29: the ger is built in front of you

This replaces section 1 and the first steps of section 5.

- [ ] Start: no ger, no dark spot on the ground. The animals, the container (far left) and the wooden things of the camp are there.
- [ ] Manzmaa (on your right): "Look, this is how our ger is built." The container opens, the frame's parts fly out of it.
- [ ] It stops at the bare frame, the container closes: "Oh no! We don't have the felt!", then the "Let's help Manzmaa" button.
- [ ] After the second fold: lining, felt, canvas, ropes, crown. Then the ger's doors open, the furniture appears inside and settles, the rest of the camp flies out of the container.
- [ ] Then the doors close and the argal step starts; the basket comes last.
- [ ] Nothing that flies comes uncomfortably close to your head.
- [ ] Rain: camp, ground and ger are as dark as the sky. While felting they get darker bit by bit, without a jump.
- [ ] **Next** during the second half shows the finished ger and camp at once.
- [ ] Frame rate: the white canvas, and the furniture and camp coming at the same time.
