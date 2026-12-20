@tool
class_name RLRunDiagnosticsCard
extends RLRunCard
## The problems a training run reported so far (the newest ones), each in the colour of its severity. Shown only while
## the run's game reports any.

const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")

## The most problems listed; older ones are left out.
const MAX_LINES := 8
const TONES := {
	RLDiagnostic.Severity.INFO: InfoBox.Tone.DIM,
	RLDiagnostic.Severity.WARNING: InfoBox.Tone.WARNING,
	RLDiagnostic.Severity.ERROR: InfoBox.Tone.ERROR,
}

var box: InfoBox


func title() -> String:
	return "Diagnostics"


func order() -> int:
	return 50


func follows_live_run() -> bool:
	return true


func is_relevant(entry: RunEntry) -> bool:
	return entry.live != null and not entry.live.diagnostics().is_empty()


func build(_context: RLEditorContext) -> Control:
	box = InfoBox.new()
	return box


func fill(entry: RunEntry) -> void:
	var lines: Array[InfoBox.Line] = []
	var diagnostics := entry.live.diagnostics()
	for i in range(maxi(diagnostics.size() - MAX_LINES, 0), diagnostics.size()):
		lines.append(InfoBox.Line.of(diagnostics[i].format(), TONES[diagnostics[i].severity]))
	box.set_lines(lines)
