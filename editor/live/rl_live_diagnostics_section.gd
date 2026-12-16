@tool
class_name RLLiveDiagnosticsSection
extends RLLiveSection
## The problems the run reported so far (the newest ones), each in the colour of its severity. Shown only while there are
## any.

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
	return 40


func build(_context: RLEditorContext) -> Control:
	box = InfoBox.new()
	return box


func is_relevant(run: LiveRun) -> bool:
	return not run.diagnostics().is_empty()


func show_run(run: LiveRun) -> void:
	var lines: Array[InfoBox.Line] = []
	var diagnostics := run.diagnostics()
	for i in range(maxi(diagnostics.size() - MAX_LINES, 0), diagnostics.size()):
		lines.append(InfoBox.Line.of(diagnostics[i].format(), TONES[diagnostics[i].severity]))
	box.set_lines(lines)
