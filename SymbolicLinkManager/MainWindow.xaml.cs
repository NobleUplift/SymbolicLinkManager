using SymbolicLinkManager.Json;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace SymbolicLinkManager;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window, INotifyPropertyChanged
{
	private static readonly string LinksJsonPath =
		Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Links.json");

	private bool _isSyncingScroll = false;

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
	{
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}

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
		ScanAllLinks();
	}

	private void CheckUACStatus()
	{
		using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
		{
			WindowsPrincipal principal = new WindowsPrincipal(identity);
			IsAdmin = principal.IsInRole(WindowsBuiltInRole.Administrator);
		}

		if (!IsAdmin)
		{
			MessageBox.Show(
				"The program is not running with User Account Control (UAC) enabled. Some features may not work correctly.",
				"UAC Warning",
				MessageBoxButton.OK,
				MessageBoxImage.Warning
			);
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
				{
					foreach (var link in linkData.Links)
					{
						LinkPairs.Add(link);
					}
				}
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

	private void LinkListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (LinkListBox.SelectedItem != null)
		{
			int index = LinkListBox.SelectedIndex;
			TargetListBox.SelectedIndex = index;
			TargetListBox.ScrollIntoView(TargetListBox.Items[LinkListBox.SelectedIndex]);
			PropertiesPanel.DataContext = LinkPairs[index];
		}
		else
		{
			foreach (var child in PropertiesPanel.Children)
			{
				if (child is CheckBox cb)
					cb.IsChecked = false;
			}
		}
	}

	private void TargetListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (TargetListBox.SelectedItem != null)
		{
			int index = TargetListBox.SelectedIndex;
			LinkListBox.SelectedIndex = index;
			PropertiesPanel.DataContext = LinkPairs[index];
			LinkListBox.ScrollIntoView(LinkListBox.Items[TargetListBox.SelectedIndex]);
		}
		else
		{
			foreach (var child in PropertiesPanel.Children)
			{
				if (child is CheckBox cb)
					cb.IsChecked = false;
			}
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

	private static LinkPair GetContextMenuLinkPair(object sender)
	{
		if (sender is MenuItem { Parent: ContextMenu { PlacementTarget: FrameworkElement element } })
			return element.DataContext as LinkPair;
		return null;
	}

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

		string fullCmd = $"{deleteCmd} && {mklinkCmd}";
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
		SaveLinksToJson();
		RefreshPropertiesPanel();

		string combined = string.Join("\n", new[] { output, error }.Where(s => !string.IsNullOrWhiteSpace(s)));
		string result = p.ExitCode == 0 ? "Success" : $"Failed (exit code {p.ExitCode})";
		MessageBox.Show(
			$"Command:\n{fullCmd}\n\n{result}\n{combined}".Trim(),
			"Recreate Link",
			MessageBoxButton.OK,
			p.ExitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Error
		);
	}

	private void ShowLink_Click(object sender, RoutedEventArgs e)
	{
		if (LinkListBox.SelectedItem is LinkPair link)
		{
			RunAttrib("-H -S", link.Link);
			link.LinkAttribute = (int)LinkAttributeEnum.None;
			SaveLinksToJson();
			RefreshPropertiesPanel();
		}
	}

	private void HideLink_Click(object sender, RoutedEventArgs e)
	{
		if (LinkListBox.SelectedItem is LinkPair link)
		{
			RunAttrib("+H", link.Link);
			link.LinkAttribute = (int)LinkAttributeEnum.Hidden;
			SaveLinksToJson();
			RefreshPropertiesPanel();
		}
	}

	private void SystemLink_Click(object sender, RoutedEventArgs e)
	{
		if (LinkListBox.SelectedItem is LinkPair link)
		{
			RunAttrib("+H +S", link.Link);
			link.LinkAttribute = (int)LinkAttributeEnum.System;
			SaveLinksToJson();
			RefreshPropertiesPanel();
		}
	}

	private void DeleteLink_Click(object sender, RoutedEventArgs e)
	{
		if (LinkListBox.SelectedItem is LinkPair link)
		{
			LinkPairs.Remove(link);
			SaveLinksToJson();
			RefreshPropertiesPanel();
		}
	}

	private void SaveProfile_Click(object sender, RoutedEventArgs e)
	{
		// Implement logic to save the profile
	}

	private void LoadProfile_Click(object sender, RoutedEventArgs e)
	{
		// Implement logic to load the profile
	}

	private void CreateLink_Click(object sender, RoutedEventArgs e)
	{
		var linkForm = new LinkForm();
		linkForm.IsAdmin = this.IsAdmin;
		if (linkForm.ShowDialog() == true)
		{
			LinkPairs.Add(linkForm.Link);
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
		SaveLinksToJson();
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
