@tool
class_name RLTrainingStatusReport
extends RLDebugReport
## The run as the Academy reports it, twice a second while there is an Academy.

const RLAcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")

var status := RLAcademyStatus.new()
## Whether the game is paused (a run steered from the editor, a pause on reward).
var paused := false


func id() -> StringName:
	return &"training_status"


func every_msec() -> int:
	return 500


func collect(link: RLGameLink) -> bool:
	var academy := link.academy()
	if academy == null:
		return false
	var read: RLAcademyStatus = academy.status()
	if read == null:
		return false
	status = read
	paused = link.get_tree().paused
	return true
