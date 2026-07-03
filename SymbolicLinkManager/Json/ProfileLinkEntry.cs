namespace SymbolicLinkManager.Json;

public class ProfileLinkEntry
{
	public string RelativeLinkPath { get; set; }
	public string RelativeTargetPath { get; set; }
	public int LinkType { get; set; }
	public int LinkAttribute { get; set; }
}
