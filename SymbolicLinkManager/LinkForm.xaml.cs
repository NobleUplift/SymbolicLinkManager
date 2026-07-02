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
		private readonly int SYMBOLIC_LINK_FLAG_FILE                      = 0;
		private readonly int SYMBOLIC_LINK_FLAG_DIRECTORY                 = 1;
		private readonly int SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE = 2;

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


		public LinkPair Link { get; private set; }

		public LinkForm(LinkPair link = null)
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

			if (link != null)
			{
				LinkTextBox.Text = link.Link;
				TargetTextBox.Text = link.Target;
				LinkTypeFileRadioButton.IsChecked = link.LinkType == (int)LinkTypeEnum.File;
				LinkTypeDirectoryRadioButton.IsChecked = link.LinkType == (int)LinkTypeEnum.Directory;
				LinkTypeHardLinkRadioButton.IsChecked = link.LinkType == (int)LinkTypeEnum.Hard;
				LinkTypeJunctionRadioButton.IsChecked = link.LinkType == (int)LinkTypeEnum.Junction;
				LinkAttributeHiddenRadioButton.IsChecked = link.LinkAttribute == (int)LinkAttributeEnum.Hidden;
				LinkAttributeSystemRadioButton.IsChecked = link.LinkAttribute == (int)LinkAttributeEnum.System;
			}
		}

		private void BrowseLink_Click(object sender, RoutedEventArgs e)
		{
			var linkBrowseDialog = new Microsoft.Win32.OpenFileDialog(); // Use OpenFileDialog from Microsoft.Win32
			linkBrowseDialog.Title = "Select file or directory to move and replace with a link"; // Use OpenFileDialog from Microsoft.Win32
			linkBrowseDialog.CheckFileExists = false; // Allow selecting folders
			linkBrowseDialog.ValidateNames = false; // Disable validation for folder selection
			linkBrowseDialog.FileName = "Select Folder"; // Set a default name for folder selection

			if (linkBrowseDialog.ShowDialog() == true) // Adjust condition for WPF linkBrowseDialog
			{
				LinkTextBox.Text = System.IO.Path.GetDirectoryName(linkBrowseDialog.FileName); // Extract folder path
				MessageBox.Show("You have selected a file/folder " + linkBrowseDialog.FileName + " to replace with a link. Where do you want to move this file/folder?", "Info", MessageBoxButton.OK, MessageBoxImage.Information);

				var targetBrowseDialog = new Microsoft.Win32.OpenFileDialog(); // Use OpenFileDialog from Microsoft.Win32
				targetBrowseDialog.Title = "Select parent directory to move file or directory to"; // Use OpenFileDialog from Microsoft.Win32
				targetBrowseDialog.CheckFileExists = false; // Allow selecting folders
				targetBrowseDialog.ValidateNames = false; // Disable validation for folder selection
				targetBrowseDialog.FileName = GetBaseName(linkBrowseDialog.FileName, "Select Folder"); // Set a default name for folder selection

				if (targetBrowseDialog.ShowDialog() == true) // Adjust condition for WPF linkBrowseDialog
				{
					TargetTextBox.Text = System.IO.Path.GetDirectoryName(targetBrowseDialog.FileName + "\\" + GetBaseName(linkBrowseDialog.FileName)); // Extract folder path
				}
			}
		}

		private void BrowseTarget_Click(object sender, RoutedEventArgs e)
		{
			var targetBrowseDialog = new Microsoft.Win32.OpenFileDialog(); // Use OpenFileDialog from Microsoft.Win32
			targetBrowseDialog.Title = "Select target file or directory"; // Use OpenFileDialog from Microsoft.Win32
			targetBrowseDialog.CheckFileExists = false; // Allow selecting folders
			targetBrowseDialog.ValidateNames = false; // Disable validation for folder selection
			targetBrowseDialog.FileName = "Select Folder"; // Set a default name for folder selection

			if (targetBrowseDialog.ShowDialog() == true) // Adjust condition for WPF linkBrowseDialog
			{
				MessageBox.Show("You have selected a file/folder " + targetBrowseDialog.FileName + " to create a link for. Where do you want to create this link?", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
				TargetTextBox.Text = System.IO.Path.GetDirectoryName(targetBrowseDialog.FileName); // Extract folder path

				var linkBrowseDialog = new Microsoft.Win32.OpenFileDialog();
				linkBrowseDialog.Title = "Select parent directory to create the link in"; // Use OpenFileDialog from Microsoft.Win32
				linkBrowseDialog.CheckFileExists = false; // Allow selecting folders
				linkBrowseDialog.ValidateNames = false; // Disable validation for folder selection
				linkBrowseDialog.FileName = GetBaseName(targetBrowseDialog.FileName, "Select Folder"); // Set a default name for folder selection

				if (linkBrowseDialog.ShowDialog() == true) // Adjust condition for WPF linkBrowseDialog
				{
					LinkTextBox.Text = System.IO.Path.GetDirectoryName(linkBrowseDialog.FileName + "\\" + GetBaseName(targetBrowseDialog.FileName)); // Extract folder path
				}
			}
		}

		public static string GetBaseName(string path, string placeholder = "")
		{
			if (string.IsNullOrEmpty(path))
				return string.Empty;

			// Remove placeholder if present
			if (!string.IsNullOrEmpty(placeholder) && path.EndsWith(placeholder, StringComparison.OrdinalIgnoreCase))
			{
				path = path.Substring(0, path.Length - placeholder.Length);
				path = path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
			}

			// Remove trailing directory separator for directories
			string trimmedPath = path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);

			string baseName = System.IO.Path.GetFileName(trimmedPath);
			return baseName;
		}

		private void CreateButton_Click(object sender, RoutedEventArgs e)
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

			/**
			 * Four Scenarios
			 * 
			 * 0A Check if Link/Target pair already exists in Links.json. If it does, show a message box and close the linkBrowseDialog.
			 * 0B Link cannot equal Target
			 * 1A Link does not exist, but Target does exist: create new link
			 * 1B Link does not exist, and Target does not exist: if directory or junction, create a new folder at Target.
			 * 2A Link exists, but Target does not exist, move Link to Target and then create a new link
			 * 2B Link exists, and Target exists, add to Links.json since the link was missing.
			 */
			// Load existing links
			string filePath = "Links.json";
			List<LinkPair> links = new List<LinkPair>();
			if (File.Exists(filePath))
			{
				string json = File.ReadAllText(filePath);
				var linkData = JsonSerializer.Deserialize<LinkData>(json);
				if (linkData?.Links != null)
					links = linkData.Links;
			}

			// Scenario 0A: Check if Link/Target pair already exists
			if (links.Any(l => l.Link == Link.Link && l.Target == Link.Target))
			{
				MessageBox.Show("This Link/Target pair already exists.", "Duplicate", MessageBoxButton.OK, MessageBoxImage.Warning);
				DialogResult = false;
				return;
			}

			// SCENARIO 0B GOES HERE

			bool linkExists = File.Exists(Link.Link) || Directory.Exists(Link.Link);
			bool linkIsLink = IsSymbolicLink(Link.Link);
			bool targetExists = File.Exists(Link.Target) || Directory.Exists(Link.Target);

			// Scenario 1A: Link does not exist, Target exists
			if (!linkExists && targetExists)
			{
				// Create the link
				CreateLinkProcess();
				SaveLinkToJson(Link);
				DialogResult = true;
				return;
			}

			// Scenario 1B: Link does not exist, Target does not exist
			if (!linkExists && !targetExists)
			{
				// If directory or junction, create folder at Target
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
				// Create the link
				CreateLinkProcess();
				SaveLinkToJson(Link);
				DialogResult = true;
				return;
			}

			// Scenario 2A: Link exists, Target does not exist
			if (linkExists && !targetExists)
			{
				// Move Link to Target, then create new link
				try
				{
					/*
					 * TODO: MOVE THE .MOVE INVOCATION INTO COMMAND PROMPT!
					 */
					if (Directory.Exists(Link.Link) && !linkIsLink)
					{
						Directory.Move(Link.Link, Link.Target);
						MessageBox.Show(Link.Link + " moved to " + Link.Target + ".", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
					}
					else if (File.Exists(Link.Link) && !linkIsLink)
					{
						File.Move(Link.Link, Link.Target);
						MessageBox.Show(Link.Link + " moved to " + Link.Target + ".", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
					}
					// It must be a link, save it like in Scenario 2B and exit
					else
					{
						SaveLinkToJson(Link);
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
				SaveLinkToJson(Link);
				DialogResult = true;
				return;
			}

			// Scenario 2B: Link exists, Target exists
			if (linkExists && targetExists)
			{
				if (linkIsLink)
				{
					// Add to Links.json since the link was missing
					SaveLinkToJson(Link);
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

		// Helper to check if a path is a symbolic link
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
				bool success = process.ExitCode == 0;

				if (!success)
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
			string filePath = "Links.json";
			try
			{
				List<LinkPair> links = new List<LinkPair>();

				// Load existing links if the file exists
				if (File.Exists(filePath))
				{
					string json = File.ReadAllText(filePath);
					var linkData = JsonSerializer.Deserialize<LinkData>(json);
					if (linkData?.Links != null)
					{
						links = linkData.Links;
					}
				}

				// Add the new link
				links.Add(newLink);

				// Serialize back to JSON
				var updatedLinkData = new LinkData { Links = links };
				string updatedJson = JsonSerializer.Serialize(updatedLinkData, new JsonSerializerOptions { WriteIndented = true });
				File.WriteAllText(filePath, updatedJson);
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

			// Add ATTRIB command if LinkAttributeHidden or LinkAttributeSystem is checked
			if (LinkAttributeSystemRadioButton.IsChecked == true)
			{
				command += $" && ATTRIB +H +S \"{link}\" /L";
			}
			else if (LinkAttributeHiddenRadioButton.IsChecked == true)
			{
				command += $" && ATTRIB +H \"{link}\" /L";
			}

			CommandPromptCommandTextBox.Text = command;
		}
	}
}
