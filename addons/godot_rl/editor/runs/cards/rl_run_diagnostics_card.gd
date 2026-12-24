@tool
class_name RLRunDiagnosticsCard
extends RLRunCard
## The problems a training run reported so far (the newest ones), each in the colour of its severity. Shown only while
## the run's game reports any.

const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")

## The most problems listed; older ones are left out.
const MAX_LINES := 8
const TONES := {
	RLDiagnostic.RLSeverity.INFO: RLInfoBox.RLTone.DIM,
	RLDiagnostic.RLSeverity.WARNING: RLInfoBox.RLTone.WARNING,
	RLDiagnostic.RLSeverity.ERROR: RLInfoBox.RLTone.ERROR,
}

var box: RLInfoBox


func title() -> String:
	return "Diagnostics"


func order() -> int:
	return 50


func is_relevant(entry: RLRunEntry) -> bool:
	return entry.live != null and not entry.live.diagnostics().is_empty()


func build_body(_context: RLEditorContext) -> Control:
	box = RLInfoBox.new()
	return box


func show(entry: RLRunEntry) -> void:
	var lines: Array[RLInfoBox.RLLine] = []
	var diagnostics := entry.live.diagnostics()
	for i in range(maxi(diagnostics.size() - MAX_LINES, 0), diagnostics.size()):
		lines.append(RLInfoBox.RLLine.of(diagnostics[i].format(), TONES[diagnostics[i].severity]))
	box.set_lines(lines)
