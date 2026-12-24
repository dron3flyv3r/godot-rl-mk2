@tool
@abstract
class_name RLModuleSummary
extends RefCounted
## What the Academy's Inspector says about one kind of module (a child of the RLAcademy that adds to training): a line or
## two under its name. One subclass per module kind, found by class, so a new module kind explains itself by a new file.

const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")


## True for the modules this summary describes.
@abstract func handles(module: Node) -> bool


## The lines under the module's name, a problem in the module's own settings as a warning.
@abstract func lines(module: Node) -> Array[RLInfoBox.RLLine]
