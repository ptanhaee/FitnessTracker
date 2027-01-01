using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FitnessTracker;

internal static partial class Checks
{
    private static void CheckProtein(string fixture, string artifacts)
    {
        var directory = Directory.CreateDirectory(Path.Combine(fixture, "protein")).FullName;
        var path = Path.Combine(directory, "ProteinHistory.json");
        var store = new FitnessStore(directory);
        var today = DateTime.Today;
        var window = new MainWindow(store);
        window.Show();
        Pump();
        Check(window.DashboardTab.IsSelected && !File.Exists(path), "Existing users start on the dashboard without a protein file");
        window.ProteinTab.IsSelected = true;
        Pump();
        var view = window.Protein;
        Check(view.IsVisible && view.EmptyHistory.IsVisible && view.DateInput.Text == $"{today:yyyy-MM-dd}" &&
              view.Week.Items.Count == 7, "Protein tab opens with today's date and an empty week");
        Render(window, Path.Combine(artifacts, "protein-empty.png"), 1100, 700);

        void Add(string grams, DateTime date)
        {
            view.GramsInput.Text = grams;
            view.DateInput.Text = $"{date:yyyy-MM-dd}";
            view.SaveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
        }
        Add("abc", today);
        Add("0", today);
        Add("-1", today);
        Add("25", today.AddDays(1));
        Check(!File.Exists(path) && view.Status.Text.Contains("future"), "Invalid, nonpositive and future protein entries are rejected");
        Add("82", today.AddDays(-7));
        Add("96", today.AddDays(-6));
        Add("72", today.AddDays(-5));
        Add("105", today.AddDays(-3));
        Add("83", today.AddDays(-2));
        Add("90", today.AddDays(-1));
        Add("27.5", today);
        Add("27.5", today);
        Check(view.TodayTotal.Text == "55 g" && view.TodayCount.Text == "2 entries" &&
              view.History.Items.Count == 7 && view.DaysLogged.Text.StartsWith("6 of"),
              "Same-day servings add up and the chart excludes entries older than seven days");
        var saved = new FitnessStore(directory);
        Check(saved.ProteinEntries.Count == 8 && !File.ReadAllText(path).Contains("\"Food\"") &&
              saved.ProteinEntries[^1].Grams == 27.5m && File.Exists(path + ".bak") &&
              Directory.GetFiles(directory).Length == 2, "Protein entries and their backup persist separately from other data");
        Render(window, Path.Combine(artifacts, "protein-small.png"), 1100, 700);
        Check(view.FormScroll.ScrollableHeight == 0, "Protein form and save feedback fit the minimum window");
        Render(window, Path.Combine(artifacts, "protein.png"), 1440, 960);
        var chips = window.PalettePicker.Children.OfType<RadioButton>().ToList();
        chips.Last().IsChecked = true;
        Render(window, Path.Combine(artifacts, "protein-light-small.png"), 1100, 700);
        chips.First().IsChecked = true;
        Pump();
        Add(decimal.MaxValue.ToString(), today);
        Check(store.ProteinEntries.Count == 8 && new FitnessStore(directory).ProteinDays[0].Grams == 55,
              "An overflowing total leaves the saved protein history untouched");

        void ClickRow(string action)
        {
            var button = Buttons(view.History).First(b => Equals(b.Content, action));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
        }
        Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() =>
        {
            var editor = Application.Current.Windows.OfType<EditProteinWindow>().Single();
            editor.GramsInput.Text = "31";
            editor.DateInput.Text = $"{today.AddDays(-1):yyyy-MM-dd}";
            editor.CommitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }));
        ClickRow("Edit");
        Check(view.TodayTotal.Text == $"{27.5m} g" && new FitnessStore(directory).ProteinEntries[^1].Grams == 31 &&
              store.ProteinEntries[^1].Date == today.AddDays(-1), "Editing a protein entry updates its grams, date and daily total");
        Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => Application.Current.Windows.OfType<DeleteEntryWindow>().Single().DialogResult = false));
        ClickRow("Delete");
        Check(store.ProteinEntries.Count == 8, "Cancel leaves the protein entry intact");
        Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => Application.Current.Windows.OfType<DeleteEntryWindow>().Single().CommitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
        ClickRow("Delete");
        Check(view.TodayTotal.Text == "0 g" && new FitnessStore(directory).ProteinEntries.Count == 7,
              "Confirmed deletion removes just the selected entry and updates today's total");
        store.AddProtein(20, today);
        store.AddProtein(20, today);
        var second = store.ProteinEntries[^1];
        store.DeleteProtein(second);
        Check(view.TodayTotal.Text == "20 g" && !store.ProteinEntries.Contains(second), "Identical servings are tracked individually");
        view.Refresh(today.AddDays(1));
        Check(view.TodayTotal.Text == "0 g" && view.DateInput.Text == $"{today.AddDays(1):yyyy-MM-dd}",
              "Day rollover advances the default date and resets today's protein");
        view.DateInput.Text = $"{today.AddDays(-3):yyyy-MM-dd}";
        view.Refresh(today);
        Check(view.DateInput.Text == $"{today.AddDays(-3):yyyy-MM-dd}", "Day rollover preserves a manually backdated entry");
        window.DashboardTab.IsSelected = true;
        Pump();
        Check(window.DashboardScroll.IsVisible && window.HistoryList.Items.Count == 0 && window.WeightPlot.Children.Count > 0,
              "Returning to the dashboard restores charts and keeps protein separate");
        window.Close();

        File.WriteAllText(path, """[{"Date":"2020-01-01","Grams":20,"Food":"Breakfast"}]""");
        var legacy = new FitnessStore(directory);
        legacy.UpdateProtein(legacy.ProteinEntries.Single(), 25, today);
        Check(new FitnessStore(directory).ProteinEntries.Single().Food == "Breakfast", "Editing a legacy protein entry preserves its old label on disk");
        File.WriteAllText(path, "[null]");
        Throws(() => new FitnessStore(directory), "Invalid protein history fails safely");
    }

    private static IEnumerable<Button> Buttons(DependencyObject parent)
    {
        if (parent is Button button) yield return button;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            foreach (var child in Buttons(VisualTreeHelper.GetChild(parent, i))) yield return child;
    }
}
