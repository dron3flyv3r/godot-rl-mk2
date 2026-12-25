@tool
extends RefCounted
## What the editor says of a checkpoint to go on from, in the Resume from checkpoint dialog and on the Models card.
## Preloaded, no class_name.

const RLRunCheckpoint := preload("res://addons/godot_rl/editor/common/run_checkpoint.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")

const NEWEST := "Newest"
const ROLLING := "Checkpoint"
const LONG_TERM := "Long-term"
const RESUME := "Resume"
const START_NEW_RUN := "Start New Run"


## "Newest · update 1,310" or "Long-term · update 846"; `rolling` names one that is not long-term.
static func label(checkpoint: RLRunCheckpoint, rolling := ROLLING) -> String:
	return "%s · update %s" % [kind(checkpoint, rolling), RunText.count(checkpoint.update)]


## label() without the update, which differs between the behaviors of a run.
static func kind(checkpoint: RLRunCheckpoint, rolling := ROLLING) -> String:
	return LONG_TERM if checkpoint.is_long_term else rolling


## "3 h 00 m"; empty when it is not known how long the run had trained.
static func trained(checkpoint: RLRunCheckpoint) -> String:
	return RunText.duration(checkpoint.trained_seconds) if checkpoint.trained_seconds >= 0.0 else ""


## The button that goes on from it.
static func action(checkpoint: RLRunCheckpoint) -> String:
	return START_NEW_RUN if checkpoint != null and checkpoint.is_long_term else RESUME


static func what_it_does(checkpoint: RLRunCheckpoint) -> String:
	if not checkpoint.is_long_term:
		return "Goes on in the same run."
	return "Starts a new run from %s into this one. The old run stays as it is." % trained(checkpoint)
