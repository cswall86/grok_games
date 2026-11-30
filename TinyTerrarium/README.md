# Tiny Terrarium

A starting Unity project for a small cozy game: one glass jar on a desk. This folder is the Unity project. The rest of the repo can hold other games later.

The editor version is pinned in `ProjectSettings/ProjectVersion.txt`:

**Unity 6000.0.86f1** (Unity 6.0 LTS, changeset `08914fffc5c2`)

## Open it in Unity Hub

You need [Unity Hub](https://unity.com/download) and that exact editor. A newer Unity will offer to upgrade the project. Stay on 6000.0.86f1 so the project matches this folder.

1. Install Unity Hub.
2. In Hub, open **Installs**, choose **Install Editor**, then **Archive** (or go to the [6000.0.86f1 release page](https://unity.com/releases/editor/whats-new/6000.0.86f1)) and install **6000.0.86f1**. The modules Hub offers for Windows, Mac, and Linux players are enough. You do not need Android or iOS for this game.
3. In Hub, click **Add** → **Add project from disk**.
4. Select this `TinyTerrarium` folder (the one that contains `Assets` and `ProjectSettings`), not the folder above it.
5. Open the project. The first open imports packages that ship with that editor. Give it a few minutes. Unity may create `Packages/packages-lock.json`; that file records the exact package versions and is safe to commit. If Unity says it needs to restart to enable the Input System, click **Yes**.
6. The game scene is `Assets/Scenes/Jar`. If it is not already open, double-click it in the Project window. Press the Play button. You should see a desk, a glass-like cylinder (the jar), and a soil disc. Nothing is playable yet.

## What's in the project

- **Jar scene** (`Assets/Scenes/Jar.unity`). One fixed camera aimed at the jar, one directional light, a desk plane, a jar made from a cylinder with a transparent material, and a flat soil disc. It is the only scene in **File → Build Settings**.
- **Low-spec rendering** (`Assets/Settings/LowSpec_Pipeline.asset`). Universal Render Pipeline (URP) with realtime shadows off, HDR off, MSAA off, one main light, and no post-processing effects turned on. The quality setting in **Edit → Project Settings → Quality** is a single level called **Low Spec**, and it uses that pipeline. This is aimed at modest PCs and Steam Deck, with flat Simple Lit materials instead of detailed art.
- **Plant data** (`Assets/Scripts/PlantData.cs`). A data asset you can create with **Assets → Create → Tiny Terrarium → Plant**. Each one stores a display name, an id, how many growth stages it has, how many seconds each stage takes, the humidity range it likes (0 is bone dry, 1 is soaked), and a placeholder prefab or mesh.
- **Three sample plants** in `Assets/Data/Plants`: Cushion Moss, Tiny Mushroom, and Fern. The numbers are placeholders, not tuned gameplay. Each one points at a built-in Unity mesh (sphere, capsule, or quad) until real models exist. The prefab slot is empty.
- **Input**. The project uses Unity's Input System package, and **Active Input Handling** is set to **Input System Package (New)**. There is no player code yet, so nothing reads input.

Repo-level `.gitignore` keeps Unity's generated folders (`Library`, `Temp`, `Logs`, `UserSettings`, and the rest) out of git for this project and for future games. `.gitattributes` stores images, audio, models, and other binary files with Git LFS. Scenes, scripts, and these data assets stay as text. Before you add art or audio, install Git LFS and run `git lfs install` once on your machine.

## What's next

Not built yet, on purpose:

- Planting seeds
- Misting the jar and keeping each plant in its humidity range
- Growth in stages over real time
- New varieties when mature plants touch
- A snail
- Saving and loading the jar

A reasonable first step after this skeleton is a script that reads a `PlantData` asset and shows its placeholder mesh in the soil.
