@tool
extends RefCounted
## A run as the game that trains it reports it (RunEntry.live): one behavior's training session as the Academy reported
## it last, with the rest of that report (its other sessions, its problems) and whether the game is paused. Tabs, cards
## and stat tiles read it through its RunEntry, with the typed section readers (progress(), description(), or any
## RLRunSection through section()). Preloaded, no class_name.

const RLAcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")
const RLSessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")

var session: RLSessionStatus
var status: RLAcademyStatus
var paused := false


func _init(session_: RLSessionStatus, status_: RLAcademyStatus, paused_ := false) -> void:
	session = session_
	status = status_
	paused = paused_


func section(reader: Script) -> RLRunSection:
	return session.section(reader)


func progress() -> RLRunProgress:
	return session.section(RLRunProgress)


func description() -> RLRunDescription:
	return session.section(RLRunDescription)


## The session's run folder as an absolute path; empty before it has one.
func folder() -> String:
	return ProjectSettings.globalize_path(session.folder).simplify_path() if not session.folder.is_empty() else ""


## Still training (a paused run is still active).
func is_active() -> bool:
	return session.is_active()


## The problems the whole run reported so far.
func diagnostics() -> Array[RLDiagnostic]:
	return status.diagnostics
