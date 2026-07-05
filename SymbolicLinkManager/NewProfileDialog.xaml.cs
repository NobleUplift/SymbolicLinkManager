using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace SymbolicLinkManager;

public partial class NewProfileDialog : Window
{
	public string Category => CategoryComboBox.Text;
	public string LinkParentDirectory => LinkParentDirComboBox.Text;

	public NewProfileDialog(IEnumerable<string> categories, IEnumerable<string> linkParentDirs)
	{
		InitializeComponent();
		CategoryComboBox.ItemsSource = new List<string>(categories);
		LinkParentDirComboBox.ItemsSource = new List<string>(linkParentDirs);
		Loaded += (_, _) => { FilenamePreview.Text = ".json"; CategoryComboBox.Focus(); };
	}

	private static string StripSpecialChars(string s) =>
		new string(s.Where(char.IsLetterOrDigit).ToArray());

	private void UpdatePreview()
	{
		string cat = CategoryComboBox.Text.Trim();
		string dir = LinkParentDirComboBox.Text.Trim();

		NamePreview.Text = cat.Length > 0 && dir.Length > 0 ? $"{cat}: {dir}"
		                 : cat.Length > 0 ? cat
		                 : dir;

		FilenamePreview.Text = cat.Length == 0 && dir.Length == 0
			? ".json"
			: $"{StripSpecialChars(cat)}_{StripSpecialChars(dir)}.json";
	}

	private void CategoryComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e) => UpdatePreview();
	private void CategoryComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (e.AddedItems.Count > 0 && e.AddedItems[0] is string selected)
			CategoryComboBox.Text = selected;
		UpdatePreview();
	}
	private void LinkParentDirComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e) => UpdatePreview();
	private void LinkParentDirComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (e.AddedItems.Count > 0 && e.AddedItems[0] is string selected)
			LinkParentDirComboBox.Text = selected;
		UpdatePreview();
	}

	private void CreateButton_Click(object sender, RoutedEventArgs e)
	{
		if (string.IsNullOrWhiteSpace(CategoryComboBox.Text) || string.IsNullOrWhiteSpace(LinkParentDirComboBox.Text))
		{
			MessageBox.Show("Both Category and Link Parent Directory are required.", "New Profile",
				MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}
		DialogResult = true;
	}
}
