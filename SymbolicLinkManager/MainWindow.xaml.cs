using SymbolicLinkManager.Json;
using System.Collections.ObjectModel;
using System.ComponentModel;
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
	private bool _isAdmin= false;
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
		string filePath = "Links.json";
		if (File.Exists(filePath))
		{
			try
			{
				string json = File.ReadAllText(filePath);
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
			MessageBox.Show("The file 'links.json' does not exist.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
		}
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
			//PropertiesPanel.Visibility = Visibility.Collapsed;
			//PropertiesPanel.Visibility = Visibility.Visible;
			foreach (var child in PropertiesPanel.Children)
			{
				if (child is CheckBox cb)
					cb.IsChecked = false;
			}
			// Optionally, handle selection to update CheckBoxes based on the selected item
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
			//PropertiesPanel.Visibility = Visibility.Visible;
		}
		else
		{
			foreach (var child in PropertiesPanel.Children)
			{
				if (child is CheckBox cb)
					cb.IsChecked = false;
			}
			//PropertiesPanel.Visibility = Visibility.Collapsed;
		}
	}

	private void RecreateLink_Click(object sender, RoutedEventArgs e)
	{
		// Implement logic to recreate the link
		RefreshPropertiesPanel();
	}

	private void ShowLink_Click(object sender, RoutedEventArgs e)
	{
		if (LinkListBox.SelectedItem is LinkPair link)
		{
			link.LinkAttribute = (int)LinkAttributeEnum.None;
			RefreshPropertiesPanel();
		}
	}

	private void HideLink_Click(object sender, RoutedEventArgs e)
	{
		if (LinkListBox.SelectedItem is LinkPair link)
		{
			link.LinkAttribute = (int)LinkAttributeEnum.Hidden;
			RefreshPropertiesPanel();
		}
	}

	private void SystemLink_Click(object sender, RoutedEventArgs e)
	{
		if (LinkListBox.SelectedItem is LinkPair link)
		{
			link.LinkAttribute = (int)LinkAttributeEnum.System;
			RefreshPropertiesPanel();
		}
	}

	private void DeleteLink_Click(object sender, RoutedEventArgs e)
	{
		if (LinkListBox.SelectedItem is LinkPair link)
		{
			LinkPairs.Remove(link);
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

	private void ScanLinks_Click(object sender, RoutedEventArgs e)
	{
		foreach (var link in LinkPairs)
		{
			link.Validate();
		}
		LinkListBox.Items.Refresh();
		TargetListBox.Items.Refresh();
		LinkListBox.SelectedIndex = -1;
		TargetListBox.SelectedIndex = -1;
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
