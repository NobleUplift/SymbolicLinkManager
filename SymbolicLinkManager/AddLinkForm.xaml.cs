using SymbolicLinkManager.Json;
using SymbolicLinkManager.Services;
using System.Windows;
using System.Windows.Controls;

namespace SymbolicLinkManager;

public partial class AddLinkForm : Window
{
	private readonly string _linkRoot;
	private readonly string _targetRoot;
	private bool _targetEdited = false;

	public ProfileLinkEntry? Entry { get; private set; }

	public AddLinkForm(string linkRoot, string targetRoot)
	{
		InitializeComponent();
		_linkRoot = linkRoot;
		_targetRoot = targetRoot;
		RelativeTargetTextBox.TextChanged += RelativeTargetTextBox_TextChanged;
	}

	private void RelativeLinkTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (!_targetEdited)
			RelativeTargetTextBox.Text = RelativeLinkTextBox.Text;
		UpdatePreviews();
	}

	private void RelativeTargetTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		// Once user manually edits target, stop mirroring
		if (RelativeTargetTextBox.Text != RelativeLinkTextBox.Text)
			_targetEdited = true;
		UpdatePreviews();
	}

	private void UpdatePreviews()
	{
		if (LinkPreviewTextBox == null) return;
		string relLink = RelativeLinkTextBox?.Text ?? "";
		string relTarget = RelativeTargetTextBox?.Text ?? "";
		LinkPreviewTextBox.Text = relLink.Length > 0 ? VariableExpander.Resolve(_linkRoot, relLink) : "";
		TargetPreviewTextBox.Text = relTarget.Length > 0 ? VariableExpander.Resolve(_targetRoot, relTarget) : "";
	}

	private void AddButton_Click(object sender, RoutedEventArgs e)
	{
		if (string.IsNullOrWhiteSpace(RelativeLinkTextBox.Text))
		{
			MessageBox.Show("Relative link path is required.", "Add Link", MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		int linkType = TypeJunctionRadio.IsChecked == true ? (int)LinkTypeEnum.Junction
			: TypeDirectoryRadio.IsChecked == true ? (int)LinkTypeEnum.Directory
			: TypeFileRadio.IsChecked == true ? (int)LinkTypeEnum.File
			: (int)LinkTypeEnum.Hard;

		int linkAttr = AttrSystemRadio.IsChecked == true ? (int)LinkAttributeEnum.System
			: AttrHiddenRadio.IsChecked == true ? (int)LinkAttributeEnum.Hidden
			: (int)LinkAttributeEnum.None;

		Entry = new ProfileLinkEntry
		{
			RelativeLinkPath = RelativeLinkTextBox.Text,
			RelativeTargetPath = string.IsNullOrWhiteSpace(RelativeTargetTextBox.Text)
				? RelativeLinkTextBox.Text
				: RelativeTargetTextBox.Text,
			LinkType = linkType,
			LinkAttribute = linkAttr
		};

		DialogResult = true;
	}

	private void CancelButton_Click(object sender, RoutedEventArgs e)
		=> DialogResult = false;
}
