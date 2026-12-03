# PSX Submarine Interior Kit - FREE SAMPLE

8 models from the **PSX Submarine Interior Kit** by Zenthrall Games, free to use in your projects.
Low poly, PS1 style, point-filtered 256 px textures, 1 unit = 1 m.

| Model | What it is | Triangles | Animated |
|---|---|---:|---|
| `SM_Hull_Curved_Lower_A` | Lower-deck pressure hull wall, 2 m module, painted | 3,824 | - |
| `SM_Deck_Floor_Lower` | Lower deck tread-plate floor | 532 | - |
| `SM_Bulkhead_Door` | Watertight door, handwheel and dog levers (left hinge) | 1,728 | Operate, 4.0 s loop |
| `SM_Station_Fuse_Box` | Fuse box: hinged door, removable fuses, breaker | 2,516 | Operate, 4.0 s loop |
| `SM_Pipe_Straight_1m` | 0.12 m pipe, flanged, 1 m | 384 | - |
| `SM_Pipe_Elbow90` | 90 degree pipe elbow | 440 | - |
| `SM_Light_Wall_Caged` | Caged bulkhead lamp, separate emissive glass | 602 | - |
| `SM_Locker` | Steel crew locker | 144 | - |

**Formats:** FBX (Unity, Unreal, Godot, Blender) and GLB (glTF 2.0, textures embedded), in the `FBX` and `GLB`
folders under `Models/` and `Animated/Models/`. Keep the folders as they are: the FBX files find `Textures/` by relative path.
**Animated models** carry one looping clip called *Operate* (24 fps).
**Textures:** `Textures/` (colour + `_n` normal maps). Set filtering to *Point / Nearest* for the PSX look.
Material values (metallic, roughness, emission) are in `materials.json`.

## Quick import
- **Unity:** drop the whole folder into Assets, set the textures to *Point* filter, extract the FBX materials and add the `_n` normal maps.
- **Godot 4:** use the `GLB` folders; materials and nearest filtering are already set. Loop the *Operate* animation.
- **Unreal 5:** import the FBX (tick *Import Animations* for the door and fuse box), set textures to *Nearest*.

## Want the whole submarine?
The full kit has **69 models, 16 animated**: a two-deck pressure hull kit, a corridor kit, ten animated
repair stations, engine-room machinery, a full submarine exterior, Blender source files and a demo scene.
👉 https://zenthrall.itch.io/psx-submarine-interior-kit

## Licence
Free for personal and commercial projects. You may not resell or redistribute these files themselves
(alone or in another asset pack). Credit appreciated: "PSX Submarine Interior Kit by Zenthrall Games".
All models and textures are original to Zenthrall Games.
