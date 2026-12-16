using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;

namespace NewComicsDay
{
    public class Issue
    {
        public string Title { get; set; }
        public string Number { get; set; }
    }

    /// <summary>The parts of one week's releases page that the widget uses.</summary>
    public class ReleasePage
    {
        // To follow another series, add a line: the name to display, and a pattern for
        // how the site may spell it. Only "<name> #<issue>" matches, so spin-offs such as
        // "G.I. JOE: A REAL AMERICAN HERO #335" and collected editions are left out.
        static readonly KeyValuePair<string, Regex>[] Series =
        {
            Follow("G.I. Joe",     @"G\.?\s?I\.?\s?JOE"),
            Follow("M.A.S.K.",     @"M\.?A\.?S\.?K\.?"),
            Follow("Transformers", @"TRANSFORMERS"),
            Follow("Void Rivals",  @"VOID\s+RIVALS"),
        };

        static readonly Regex DateHeading = new Regex(
            @"<h2[^>]*>\s*#newcomicsday\s+(?:will be|was|is)\s+(\d{1,2})/(\d{1,2})", RegexOptions.IgnoreCase);
        static readonly Regex BackInPrint = new Regex(
            @"<h2[^>]*>\s*Back in Print", RegexOptions.IgnoreCase);
        static readonly Regex ReleaseTitle = new Regex(
            @"<a\s+href=""[^""]*/comics/releases/[^""]+""\s*>\s*<span[^>]*>([^<]+)</span>", RegexOptions.IgnoreCase);

        // The site shows this button only while it has a later week to offer.
        static readonly Regex NextWeekButton = new Regex(
            @"<a\s+href=""([^""]+)""[^>]*>\s*Next Week\s*</a>", RegexOptions.IgnoreCase);

        public DateTime Date { get; private set; }
        public List<Issue> Issues { get; private set; }

        /// <summary>Where the Next Week button leads, or null when the page doesn't have one.</summary>
        public string NextWeekLink { get; private set; }

        static KeyValuePair<string, Regex> Follow(string name, string spelling)
        {
            return new KeyValuePair<string, Regex>(name,
                new Regex(@"^\s*" + spelling + @"\s*#\s*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase));
        }

        /// <exception cref="FormatException">The page no longer has the expected layout.</exception>
        public static ReleasePage Parse(string html, DateTime today)
        {
            Match heading = DateHeading.Match(html);
            if (!heading.Success) throw new FormatException("No new comics day heading.");

            // Everything after "Back in Print" is a reprint of an older issue.
            Match reprints = BackInPrint.Match(html);
            string current = reprints.Success ? html.Substring(0, reprints.Index) : html;

            MatchCollection titles = ReleaseTitle.Matches(current);
            if (titles.Count == 0) throw new FormatException("No releases found.");

            var issues = new List<Issue>();
            foreach (var series in Series)
            {
                foreach (Match title in titles)
                {
                    Match m = series.Value.Match(WebUtility.HtmlDecode(title.Groups[1].Value));
                    if (!m.Success) continue;
                    string number = "#" + m.Groups[1].Value;
                    if (!issues.Exists(i => i.Title == series.Key && i.Number == number))
                        issues.Add(new Issue { Title = series.Key, Number = number });
                }
            }

            Match next = NextWeekButton.Match(html);
            return new ReleasePage
            {
                NextWeekLink = next.Success ? WebUtility.HtmlDecode(next.Groups[1].Value) : null,
                Date = NearestDate(int.Parse(heading.Groups[1].Value), int.Parse(heading.Groups[2].Value), today),
                Issues = issues
            };
        }

        // The page gives month and day only, so choose the year that lands closest to today.
        static DateTime NearestDate(int month, int day, DateTime today)
        {
            DateTime? best = null;
            for (int year = today.Year - 1; year <= today.Year + 1; year++)
            {
                if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) continue;
                var date = new DateTime(year, month, day);
                if (best == null || (date - today).Duration() < (best.Value - today).Duration()) best = date;
            }
            if (best == null) throw new FormatException("Unreadable date.");
            return best.Value;
        }
    }
}
