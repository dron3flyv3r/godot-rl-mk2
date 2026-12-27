@tool
class_name RLToolInputMaking
extends RefCounted
## Something an RLToolInputMaker is making. The page shows how far it is; when it is ready, the page chooses it for the input that asked
## and runs the tool, also when the user looked at something else meanwhile. Extend it to do the work: call report() on the way and
## succeed() or fail() at the end.

const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")

## Any of what it says about itself is another.
signal changed()

enum RLState { WORKING, READY, FAILED }

var state := RLState.WORKING
## What is being made ("Recording play.tscn").
var title := ""
## How far it is, 0 to 1; 0 while that is not known.
var fraction := 0.0
## How far it is, in words.
var progress_text := ""
## One line about what happens next.
var note := ""
## The text of the button that ends it early; empty: there is no such button.
var stop_text := ""
## Of what was made: the key its input kind offers it under.
var key := ""
## Why nothing was made.
var reason := ""
## What the user must know about something that is ready, such as that a part of it is missing; empty: nothing.
var warning := ""


# docs: hook
## The user pressed the button that ends it early. What was made so far may still count: succeed() with it.
func stop() -> void:
	pass


# docs: hook
## What a program that did the work printed, to read after a failure; null: there is nothing to read.
func output() -> RLProcessOutput:
	return null


func is_working() -> bool:
	return state == RLState.WORKING


## Says how far it is.
func report(fraction_: float, text: String) -> void:
	fraction = fraction_
	progress_text = text
	changed.emit()


## It is ready: the input kind offers it under `key_` from now on. The page shows `warning_` until the user closes it.
func succeed(key_: String, warning_ := "") -> void:
	key = key_
	warning = warning_
	_end(RLState.READY)


## Nothing was made; `reason_` tells the user why.
func fail(reason_: String) -> void:
	reason = reason_
	_end(RLState.FAILED)


func _end(next: RLState) -> void:
	state = next
	changed.emit()
