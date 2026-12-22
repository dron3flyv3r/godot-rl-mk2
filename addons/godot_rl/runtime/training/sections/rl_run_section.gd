@tool
@abstract
# docs: internal
class_name RLRunSection
extends RefCounted
## Reads one section of what a session reports about its run: the same object in run.json (run_folder.gd) and in the
## live status (session_status.gd). A section is written in C# by an IRunSection under its key; its reader extends
## this, names the same key and fills typed fields. A value the section lacks is null (unknown), never a stand-in.
## Read one with RunSections.read(holder_sections, ReaderScript); an outside section is one more reader script.


## The section's key (its object's name), the C# section's RunSectionKey.
@abstract func key() -> StringName


## Fills the fields from the section's object ({} when the run has no such section).
@abstract func read(data: Dictionary) -> void


static func text_of(data: Dictionary, key_: String, fallback := "") -> String:
	var value: Variant = data.get(key_)
	return fallback if value == null else String(value)


static func whole_or_null(value: Variant) -> Variant:
	if value == null:
		return null
	return int(value)


static func number_or_null(value: Variant) -> Variant:
	if value == null:
		return null
	return float(value)
