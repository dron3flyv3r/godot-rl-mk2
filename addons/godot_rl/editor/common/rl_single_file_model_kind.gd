@tool
@abstract
class_name RLSingleFileModelKind
extends RLRunModelKind
## A kind the run keeps in one file of its folder.


## The file's name in the run folder.
@abstract func file_name() -> String


func models_in(folder: String) -> Array[RLRunModel]:
	var found: Array[RLRunModel] = []
	if FileAccess.file_exists(folder.path_join(file_name())):
		found.append(RLRunModel.new(self, folder.path_join(file_name())))
	return found
