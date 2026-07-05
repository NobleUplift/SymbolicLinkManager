using Microsoft.Win32;
using SymbolicLinkManager.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace SymbolicLinkManager
{
    /// <summary>
    /// Interaction logic for CreateOrEditLinkForm.xaml
    /// </summary>
    public partial class LinkForm : Window
	{
		private static readonly string LinksJsonPath =
			Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Links.json");

public bool IsAdmin { get; set; }

		/**
		// https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createsymboliclinka
		// https://stackoverflow.com/a/1792735/3995947
		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		[return: MarshalAs(UnmanagedType.I1)]
		static extern bool CreateSymbolicLink(string lpSymlinkFileName, string lpTargetFileName, int dwFlags);


		// https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createhardlinkw
		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		[return: MarshalAs(UnmanagedType.I1)]
		static extern bool CreateHardLink(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);
		*/


		private readonly LinkPair? _originalLink;

		public LinkPair Link { get; private set; }

		public LinkForm(LinkPair link = null, string initialLinkRoot = null, string initialTargetRoot = null)
		{
			InitializeComponent();
			DataContext = this;

			LinkTextBox.TextChanged += (s, e) => UpdateCommandPromptCommand();
			TargetTextBox.TextChanged += (s, e) => UpdateCommandPromptCommand();
			LinkTypeFileRadioButton.Checked += (s, e) => UpdateCommandPromptCommand();
			LinkTypeDirectoryRadioButton.Checked += (s, e) => UpdateCommandPromptCommand();
			LinkTypeJunctionRadioButton.Checked += (s, e) => UpdateCommandPromptCommand();
			LinkTypeHardLinkRadioButton.Checked += (s, e) => UpdateCommandPromptCommand();
			LinkAttributeNoneRadioButton.Checked += (s, e) => UpdateCommandPromptCommand();
			LinkAttributeHiddenRadioButton.Checked += (s, e) => UpdateCommandPromptCommand();
			LinkAttributeSystemRadioButton.Checked += (s, e) => UpdateCommandPromptCommand();

			if (!string.IsNullOrEmpty(initialLinkRoot))
				LinkTextBox.Text = initialLinkRoot + "\\";
			if (!string.IsNullOrEmpty(initialTargetRoot))
				TargetTextBox.Text = initialTargetRoot + "\\";

			if (link != null)
			{
				_originalLink = link;
				Title = "Edit Link";
				CreateButton.Visibility = Visibility.Collapsed;
				SaveButton.Visibility = Visibility.Visible;
				SaveAndCreateButton.Visibility = Visibility.Visible;
				SaveButton.IsDefault = true;
				LinkTextBox.Text = link.Link;
				TargetTextBox.Text = link.Target;
				LinkTypeFileRadioButton.IsChecked = link.LinkType == (int)LinkTypeEnum.File;
				LinkTypeDirectoryRadioButton.IsChecked = link.LinkType == (int)LinkTypeEnum.Directory;
				LinkTypeHardLinkRadioButton.IsChecked = link.LinkType == (int)LinkTypeEnum.Hard;
				LinkTypeJunctionRadioButton.IsChecked = link.LinkType == (int)LinkTypeEnum.Junction;
				LinkAttributeNoneRadioButton.IsChecked = link.LinkAttribute == (int)LinkAttributeEnum.None;
				LinkAttributeHiddenRadioButton.IsChecked = link.LinkAttribute == (int)LinkAttributeEnum.Hidden;
				LinkAttributeSystemRadioButton.IsChecked = link.LinkAttribute == (int)LinkAttributeEnum.System;
			}
			else
			{
				LinkTypeJunctionRadioButton.IsChecked = true;
				LinkAttributeNoneRadioButton.IsChecked = true;
			}
		}

		private void BrowseLink_Click(object sender, RoutedEventArgs e)
		{
			bool isDirectory = LinkTypeDirectoryRadioButton.IsChecked == true
				|| LinkTypeJunctionRadioButton.IsChecked == true;

			if (isDirectory)
			{
				var dialog = new System.Windows.Forms.FolderBrowserDialog
				{
					Description = "Select the folder to use as the link location",
					UseDescriptionForTitle = true
				};
				if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
					LinkTextBox.Text = dialog.SelectedPath;
			}
			else
			{
				var dialog = new Microsoft.Win32.OpenFileDialog
				{
					Title = "Select the file to use as the link location",
					CheckFileExists = false
				};
				if (dialog.ShowDialog() == true)
					LinkTextBox.Text = dialog.FileName;
			}
		}

		private void BrowseTarget_Click(object sender, RoutedEventArgs e)
		{
			bool isDirectory = LinkTypeDirectoryRadioButton.IsChecked == true
				|| LinkTypeJunctionRadioButton.IsChecked == true;

			if (isDirectory)
			{
				var dialog = new System.Windows.Forms.FolderBrowserDialog
				{
					Description = "Select the target folder",
					UseDescriptionForTitle = true
				};
				if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
					TargetTextBox.Text = dialog.SelectedPath;
			}
			else
			{
				var dialog = new Microsoft.Win32.OpenFileDialog
				{
					Title = "Select the target file",
					CheckFileExists = false
				};
				if (dialog.ShowDialog() == true)
					TargetTextBox.Text = dialog.FileName;
			}
		}

		public static string GetBaseName(string path, string placeholder = "")
		{
			if (string.IsNullOrEmpty(path))
				return string.Empty;

			if (!string.IsNullOrEmpty(placeholder) && path.EndsWith(placeholder, StringComparison.OrdinalIgnoreCase))
			{
				path = path.Substring(0, path.Length - placeholder.Length);
				path = path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
			}

			string trimmedPath = path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
			return System.IO.Path.GetFileName(trimmedPath);
		}

		private bool TryBuildLink()
		{
			Link = new LinkPair
			{
				Link = LinkTextBox.Text,
				Target = TargetTextBox.Text,
				LinkType =
					LinkTypeFileRadioButton.IsChecked == true
						? (int)LinkTypeEnum.File
						: LinkTypeDirectoryRadioButton.IsChecked == true
							? (int)LinkTypeEnum.Directory
							: LinkTypeHardLinkRadioButton.IsChecked == true
								? (int)LinkTypeEnum.Hard
								: LinkTypeJunctionRadioButton.IsChecked == true
									? (int)LinkTypeEnum.Junction
									: (int)LinkTypeEnum.None,
				LinkAttribute =
					LinkAttributeSystemRadioButton.IsChecked == true
						? (int)LinkAttributeEnum.System
						: LinkAttributeHiddenRadioButton.IsChecked == true
							? (int)LinkAttributeEnum.Hidden
							: (int)LinkAttributeEnum.None
			};

			List<LinkPair> links = new List<LinkPair>();
			if (File.Exists(LinksJsonPath))
			{
				string json = File.ReadAllText(LinksJsonPath);
				var linkData = JsonSerializer.Deserialize<LinkData>(json);
				if (linkData?.Links != null)
					links = linkData.Links;
			}

			// Scenario 0A: Check if Link/Target pair already exists (exclude the entry being edited)
			if (links.Any(l => l.Link == Link.Link && l.Target == Link.Target
				&& !(_originalLink != null
					 && l.Link == _originalLink.Link
					 && l.Target == _originalLink.Target)))
			{
				MessageBox.Show("This Link/Target pair already exists.", "Duplicate", MessageBoxButton.OK, MessageBoxImage.Warning);
				return false;
			}

			return true;
		}

		private void SaveButton_Click(object sender, RoutedEventArgs e)
		{
			if (!TryBuildLink()) return;
			DialogResult = true;
		}

		private void SaveAndCreateButton_Click(object sender, RoutedEventArgs e)
		{
			if (!TryBuildLink()) return;
			RunCreationScenarios(saveToJson: false);
		}

		private void CreateButton_Click(object sender, RoutedEventArgs e)
		{
			if (!TryBuildLink()) return;
			RunCreationScenarios(saveToJson: true);
		}

		private void RunCreationScenarios(bool saveToJson)
		{
			/**
			 * Four Scenarios
			 *
			 * 0B Link cannot equal Target
			 * 1A Link does not exist, but Target does exist: create new link
			 * 1B Link does not exist, and Target does not exist: if directory or junction, create a new folder at Target.
			 * 2A Link exists, but Target does not exist, move Link to Target and then create a new link
			 * 2B Link exists, and Target exists, add to Links.json since the link was missing.
			 */

			// SCENARIO 0B GOES HERE

			bool linkExists = File.Exists(Link.Link) || Directory.Exists(Link.Link);
			bool linkIsLink = IsSymbolicLink(Link.Link);
			bool targetExists = File.Exists(Link.Target) || Directory.Exists(Link.Target);

			// Scenario 1A: Link does not exist, Target exists
			if (!linkExists && targetExists)
			{
				CreateLinkProcess();
				if (saveToJson) SaveLinkToJson(Link);
				DialogResult = true;
				return;
			}

			// Scenario 1B: Link does not exist, Target does not exist
			if (!linkExists && !targetExists)
			{
				if (Link.LinkType == (int)LinkTypeEnum.Directory || Link.LinkType == (int)LinkTypeEnum.Junction)
				{
					Directory.CreateDirectory(Link.Target);
					MessageBox.Show("Target directory created.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				else
				{
					MessageBox.Show("Target does not exist. Please create the target file first.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
					return;
				}
				CreateLinkProcess();
				if (saveToJson) SaveLinkToJson(Link);
				DialogResult = true;
				return;
			}

			// Scenario 2A: Link exists, Target does not exist
			if (linkExists && !targetExists)
			{
				try
				{
					if (Directory.Exists(Link.Link) && !linkIsLink)
					{
						string? targetParent = Path.GetDirectoryName(Link.Target);
						if (!string.IsNullOrEmpty(targetParent))
							Directory.CreateDirectory(targetParent);

						string robocopyCmd = $"robocopy \"{Link.Link}\" \"{Link.Target}\" /E /MOVE /COPY:DATSO /NP /NFL /NDL /NJS /NJH";
						var psiRobo = new ProcessStartInfo { FileName = "cmd.exe", Arguments = $"/c {robocopyCmd}", UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
						int roboExit;
						using (var pRobo = Process.Start(psiRobo))
						{
							pRobo.StandardOutput.ReadToEnd();
							pRobo.StandardError.ReadToEnd();
							pRobo.WaitForExit();
							roboExit = pRobo.ExitCode;
						}
						if (roboExit >= 8)
							throw new Exception($"robocopy failed (exit {roboExit})");

						// robocopy /MOVE may leave the empty source root — remove it
						if (Directory.Exists(Link.Link))
						{
							var psiRd = new ProcessStartInfo { FileName = "cmd.exe", Arguments = $"/c rd /Q \"{Link.Link}\"", UseShellExecute = false, CreateNoWindow = true };
							using var pRd = Process.Start(psiRd);
							pRd?.WaitForExit();
						}

						MessageBox.Show(Link.Link + " moved to " + Link.Target + ".", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
					}
					else if (File.Exists(Link.Link) && !linkIsLink)
					{
						string? targetParent = Path.GetDirectoryName(Link.Target);
						if (!string.IsNullOrEmpty(targetParent))
							Directory.CreateDirectory(targetParent);

						string moveCmd = $"move /Y \"{Link.Link}\" \"{Link.Target}\"";
						var psiMv = new ProcessStartInfo { FileName = "cmd.exe", Arguments = $"/c {moveCmd}", UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
						int mvExit;
						using (var pMv = Process.Start(psiMv))
						{
							pMv.StandardOutput.ReadToEnd();
							pMv.StandardError.ReadToEnd();
							pMv.WaitForExit();
							mvExit = pMv.ExitCode;
						}
						if (mvExit != 0)
							throw new Exception($"move failed (exit {mvExit})");

						MessageBox.Show(Link.Link + " moved to " + Link.Target + ".", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
					}
					else
					{
						if (saveToJson) SaveLinkToJson(Link);
						MessageBox.Show("Link added to profile.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
						DialogResult = true;
						return;
					}
				}
				catch (Exception ex)
				{
					MessageBox.Show($"Failed to move Link to Target: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
					DialogResult = false;
					return;
				}
				CreateLinkProcess();
				if (saveToJson) SaveLinkToJson(Link);
				DialogResult = true;
				return;
			}

			// Scenario 2B: Link exists, Target exists
			if (linkExists && targetExists)
			{
				if (linkIsLink)
				{
					if (saveToJson) SaveLinkToJson(Link);
					MessageBox.Show("Link added to profile.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				else
				{
					MessageBox.Show("Both Link and Target are regular files/directories. Cannot move or create links.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				DialogResult = true;
				return;
			}

			/*bool success;
			if (LinkTypeFileRadioButton.IsChecked == true)
			{
				success = CreateSymbolicLink(Link.Link, Link.Target, SYMBOLIC_LINK_FLAG_FILE);
			}
			else if (LinkTypeDirectoryRadioButton.IsChecked == true)
			{
				success = CreateSymbolicLink(Link.Link, Link.Target, SYMBOLIC_LINK_FLAG_DIRECTORY);
			}
			else if (LinkTypeJunctionRadioButton.IsChecked == true)
			{
				success = CreateSymbolicLink(Link.Link, Link.Target, SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE);
			}
			else if (LinkTypeHardLinkRadioButton.IsChecked == true)
			{
				success = CreateHardLink(Link.Link, Link.Target, IntPtr.Zero);
			}
			else
			{
				MessageBox.Show("You must select a link type.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
				return;
			}

			if (success)
			{
				MessageBox.Show("Symbolic link created successfully.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
				SaveLinkToJson(Link);
				DialogResult = success;
			}
			else
			{
				MessageBox.Show("Failed to create symbolic link.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
			}*/
		}

		private static bool IsSymbolicLink(string path)
		{
			if (!File.Exists(path) && !Directory.Exists(path))
				return false;
			var attr = File.GetAttributes(path);
			return (attr & FileAttributes.ReparsePoint) != 0;
		}

		private void CreateLinkProcess()
		{
			var psi = new ProcessStartInfo
			{
				FileName = "cmd.exe",
				Arguments = "/c " + CommandPromptCommandTextBox.Text,
				UseShellExecute = false,
				CreateNoWindow = true
			};

			using (var process = Process.Start(psi))
			{
				process.WaitForExit();
				if (process.ExitCode != 0)
				{
					MessageBox.Show("Failed to create link. Exit code: " + process.ExitCode, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
				}
			}
		}

		private void CancelButton_Click(object sender, RoutedEventArgs e)
		{
			DialogResult = false;
		}

		private void SaveLinkToJson(LinkPair newLink)
		{
			try
			{
				List<LinkPair> links = new List<LinkPair>();

				if (File.Exists(LinksJsonPath))
				{
					string json = File.ReadAllText(LinksJsonPath);
					var linkData = JsonSerializer.Deserialize<LinkData>(json);
					if (linkData?.Links != null)
						links = linkData.Links;
				}

				links.Add(newLink);

				var updatedLinkData = new LinkData { Links = links };
				string updatedJson = JsonSerializer.Serialize(updatedLinkData, new JsonSerializerOptions { WriteIndented = true });
				File.WriteAllText(LinksJsonPath, updatedJson);
			}
			catch (Exception ex)
			{
				MessageBox.Show($"Failed to save the link to JSON: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
			}
		}

		private void UpdateCommandPromptCommand()
		{
			string link = LinkTextBox.Text;
			string target = TargetTextBox.Text;
			string command = "mklink";

			if (LinkTypeDirectoryRadioButton.IsChecked == true)
				command += " /D";
			else if (LinkTypeJunctionRadioButton.IsChecked == true)
				command += " /J";
			else if (LinkTypeHardLinkRadioButton.IsChecked == true)
				command += " /H";

			command += $" \"{link}\" \"{target}\"";

			if (LinkAttributeSystemRadioButton.IsChecked == true)
				command += $" && ATTRIB +H +S \"{link}\" /L";
			else if (LinkAttributeHiddenRadioButton.IsChecked == true)
				command += $" && ATTRIB +H \"{link}\" /L";

			CommandPromptCommandTextBox.Text = command;
		}
	}
}
