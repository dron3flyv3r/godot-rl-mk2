@tool
@abstract
class_name RLSceneUpgrade
extends RefCounted
## One change to scenes saved with an older version of GodotRL, such as a property with a new name. Extend it in a file of
## its own: the editor finds the class and runs it on each scene it opens. Godot saves a scene without the properties it
## does not know, so an old value that is not moved here is lost at the next save.

## What it changed, for the line in the Output panel: "Max Steps is now Max Decisions".
@abstract func title() -> String


## Upgrades `node` of the open scene; true when there was something to upgrade. `stored` holds the properties the
## scene's own file stores for it (name -> value): a value `node` only has from a scene it is an instance of is not in it,
## and stays that scene's to upgrade.
@abstract func upgrade(node: Node, stored: Dictionary[StringName, Variant]) -> bool
