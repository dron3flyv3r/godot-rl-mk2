@tool
extends RefCounted
## The diagnostic codes of a recording. Preloaded, no class_name.

## Error: The game was recorded, but no agent decided anything, so there is no recording.
## Fix: Choose a scene in which agents with this behavior play, and let the game run until they do. A game that waits in a menu has
## to be shown in a window, so you can start it.
const NOTHING_RECORDED := &"recording.nothing_recorded"
## Error: The recording cannot be written.
## Fix: Check that the runs folder can be written to and that the disk is not full.
const NOT_WRITTEN := &"recording.not_written"
## Warning: Some agents see or do other things than the recorded ones, and a recording holds one kind of agent only, so
## they are left out.
## Fix: Name the behavior to record, and give all its agents the same observations and actions.
const OTHER_SPECS := &"recording.other_specs"
