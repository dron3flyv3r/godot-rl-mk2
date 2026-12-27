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
## Error: The model file this launch should play cannot be read.
## Fix: Choose the model again: a run that still trains replaces its oldest versions.
const MODEL_UNREADABLE := &"launch.model_unreadable"
## Warning: The model of this launch fits no agent in the scene, so nobody plays it.
## Fix: Choose a scene whose agents have the observations and actions the model was trained with, or train a new model.
const MODEL_FITS_NOBODY := &"launch.model_fits_nobody"
