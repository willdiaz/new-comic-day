using System;
using System.Globalization;
using System.IO;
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
    static class Program
    {
        static string url = "https://imagecomics.com/comics/new-releases";
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };

        static Window window;
        static TextBlock dateText, message, status;
        static ItemsControl issueList;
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
            issueList = Find<ItemsControl>("IssueList");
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
                string html = await Http.GetStringAsync(url);
                Show(ReleasePage.Parse(html, DateTime.Today));
            }
            catch (FormatException)
            {
                ShowError("Image's new releases page has changed, so this app can't read it.", "Couldn't read page");
            }
            catch (Exception e)
            {
                if (!(e is HttpRequestException || e is TaskCanceledException)) throw;
                ShowError("Couldn't reach imagecomics.com. Check your connection, then select Refresh.", "Couldn't refresh");
            }
            finally
            {
                refreshButton.IsEnabled = true;
            }
        }

        static void Show(ReleasePage page)
        {
            hasData = true;
            dateText.Text = page.Date.ToString("ddd, MMMM d", CultureInfo.GetCultureInfo("en-US"));
            issueList.ItemsSource = page.Issues;
            message.Text = "Nothing from your series this week.";
            message.Visibility = page.Issues.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            status.Text = "Checked " + DateTime.Now.ToString("ddd h:mm tt", CultureInfo.GetCultureInfo("en-US"));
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
