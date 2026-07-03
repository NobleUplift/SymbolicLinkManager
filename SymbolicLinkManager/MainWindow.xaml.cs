using SymbolicLinkManager.Json;
using SymbolicLinkManager.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SymbolicLinkManager;

public partial class MainWindow : Window, INotifyPropertyChanged
{
	private static readonly string LinksJsonPath =
		Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Links.json");
	private static readonly string ProfilesDir =
		Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Profiles");
	private static readonly string UserProfilesDir =
		Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UserProfiles");

	private bool _isSyncingScroll = false;
	private bool _suppressRootEvents = false;

	private Profile? _activeProfile = null;
	private string _activeLinkRoot = "";
	private string _activeTargetRoot = "";

	private bool _isAdmin = false;
	public bool IsAdmin
	{
		get => _isAdmin;
		private set
		{
			_isAdmin = value;
			OnPropertyChanged(nameof(IsAdmin));
		}
	}

	public event PropertyChangedEventHandler PropertyChanged;

	private void OnPropertyChanged(string propertyName)
		=> PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

	public ObservableCollection<LinkPair> LinkPairs { get; set; }

	public MainWindow()
	{
		InitializeComponent();
		DataContext = this;
		CheckUACStatus();

		LinkPairs = new ObservableCollection<LinkPair>();
		LoadLinksFromJson();
		LinkListBox.ItemsSource = LinkPairs;
		TargetListBox.ItemsSource = LinkPairs;
		LoadProfiles();
		ScanAllLinks();
	}

