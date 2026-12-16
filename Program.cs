using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("New Comics Day")]
[assembly: AssemblyProduct("New Comics Day")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace NewComicsDay
{
    /// <summary>One week as listed in the window.</summary>
    public class WeekView
    {
        public string Heading { get; set; } // Null for the first week, whose date is in the header.
        public List<Issue> Issues { get; set; }
    }

    static class Program
    {
        // The site currently offers two or three weeks. This only stops a runaway chain of links.
        const int MaxWeeks = 8;

        static string url = "https://imagecomics.com/comics/new-releases";
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };

        static Window window;
        static TextBlock dateText, message, status;
        static ItemsControl weekList;
        static Button refreshButton;
        static bool hasData;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [STAThread]
        static void Main(string[] args)
        {
#if TEST
            if (args.Length > 0) url = args[0];
#endif
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) NewComicsDay/1.0");

            using (Stream xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                window = (Window)XamlReader.Load(xaml);
            using (Stream icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                window.Icon = BitmapFrame.Create(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

            dateText = Find<TextBlock>("DateText");
            message = Find<TextBlock>("Message");
            status = Find<TextBlock>("Status");
            weekList = Find<ItemsControl>("WeekList");
            refreshButton = Find<Button>("RefreshButton");

            Find<Grid>("Header").MouseLeftButtonDown += (s, e) => window.DragMove();
            Find<Button>("MinimizeButton").Click += (s, e) => window.WindowState = WindowState.Minimized;
            Find<Button>("CloseButton").Click += (s, e) => window.Close();
            refreshButton.Click += async (s, e) => await Refresh();
            window.SourceInitialized += (s, e) => RoundCorners();
            window.Loaded += async (s, e) => await Refresh();

            // There are no maximize controls; this undoes a maximize requested from outside the app.
            window.StateChanged += (s, e) =>
            {
                if (window.WindowState == WindowState.Maximized) window.WindowState = WindowState.Normal;
            };

            // Picks up the new week if the widget is left open.
            var timer = new DispatcherTimer { Interval = TimeSpan.FromHours(3) };
            timer.Tick += async (s, e) => await Refresh();
            timer.Start();

            new Application().Run(window);
        }

        static T Find<T>(string name) where T : class
        {
            return (T)window.FindName(name);
        }

        static async Task Refresh()
        {
            if (!refreshButton.IsEnabled) return;
            refreshButton.IsEnabled = false;
            status.Text = "Checking…";
            try
            {
                var address = new Uri(url);
                var weeks = new List<ReleasePage> { await GetPage(address) };
                bool complete = true;
                try
                {
                    await AddLaterWeeks(weeks, address);
                }
                catch (Exception e)
                {
                    if (!IsPageProblem(e)) throw;
                    complete = false; // Still show the weeks that did load.
                }
                Show(weeks, complete);
            }
            catch (Exception e)
            {
                if (!IsPageProblem(e)) throw;
                if (e is FormatException)
                    ShowError("Image's new releases page has changed, so this app can't read it.", "Couldn't read page");
                else
                    ShowError("Couldn't reach imagecomics.com. Check your connection, then select Refresh.", "Couldn't refresh");
            }
            finally
            {
                refreshButton.IsEnabled = true;
            }
        }

        static async Task<ReleasePage> GetPage(Uri address)
        {
            return ReleasePage.Parse(await Http.GetStringAsync(address), DateTime.Today);
        }

        /// <summary>Follows the Next Week button from page to page until a page doesn't have one.</summary>
        static async Task AddLaterWeeks(List<ReleasePage> weeks, Uri address)
        {
            while (weeks.Count < MaxWeeks && weeks.Last().NextWeekLink != null)
            {
                Uri next;
                if (!Uri.TryCreate(address, weeks.Last().NextWeekLink, out next) || next.Host != address.Host)
                    throw new FormatException("Unexpected Next Week link.");

                ReleasePage page = await GetPage(next);
                if (page.Date <= weeks.Last().Date) throw new FormatException("Next Week didn't lead to a later week.");
                weeks.Add(page);
                address = next;
            }
        }

        /// <summary>True when the site couldn't be reached or read, as opposed to a bug in this app.</summary>
        static bool IsPageProblem(Exception e)
        {
            return e is FormatException || e is HttpRequestException || e is TaskCanceledException;
        }

        static void Show(List<ReleasePage> weeks, bool complete)
        {
            hasData = true;
            dateText.Text = FormatDate(weeks[0].Date);
            weekList.ItemsSource = weeks.Select((week, i) => new WeekView
            {
                Heading = i == 0 ? null : FormatDate(week.Date),
                Issues = week.Issues
            }).ToList();
            message.Visibility = Visibility.Collapsed;
            status.Text = complete
                ? "Checked " + DateTime.Now.ToString("ddd h:mm tt", CultureInfo.GetCultureInfo("en-US"))
                : "Couldn't check later weeks";
        }

        static string FormatDate(DateTime date)
        {
            return date.ToString("ddd, MMMM d", CultureInfo.GetCultureInfo("en-US"));
        }

        static void ShowError(string detail, string shortText)
        {
            status.Text = shortText;
            if (hasData) return; // Keep the last good list on screen.
            dateText.Text = "Unavailable";
            message.Text = detail;
            message.Visibility = Visibility.Visible;
        }

        static void RoundCorners()
        {
            const int CornerPreference = 33;
            int round = 2;
            // Windows 10 doesn't support this and returns an error code, leaving square corners.
            DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, CornerPreference, ref round, sizeof(int));
        }
    }
}
