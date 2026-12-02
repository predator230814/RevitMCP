namespace BimIt.Revit.Server;

internal sealed class ServerTimeouts
{
    public TimeSpan BootstrapTimeout { get; init; } = TimeSpan.FromSeconds(2);

    public TimeSpan CapabilityTimeout { get; init; } = TimeSpan.FromSeconds(15);

    public TimeSpan RunCSharpQueryTimeout { get; init; } = TimeSpan.FromSeconds(40);

    /// <summary>
    /// One <c>revit_preview_csharp_write</c> or <c>revit_apply_csharp_write</c> call.
    /// The Assistant turn budget stays 360 seconds and is not this value.
    /// </summary>
    public TimeSpan GeneratedCSharpWriteTimeout { get; init; } = TimeSpan.FromSeconds(120);
}
