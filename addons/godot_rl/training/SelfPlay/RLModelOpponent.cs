using System.Collections.Generic;
using Godot;
using GodotRL.Models;
using GodotRL.SelfPlay;
using GodotRL.Training.Session;

namespace GodotRL;

/// <summary>Trained models as an opponent in <see cref="RLSelfPlay"/>, for example the best of an earlier run.</summary>
[GlobalClass]
public partial class RLModelOpponent : RLOpponent
{
    /// <summary>One model for each behavior of the side it plays. Each plays the behavior it was trained as.</summary>
    [Export(PropertyHint.TypeString, "24/17:RLModel")] public Godot.Collections.Array<Resource> Models { get; set; } = new();

    internal override string KindName => "Trained model";

    protected internal override ListedOpponent? Read(RunSetup setup, string name)
    {
        var models = new List<(string, ModelFile)>();
        foreach (var model in Models)
        {
            if (model is not { ResourcePath: { Length: > 0 } path })
            {
                models.Clear();
                break;
            }
            if (ModelFile.Read(ProjectSettings.GlobalizePath(path), setup.Diagnostics) is not { } file) return null;
            models.Add((file.Header.Metadata.GetValueOrDefault(ModelOrigin.Behavior, ""), file));
        }
        if (models.Count > 0) return new ListedOpponent(name, Weight, Rating, models);
        setup.Diagnostics.Error(SelfPlayCodes.NoOpponentModel, name, $"{name} has no model file to play with.");
        return null;
    }
}
