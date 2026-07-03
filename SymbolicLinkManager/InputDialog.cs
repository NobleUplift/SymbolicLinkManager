using System.Windows;
using System.Windows.Controls;
using TextBox = System.Windows.Controls.TextBox;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace SymbolicLinkManager;

internal static class InputDialog
{
	public static string? Show(string prompt, string title, string defaultValue = "")
	{
		var win = new Window
		{
			Title = title,
			Width = 380,
			Height = 140,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false
		};

		var grid = new Grid { Margin = new Thickness(10) };
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		var label = new TextBlock { Text = prompt, Margin = new Thickness(0, 0, 0, 4) };
		Grid.SetRow(label, 0);

		var textBox = new TextBox { Text = defaultValue, Margin = new Thickness(0, 0, 0, 8) };
		Grid.SetRow(textBox, 1);

		var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
		Grid.SetRow(btnPanel, 2);

		string? result = null;

		var ok = new Button { Content = "OK", Width = 70, Margin = new Thickness(0, 0, 5, 0), IsDefault = true };
		ok.Click += (_, _) => { result = textBox.Text; win.DialogResult = true; };

		var cancel = new Button { Content = "Cancel", Width = 70, IsCancel = true };

		btnPanel.Children.Add(ok);
		btnPanel.Children.Add(cancel);

		grid.Children.Add(label);
		grid.Children.Add(textBox);
		grid.Children.Add(btnPanel);
		win.Content = grid;

		textBox.Focus();
		textBox.SelectAll();

		win.ShowDialog();
		return result;
	}
}
