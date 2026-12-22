@tool
@abstract
class_name RLLaunchMode
extends RefCounted
## Decides what a launch does with a scene: train it, check it, play it, or something of your own. To add a mode,
## write one class_name script that extends this.
##
## A mode is found by its id among the project's global classes (launch_modes.gd); the
## launcher, the Academy and the editor read what it does from these methods, never from which mode it is.


## Override to name the mode: snake_case and unique; outside the plugin it starts with its owner ("lab.benchmark").
@abstract func id() -> StringName


## Override with the mode's name in menus and status lines ("Training").
@abstract func label() -> String


# docs: hook
## Override to say whether the Academy builds a training session for each behavior. True unless overridden.
func builds_sessions() -> bool:
	return true


# docs: hook
## Override to say whether the sessions write a run folder (models, checkpoints, metrics). False unless overridden.
func writes_run() -> bool:
	return false


# docs: hook
## Override to make the run a scene check: the agents act randomly for the request's ticks, then a report is made.
##
## Nothing is written by a check.
func is_check() -> bool:
	return false


# docs: hook
## Override to leave out of a scene check the diagnostic codes this mode causes on purpose.
##
## A check acts randomly by design, so "acting randomly" is no finding there.
func expected_codes() -> Array[StringName]:
	return []


# docs: hook
## Override to run scenes without an RLAcademy. True unless overridden.
func needs_academy() -> bool:
	return true
