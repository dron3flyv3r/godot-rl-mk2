@tool
class_name RLRecordingReport
extends RLDebugReport
## How far the recording of a launch in RLRecordMode is, four times a second and once more when it ends.

## Steps recorded so far, all agents together.
var steps := 0
## The steps the launch asked for.
var asked_steps := 0
## Episodes recorded so far, unfinished ones too.
var episodes := 0
## The file as an absolute path; empty before the first step, so also when nothing was recorded.
var file := ""


func id() -> StringName:
	return &"recording"


func every_msec() -> int:
	return 250


func collect(_link: RLGameLink) -> bool:
	if not is_instance_valid(RLObservationRecorder.current):
		return false
	RLObservationRecorder.current.fill(self)
	return true
