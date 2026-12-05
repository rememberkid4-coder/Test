# GAPE

A multiplayer VR horror game for Meta Quest (Unity 6, URP, OpenXR). You move like a gorilla: there is no stick movement,
you push yourself along the ground and up trees with your hands. It is night in a pine forest and you have one torch.
Something with long arms and no legs lives here. It walks on its hands like you do.

## How it plays

- **Lurk.** It stays far off and only crosses between trees where you aren't looking.
- **Peek.** It leans out from behind a trunk once you look away. Look straight at it, or put the torch on it, and it
  snaps back, then later picks another tree, closer and off to your side.
- **Dread.** Your heartbeat speeds up and your controllers pulse with it. The wind goes quiet when it is near. The torch
  flickers and dies. You hear breathing behind you, and when you turn round it bolts. The torch cuts out, and when it
  comes back on the thing is standing in the beam.
- **Hunt.** After enough peeks it comes for you. It sprints while you look away, darts trunk to trunk while you watch,
  aims at where you're heading and leaps when you climb.
- **Death.** It grabs you, lifts you, and slams you into the nearest tree until you're dead. Then it pins you to the bark
  and bites until the picture cuts to black. You wake up at the board.

Multiplayer supports up to 6 players. The host runs the monster. Everyone sees each other's bodies, hands and torch
beams, and hears each other die.

## Setup (once)

1. **Open the project.** Clone this repo and open the folder in Unity Hub (Add > select folder), using Unity 6000.0 LTS.
   `Packages/manifest.json` installs every package automatically.
2. **Set up the project.** Run **GAPE > Setup Project**. It creates URP and sets Android, OpenXR and Meta Quest. This
   replaces steps 3–5 below, which are kept only as a reference.
3. **Install packages.** Window > Package Manager > + > *Add package by name*, then add each of these:
   | Package | Version |
   |---|---|
   | com.unity.netcode.gameobjects | 2.14.0 |
   | com.unity.services.multiplayer | 2.4.1 |
   | com.unity.transport | 2.7.5 |
   | com.unity.xr.management | 4.7.0 |
   | com.unity.xr.openxr | 1.19.0 |
   | com.unity.inputsystem | 1.20.1 |
   | com.unity.cloud.gltfast | 6.20.0 |

   When asked to enable the new Input System backend, say yes. GAPE works with either input backend.
4. **Set up XR.** Edit > Project Settings > XR Plug-in Management. On the **Android** tab, tick **OpenXR**, then under
   OpenXR add the **Oculus Touch Controller Profile** and tick **Meta Quest Support**. Set Render Mode to
   **Single Pass Instanced**. All GAPE shaders support it.
5. **Set up the build.** File > Build Profiles > Android > Switch Platform. In Player settings, set Minimum API Level 32,
   Scripting Backend IL2CPP and Target Architectures ARM64.
6. **Enable online play (optional).** Edit > Project Settings > Services, then link a Unity Cloud project. In the Unity
   Cloud dashboard, enable **Relay** and **Lobby** for that project. Without this the game still runs solo, and the board
   shows "ONLINE UNAVAILABLE".
7. **Build the scene.** Wait for the models in `Assets/GAPE/Models` to import, then run **GAPE > Build Everything**. It
   creates the materials, the player and monster prefabs, the forest of 320 trees with colliders, the board, the
   lighting, fog and post-processing, and saves `Assets/GAPE/GAPE.unity` into the build list.
8. **Run it.** Press Play in the editor (desktop test mode), or Build And Run to a Quest.

## Cloud build (no PC needed)

