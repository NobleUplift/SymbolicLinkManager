using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;

namespace SymbolicLinkManager;

public partial class CreateAllLinksResultWindow : Window
{
    public CreateAllLinksResultWindow(IReadOnlyList<LinkCreationResult> results)
    {
        InitializeComponent();

        int succeeded = 0, failed = 0, skipped = 0;
        var items = new ObservableCollection<LinkCreationResult>();
        foreach (var r in results)
        {
            items.Add(r);
            if (r.Status == "Success") succeeded++;
            else if (r.Status == "Failed") failed++;
            else skipped++;
        }

        ResultsGrid.ItemsSource = items;
        SucceededText.Text = $"Succeeded: {succeeded}";
        FailedText.Text    = $"Failed: {failed}";
        SkippedText.Text   = $"Skipped: {skipped}";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

public record LinkCreationResult(string Status, string Link, string Target, string Detail)
{
    public string DetailDisplay => Detail.Replace('\n', ' ');
}
