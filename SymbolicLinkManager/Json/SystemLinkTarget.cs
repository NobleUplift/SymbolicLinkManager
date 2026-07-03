namespace SymbolicLinkManager.Json;

public class SystemLinkTarget
{
    public string Name { get; set; }
    public List<string> PathsToCheck { get; set; } = new();
}
