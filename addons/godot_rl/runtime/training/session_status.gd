@tool
extends RefCounted
## One behavior's training session as the Academy reports it (AcademyStatus.sessions): its state, folder, how it
## finished (null before it ended), and its run sections by key (the objects its run.json holds: read them typed with
## section(RLRunProgress) and the like). Read from the dictionary the C# engine writes (Keys); sent to the editor as it
## is. Preloaded, no class_name.

const RLRunSections := preload("res://addons/godot_rl/runtime/training/sections/run_sections.gd")

## Where a session is in its life.
enum RLSessionState { CREATED, PREFLIGHT, RUNNING, FINISHED, FAILED }

## How a session ended.
enum FinishKind { COMPLETED, STOP_CONDITION, STOPPED_BY_USER, FAILED, DIVERGED, PREFLIGHT_FAILED }


class RLKeys:
	const BEHAVIOR := &"behavior"
	const STATE := &"state"
	const FOLDER := &"folder"
	const FINISH := &"finish"
	const FINISH_DETAIL := &"finish_detail"
	const SECTIONS := &"sections"


var behavior := ""
var state: RLSessionState = RLSessionState.CREATED
## The session's run folder; empty when nothing is written (a scene check).
var folder := ""
## A FinishKind once the session ended.
var finish: Variant = null
var finish_detail := ""
## Section key -> the section's object, as run.json holds it.
var sections := {}
var _sections: RLRunSections


static func from_dict(data: Dictionary) -> RefCounted:
	var status: RefCounted = load("res://addons/godot_rl/runtime/training/session_status.gd").new()
	status.behavior = String(data.get(RLKeys.BEHAVIOR, ""))
	status.state = int(data.get(RLKeys.STATE, RLSessionState.CREATED))
	status.folder = String(data.get(RLKeys.FOLDER, ""))
	status.finish = data.get(RLKeys.FINISH)
	status.finish_detail = String(data.get(RLKeys.FINISH_DETAIL, ""))
	var read: Variant = data.get(RLKeys.SECTIONS)
	status.sections = read if read is Dictionary else {}
	return status


## The section `reader` reads (an RLRunSection script, e.g. RLRunProgress), filled from this status.
func section(reader: Script) -> RLRunSection:
	if _sections == null:
		_sections = RLRunSections.new(sections)
	return _sections.of(reader)


func is_active() -> bool:
	return state == RLSessionState.PREFLIGHT or state == RLSessionState.RUNNING
