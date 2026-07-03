namespace SymbolicLinkManager.Json;

public class Profile
{
	public string Name { get; set; }
	public bool IsReadOnly { get; set; }
	public List<string> DefaultLinkRoots { get; set; } = new();
	public List<string> DefaultTargetRoots { get; set; } = new();
	public List<ProfileLinkEntry> Links { get; set; } = new();
}
