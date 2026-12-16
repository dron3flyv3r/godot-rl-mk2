@tool
extends RefCounted
## A model file a run kept: its kind, the lesson for the per-lesson kinds (else null) and its path. Preloaded, no
## class_name.

enum ModelKind { LATEST, BEST, BEST_OF_LESSON, LESSON_COMPLETE }

var kind: ModelKind
var lesson: Variant
var path: String


func _init(kind_: ModelKind, path_: String, lesson_: Variant = null) -> void:
	kind = kind_
	path = path_
	lesson = lesson_
