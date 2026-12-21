using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.Seeding;

namespace GodotRL.Curriculum;

/// <summary>
/// What a driver and its controller are built with: the parameter fields and the curriculum's seed sequence
/// (<c>Seeds.Spawn("curriculum")</c> of the run). The driver draws episodes from its own child stream
/// <c>Seeds.Spawn("draws")</c>; a controller spawns any other stream it needs.
/// </summary>
public sealed record CurriculumSetup(FieldSchema Fields, SeedSequence Seeds, DiagnosticList Diagnostics);
