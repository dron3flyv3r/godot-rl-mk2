extends RefCounted
## Keys of the spec Dictionaries an agent core hands C# once at registration (observation_spec(),
## action_spec()). runtime_cs/Bridge/ObservationSpecKeys.cs and ActionBranchKeys.cs hold the same names.
## Preloaded, no class_name.


## observation_spec(): the packed vector's size and value names, then each tensor key in name order.
class RLObservationSpec:
	const SIZE := "size"
	const NAMES := "names"
	const TENSORS := "tensors"
	## Keys of one entry of TENSORS.
	const TENSOR_NAME := "name"
	const TENSOR_SHAPE := "shape"
	const TENSOR_IS_IMAGE := "is_image"


## action_spec(): {BRANCHES: [branch]}, each branch an RLField.to_branch() in the model header's form.
class RLActionBranchKeys:
	const BRANCHES := "branches"
	const NAME := "name"
	const KIND := "kind"
	const SIZE := "size"
	const LOW := "low"
	const HIGH := "high"
	const LABELS := "labels"
	## A head id; only when the field chose one.
	const HEAD := "head"
	## Values of KIND.
	const DISCRETE := "discrete"
	const CONTINUOUS := "continuous"
