namespace TabTabGo.WebStream.Tests;

/// <summary>
/// Tests that listen to the process-wide meters and activity sources run alone, never beside other tests, so a listener
/// never sees measurements from a test it does not belong to. Independent of the runner settings.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TelemetryCollection
{
    public const string Name = "telemetry";
}
