@tool
class_name RLTrainingStatusReport
extends RLDebugReport
## The run as the Academy reports it, twice a second while there is an Academy.

const AcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")

var status := AcademyStatus.new()


func id() -> StringName:
	return &"training_status"


func every_msec() -> int:
	return 500


func collect(link: RLGameLink) -> bool:
	var academy := link.academy()
	if academy == null:
		return false
	var read: AcademyStatus = academy.status()
	if read == null:
		return false
	status = read
	return true
