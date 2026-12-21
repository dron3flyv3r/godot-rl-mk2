using System.Runtime.CompilerServices;
using GodotRL.NN.Layers;

namespace GodotRL.NN.Networks;

/// <summary>
/// A layer made from any settings record: the primitive under the generated classes (<c>new Linear(64)</c> is
/// <c>new SettingsLayer(new LinearSettings(64))</c>), for code that holds layer settings as data, such as a tool or a
/// layer list read from a file.
/// </summary>
public sealed class SettingsLayer(LayerSettings settings, [CallerFilePath] string callerFile = "", [CallerLineNumber] int callerLine = 0)
    : NetworkLayer(settings, SourceAt(callerFile, callerLine));
