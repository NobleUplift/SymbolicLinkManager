using System;
using System.ComponentModel;
using System.IO;

namespace SymbolicLinkManager.Json
{
	public enum LinkValidityEnum
	{
		Unknown = 0,
		Valid = 1,      // Green  — correct type, resolves, matches Links.json
		Missing = 2,    // Yellow — nothing exists at the path
		Broken = 3,     // Orange — reparse point exists but its target is missing
		WrongType = 4,  // Red    — real file/folder instead of link, or target type mismatch
		Mismatch = 5,   // Purple — link works but wrong link type or wrong target path
		AccessDenied = 6 // Gray  — cannot determine state
	}

	public enum LinkTypeEnum
	{
		None = 0,
		File = 1,
		Directory = 2,
		Hard = 3,
		Junction = 4
	}

	public enum LinkAttributeEnum
	{
		None = 0,
		Hidden = 1,
		System = 2
	}

	public class LinkPair : INotifyPropertyChanged
	{
		public event PropertyChangedEventHandler? PropertyChanged;

		private void Notify(string name) =>
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

		public string Link { get; set; }
		public string Target { get; set; }

		private int _linkValidity;
		public int LinkValidity
		{
			get => _linkValidity;
			set { if (_linkValidity != value) { _linkValidity = value; Notify(nameof(LinkValidity)); } }
		}

		private int _targetValidity;
		public int TargetValidity
		{
			get => _targetValidity;
			set { if (_targetValidity != value) { _targetValidity = value; Notify(nameof(TargetValidity)); } }
		}

		private string _linkStatusMessage;
		public string LinkStatusMessage
		{
			get => _linkStatusMessage;
			private set { if (_linkStatusMessage != value) { _linkStatusMessage = value; Notify(nameof(LinkStatusMessage)); } }
		}

		private string _targetStatusMessage;
		public string TargetStatusMessage
		{
			get => _targetStatusMessage;
			private set { if (_targetStatusMessage != value) { _targetStatusMessage = value; Notify(nameof(TargetStatusMessage)); } }
		}

		public int LinkType { get; set; }
		public int LinkAttribute { get; set; }

		public string? ProfileId { get; set; }

		[System.Text.Json.Serialization.JsonIgnore]
		private string? _profileName;
		[System.Text.Json.Serialization.JsonIgnore]
		public string? ProfileName
		{
			get => _profileName;
			set { if (_profileName != value) { _profileName = value; Notify(nameof(ProfileName)); } }
		}

		public LinkPair() { }

		public void Validate()
		{
			try { ValidateLink(); }
			catch (UnauthorizedAccessException)
			{
				LinkValidity = (int)LinkValidityEnum.AccessDenied;
				LinkStatusMessage = "Access denied — cannot read this path.";
			}
			catch
			{
				LinkValidity = (int)LinkValidityEnum.Unknown;
				LinkStatusMessage = null;
			}

			try { ValidateTarget(); }
			catch (UnauthorizedAccessException)
			{
				TargetValidity = (int)LinkValidityEnum.AccessDenied;
				TargetStatusMessage = "Access denied — cannot read this path.";
			}
			catch
			{
				TargetValidity = (int)LinkValidityEnum.Unknown;
				TargetStatusMessage = null;
			}
		}

