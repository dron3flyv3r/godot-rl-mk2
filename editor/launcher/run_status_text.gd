@tool
extends RefCounted
## What the run bar's status chip says for the launcher's state: idle says nothing, a scene check or a training run says
## what runs and how far it got (behavior, lesson, share done, steps per second), a finished run its best reward and
## whether a model was saved, a problem why it stopped. tooltip() holds the whole story. Preloaded, no class_name.

const LauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const SessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")

const SEPARATOR := " · "
## A problem longer than this is cut in the chip (the tooltip keeps it all).
const PROBLEM_CHARS := 48


static func text(launcher: LauncherStatus) -> String:
	match launcher.state:
		LauncherStatus.LauncherState.CHECKING:
			return _joined("Checking scene", _scene_of(launcher))
		LauncherStatus.LauncherState.TRAINING:
			return _training(launcher)
		LauncherStatus.LauncherState.PLAYING:
			return _joined("Playing", _scene_of(launcher))
		LauncherStatus.LauncherState.FINISHED:
			return _finished(launcher)
		LauncherStatus.LauncherState.PROBLEM:
			return _problem(launcher)
	return ""


static func tooltip(launcher: LauncherStatus) -> String:
	var lines := PackedStringArray()
	if launcher.request != null:
		lines.append("%s: %s" % [launcher.request.mode.label(), launcher.request.scene])
	elif launcher.hello != null and not launcher.hello.scene.is_empty():
		lines.append("Played from the editor: %s" % launcher.hello.scene)
	for session in launcher.status.sessions if launcher.status != null else []:
		lines.append("Behavior: %s" % session.behavior)
	for problem in launcher.problems:
		lines.append(problem.format())
	if launcher.state == LauncherStatus.LauncherState.FINISHED or launcher.state == LauncherStatus.LauncherState.PROBLEM:
		lines.append("Click to open the GodotRL screen.")
	elif launcher.is_busy():
		lines.append("Click to open the GodotRL screen. Stop ends the run and saves it.")
	return "\n".join(lines)


## The launched scene, or for a game the editor plays the main scene its hello names; empty when neither is known.
static func _scene_of(launcher: LauncherStatus) -> String:
	if launcher.request != null:
		return LaunchLabels.scene_name(launcher.request.scene)
	return LaunchLabels.scene_name(launcher.hello.scene) if launcher.hello != null else ""


static func _joined(head: String, detail: String) -> String:
	return head if detail.is_empty() else head + SEPARATOR + detail


static func _training(launcher: LauncherStatus) -> String:
	var sessions: Array = launcher.status.sessions if launcher.status != null else []
	if sessions.is_empty():
		return "Training" + SEPARATOR + "starting"
	var first: SessionStatus = sessions[0]
	var behavior := first.behavior if sessions.size() == 1 else "%s +%d" % [first.behavior, sessions.size() - 1]
	var parts := PackedStringArray(["Training", behavior])
	var progress: RLRunProgress = first.section(RLRunProgress)
	if progress.lessons > 1 and progress.lesson != null:
		parts.append("lesson %d/%d" % [int(progress.lesson) + 1, progress.lessons])
	var done: Variant = progress.fraction_done()
	if done != null:
		parts.append("%d %%" % roundi(float(done) * 100.0))
	if progress.steps_per_second != null:
		parts.append("%s sps" % ChartMath.steps_label(float(progress.steps_per_second)))
	return SEPARATOR.join(parts)


static func _finished(launcher: LauncherStatus) -> String:
	if launcher.request != null and launcher.request.mode.is_check():
		return "Scene check passed" + _warnings(launcher)
	var parts := PackedStringArray(["Finished"])
	var best: Variant = _best_reward(launcher)
	if best != null:
		parts.append("best %s" % ChartMath.value_label(float(best)))
	if launcher.request != null and launcher.request.mode.writes_run():
		parts.append("model saved")
	return SEPARATOR.join(parts)


static func _warnings(launcher: LauncherStatus) -> String:
	if launcher.check == null or launcher.check.warning_count() == 0:
		return ""
	var count := launcher.check.warning_count()
	return SEPARATOR + "%d warning%s" % [count, "" if count == 1 else "s"]


static func _best_reward(launcher: LauncherStatus) -> Variant:
	var best: Variant = null
	if launcher.status == null:
		return best
	for session in launcher.status.sessions:
		var reward: Variant = (session.section(RLRunProgress) as RLRunProgress).best_reward
		if reward != null and (best == null or float(reward) > float(best)):
			best = reward
	return best


static func _problem(launcher: LauncherStatus) -> String:
	if launcher.request != null and launcher.request.mode.is_check() and launcher.check != null:
		var count := launcher.check.error_count()
		return "Scene check found %d problem%s" % [count, "" if count == 1 else "s"]
	var first := launcher.problems[0].message if not launcher.problems.is_empty() else "see Output"
	if first.length() > PROBLEM_CHARS:
		first = first.left(PROBLEM_CHARS - 1).strip_edges() + "…"
	return "Stopped: %s" % first
