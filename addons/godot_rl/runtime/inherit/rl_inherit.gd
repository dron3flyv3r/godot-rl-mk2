@tool
# docs: internal
class_name RLInherit
extends RefCounted
## The one rule for every setting that takes its value from the owner above it unless it overrides it: a behavior's
## decision period for its agents, an Academy's default algorithm for its behaviors.
## An inheritable setting is a pair on the node or resource that owns it: a flag `override_<name>` and the value
## `<name>`. With the flag off the value is ignored and the one above is used; with it on the value wins. The flag is
## explicit, so no value of the setting itself ever means "inherit".
## The owner's _validate_property() calls validate_property(), which makes a value read-only while its flag is off.
## Setters of the flags call changed(), which refreshes the Inspector.

const OVERRIDE_PREFIX := "override_"


## The value in force: `own` when overridden, else what the owner above gives.
static func resolve(overridden: bool, own: Variant, inherited: Variant) -> Variant:
	return own if overridden else inherited


## In an owner's _validate_property(property): a value whose override flag is off is read-only.
static func validate_property(owner: Object, property: Dictionary) -> void:
	var flag := OVERRIDE_PREFIX + String(property.name)
	if flag in owner and not owner.get(flag):
		property.usage |= PROPERTY_USAGE_READ_ONLY


## After an override flag changed: the Inspector shows which values are read-only now.
static func changed(owner: Object) -> void:
	if Engine.is_editor_hint():
		owner.notify_property_list_changed()
