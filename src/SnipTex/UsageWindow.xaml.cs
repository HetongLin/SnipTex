using System.Windows;
using SnipTex.Domain;

namespace SnipTex;

public partial class UsageWindow : Window
{
    public UsageWindow(IReadOnlyList<UsageRecord> records)
    {
        InitializeComponent();
        var now = DateTimeOffset.Now;
        var today = records.Where(record => record.TimestampUtc.ToLocalTime().Date == now.Date).ToList();
        var month = records.Where(record =>
        {
            var local = record.TimestampUtc.ToLocalTime();
            return local.Year == now.Year && local.Month == now.Month;
        }).ToList();

        SummaryText.Text =
            $"Today\n" +
            $"  Requests: {today.Count}\n" +
            $"  Successful: {today.Count(record => record.Success)}\n" +
            $"  Estimated cost: CNY {today.Sum(record => record.EstimatedCostCny):F4}\n\n" +
            $"This month\n" +
            $"  Requests: {month.Count}\n" +
            $"  Successful: {month.Count(record => record.Success)}\n" +
            $"  Input tokens: {month.Sum(record => record.InputTokens)}\n" +
            $"  Output tokens: {month.Sum(record => record.OutputTokens)}\n" +
            $"  Estimated cost: CNY {month.Sum(record => record.EstimatedCostCny):F4}\n\n" +
            "No screenshots or recognized text are stored.";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