		private void ValidateLink()
		{
			if (string.IsNullOrEmpty(Link))
			{
				LinkValidity = (int)LinkValidityEnum.Missing;
				LinkStatusMessage = "Link path is not set.";
				return;
			}

			if (LinkType == (int)LinkTypeEnum.None)
			{
				LinkValidity = (int)LinkValidityEnum.Unknown;
				LinkStatusMessage = null;
				return;
			}

			// Hard links are not reparse points — validate as a plain file
			if (LinkType == (int)LinkTypeEnum.Hard)
			{
				ValidateHardLink();
				return;
			}

			bool expectsDirectory = LinkType == (int)LinkTypeEnum.Directory
			                     || LinkType == (int)LinkTypeEnum.Junction;

			FileAttributes attrs;
			try
			{
				// GetAttributes reads the entry itself without following the reparse point,
				// so it works correctly for broken symlinks and junctions
				attrs = File.GetAttributes(Link);
			}
			catch (UnauthorizedAccessException) { throw; }
			catch
			{
				LinkValidity = (int)LinkValidityEnum.Missing;
				LinkStatusMessage = "Nothing exists at this path — link has not been created.";
				return;
			}

			bool isReparsePoint = (attrs & FileAttributes.ReparsePoint) != 0;
			bool isDirectory = (attrs & FileAttributes.Directory) != 0;

			if (!isReparsePoint)
			{
				LinkValidity = (int)LinkValidityEnum.WrongType;
				LinkStatusMessage = isDirectory
					? "A real folder exists here instead of a link. Move or delete it before creating the link."
					: "A real file exists here instead of a link. Move or delete it before creating the link.";
				return;
			}

			// Reparse point exists — check file vs directory type matches the entry
			if (expectsDirectory != isDirectory)
			{
				LinkValidity = (int)LinkValidityEnum.Mismatch;
				LinkStatusMessage = expectsDirectory
					? "A file link exists here but a directory link is expected."
					: "A directory link exists here but a file link is expected.";
				return;
			}

			// Check whether the reparse point resolves (target exists).
			// Directory.Exists(Link) returns true even for broken junctions because
			// GetFileAttributesW returns the junction's own attributes without following
			// it. Resolve the stored target path and check that path directly instead.
			bool resolves;
			try
			{
				if (isDirectory)
				{
					var linkTarget = new DirectoryInfo(Link).ResolveLinkTarget(returnFinalTarget: false);
					resolves = linkTarget != null && Directory.Exists(linkTarget.FullName);
				}
				else
				{
					resolves = File.Exists(Link);
				}
			}
			catch (UnauthorizedAccessException) { throw; }
			catch { resolves = false; }

			if (!resolves)
			{
				LinkValidity = (int)LinkValidityEnum.Broken;
				LinkStatusMessage = "Link exists but its target is missing or inaccessible.";
				return;
			}

			// Link resolves — compare actual target against what Links.json expects
			if (!string.IsNullOrEmpty(Target))
			{
				try
				{
					FileSystemInfo fsi = isDirectory ? new DirectoryInfo(Link) : (FileSystemInfo)new FileInfo(Link);
					string actualTarget = fsi.ResolveLinkTarget(returnFinalTarget: false)?.FullName;
					if (actualTarget != null &&
					    !NormalizePath(actualTarget).Equals(NormalizePath(Target), StringComparison.OrdinalIgnoreCase))
					{
						LinkValidity = (int)LinkValidityEnum.Mismatch;
						LinkStatusMessage = $"Link points to a different path: {actualTarget}";
						return;
					}
				}
				catch { /* skip comparison if resolve fails */ }
			}

			LinkValidity = (int)LinkValidityEnum.Valid;
			LinkStatusMessage = LinkAttribute switch
			{
				(int)LinkAttributeEnum.Hidden => "Link exists and is hidden.",
				(int)LinkAttributeEnum.System => "Link exists as a system link.",
				_ => "Link exists and is shown."
			};
		}

		private void ValidateHardLink()
		{
			try
			{
				var attrs = File.GetAttributes(Link);
				bool isDirectory = (attrs & FileAttributes.Directory) != 0;
				if (isDirectory)
				{
					LinkValidity = (int)LinkValidityEnum.WrongType;
					LinkStatusMessage = "A folder exists here, but a hard link (file) is expected.";
				}
				else
				{
					LinkValidity = (int)LinkValidityEnum.Valid;
					LinkStatusMessage = LinkAttribute switch
					{
						(int)LinkAttributeEnum.Hidden => "Link exists and is hidden.",
						(int)LinkAttributeEnum.System => "Link exists as a system link.",
						_ => "Link exists and is shown."
					};
				}
			}
			catch (UnauthorizedAccessException) { throw; }
			catch
			{
				LinkValidity = (int)LinkValidityEnum.Missing;
				LinkStatusMessage = "Nothing exists at this path — hard link has not been created.";
			}
		}

		private void ValidateTarget()
		{
			if (string.IsNullOrEmpty(Target))
			{
				TargetValidity = (int)LinkValidityEnum.Missing;
				TargetStatusMessage = "Target path is not set.";
				return;
			}

			bool expectsFile = LinkType == (int)LinkTypeEnum.File || LinkType == (int)LinkTypeEnum.Hard;

			FileAttributes attrs;
			try
			{
				attrs = File.GetAttributes(Target);
			}
			catch (UnauthorizedAccessException) { throw; }
			catch
			{
				TargetValidity = (int)LinkValidityEnum.Missing;
				TargetStatusMessage = "Target does not exist.";
				return;
			}

			bool isDirectory = (attrs & FileAttributes.Directory) != 0;

			if (expectsFile && isDirectory)
			{
				TargetValidity = (int)LinkValidityEnum.WrongType;
				TargetStatusMessage = "Target is a directory, but a file is expected for this link type.";
				return;
			}

			if (!expectsFile && !isDirectory)
			{
				TargetValidity = (int)LinkValidityEnum.WrongType;
				TargetStatusMessage = "Target is a file, but a directory is expected for this link type.";
				return;
			}

			TargetValidity = (int)LinkValidityEnum.Valid;
			TargetStatusMessage = isDirectory ? "Target is a folder." : "Target is a file.";
		}

		private static string NormalizePath(string path)
		{
			try { return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
			catch { return path; }
		}
	}
}
