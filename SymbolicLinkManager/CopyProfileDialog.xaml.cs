using System.Windows;

namespace SymbolicLinkManager;

public partial class CopyProfileDialog : Window
{
	public string? ProfileName => NameTextBox.Text;

	public CopyProfileDialog(string defaultName)
	{
		InitializeComponent();
		NameTextBox.Text = defaultName;
		Loaded += (_, _) => { NameTextBox.Focus(); NameTextBox.SelectAll(); };
	}

	private void CopyButton_Click(object sender, RoutedEventArgs e)
		=> DialogResult = true;
}