	private void CheckUACStatus()
	{
		using var identity = WindowsIdentity.GetCurrent();
		var principal = new WindowsPrincipal(identity);
		IsAdmin = principal.IsInRole(WindowsBuiltInRole.Administrator);

		if (!IsAdmin)
		{
			MessageBox.Show(
				"The program is not running with User Account Control (UAC) enabled. Some features may not work correctly.",
				"UAC Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
		}
	}

	private void LoadLinksFromJson()
	{
		if (File.Exists(LinksJsonPath))
		{
			try
			{
				string json = File.ReadAllText(LinksJsonPath);
				var linkData = JsonSerializer.Deserialize<LinkData>(json);
				if (linkData?.Links != null)
					foreach (var link in linkData.Links)
						LinkPairs.Add(link);
			}
			catch (Exception ex)
			{
				MessageBox.Show($"Failed to load links from JSON: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
			}
		}
		else
		{
			MessageBox.Show("The file 'Links.json' does not exist.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
		}
	}

	private void SaveLinksToJson()
	{
		try
		{
			var data = new LinkData { Links = LinkPairs.ToList() };
			var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
			File.WriteAllText(LinksJsonPath, json);
		}
		catch (Exception ex)
		{
			MessageBox.Show($"Failed to save: {ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
		}
	}

	// ── Profile loading ───────────────────────────────────────────────────────

	private void LoadProfiles()
	{
		// Keep "< All Links >" as first item, remove any previously loaded profiles
		while (FiltersComboBox.Items.Count > 1)
			FiltersComboBox.Items.RemoveAt(1);

		foreach (var dir in new[] { ProfilesDir, UserProfilesDir })
		{
			if (!Directory.Exists(dir)) continue;
			foreach (var file in Directory.GetFiles(dir, "*.json").OrderBy(f => f))
			{
				try
				{
					var profile = JsonSerializer.Deserialize<Profile>(File.ReadAllText(file),
						new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
					if (profile == null) continue;
					var item = new ComboBoxItem { Content = profile.Name, Tag = (profile, file) };
					FiltersComboBox.Items.Add(item);
				}
				catch { /* skip malformed profiles */ }
			}
		}
	}

	private void FiltersComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (LinkPairs == null) return; // fired during InitializeComponent before setup

		if (FiltersComboBox.SelectedItem is ComboBoxItem { Tag: (Profile profile, string filePath) })
		{
			_activeProfile = profile;
			RootSelectorRow.Visibility = Visibility.Visible;
			AddLinkButton.Visibility = Visibility.Visible;
			AddLinkButton.IsEnabled = !profile.IsReadOnly;

			_suppressRootEvents = true;
			LinkRootComboBox.ItemsSource = profile.DefaultLinkRoots;
			TargetRootComboBox.ItemsSource = profile.DefaultTargetRoots;
			LinkRootComboBox.SelectedIndex = profile.DefaultLinkRoots.Count > 0 ? 0 : -1;
			TargetRootComboBox.SelectedIndex = profile.DefaultTargetRoots.Count > 0 ? 0 : -1;
			_activeLinkRoot = profile.DefaultLinkRoots.FirstOrDefault() ?? "";
			_activeTargetRoot = profile.DefaultTargetRoots.FirstOrDefault() ?? "";
			_suppressRootEvents = false;

			LoadProfileLinks();
		}
		else
		{
			// "< All Links >" selected
			_activeProfile = null;
			RootSelectorRow.Visibility = Visibility.Collapsed;
			AddLinkButton.Visibility = Visibility.Collapsed;

			LinkPairs.Clear();
			LoadLinksFromJson();
			LinkListBox.ItemsSource = LinkPairs;
			TargetListBox.ItemsSource = LinkPairs;
			ScanAllLinks();
		}
	}

	private void LoadProfileLinks()
	{
		if (_activeProfile == null) return;

		LinkPairs.Clear();
		foreach (var entry in _activeProfile.Links)
		{
			var pair = new LinkPair
			{
				Link = VariableExpander.Resolve(_activeLinkRoot, entry.RelativeLinkPath),
				Target = VariableExpander.Resolve(_activeTargetRoot, entry.RelativeTargetPath),
				LinkType = entry.LinkType,
				LinkAttribute = entry.LinkAttribute
			};
			LinkPairs.Add(pair);
		}
		// Scan without saving — profile validity is display-only
		foreach (var link in LinkPairs) link.Validate();
		LinkListBox.Items.Refresh();
		TargetListBox.Items.Refresh();
		LinkListBox.SelectedIndex = -1;
		TargetListBox.SelectedIndex = -1;
	}

	private void SaveActiveProfile()
	{
		if (_activeProfile == null) return;
		if (FiltersComboBox.SelectedItem is ComboBoxItem { Tag: (Profile _, string filePath) })
		{
			var json = JsonSerializer.Serialize(_activeProfile, new JsonSerializerOptions { WriteIndented = true });
			File.WriteAllText(filePath, json);
		}
	}

	// ── Root ComboBox handlers ────────────────────────────────────────────────

	private void LinkRootComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_suppressRootEvents) return;
		if (LinkRootComboBox.SelectedItem is string root)
		{
			_activeLinkRoot = root;
			LoadProfileLinks();
		}
	}

	private void LinkRootComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e)
	{
		if (_suppressRootEvents) return;
		string text = LinkRootComboBox.Text;
		if (text != _activeLinkRoot)
		{
			_activeLinkRoot = text;
			LoadProfileLinks();
		}
	}

	private void TargetRootComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_suppressRootEvents) return;
		if (TargetRootComboBox.SelectedItem is string root)
		{
			_activeTargetRoot = root;
			LoadProfileLinks();
		}
	}

	private void TargetRootComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e)
	{
		if (_suppressRootEvents) return;
		string text = TargetRootComboBox.Text;
		if (text != _activeTargetRoot)
		{
			_activeTargetRoot = text;
			LoadProfileLinks();
		}
	}

	// ── Attrib helper ─────────────────────────────────────────────────────────

	private void RunAttrib(string flags, string path)
	{
		var psi = new ProcessStartInfo
		{
			FileName = "cmd.exe",
			Arguments = $"/c ATTRIB {flags} \"{path}\"",
			UseShellExecute = false,
			CreateNoWindow = true
		};
		using var p = Process.Start(psi);
		p?.WaitForExit();
	}

	// ── Selection sync ────────────────────────────────────────────────────────

	private void LinkListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (LinkListBox.SelectedItem != null)
		{
			int index = LinkListBox.SelectedIndex;
			TargetListBox.SelectedIndex = index;
			TargetListBox.ScrollIntoView(TargetListBox.Items[index]);
			PropertiesPanel.DataContext = LinkPairs[index];
		}
		else
		{
			foreach (var child in PropertiesPanel.Children)
				if (child is System.Windows.Controls.CheckBox cb) cb.IsChecked = false;
		}
	}

	private void TargetListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (TargetListBox.SelectedItem != null)
		{
			int index = TargetListBox.SelectedIndex;
			LinkListBox.SelectedIndex = index;
			PropertiesPanel.DataContext = LinkPairs[index];
			LinkListBox.ScrollIntoView(LinkListBox.Items[index]);
		}
		else
		{
			foreach (var child in PropertiesPanel.Children)
				if (child is System.Windows.Controls.CheckBox cb) cb.IsChecked = false;
		}
	}

	private static ScrollViewer GetScrollViewer(DependencyObject obj)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
		{
			var child = VisualTreeHelper.GetChild(obj, i);
			if (child is ScrollViewer sv) return sv;
			var result = GetScrollViewer(child);
			if (result != null) return result;
		}
		return null;
	}

	private void LinkListBox_ScrollChanged(object sender, ScrollChangedEventArgs e)
	{
		if (_isSyncingScroll || e.VerticalChange == 0) return;
		_isSyncingScroll = true;
		GetScrollViewer(TargetListBox)?.ScrollToVerticalOffset(e.VerticalOffset);
		_isSyncingScroll = false;
	}

	private void TargetListBox_ScrollChanged(object sender, ScrollChangedEventArgs e)
	{
		if (_isSyncingScroll || e.VerticalChange == 0) return;
		_isSyncingScroll = true;
		GetScrollViewer(LinkListBox)?.ScrollToVerticalOffset(e.VerticalOffset);
		_isSyncingScroll = false;
	}

	// ── Context menu helper ───────────────────────────────────────────────────

	private static LinkPair GetContextMenuLinkPair(object sender)
	{
		if (sender is MenuItem { Parent: ContextMenu { PlacementTarget: FrameworkElement element } })
			return element.DataContext as LinkPair;
		return null;
	}

	// ── Context menu actions ──────────────────────────────────────────────────

	private void RecreateLink_Click(object sender, RoutedEventArgs e)
	{
		var link = GetContextMenuLinkPair(sender) ?? LinkListBox.SelectedItem as LinkPair;
		if (link == null)
		{
			MessageBox.Show("No link selected.", "Recreate Link", MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		string deleteCmd = (link.LinkType == (int)LinkTypeEnum.File || link.LinkType == (int)LinkTypeEnum.Hard)
			? $"del /F \"{link.Link}\""
			: $"rd /Q \"{link.Link}\"";

		string mklinkCmd = link.LinkType switch
		{
			(int)LinkTypeEnum.File      => $"mklink \"{link.Link}\" \"{link.Target}\"",
			(int)LinkTypeEnum.Directory => $"mklink /D \"{link.Link}\" \"{link.Target}\"",
			(int)LinkTypeEnum.Hard      => $"mklink /H \"{link.Link}\" \"{link.Target}\"",
			(int)LinkTypeEnum.Junction  => $"mklink /J \"{link.Link}\" \"{link.Target}\"",
			_ => null
		};

		if (mklinkCmd == null)
		{
			MessageBox.Show($"Cannot recreate: link type is not set for\n{link.Link}", "Recreate Link", MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		bool dirExists = Directory.Exists(link.Link);
		bool fileExists = !dirExists && File.Exists(link.Link);
		bool linkPathExists = dirExists || fileExists;

		if (linkPathExists)
		{
			bool isReparsePoint = File.GetAttributes(link.Link).HasFlag(FileAttributes.ReparsePoint);
			if (!isReparsePoint)
			{
				string kind = dirExists ? "Directory" : "File";
				MessageBox.Show($"{kind} exists at this location, please re/move it.\n\n{link.Link}",
					"Recreate Link", MessageBoxButton.OK, MessageBoxImage.Warning);
				return;
			}
		}

		string fullCmd = linkPathExists ? $"{deleteCmd} && {mklinkCmd}" : mklinkCmd;
		var psi = new ProcessStartInfo
		{
			FileName = "cmd.exe",
			Arguments = $"/c {fullCmd}",
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};

		using var p = Process.Start(psi);
		string output = p.StandardOutput.ReadToEnd();
		string error = p.StandardError.ReadToEnd();
		p.WaitForExit();

		link.Validate();
		if (_activeProfile == null) SaveLinksToJson();
		RefreshPropertiesPanel();

		string combined = string.Join("\n", new[] { output, error }.Where(s => !string.IsNullOrWhiteSpace(s)));
		string result = p.ExitCode == 0 ? "Success" : $"Failed (exit code {p.ExitCode})";
		MessageBox.Show(
			$"Command:\n{fullCmd}\n\n{result}\n{combined}".Trim(),
			"Recreate Link", MessageBoxButton.OK,
			p.ExitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Error);
	}

	private void ShowLink_Click(object sender, RoutedEventArgs e)
	{
		var link = GetContextMenuLinkPair(sender) ?? LinkListBox.SelectedItem as LinkPair;
		if (link == null) return;
		RunAttrib("-H -S", link.Link);
		link.LinkAttribute = (int)LinkAttributeEnum.None;
		if (_activeProfile == null) SaveLinksToJson();
		RefreshPropertiesPanel();
	}

	private void HideLink_Click(object sender, RoutedEventArgs e)
	{
		var link = GetContextMenuLinkPair(sender) ?? LinkListBox.SelectedItem as LinkPair;
		if (link == null) return;
		RunAttrib("+H", link.Link);
		link.LinkAttribute = (int)LinkAttributeEnum.Hidden;
		if (_activeProfile == null) SaveLinksToJson();
		RefreshPropertiesPanel();
	}

	private void SystemLink_Click(object sender, RoutedEventArgs e)
	{
		var link = GetContextMenuLinkPair(sender) ?? LinkListBox.SelectedItem as LinkPair;
		if (link == null) return;
		RunAttrib("+H +S", link.Link);
		link.LinkAttribute = (int)LinkAttributeEnum.System;
		if (_activeProfile == null) SaveLinksToJson();
		RefreshPropertiesPanel();
	}

	private void DeleteLink_Click(object sender, RoutedEventArgs e)
	{
		var link = GetContextMenuLinkPair(sender) ?? LinkListBox.SelectedItem as LinkPair;
		if (link == null) return;

		if (_activeProfile != null)
		{
			// Find and remove the corresponding profile entry by resolved path
			int index = LinkPairs.IndexOf(link);
			if (index >= 0 && index < _activeProfile.Links.Count)
				_activeProfile.Links.RemoveAt(index);
			SaveActiveProfile();
			LoadProfileLinks();
		}
		else
		{
			LinkPairs.Remove(link);
			SaveLinksToJson();
		}
		RefreshPropertiesPanel();
	}

	private void OpenLinkRoot_Click(object sender, RoutedEventArgs e)
	{
		var link = GetContextMenuLinkPair(sender) ?? LinkListBox.SelectedItem as LinkPair;
		if (link == null) return;
		OpenInExplorer(link.Link);
	}

	private void OpenTargetRoot_Click(object sender, RoutedEventArgs e)
	{
		var link = GetContextMenuLinkPair(sender) ?? LinkListBox.SelectedItem as LinkPair;
		if (link == null) return;
		OpenInExplorer(link.Target);
	}

	private static void OpenInExplorer(string path)
	{
		if (string.IsNullOrWhiteSpace(path)) return;
		Process.Start("explorer.exe", $"/select,\"{path}\"");
	}

	// ── Toolbar buttons ───────────────────────────────────────────────────────

	private void SaveProfile_Click(object sender, RoutedEventArgs e)
	{
		if (_activeProfile == null)
		{
			MessageBox.Show("Select a profile first.", "Save Profile", MessageBoxButton.OK, MessageBoxImage.Information);
			return;
		}

		if (_activeProfile.IsReadOnly)
		{
			string? name = InputDialog.Show(
				"Enter a name for your copy of this profile:", "Save Profile As", _activeProfile.Name);
			if (string.IsNullOrWhiteSpace(name)) return;

			Directory.CreateDirectory(UserProfilesDir);
			string safeName = string.Concat(name.Split(Path.GetInvalidFileNameChars()));
			string destPath = Path.Combine(UserProfilesDir, safeName + ".json");

			var copy = new Profile
			{
				Name = name,
				IsReadOnly = false,
				DefaultLinkRoots = new List<string>(_activeProfile.DefaultLinkRoots),
				DefaultTargetRoots = new List<string>(_activeProfile.DefaultTargetRoots),
				Links = _activeProfile.Links.Select(l => new ProfileLinkEntry
				{
					RelativeLinkPath = l.RelativeLinkPath,
					RelativeTargetPath = l.RelativeTargetPath,
					LinkType = l.LinkType,
					LinkAttribute = l.LinkAttribute
				}).ToList()
			};

			var json = JsonSerializer.Serialize(copy, new JsonSerializerOptions { WriteIndented = true });
			File.WriteAllText(destPath, json);

			LoadProfiles();

			// Select the newly saved profile
			foreach (ComboBoxItem item in FiltersComboBox.Items)
			{
				if (item.Tag is (Profile p, string _) && p.Name == name)
				{
					FiltersComboBox.SelectedItem = item;
					break;
				}
			}
		}
		else
		{
			SaveActiveProfile();
			MessageBox.Show("Profile saved.", "Save Profile", MessageBoxButton.OK, MessageBoxImage.Information);
		}
	}

	private void LoadProfile_Click(object sender, RoutedEventArgs e)
	{
		// Profiles are loaded automatically at startup from the Profiles/ and UserProfiles/ dirs.
		// This button reloads them in case files were added externally.
		LoadProfiles();
		MessageBox.Show("Profiles reloaded.", "Load Profile", MessageBoxButton.OK, MessageBoxImage.Information);
	}

	private void CreateLink_Click(object sender, RoutedEventArgs e)
	{
		string linkRoot = _activeProfile != null ? VariableExpander.Expand(_activeLinkRoot) : null;
		string targetRoot = _activeProfile != null ? VariableExpander.Expand(_activeTargetRoot) : null;
		var linkForm = new LinkForm(initialLinkRoot: linkRoot, initialTargetRoot: targetRoot)
		{
			IsAdmin = this.IsAdmin
		};
		if (linkForm.ShowDialog() == true && _activeProfile == null)
			LinkPairs.Add(linkForm.Link);
	}

	private void AddLink_Click(object sender, RoutedEventArgs e)
	{
		if (_activeProfile == null) return;

		if (_activeProfile.IsReadOnly)
		{
			MessageBox.Show("This is a read-only profile. Use 'Save Profile' to create a personal copy first.",
				"Add Link", MessageBoxButton.OK, MessageBoxImage.Information);
			return;
		}

		var form = new AddLinkForm(_activeLinkRoot, _activeTargetRoot);
		if (form.ShowDialog() == true)
		{
			_activeProfile.Links.Add(form.Entry);
			SaveActiveProfile();
			LoadProfileLinks();
		}
	}

	private void ScanAllLinks()
	{
		foreach (var link in LinkPairs)
			link.Validate();
		LinkListBox.Items.Refresh();
		TargetListBox.Items.Refresh();
		LinkListBox.SelectedIndex = -1;
		TargetListBox.SelectedIndex = -1;
		if (_activeProfile == null) SaveLinksToJson();
	}

	private void ScanLinks_Click(object sender, RoutedEventArgs e)
	{
		ScanAllLinks();
		MessageBox.Show("Successfully scanned links.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
	}

	private void RefreshPropertiesPanel()
	{
		if (LinkListBox.SelectedItem != null)
		{
			PropertiesPanel.DataContext = null;
			PropertiesPanel.DataContext = LinkListBox.SelectedItem;
		}
	}
}
