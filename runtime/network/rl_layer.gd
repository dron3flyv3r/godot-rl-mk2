@abstract
class_name RLLayer
extends RLModule
## One layer of a network script. The typed layers (RLLinear, RLConv2D, RLLstm, ...) extend it and are generated from
## the C# layer catalog; you make them, you do not extend this class.

const _NotBuilt := "Not built yet: part B (the GDScript network API)."


func forward(_x: RLTensor) -> RLTensor:
	push_error(_NotBuilt)
	return null
