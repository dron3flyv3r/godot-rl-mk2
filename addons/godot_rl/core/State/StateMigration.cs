using System;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>What an <see cref="IStateMigration"/> decided: the signature the saved one counts as, and each saved key's name today.</summary>
public sealed record StateMigration(PolicySignature Signature, Func<string, string> Keys);
