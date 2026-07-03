using System.Text.RegularExpressions;

namespace SymbolicLinkManager.Services;

public static class VariableExpander
{
	// Matches %VAR:old=new% — group 1=var name, group 2=search, group 3=replacement
	private static readonly Regex SubstitutionPattern =
		new Regex(@"%([^%:]+):([^=]+)=([^%]*)%", RegexOptions.Compiled);

	public static string Expand(string template)
	{
		if (string.IsNullOrEmpty(template)) return template;

		// Handle %VAR:old=new% substitutions first
		string result = SubstitutionPattern.Replace(template, match =>
		{
			string varName = match.Groups[1].Value;
			string search = match.Groups[2].Value;
			string replacement = match.Groups[3].Value;
			string expanded = Environment.GetEnvironmentVariable(varName) ?? string.Empty;
			return expanded.Replace(search, replacement);
		});

		// Pass remainder through standard env var expansion
		return Environment.ExpandEnvironmentVariables(result);
	}

	public static string Resolve(string root, string relativePath)
		=> Path.Combine(Expand(root), relativePath);
}
