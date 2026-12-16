@tool
extends RefCounted
## A model's network in one line, "50 → 64 → 64 → 5": the observation size, the units of each dense layer of the
## actor's body, then the number of values the actor's heads give. Preloaded, no class_name.

const SEPARATOR := " → "
const BODY_ROLE := "torso"
const ACTOR := "actor"
const DENSE_OP := "linear"


## The summary of the model file at `path`; empty when it cannot be read.
static func of_file(path: String) -> String:
	var model := RLModel.load_file(path)
	return of_model(model) if model != null else ""


static func of_model(model: RLModel) -> String:
	var header := model.header
	var sizes: Array[String] = [str(header.observation_size)]
	for node in header.graph.get("nodes", []):
		var tag: Dictionary = node.get("tag", {})
		if node.get("op", "") == DENSE_OP and tag.get("role", "") == BODY_ROLE and tag.get("branch", "") == ACTOR:
			sizes.append(str(int(node.get("units", 0))))
	var outputs := 0
	for branch in header.branches():
		outputs += branch.size
	sizes.append(str(outputs))
	return SEPARATOR.join(sizes)
