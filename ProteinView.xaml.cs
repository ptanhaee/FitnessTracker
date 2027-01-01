using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace FitnessTracker;

public partial class ProteinView : UserControl
{
    internal FitnessStore Store { private get; set; } = null!;
    private DateTime displayedDay;

    public ProteinView() => InitializeComponent();

    internal void Refresh(DateTime today)
    {
        if (displayedDay != today)
        {
            if (displayedDay == default || DateInput.Text == displayedDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                DateInput.Text = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            displayedDay = today;
            Status.Text = "";
        }

        var days = Store.ProteinDays;
        History.ItemsSource = days;
        HistoryCount.Text = days.Count == 1 ? "1 day logged" : $"{days.Count:N0} days logged";
        EmptyHistory.Visibility = days.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var recent = days.Where(d => d.Date >= today.AddDays(-6) && d.Date <= today).ToDictionary(d => d.Date);
        var current = recent.GetValueOrDefault(today);
        TodayTotal.Text = current?.Total ?? "0 g";
        TodayCount.Text = current?.Entries.Count switch
        {
            null => "No entries yet",
            1 => "1 entry",
            var count => $"{count} entries"
        };
        DaysLogged.Text = $"{recent.Count} of the last 7 days logged";
        var peak = recent.Count == 0 ? 1m : recent.Values.Max(d => d.Grams);
        Week.ItemsSource = Enumerable.Range(-6, 7).Select(offset =>
        {
            var date = today.AddDays(offset);
            var data = recent.GetValueOrDefault(date);
            return new
            {
                Date = date,
                IsToday = date == today,
                Day = date == today ? "Today" : date.ToString("ddd"),
                Amount = data?.Total ?? "—",
                Height = data == null ? 0 : Math.Max(2, 108 * (double)(data.Grams / peak))
            };
        }).ToList();
    }

    private void ProteinKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.OriginalSource is not TextBox) return;
        SaveProtein(sender, e);
        e.Handled = true;
    }

    private void SaveProtein(object sender, RoutedEventArgs e) => MainWindow.SaveEntry(Status, () =>
    {
        if (!FitnessStore.TryNumber(GramsInput.Text.Trim(), out var grams))
            throw new ArgumentException("Enter protein in grams, for example 25 or 12.5.");
        var date = MainWindow.ParseDate(DateInput.Text);
        Store.AddProtein(grams, date);
        GramsInput.Clear();
        GramsInput.Focus();
        return $"Added {grams:G29} g · {date:MMM d, yyyy}";
    });

    private void EditProtein(object sender, RoutedEventArgs e)
    {
        var entry = (ProteinEntry)((Button)sender).DataContext;
        var dialog = new EditProteinWindow(Store, entry) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) ShowStatus("Entry updated.");
    }

    private void DeleteProtein(object sender, RoutedEventArgs e)
    {
        var entry = (ProteinEntry)((Button)sender).DataContext;
        var summary = $"Protein\n{entry.Date:MMM d, yyyy} · {entry.Grams:G29} g";
        var dialog = new DeleteEntryWindow(summary, () => Store.DeleteProtein(entry)) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) ShowStatus("Entry deleted.");
    }

    private void ShowStatus(string message)
    {
        Status.Text = message;
        Status.SetResourceReference(ForegroundProperty, "AccentBrush");
    }
}
