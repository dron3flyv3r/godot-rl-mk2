@tool
@abstract
class_name RLLaunchMode
extends RefCounted
## What a launch does with a scene: train it, check it, play it, or a mode of a project's own. A mode is one
## class_name script extending this, found by its id among the project's global classes (launch_modes.gd); the
## launcher, the Academy and the editor read what it does from these methods, never from which mode it is.


## The mode's id: snake_case, unique; an outside mode starts with its owner ("lab.benchmark").
@abstract func id() -> StringName


## The mode's name in menus and status lines ("Training").
@abstract func label() -> String


## The Academy builds a training session per behavior (and trains them).
func builds_sessions() -> bool:
	return true


## The sessions write a run folder (models, checkpoints, metrics, run.json).
func writes_run() -> bool:
	return false


## A scene check: the agents act randomly for the request's preflight ticks, then the run ends with a scene check
## report; nothing is written.
func is_check() -> bool:
	return false


## Diagnostic codes this mode causes on purpose, so a scene check run in it leaves them out (a check acts randomly by
## design, so "acting randomly" is no finding there).
func expected_codes() -> Array[StringName]:
	return []


## The scene must hold an RLAcademy to run in this mode.
func needs_academy() -> bool:
	return true
