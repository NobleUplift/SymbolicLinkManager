using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace SymbolicLinkManager;

public partial class NewProfileDialog : Window
{
	public string Category => CategoryComboBox.Text;
	public string LinkRoot => LinkRootComboBox.Text;
	public string TargetRoot => TargetRootComboBox.Text;
	public string ProfileName => NameTextBox.Text;
	public string FileName => FilenameTextBox.Text;

	private bool _nameOverridden;
	private bool _filenameOverridden;
	private bool _updatingPreview;

	public NewProfileDialog(IEnumerable<string> categories, IEnumerable<string> linkRoots, IEnumerable<string> targetRoots)
	{
		InitializeComponent();
		CategoryComboBox.ItemsSource = new List<string>(categories);
		LinkRootComboBox.ItemsSource = new List<string>(linkRoots);
		TargetRootComboBox.ItemsSource = new List<string>(targetRoots);
		Loaded += (_, _) =>
		{
			_updatingPreview = true;
			FilenameTextBox.Text = ".json";
			_updatingPreview = false;
			CategoryComboBox.Focus();
		};
	}

	private static string StripSpecialChars(string s) =>
		new string(s.Where(char.IsLetterOrDigit).ToArray());

	// "%LOCALAPPDATA:C=D%" → "LOCALAPPDATA", "%APPDATA%" → "APPDATA", "Documents" → "Documents"
	private static string EnvVarName(string root)
	{
		var s = root.Trim('%');
		var colon = s.IndexOf(':');
		return colon >= 0 ? s[..colon] : s;
	}

	private void UpdatePreview()
	{
		string cat    = CategoryComboBox.Text.Trim();
		string dir    = LinkRootComboBox.Text.Trim();
		string target = TargetRootComboBox.Text.Trim();

		bool varsDiffer = dir.Length > 0 && target.Length > 0 &&
			!EnvVarName(dir).Equals(EnvVarName(target), StringComparison.OrdinalIgnoreCase);

		_updatingPreview = true;

		if (!_nameOverridden)
		{
			string nameSuffix = varsDiffer ? $"{dir} to {target}" : dir;
			NameTextBox.Text = cat.Length > 0 && dir.Length > 0 ? $"{cat}: {nameSuffix}"
			                 : cat.Length > 0 ? cat
			                 : dir;
		}

		if (!_filenameOverridden)
		{
			string fileSuffix = varsDiffer
				? $"{StripSpecialChars(dir)}_{StripSpecialChars(target)}"
				: StripSpecialChars(dir);
			FilenameTextBox.Text = cat.Length == 0 && dir.Length == 0
				? ".json"
				: $"{StripSpecialChars(cat)}_{fileSuffix}.json";
		}

		_updatingPreview = false;
	}

	private void NameTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (!_updatingPreview) _nameOverridden = true;
	}

	private void FilenameTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (!_updatingPreview) _filenameOverridden = true;
	}

	private void CategoryComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e) => UpdatePreview();
	private void CategoryComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (e.AddedItems.Count > 0 && e.AddedItems[0] is string selected)
			CategoryComboBox.Text = selected;
		UpdatePreview();
	}
	private void LinkRootComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e) => UpdatePreview();
	private void LinkRootComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (e.AddedItems.Count > 0 && e.AddedItems[0] is string selected)
			LinkRootComboBox.Text = selected;
		UpdatePreview();
	}
	private void TargetRootComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e) => UpdatePreview();
	private void TargetRootComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (e.AddedItems.Count > 0 && e.AddedItems[0] is string selected)
			TargetRootComboBox.Text = selected;
		UpdatePreview();
	}

	private void CreateButton_Click(object sender, RoutedEventArgs e)
	{
		if (string.IsNullOrWhiteSpace(CategoryComboBox.Text) ||
		    string.IsNullOrWhiteSpace(LinkRootComboBox.Text) ||
		    string.IsNullOrWhiteSpace(TargetRootComboBox.Text))
		{
			MessageBox.Show("Category, Link Root, and Target Root are all required.", "New Profile",
				MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}
		if (string.IsNullOrWhiteSpace(NameTextBox.Text))
		{
			MessageBox.Show("Name is required.", "New Profile",
				MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}
		if (string.IsNullOrWhiteSpace(FilenameTextBox.Text) || FilenameTextBox.Text == ".json")
		{
			MessageBox.Show("Filename is required.", "New Profile",
				MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}
		DialogResult = true;
	}
}
