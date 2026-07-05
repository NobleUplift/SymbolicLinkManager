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
		Loaded += (_, _) => CategoryComboBox.Focus();
	}

	private void UpdatePreview()
	{
		string cat = CategoryComboBox.Text.Trim();
		string dir = LinkParentDirComboBox.Text.Trim();
		FilenamePreview.Text = (cat.Length > 0 || dir.Length > 0)
			? $"{cat}_{dir}.json"
			: string.Empty;
	}

	private void CategoryComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e) => UpdatePreview();
	private void CategoryComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePreview();
	private void LinkParentDirComboBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e) => UpdatePreview();
	private void LinkParentDirComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePreview();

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
