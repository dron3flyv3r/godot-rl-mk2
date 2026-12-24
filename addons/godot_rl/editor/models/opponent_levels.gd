@tool
extends RefCounted
## Picks versions of clearly different strength: evenly spread by rating, weakest first. Preloaded, no class_name.

const LABELS := {
	1: ["Normal"],
	2: ["Easy", "Hard"],
	3: ["Easy", "Normal", "Hard"],
	4: ["Easy", "Normal", "Hard", "Expert"],
}


## At most `count` versions: the weakest, the strongest and those nearest to even steps between them.
static func pick(versions: Array[RLRunSelfPlay.RLVersion], count: int) -> Array[RLRunSelfPlay.RLVersion]:
	var left := versions.duplicate()
	left.sort_custom(func(a: RLRunSelfPlay.RLVersion, b: RLRunSelfPlay.RLVersion) -> bool: return a.rating < b.rating)
	if left.size() <= count:
		return left
	if count <= 1:
		return left.slice(left.size() - count)
	var weakest: float = left[0].rating
	var strongest: float = left[-1].rating
	var picked: Array[RLRunSelfPlay.RLVersion] = [left.pop_front(), left.pop_back()]
	for step in range(1, count - 1):
		picked.append(left.pop_at(_nearest(left, lerpf(weakest, strongest, step / float(count - 1)))))
	picked.sort_custom(func(a: RLRunSelfPlay.RLVersion, b: RLRunSelfPlay.RLVersion) -> bool: return a.rating < b.rating)
	return picked


## The name of level `index` of `count`, weakest first.
static func label(index: int, count: int) -> String:
	return LABELS[count][index] if LABELS.has(count) else "Level %d" % (index + 1)


static func _nearest(versions: Array[RLRunSelfPlay.RLVersion], rating: float) -> int:
	var nearest := 0
	for i in versions.size():
		if absf(versions[i].rating - rating) < absf(versions[nearest].rating - rating):
			nearest = i
	return nearest
