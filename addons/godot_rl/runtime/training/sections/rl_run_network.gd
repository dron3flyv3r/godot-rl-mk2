@tool
class_name RLRunNetwork
extends RLRunSection
## The network a run trains (run.json and status section "network"): its hash (the policy signature's) and its whole
## graph as canonical graph JSON, every node with its "info" (module path, stream, part, source line). Empty ({} and "")
## when the run had no graph policy.


class RLKeys:
	const SECTION := "network"
	const HASH := "hash"
	const GRAPH := "graph"


var network_hash := ""
var graph := {}


func key() -> StringName:
	return RLKeys.SECTION


func read(data: Dictionary) -> void:
	network_hash = text_of(data, RLKeys.HASH)
	var value: Variant = data.get(RLKeys.GRAPH)
	graph = value if value is Dictionary else {}


## The graph's nodes in graph order (each a Dictionary as NetworkGraph writes it); empty when unknown.
func nodes() -> Array:
	return graph.get("nodes", [])
