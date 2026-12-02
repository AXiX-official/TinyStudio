namespace TinyStudio.Previewer;

public sealed class PreviewRequest
{
    internal PreviewRequest(long version)
    {
        Version = version;
    }

    internal long Version { get; }

    public bool IsCurrent => PreviewerFactory.CurrentVersion == Version;
}
