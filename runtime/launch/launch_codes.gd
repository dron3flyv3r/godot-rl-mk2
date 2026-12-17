@tool
extends RefCounted
## The diagnostic codes of a launch that cannot run its scene (the launcher reports them, the editor tells the fix for
## each). Preloaded, no class_name.

## Error: No scene was named to train or check, or the scene cannot be loaded.
## Fix: Open the scene to train, or pick one with Training scene in the Train menu.
const NO_SCENE := &"launch.no_scene"
## Error: The scene to train or check has no RLAcademy.
## Fix: Add an RLAcademy node to the scene.
const NO_ACADEMY := &"launch.no_academy"
