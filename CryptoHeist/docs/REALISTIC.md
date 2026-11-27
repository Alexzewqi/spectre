# Making Crypto Heist look realistic

The game ships with free low-poly models so it runs out of the box. A realistic look needs three
things that have to be done in the Unity editor with assets you choose. The game is set up so each
one plugs in without touching code.

1. A modern render pipeline with post-processing (the biggest single change).
2. Your own lighting and camera.
3. Realistic models for characters, cars, buildings and guns.

Do them in this order and press Play after each step, so you can see what each one buys you.

## 1. Switch to the Universal Render Pipeline (URP)

URP is the supported choice. HDRP looks better still, but the game's glow and beam shaders are not
written for it yet.

1. **Window > Package Manager**, switch the list to **Unity Registry**, install **Universal RP**.
2. In the Project window: **Create > Rendering > URP Asset (with Universal Renderer)**.
3. **Edit > Project Settings > Graphics**: drag that asset into **Scriptable Render Pipeline Settings**.
   Do the same in **Project Settings > Quality** for the quality level you use.
4. **Window > Rendering > Render Pipeline Converter**: choose *Built-in to URP*, tick
   *Material Upgrade*, run it. This fixes any pink materials.
5. Select the *Universal Renderer* asset created in step 2 and **Add Renderer Feature >
   Screen Space Ambient Occlusion**. This adds the soft contact shadows that make scenes look grounded.
6. On the URP asset: turn on **HDR**, set **Anti Aliasing (MSAA)** to 4x, raise **Shadow Resolution**
   to 4096 and **Cascade Count** to 4.

## 2. Your own camera, sky and post-processing

Open `Assets/Scenes/Game.unity` and create an empty object named exactly **`Environment`**. The game
keeps everything under it and uses it instead of its own basic camera and sun.

Inside `Environment` add:

- **Camera**, tagged `MainCamera`. In its inspector tick **Post Processing** and set
  **Anti-aliasing** to SMAA or TAA.
- **Directional Light** (the sun): soft shadows, intensity around 1.5 to 2, warm colour, low angle
  for long shadows.
- **Volume > Global Volume**, with a new profile and these overrides:
  - *Tonemapping*: ACES
  - *Bloom*: threshold about 0.9, intensity about 0.4
  - *Color Adjustments*: a little contrast and saturation
  - *Vignette*: about 0.25
  - optionally *Depth of Field* and *Film Grain*
- A sky: **Window > Rendering > Lighting > Environment**, assign an HDRI skybox material. Free HDRIs:
  Poly Haven (polyhaven.com, CC0). Then press **Generate Lighting** once.

The game moves this camera itself (third-person follow), so its position in the scene does not matter.

## 3. Realistic models

Put assets in `Assets/Resources/Custom` using the names listed in that folder's `README.md`.
Whatever you add replaces the low-poly version; whatever you leave out keeps it.

### Characters and animations (free): Mixamo

Mixamo (mixamo.com, free with an Adobe account) has realistic rigged characters and animations.

1. Pick a police or SWAT style character for cops and a different one for robbers.
2. Download each as **FBX for Unity**, *With Skin*. Save them as `Cop.fbx` and `Robber.fbx` in
   `Assets/Resources/Custom`. Add `Cop_1` .. `Cop_4` / `Robber_1` .. `Robber_4` for variety.
3. With one character selected in Mixamo, download four animations as **FBX for Unity**,
   *Without Skin*: an idle, a walk, a run and a death. Tick **In Place** for the walk and run.
   Save them as `Idle.fbx`, `Walk.fbx`, `Run.fbx`, `Death.fbx` in `Assets/Resources/Custom/Anim`.
4. In Unity select every one of those files, **Rig tab > Animation Type: Humanoid > Apply**.
   For the walk and run files also tick **Loop Time** on the Animation tab.

The game finds the bones through the humanoid avatar, blends the four clips by movement speed, and
aims the arms and gun itself.

### Cars, buildings, guns

Any model works as long as it faces +Z. Sources:

- **Unity Asset Store**: filter by *Free* and search for city, building, car or weapon packs.
  Assets you claim appear under **Package Manager > My Assets**.
- **Sketchfab**: filter by *Downloadable* and a CC0 or CC-BY licence. Download as FBX.
- **Poly Haven**: CC0 props and textures.

Rename (or make a prefab named) `Car_Police`, `Car_1`, `Building_1`, `Gun_Rifle` and so on, and drop
them in `Assets/Resources/Custom`. Check each pack's licence before you publish a build.

## What will still look basic

- The vault, police station and hideout interiors are simple generated walls.
- Mining rigs, turrets, ATMs and player-built walls are generated models.
- The ground is flat-coloured asphalt and pavement.

Those need custom work in code; say which one bothers you most.

## If something looks wrong

- **Everything pink**: run the Render Pipeline Converter again (step 1.4).
- **A character stands in a T-pose**: its file is not set to Humanoid, or the `Anim` files are missing.
- **A character or car faces backwards**: rotate it 180 degrees inside a prefab and use the prefab.
- **No bloom or colour grading**: the camera under `Environment` needs **Post Processing** ticked.