GitHub builds the Quest APK for you with [GameCI](https://game.ci). The workflow is `.github/workflows/build-quest.yml`,
and it uses Unity 6000.0.86f1. You only need a browser, and the Quest browser works.

**1. Get a Unity licence file (one time).** GameCI needs a `.ulf` file, which only Unity Hub can create.
- On any computer: install Unity Hub, sign in, go to Preferences > Licenses > Add > *Get a free personal license*. Then
  add the file as a secret (step 2). The file is at:
  - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
  - Mac: `/Library/Application Support/Unity/Unity_lic.ulf`
- With no computer, use a Codespace. No typing in a terminal is needed:
  1. On GitHub: **Code > Codespaces > Create codespace on main**. If you already have an older GAPE Codespace, delete
     it first, so the new one picks up the latest setup.
  2. Wait about 5 minutes for setup. Open the **Ports** tab, then **6080** (password `gape`). Unity Hub opens there by
     itself; it can take a minute to appear.
  3. Sign in to Unity Hub. If the Quest keyboard won't type on the desktop, open the sidebar on the desktop's left edge
     and paste into its clipboard box, then right-click > Paste in the field. Then go to the gear icon > Licenses >
     Add > *Get a free personal license*.
  4. Open port **8080**. When the licence is ready, the page shows it. Tap **Select all**, then copy it.
  5. Delete the Codespace afterwards. It uses free monthly hours.

**2. Add repository secrets.** Go to Settings > Secrets and variables >
Actions > New repository secret, and add:
- `UNITY_LICENSE`: the whole contents of the `.ulf` file
- `UNITY_EMAIL`: your Unity account email
- `UNITY_PASSWORD`: your Unity account password

**3. Build.** Go to Actions > **Build Quest APK** > Run workflow. A build takes roughly 30–60 minutes the first time and
is faster later, because the build cache is reused. When it's done, open the run and download the
`GAPE-quest-apk-N` artifact. It's a zip containing `GAPE.apk`. Every push to `main` also starts a build.

**4. Install on the Quest without a PC.**
1. In the Meta Horizon phone app, turn on Developer Mode (you need a free Meta developer account).
2. Connect the Quest to an **Android** phone with a USB-C cable.
3. Install the APK with **Bugjaeger** (Play Store). It shows up in the headset under Library > Unknown Sources.

**If a build fails,** open the failed run, then the **Build** step, and search the log for `[GAPE]` or `error`. Paste that
part to whoever is fixing it.

The CI build calls `Gape.EditorTools.GapeCI.BuildQuest`, which does the following. The same steps are on the GAPE menu as
**Setup Project**.
- Creates a Quest-tuned URP asset.
- Sets Android to IL2CPP, ARM64, API level 32, Vulkan and linear colour.
- Turns on OpenXR with Meta Quest support and the Touch controller profile, in single-pass instanced mode.
- Runs Build Everything.
- Applies OpenXR's automatic validation fixes.
- Builds the APK.

## Controls

| Action | Quest | Desktop test mode |
|---|---|---|
| Move | Push the ground or bark with your hands | WASD (Shift to run) |
| Turn | Right stick, 45° snaps | Hold right mouse and move |
| Torch on/off | Y or B | F |
| Board keys | Poke with a finger | Left click |

**The board** (in front of you at spawn) has these keys:

| Key | What it does |
|---|---|
| Letters, digits, DEL | Type a join code. |
| JOIN CODE | Join the session with that code. |
| QUICK JOIN | Join any open forest, or create one. |
| CREATE PRIVATE | Make a forest that only people with the code can join. |
| LEAVE | Leave the session. |
| START NIGHT / END NIGHT | Host only. Starts or ends the night. |
| EYE − / EYE + | Change how low your body sits. |

## Layout

- `Assets/GAPE/Scripts`: game code (namespace `Gape`, assembly `Gape`).
  - `Core`: tuning, input, collision.
  - `Player`: gorilla locomotion, torch, fear, overlays, gore.
  - `Monster`: AI brain, rig and IK.
  - `Net`: Netcode sync, Sessions.
  - `Lobby`: the board.
  - `Audio`: everything is synthesized at startup, with no audio files.
  - `World`: the forest.
- `Assets/GAPE/Editor/GapeBuilder.cs`: the one-click scene and prefab builder.
- `Assets/GAPE/Shaders`: the overlay, torch beam, lens glow, beam dust and blood shaders.
- `Assets/GAPE/Models`, `Assets/GAPE/Textures`: the models and the ground textures.
- `Tools/prep_models.py`: how `Pines.glb` and `OldTree.glb` were cut out of the original Sketchfab files.
- All gameplay numbers are in `Scripts/Core/Tuning.cs`.

## Status

- **Checked.** All C# (game and editor builder) compiles against the real Netcode for GameObjects and Unity Transport
  sources, against the Unity engine and editor reference assemblies, and against API stubs checked line by line against
  the URP 17, Input System and Multiplayer Services sources. It compiles with both input backends.
- **Cloud build.** The workflow and `GapeCI.cs` have never run. The first runs will likely need fixes.
  `GapeCI.cs` was compile-checked against XR Management, OpenXR and URP signatures taken from their real sources. Three
  Unity 6-only player-setting APIs could only be confirmed by reading the OpenXR source that uses them.
- **Not yet checked.**
  - It has not been opened in the Unity editor, built for Quest, or played. Expect a first round of in-editor fixes.
  - Shaders, the glTFast import, and the scene builder's output have only been checked by reading them.
- **Tuned on the WebXR version only.** The gameplay numbers were tuned there. Torch brightness, fog density, post-FX and
  glove offsets have not been tuned on a headset.
- **Not ported** from the web version: finger injuries and bandaging.

## Credits

- **Gape** and **Survivor** models: the author's own.
- ["[Horror game] Flashlight"](https://sketchfab.com/3d-models/horror-game-flashlight-download-game-ready-a8def4fb92ee4b3383726d053ff0f0e1)
  by Wenedi (^-^)/, CC Attribution.
- ["Seamless Muddy Forest Ground PBR Texture"](https://sketchfab.com/3d-models/seamless-muddy-forest-ground-pbr-texture-bce20d03c0a44d8285fa566c9fb3fbde)
  by d0ggo, CC Attribution.
- ["Scots Pine Trees Set"](https://sketchfab.com/3d-models/scots-pine-trees-set-422b961ff3d14e7baa7e9077572b2247)
  by Maksim Batyrev, CC Attribution.
- ["Old tree"](https://sketchfab.com/3d-models/old-tree-3cb4d59eb4844dc4802480e9ee53785e) by evolveduk, CC Attribution.
