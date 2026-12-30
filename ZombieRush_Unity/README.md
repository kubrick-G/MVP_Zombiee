# Zombie Rush Unity MVP

Unity 6.7 LTS project. The core game uses built-in Unity APIs and geometry; optional imported free Asset Store visuals are used when present and fall back to primitives when absent. Imported asset packs are excluded from the Git repository.

Open this folder with Unity `6000.7.1f1`, open `Assets/Scenes/ZombieRush.unity`, and press Play. The runtime bootstrap creates the game world automatically. Zombie spawning is currently disabled for environment review.

Controls: WASD move, Shift sprint, E hide/interact/heal, left click shoot, Esc release mouse.

Current environment-review Windows player: `BuildOutput_SolidPillars/ZombieRush_Unity.exe` (keep its `_Data` folder beside it). The main house garage is enterable from the living area and contains an uncluttered workbench, shelves, ladder, extinguisher and spare tires. Porch pillars and garage support legs now have solid collision. Five models from the free Unity Asset Store **Workplace Tools** pack appear on the workbench when imported. To restore these visuals from this source repository, import Workplace Tools and House Interior - Free through your own Unity Asset Store account; the editor setup scripts then save build-safe references and convert Workplace Tools materials to the built-in Standard shader. The package files and local player builds are excluded from Git. The game falls back to procedural garage equipment if the pack is absent.
