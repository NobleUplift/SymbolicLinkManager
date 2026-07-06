using SharpVectors.Converters;
using SharpVectors.Renderers.Wpf;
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
using System.Windows.Input;
using System.Windows.Media;

namespace SymbolicLinkManager;

public partial class MainWindow : Window, INotifyPropertyChanged
{
	private static readonly string DataDir =
		Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SymbolicLinkManager");
	private static readonly string LinksJsonPath =
		Path.Combine(DataDir, "Links.json");
	private static readonly string SystemProfilesDir =
		Path.Combine(DataDir, "SystemProfiles");
	private static readonly string DefaultProfilesDir =
		Path.Combine(DataDir, "DefaultProfiles");
	private static readonly string UserProfilesDir =
		Path.Combine(DataDir, "UserProfiles");

	private bool _suppressRootEvents = false;

	private Profile? _activeProfile = null;
	private SystemLinkTarget? _activeSystemTarget = null;
	private string? _activeProfilePath = null;
	private string _activeLinkRoot = "";
	private string _activeTargetRoot = "";
	private readonly Dictionary<string, string> _profileNameById = new(StringComparer.OrdinalIgnoreCase);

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

	public event PropertyChangedEventHandler? PropertyChanged;

	private void OnPropertyChanged(string propertyName)
		=> PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

	public ObservableCollection<LinkPair> LinkPairs { get; set; }

	public MainWindow()
	{
		LinkPairs = new ObservableCollection<LinkPair>();
		InitializeComponent();
		DataContext = this;
		LoadAppIcon();
		CheckUACStatus();

		LoadLinksFromJson();
		LoadProfiles();
		ScanAllLinks();
	}

	private void LoadAppIcon()
	{
		try
		{
			var iconUri = new Uri("pack://application:,,,/Resources/app-icon.svg", UriKind.Absolute);
			var resourceInfo = Application.GetResourceStream(iconUri);
			if (resourceInfo == null) return;
			using var stream = resourceInfo.Stream;
			var reader = new FileSvgReader(new WpfDrawingSettings());
			var drawing = reader.Read(stream);
			if (drawing != null)
				Icon = new DrawingImage(drawing);
		}
		catch { }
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
	}

