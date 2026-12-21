@tool
extends RefCounted
## A model file a run kept: its kind (one of the discovered RLRunModelKind), the lesson for the per-lesson kinds (else
## null) and its path. Preloaded, no class_name.

var kind: RLRunModelKind
var lesson: Variant
var path: String


func _init(kind_: RLRunModelKind, path_: String, lesson_: Variant = null) -> void:
	kind = kind_
	path = path_
	lesson = lesson_


## What the kind calls this model ("Best model", "Best of lesson 2").
func label() -> String:
	return kind.name_of(self)
