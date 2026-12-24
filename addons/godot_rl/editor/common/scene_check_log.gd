@tool
extends RefCounted
## The newest scene check of every scene the editor checked, and when it came in. A new check of a scene replaces its
## older one, so the log never holds more than one report per scene. Preloaded, no class_name.

## A check report and the unix time (seconds) it came in.
class RLEntry:
	extends RefCounted
	var report: RLSceneCheckReport
	var seen_at := 0.0

	func age_seconds() -> int:
		return int(Time.get_unix_time_from_system() - seen_at)


## A scene's check was recorded (a new one replaced the older).
signal changed(scene: String)

var _latest := {}


func record(report: RLSceneCheckReport) -> void:
	var entry := RLEntry.new()
	entry.report = report
	entry.seen_at = Time.get_unix_time_from_system()
	_latest[report.scene] = entry
	changed.emit(report.scene)


## The newest check of `scene` (a res:// path), or null when it was not checked in this editor.
func latest_of(scene: String) -> RLEntry:
	return _latest.get(scene)


## How many scenes have a check.
func size() -> int:
	return _latest.size()