	private void SaveLinksToJson()
	{
		try
		{
			Directory.CreateDirectory(DataDir);
			var data = new LinkData { Links = LinkPairs.ToList() };
			var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
			File.WriteAllText(LinksJsonPath, json);
		}
		catch (Exception ex)
		{
			MessageBox.Show($"Failed to save: {ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
		}
	}

	private void AppendLinkToJson(LinkPair link)
	{
		try
		{
			var links = new List<LinkPair>();
			if (File.Exists(LinksJsonPath))
			{
				var existing = JsonSerializer.Deserialize<LinkData>(File.ReadAllText(LinksJsonPath));
				if (existing?.Links != null)
					links = existing.Links;
			}
			if (links.Any(l => l.Link.Equals(link.Link, StringComparison.OrdinalIgnoreCase)))
				return;
			links.Add(link);
			Directory.CreateDirectory(DataDir);
			File.WriteAllText(LinksJsonPath, JsonSerializer.Serialize(
				new LinkData { Links = links }, new JsonSerializerOptions { WriteIndented = true }));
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

		_profileNameById.Clear();

		// Windows System group — loaded from SystemProfiles/
		var systemFiles = Directory.Exists(SystemProfilesDir)
			? Directory.GetFiles(SystemProfilesDir, "*.json").OrderBy(f => f).ToList()
			: new List<string>();
		if (systemFiles.Count > 0)
		{
			FiltersComboBox.Items.Add(CreateGroupHeader("Windows System"));
			foreach (var file in systemFiles)
				TryAddSystemProfileItem(file);
		}

		// Built-in group
		var builtInFiles = Directory.Exists(DefaultProfilesDir)
			? Directory.GetFiles(DefaultProfilesDir, "*.json").OrderBy(f => f).ToList()
			: new List<string>();
		if (builtInFiles.Count > 0)
		{
			FiltersComboBox.Items.Add(CreateGroupHeader("Built-in"));
			foreach (var file in builtInFiles)
				TryAddProfileItem(file);
		}

		// My Profiles group
		var userFiles = Directory.Exists(UserProfilesDir)
			? Directory.GetFiles(UserProfilesDir, "*.json").OrderBy(f => f).ToList()
			: new List<string>();
		if (userFiles.Count > 0)
		{
			FiltersComboBox.Items.Add(CreateGroupHeader("My Profiles"));
			foreach (var file in userFiles)
				TryAddProfileItem(file);
		}

		ApplyProfileNames();
	}

	private static ComboBoxItem CreateGroupHeader(string text) => new ComboBoxItem
	{
		Content = text,
		IsEnabled = false,
		FontWeight = FontWeights.Bold,
		Foreground = System.Windows.Media.Brushes.Gray,
		Padding = new Thickness(4, 6, 0, 2),
	};

	private void TryAddProfileItem(string file)
	{
		try
		{
			var profile = JsonSerializer.Deserialize<Profile>(File.ReadAllText(file),
				new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
			if (profile == null) return;
			FiltersComboBox.Items.Add(new ComboBoxItem { Content = profile.Name, Tag = (profile, file) });
			_profileNameById[Path.GetRelativePath(DataDir, file).Replace('\\', '/')] = profile.Name;
		}
		catch { /* skip malformed profiles */ }
	}

	private void TryAddSystemProfileItem(string file)
	{
		try
		{
			var json = File.ReadAllText(file);
			var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
			using var doc = JsonDocument.Parse(json);
			if (doc.RootElement.TryGetProperty("PathsToCheck", out _))
			{
				var target = JsonSerializer.Deserialize<SystemLinkTarget>(json, options);
				if (target == null) return;
				FiltersComboBox.Items.Add(new ComboBoxItem { Content = target.Name, Tag = target });
			}
			else
			{
				var profile = JsonSerializer.Deserialize<Profile>(json, options);
				if (profile == null) return;
				FiltersComboBox.Items.Add(new ComboBoxItem { Content = profile.Name, Tag = (profile, file) });
				_profileNameById[Path.GetRelativePath(DataDir, file).Replace('\\', '/')] = profile.Name;
			}
		}
		catch { /* skip malformed system profiles */ }
	}

	private void FiltersComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (LinkDataGrid == null) return; // fired during InitializeComponent before setup

		if (FiltersComboBox.SelectedItem is ComboBoxItem { Tag: (Profile profile, string filePath) })
		{
			_activeProfile = profile;
			_activeProfilePath = filePath;
			_activeSystemTarget = null;
			ProfileColumn.Visibility = Visibility.Collapsed;
			RootSelectorRow.Visibility = Visibility.Visible;
			CreateLinkButton.Visibility = Visibility.Collapsed;
			CreateAllLinksButton.Visibility = Visibility.Visible;
			AddLinkButton.Visibility = profile.IsReadOnly ? Visibility.Collapsed : Visibility.Visible;
			DeleteProfileButton.Visibility = profile.IsReadOnly ? Visibility.Collapsed : Visibility.Visible;
			ScanLinksButton.Visibility = Visibility.Collapsed;
			bool isBuiltIn = filePath.StartsWith(DefaultProfilesDir, StringComparison.OrdinalIgnoreCase);
			CopyProfileButton.Visibility = isBuiltIn ? Visibility.Visible : Visibility.Collapsed;
			NewProfileButton.Visibility = Visibility.Collapsed;
			LinkRootComboBox.IsEditable = !isBuiltIn;
			TargetRootComboBox.IsEditable = !isBuiltIn;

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
		else if (FiltersComboBox.SelectedItem is ComboBoxItem { Tag: SystemLinkTarget systemTarget })
		{
			_activeProfile = null;
			_activeProfilePath = null;
			_activeSystemTarget = systemTarget;
			ProfileColumn.Visibility = Visibility.Collapsed;
			RootSelectorRow.Visibility = Visibility.Collapsed;
			CreateLinkButton.Visibility = Visibility.Collapsed;
			CreateAllLinksButton.Visibility = Visibility.Collapsed;
			AddLinkButton.Visibility = Visibility.Collapsed;
			DeleteProfileButton.Visibility = Visibility.Collapsed;
			ScanLinksButton.Visibility = Visibility.Collapsed;
			CopyProfileButton.Visibility = Visibility.Collapsed;
			NewProfileButton.Visibility = Visibility.Collapsed;

			LinkPairs.Clear();
			foreach (var pair in SystemLinkScanner.Scan(systemTarget))
				LinkPairs.Add(pair);
			LinkDataGrid.Items.Refresh();
			LinkDataGrid.UnselectAll();
		}
		else
		{
			// "< All Links >" selected
			_activeProfile = null;
			_activeProfilePath = null;
			_activeSystemTarget = null;
			ProfileColumn.Visibility = Visibility.Visible;
			RootSelectorRow.Visibility = Visibility.Collapsed;
			CreateLinkButton.Visibility = Visibility.Visible;
			CreateAllLinksButton.Visibility = Visibility.Collapsed;
			AddLinkButton.Visibility = Visibility.Collapsed;
			DeleteProfileButton.Visibility = Visibility.Collapsed;
			ScanLinksButton.Visibility = Visibility.Visible;
			CopyProfileButton.Visibility = Visibility.Collapsed;
			NewProfileButton.Visibility = Visibility.Visible;

			LinkPairs.Clear();
			LoadLinksFromJson();
			ApplyProfileNames();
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
		LinkDataGrid.Items.Refresh();
		LinkDataGrid.UnselectAll();
	}

	private void ApplyProfileNames()
	{
		foreach (var link in LinkPairs)
		{
			if (link.ProfileId == null) { link.ProfileName = null; continue; }
			link.ProfileName = _profileNameById.TryGetValue(link.ProfileId, out var name) ? name : link.ProfileId;
		}
	}

	private bool AssignMissingProfileIds()
	{
		var profiles = new List<(Profile profile, string filePath)>();
		foreach (var item in FiltersComboBox.Items)
			if (item is ComboBoxItem { Tag: (Profile p, string fp) })
				profiles.Add((p, fp));

		bool anyAssigned = false;
		foreach (var link in LinkPairs)
		{
			if (!string.IsNullOrEmpty(link.ProfileId)) continue;

			bool matched = false;
			foreach (var (profile, filePath) in profiles)
			{
				foreach (var linkRoot in profile.DefaultLinkRoots)
				{
					string expanded = VariableExpander.Expand(linkRoot);
					string rootWithSep = expanded.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
					                     + Path.DirectorySeparatorChar;
					if (!link.Link.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase)) continue;

					string rel = Path.GetRelativePath(expanded, link.Link);
					foreach (var entry in profile.Links)
					{
						if (!string.Equals(entry.RelativeLinkPath, rel, StringComparison.OrdinalIgnoreCase)) continue;
						link.ProfileId = Path.GetRelativePath(DataDir, filePath).Replace('\\', '/');
						anyAssigned = true;
						matched = true;
						break;
					}
					if (matched) break;
				}
				if (matched) break;
			}
		}
		return anyAssigned;
	}

	// Strips only characters illegal in Windows filenames — used to produce human-readable display values
	private static string StripWindowsIllegalChars(string s) =>
		new string(s.Where(c => "/\\:*?\"<>|".IndexOf(c) < 0).ToArray());

	// Strips all non-alphanumeric characters — used to produce compact filename IDs
	private static string StripSpecialChars(string s) =>
		new string(s.Where(char.IsLetterOrDigit).ToArray());

	private (List<string> categories, List<string> linkRoots, List<string> targetRoots) GetProfileParts()
	{
		var cats = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
		var linkRoots = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
		var targetRoots = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var name in _profileNameById.Values)
		{
			int idx = name.IndexOf(": ", StringComparison.Ordinal);
			if (idx > 0 && idx < name.Length - 2)
			{
				cats.Add(StripWindowsIllegalChars(name[..idx].Trim()));
				linkRoots.Add(StripWindowsIllegalChars(name[(idx + 2)..].Trim()));
			}
		}
		foreach (ComboBoxItem item in FiltersComboBox.Items)
		{
			if (item.Tag is (Profile profile, string _))
			{
				foreach (var r in profile.DefaultTargetRoots)
					if (!string.IsNullOrWhiteSpace(r)) targetRoots.Add(r);
			}
		}
		return (cats.ToList(), linkRoots.ToList(), targetRoots.ToList());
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

	private (int exitCode, string output, string error) RunAttrib(string flags, string path)
	{
		var psi = new ProcessStartInfo
		{
			FileName = "cmd.exe",
			Arguments = $"/c ATTRIB {flags} \"{path}\" /L",
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};
		using var p = Process.Start(psi);
		string output = p.StandardOutput.ReadToEnd();
		string error = p.StandardError.ReadToEnd();
		p.WaitForExit();
		return (p.ExitCode, output, error);
	}

	// ── Context menu ─────────────────────────────────────────────────────────

	private void LinkDataGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
	{
		var row = FindAncestor<DataGridRow>((DependencyObject)e.OriginalSource);
		if (row == null)
		{
			LinkDataGrid.ContextMenu = null;
			return;
		}

		LinkDataGrid.SelectedItem = row.Item;

		if (row.Item is not LinkPair link) return;

		bool linkExists = link.LinkValidity == (int)LinkValidityEnum.Valid;
		bool isHidden = link.LinkAttribute != (int)LinkAttributeEnum.None;

		var menu = new ContextMenu();

		if (link.LinkValidity == (int)LinkValidityEnum.Missing)
		{
			var createItem = new MenuItem { Header = "Create Link" };
			createItem.Click += RecreateLink_Click;
			menu.Items.Add(createItem);
		}
		else if (link.LinkValidity == (int)LinkValidityEnum.Broken ||
		         link.LinkValidity == (int)LinkValidityEnum.Mismatch)
		{
			var recreateItem = new MenuItem { Header = "Recreate Link" };
			recreateItem.Click += RecreateLink_Click;
			menu.Items.Add(recreateItem);
		}
		else if (link.LinkValidity == (int)LinkValidityEnum.WrongType &&
		         link.TargetValidity == (int)LinkValidityEnum.Missing)
		{
			var moveCreateItem = new MenuItem { Header = "Move and Create Link" };
			moveCreateItem.Click += MoveAndCreateLink_Click;
			menu.Items.Add(moveCreateItem);
		}

		bool canEdit = _activeSystemTarget == null && _activeProfile != null && !_activeProfile.IsReadOnly;
		if (canEdit)
		{
			var editItem = new MenuItem { Header = "Edit Link" };
			editItem.Click += EditLink_Click;
			menu.Items.Add(editItem);
		}

		if (linkExists)
		{
			var deleteItem = new MenuItem { Header = "Delete Link" };
			deleteItem.Click += DeleteLink_Click;
			menu.Items.Add(deleteItem);
		}

		bool canRemove = (_activeProfile == null && link.LinkValidity == (int)LinkValidityEnum.Missing)
		               || (_activeProfile != null && !_activeProfile.IsReadOnly);
		if (canRemove)
		{
			var removeItem = new MenuItem { Header = "Remove Link" };
			removeItem.Click += RemoveLink_Click;
			menu.Items.Add(removeItem);
		}

		bool canShowHideSystem = _activeSystemTarget == null &&
		                         (_activeProfile == null || !_activeProfile.IsReadOnly);

		if (canShowHideSystem)
		{
			if (isHidden)
			{
				var showItem = new MenuItem { Header = "Show Link" };
				showItem.Click += ShowLink_Click;
				menu.Items.Add(showItem);
			}
			else
			{
				var hideItem = new MenuItem { Header = "Hide Link" };
				hideItem.Click += HideLink_Click;
				menu.Items.Add(hideItem);
			}

			if (link.LinkAttribute == (int)LinkAttributeEnum.Hidden)
			{
				var sysItem = new MenuItem { Header = "System Link" };
				sysItem.Click += SystemLink_Click;
				menu.Items.Add(sysItem);
			}
		}

		if (menu.Items.Count > 0)
			menu.Items.Add(new Separator());

		var openLinkItem = new MenuItem { Header = "Open Link Parent" };
		openLinkItem.Click += OpenLinkRoot_Click;
		menu.Items.Add(openLinkItem);

		var openTargetItem = new MenuItem { Header = "Open Target Parent" };
		openTargetItem.Click += OpenTargetRoot_Click;
		menu.Items.Add(openTargetItem);

		LinkDataGrid.ContextMenu = menu;
	}

	private void EditLink_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;

		var linkForm = new LinkForm(link: link) { IsAdmin = this.IsAdmin };
		if (linkForm.ShowDialog() != true) return;

		var updated = linkForm.Link;
		link.Link = updated.Link;
		link.Target = updated.Target;
		link.LinkType = updated.LinkType;
		link.LinkAttribute = updated.LinkAttribute;
		link.Validate();

		if (_activeProfile == null) SaveLinksToJson();
		LinkDataGrid.Items.Refresh();
	}

	private static T FindAncestor<T>(DependencyObject current) where T : DependencyObject
	{
		while (current != null)
		{
			if (current is T t) return t;
			current = VisualTreeHelper.GetParent(current);
		}
		return null;
	}

	private void RecreateLink_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;

		bool isRecreate = link.LinkValidity == (int)LinkValidityEnum.Valid
		               || link.LinkValidity == (int)LinkValidityEnum.Broken
		               || link.LinkValidity == (int)LinkValidityEnum.Mismatch;
		string title = isRecreate ? "Recreate Link" : "Create Link";

		var result = TryCreateLink(link);

		if (result.Status == "Skipped")
		{
			MessageBox.Show(result.Detail, title, MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		if (_activeProfile == null && _activeSystemTarget == null)
			SaveLinksToJson();
		else
		{
			if (_activeProfilePath != null)
				link.ProfileId = Path.GetRelativePath(DataDir, _activeProfilePath).Replace('\\', '/');
			AppendLinkToJson(link);
		}
		LinkDataGrid.Items.Refresh();

		MessageBox.Show(result.Detail, title, MessageBoxButton.OK,
			result.Status == "Success" ? MessageBoxImage.Information : MessageBoxImage.Error);
	}

	private static string? BuildMklinkCommand(LinkPair link) => link.LinkType switch
	{
		(int)LinkTypeEnum.File      => $"mklink \"{link.Link}\" \"{link.Target}\"",
		(int)LinkTypeEnum.Directory => $"mklink /D \"{link.Link}\" \"{link.Target}\"",
		(int)LinkTypeEnum.Hard      => $"mklink /H \"{link.Link}\" \"{link.Target}\"",
		(int)LinkTypeEnum.Junction  => $"mklink /J \"{link.Link}\" \"{link.Target}\"",
		_ => null
	};

	private static string BuildDeleteCommand(LinkPair link) =>
		(link.LinkType == (int)LinkTypeEnum.File || link.LinkType == (int)LinkTypeEnum.Hard)
			? $"del /F \"{link.Link}\""
			: $"rd /Q \"{link.Link}\"";

	private static string? BuildAttribFlags(LinkPair link) => link.LinkAttribute switch
	{
		(int)LinkAttributeEnum.System => "+H +S",
		(int)LinkAttributeEnum.Hidden => "+H",
		_ => null
	};

	private LinkCreationResult TryCreateLink(LinkPair link)
	{
		bool isRecreate = link.LinkValidity == (int)LinkValidityEnum.Valid
		               || link.LinkValidity == (int)LinkValidityEnum.Broken
		               || link.LinkValidity == (int)LinkValidityEnum.Mismatch;

		string? mklinkCmd = BuildMklinkCommand(link);
		if (mklinkCmd == null)
			return new LinkCreationResult("Skipped", link.Link, link.Target, $"Link type is not set for\n{link.Link}");

		// Use GetAttributes to detect broken reparse points — Exists() returns false for broken symlinks
		bool dirExists = Directory.Exists(link.Link);
		bool fileExists = !dirExists && File.Exists(link.Link);
		bool linkPathExists = dirExists || fileExists;
		if (!linkPathExists)
		{
			try { _ = File.GetAttributes(link.Link); linkPathExists = true; }
			catch { }
		}

		if (!isRecreate)
		{
			if (linkPathExists)
				return new LinkCreationResult("Skipped", link.Link, link.Target,
					$"Something already exists at this location. Use Scan Links to refresh the status before creating.\n\n{link.Link}");
		}
		else
		{
			if (linkPathExists)
			{
				bool isReparsePoint = File.GetAttributes(link.Link).HasFlag(FileAttributes.ReparsePoint);
				if (!isReparsePoint)
				{
					string kind = dirExists ? "Directory" : "File";
					return new LinkCreationResult("Skipped", link.Link, link.Target,
						$"{kind} exists at this location, please re/move it.\n\n{link.Link}");
				}
			}
		}

		string deleteCmd = BuildDeleteCommand(link);
		string fullCmd = (isRecreate && linkPathExists) ? $"{deleteCmd} && {mklinkCmd}" : mklinkCmd;

		string? attribFlags = BuildAttribFlags(link);
		if (attribFlags != null)
			fullCmd += $" && ATTRIB {attribFlags} \"{link.Link}\" /L";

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

		string combined = string.Join("\n", new[] { output, error }.Where(s => !string.IsNullOrWhiteSpace(s)));
		string statusText = p.ExitCode == 0 ? "Success" : $"Failed (exit code {p.ExitCode})";
		string detail = $"Command:\n{fullCmd}\n\n{statusText}\n{combined}".Trim();

		return new LinkCreationResult(p.ExitCode == 0 ? "Success" : "Failed", link.Link, link.Target, detail);
	}

	private void CreateAllLinks_Click(object sender, RoutedEventArgs e)
	{
		var results = new List<LinkCreationResult>();

		foreach (var link in LinkPairs.ToList())
		{
			int validity = link.LinkValidity;
			string? skipReason = null;

			if (validity == (int)LinkValidityEnum.Valid)
				skipReason = "Already valid";
			else if (validity == (int)LinkValidityEnum.WrongType)
				skipReason = "Real file/folder at path — use Move and Create Link";
			else if (validity == (int)LinkValidityEnum.AccessDenied)
				skipReason = "Access denied";
			else if (validity != (int)LinkValidityEnum.Missing &&
			         validity != (int)LinkValidityEnum.Broken &&
			         validity != (int)LinkValidityEnum.Mismatch)
				skipReason = "Unknown status";

			if (skipReason != null)
			{
				results.Add(new LinkCreationResult("Skipped", link.Link, link.Target, skipReason));
				continue;
			}

			var result = TryCreateLink(link);
			if (result.Status != "Skipped")
			{
				if (_activeProfilePath != null)
					link.ProfileId = Path.GetRelativePath(DataDir, _activeProfilePath).Replace('\\', '/');
				AppendLinkToJson(link);
			}
			results.Add(result);
		}

		LinkDataGrid.Items.Refresh();
		new CreateAllLinksResultWindow(results) { Owner = this }.ShowDialog();
	}

	private void MoveAndCreateLink_Click(object sender, RoutedEventArgs e)
	{
		const string title = "Move and Create Link";
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;

		link.Validate();
		if (link.LinkValidity != (int)LinkValidityEnum.WrongType)
		{
			MessageBox.Show("Link is no longer WrongType — scan first to refresh status.", title, MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}
		if (link.TargetValidity != (int)LinkValidityEnum.Missing)
		{
			MessageBox.Show("Target is no longer Missing — scan first to refresh status.", title, MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		bool isDirectory = Directory.Exists(link.Link);
		bool isFile = !isDirectory && File.Exists(link.Link);
		if (!isFile && !isDirectory)
		{
			MessageBox.Show($"Cannot determine if link path is a file or directory:\n{link.Link}", title, MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		string? mklinkCmd = BuildMklinkCommand(link);

		if (mklinkCmd == null)
		{
			MessageBox.Show($"Link type is not set for\n{link.Link}", title, MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		if (MessageBox.Show(
			$"Move:\n  {link.Link}\n\nTo:\n  {link.Target}\n\nThen create a link at the original location. Proceed?",
			title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

		string? targetParent = Path.GetDirectoryName(link.Target);
		if (!string.IsNullOrEmpty(targetParent))
			Directory.CreateDirectory(targetParent);

		// Move: robocopy for directories (handles cross-drive), move /Y for files
		string moveCmd = isDirectory
			? $"robocopy \"{link.Link}\" \"{link.Target}\" /E /MOVE /COPYALL /NP /NFL /NDL /NJS /NJH"
			: $"move /Y \"{link.Link}\" \"{link.Target}\"";

		string moveOutput, moveError;
		int moveExitCode;
		var psiMove = new ProcessStartInfo
		{
			FileName = "cmd.exe",
			Arguments = $"/c {moveCmd}",
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};
		using (var pMove = Process.Start(psiMove))
		{
			moveOutput = pMove.StandardOutput.ReadToEnd();
			moveError = pMove.StandardError.ReadToEnd();
			pMove.WaitForExit();
			moveExitCode = pMove.ExitCode;
		}

		// robocopy exit codes 0–7 are success; file move requires exit 0
		bool moveSuccess = isDirectory ? moveExitCode < 8 : moveExitCode == 0;
		if (!moveSuccess)
		{
			link.Validate();
			LinkDataGrid.Items.Refresh();
			string moveCombined = string.Join("\n", new[] { moveOutput, moveError }.Where(s => !string.IsNullOrWhiteSpace(s)));
			MessageBox.Show(
				$"Move failed (exit code {moveExitCode}).\n\nCommand:\n{moveCmd}\n\n{moveCombined}".Trim(),
				title, MessageBoxButton.OK, MessageBoxImage.Error);
			return;
		}

		// robocopy /MOVE removes files/subdirs but may leave the empty source root — clean it up
		if (isDirectory && Directory.Exists(link.Link))
		{
			var psiRd = new ProcessStartInfo
			{
				FileName = "cmd.exe",
				Arguments = $"/c rd /Q \"{link.Link}\"",
				UseShellExecute = false,
				CreateNoWindow = true
			};
			using var pRd = Process.Start(psiRd);
			pRd?.WaitForExit();
		}

		// Create the link
		string? linkAttribFlags = BuildAttribFlags(link);
		string linkCmd = linkAttribFlags != null
			? $"{mklinkCmd} && ATTRIB {linkAttribFlags} \"{link.Link}\" /L"
			: mklinkCmd;

		string linkOutput, linkError;
		int linkExitCode;
		var psiLink = new ProcessStartInfo
		{
			FileName = "cmd.exe",
			Arguments = $"/c {linkCmd}",
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};
		using (var pLink = Process.Start(psiLink))
		{
			linkOutput = pLink.StandardOutput.ReadToEnd();
			linkError = pLink.StandardError.ReadToEnd();
			pLink.WaitForExit();
			linkExitCode = pLink.ExitCode;
		}

		link.Validate();
		if (_activeProfile == null && _activeSystemTarget == null)
			SaveLinksToJson();
		else
		{
			if (_activeProfilePath != null)
				link.ProfileId = Path.GetRelativePath(DataDir, _activeProfilePath).Replace('\\', '/');
			AppendLinkToJson(link);
		}
		LinkDataGrid.Items.Refresh();

		string allOutput = string.Join("\n", new[]
		{
			$"Move:  {moveCmd}",
			!string.IsNullOrWhiteSpace(moveOutput) ? moveOutput.Trim() : null,
			$"Link:  {linkCmd}",
			!string.IsNullOrWhiteSpace(linkOutput) ? linkOutput.Trim() : null,
			!string.IsNullOrWhiteSpace(linkError)  ? linkError.Trim()  : null
		}.Where(s => s != null));

		string result = linkExitCode == 0 ? "Success" : $"Failed (exit code {linkExitCode})";
		MessageBox.Show($"{result}\n\n{allOutput}".Trim(), title, MessageBoxButton.OK,
			linkExitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Error);
	}

	private void ShowLink_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;

		if (_activeProfile == null)
		{
			string cmd = $"ATTRIB -H -S \"{link.Link}\" /L";
			var (exitCode, output, error) = RunAttrib("-H -S", link.Link);
			link.LinkAttribute = (int)LinkAttributeEnum.None;
			SaveLinksToJson();
			string combined = string.Join("\n", new[] { output, error }.Where(s => !string.IsNullOrWhiteSpace(s)));
			string result = exitCode == 0 ? "Success" : $"Failed (exit code {exitCode})";
			MessageBox.Show($"Command:\n{cmd}\n\n{result}\n{combined}".Trim(), "Show Link",
				MessageBoxButton.OK, exitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Error);
		}
		else
		{
			int index = LinkPairs.IndexOf(link);
			if (index >= 0) _activeProfile.Links[index].LinkAttribute = (int)LinkAttributeEnum.None;
			link.LinkAttribute = (int)LinkAttributeEnum.None;
			SaveActiveProfile();
		}

		LinkDataGrid.Items.Refresh();
	}

	private void HideLink_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;

		if (_activeProfile == null)
		{
			string cmd = $"ATTRIB +H \"{link.Link}\" /L";
			var (exitCode, output, error) = RunAttrib("+H", link.Link);
			link.LinkAttribute = (int)LinkAttributeEnum.Hidden;
			SaveLinksToJson();
			string combined = string.Join("\n", new[] { output, error }.Where(s => !string.IsNullOrWhiteSpace(s)));
			string result = exitCode == 0 ? "Success" : $"Failed (exit code {exitCode})";
			MessageBox.Show($"Command:\n{cmd}\n\n{result}\n{combined}".Trim(), "Hide Link",
				MessageBoxButton.OK, exitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Error);
		}
		else
		{
			int index = LinkPairs.IndexOf(link);
			if (index >= 0) _activeProfile.Links[index].LinkAttribute = (int)LinkAttributeEnum.Hidden;
			link.LinkAttribute = (int)LinkAttributeEnum.Hidden;
			SaveActiveProfile();
		}

		LinkDataGrid.Items.Refresh();
	}

	private void SystemLink_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;

		if (_activeProfile == null)
		{
			string cmd = $"ATTRIB +H +S \"{link.Link}\" /L";
			var (exitCode, output, error) = RunAttrib("+H +S", link.Link);
			link.LinkAttribute = (int)LinkAttributeEnum.System;
			SaveLinksToJson();
			string combined = string.Join("\n", new[] { output, error }.Where(s => !string.IsNullOrWhiteSpace(s)));
			string result = exitCode == 0 ? "Success" : $"Failed (exit code {exitCode})";
			MessageBox.Show($"Command:\n{cmd}\n\n{result}\n{combined}".Trim(), "System Link",
				MessageBoxButton.OK, exitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Error);
		}
		else
		{
			int index = LinkPairs.IndexOf(link);
			if (index >= 0) _activeProfile.Links[index].LinkAttribute = (int)LinkAttributeEnum.System;
			link.LinkAttribute = (int)LinkAttributeEnum.System;
			SaveActiveProfile();
		}

		LinkDataGrid.Items.Refresh();
	}

	private void DeleteLink_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;

		string deleteCmd = BuildDeleteCommand(link);

		var psi = new ProcessStartInfo
		{
			FileName = "cmd.exe",
			Arguments = $"/c {deleteCmd}",
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};

		using var p = Process.Start(psi);
		string output = p.StandardOutput.ReadToEnd();
		string error = p.StandardError.ReadToEnd();
		p.WaitForExit();

		string combined = string.Join("\n", new[] { output, error }.Where(s => !string.IsNullOrWhiteSpace(s)));
		string result = p.ExitCode == 0 ? "Success" : $"Failed (exit code {p.ExitCode})";
		MessageBox.Show(
			$"Command:\n{deleteCmd}\n\n{result}\n{combined}".Trim(),
			"Delete Link", MessageBoxButton.OK,
			p.ExitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Error);

		if (p.ExitCode == 0)
		{
			if (_activeProfile == null && _activeSystemTarget == null)
			{
				LinkPairs.Remove(link);
				SaveLinksToJson();
			}
			else
			{
				link.Validate();
				LinkDataGrid.Items.Refresh();
			}
		}
		else
		{
			link.Validate();
			LinkDataGrid.Items.Refresh();
		}
	}

	private void RemoveLink_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;

		if (_activeProfile == null)
		{
			LinkPairs.Remove(link);
			SaveLinksToJson();
			return;
		}

		int index = LinkPairs.IndexOf(link);
		if (index >= 0 && index < _activeProfile.Links.Count)
			_activeProfile.Links.RemoveAt(index);
		SaveActiveProfile();
		LoadProfileLinks();
	}

	private void OpenLinkRoot_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;
		OpenInExplorer(link.Link);
	}

	private void OpenTargetRoot_Click(object sender, RoutedEventArgs e)
	{
		var link = LinkDataGrid.SelectedItem as LinkPair;
		if (link == null) return;
		OpenInExplorer(link.Target);
	}

	private static void OpenInExplorer(string path)
	{
		if (string.IsNullOrWhiteSpace(path)) return;
		string parent = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(parent))
			Process.Start("explorer.exe", $"\"{parent}\"");
	}

	// ── Toolbar buttons ───────────────────────────────────────────────────────

	private void CopyProfile_Click(object sender, RoutedEventArgs e)
	{
		if (_activeProfile == null) return;

		var dlg = new CopyProfileDialog(_activeProfile.Name) { Owner = this };
		if (dlg.ShowDialog() != true) return;
		string name = dlg.ProfileName!;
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

		foreach (ComboBoxItem item in FiltersComboBox.Items)
		{
			if (item.Tag is (Profile p, string _) && p.Name == name)
			{
				FiltersComboBox.SelectedItem = item;
				break;
			}
		}
	}

	private void NewProfile_Click(object sender, RoutedEventArgs e)
	{
		var (categories, linkRoots, targetRoots) = GetProfileParts();
		var dlg = new NewProfileDialog(categories, linkRoots, targetRoots) { Owner = this };
		if (dlg.ShowDialog() != true) return;

		string linkRoot = dlg.LinkRoot.Trim();
		string targetRoot = dlg.TargetRoot.Trim();
		string name = dlg.ProfileName.Trim();
		string rawFileName = dlg.FileName.Trim();
		string fileName = rawFileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
			? rawFileName : rawFileName + ".json";
		if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(fileName)) return;

		Directory.CreateDirectory(UserProfilesDir);
		string destPath = Path.Combine(UserProfilesDir, fileName);

		var profile = new Profile
		{
			Name = name,
			IsReadOnly = false,
			DefaultLinkRoots = new List<string> { linkRoot },
			DefaultTargetRoots = new List<string> { targetRoot },
			Links = new List<ProfileLinkEntry>()
		};

		File.WriteAllText(destPath, JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
		LoadProfiles();

		foreach (ComboBoxItem item in FiltersComboBox.Items)
		{
			if (item.Tag is (Profile _, string path) && path.Equals(destPath, StringComparison.OrdinalIgnoreCase))
			{
				FiltersComboBox.SelectedItem = item;
				break;
			}
		}
	}

	private void LoadProfile_Click(object sender, RoutedEventArgs e)
	{
		// Profiles are loaded automatically at startup from the Profiles/ and UserProfiles/ dirs.
		// This button reloads them in case files were added externally.
		LoadProfiles();
		MessageBox.Show("Profiles reloaded.", "Reload Profiles", MessageBoxButton.OK, MessageBoxImage.Information);
	}

	private void DeleteProfile_Click(object sender, RoutedEventArgs e)
	{
		if (_activeProfile == null || _activeProfile.IsReadOnly) return;
		if (FiltersComboBox.SelectedItem is not ComboBoxItem { Tag: (Profile _, string filePath) }) return;

		var result = MessageBox.Show(
			$"Delete profile \"{_activeProfile.Name}\"? This cannot be undone.",
			"Delete Profile", MessageBoxButton.YesNo, MessageBoxImage.Warning);
		if (result != MessageBoxResult.Yes) return;

		File.Delete(filePath);
		LoadProfiles();
		FiltersComboBox.SelectedIndex = 0;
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
		LinkDataGrid.Items.Refresh();
		LinkDataGrid.UnselectAll();
		if (_activeProfile == null) SaveLinksToJson();
	}

	private void RefreshLinks_Click(object sender, RoutedEventArgs e)
	{
		ScanAllLinks();
		if (_activeProfile == null && AssignMissingProfileIds())
		{
			ApplyProfileNames();
			SaveLinksToJson();
			LinkDataGrid.Items.Refresh();
		}
		MessageBox.Show("Successfully refreshed links.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
	}

	private async void ScanLinks_Click(object sender, RoutedEventArgs e)
	{
		var dialog = new System.Windows.Forms.FolderBrowserDialog
		{
			Description = "Select a folder to scan for existing symbolic links and junctions",
			UseDescriptionForTitle = true
		};

		if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
			return;

		ScanLinksButton.IsEnabled = false;
		RefreshLinksButton.IsEnabled = false;
		ScanProgressRow.Visibility = Visibility.Visible;

		var progress = new Progress<string>(path => ScanStatusText.Text = path);
		var found = await Task.Run(() => SystemLinkScanner.ScanDirectory(dialog.SelectedPath, progress));

		ScanProgressRow.Visibility = Visibility.Collapsed;
		ScanStatusText.Text = string.Empty;
		ScanLinksButton.IsEnabled = true;
		RefreshLinksButton.IsEnabled = true;

		int added = 0;
		int skipped = 0;

		foreach (var pair in found)
		{
			bool alreadyExists = LinkPairs.Any(
				lp => lp.Link.Equals(pair.Link, StringComparison.OrdinalIgnoreCase));

			if (alreadyExists)
			{
				skipped++;
			}
			else
			{
				LinkPairs.Add(pair);
				AppendLinkToJson(pair);
				added++;
			}
		}

		LinkDataGrid.Items.Refresh();
		LinkDataGrid.UnselectAll();

		MessageBox.Show(
			$"Found {found.Count} link{(found.Count == 1 ? "" : "s")}. " +
			$"Added {added} new, {skipped} already in list.",
			"Scan Complete", MessageBoxButton.OK, MessageBoxImage.Information);
	}
}
