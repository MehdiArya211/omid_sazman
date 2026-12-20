using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VisitorManagment.Core.Constants;
using VisitorManagment.Web.Services.Monitoring;

namespace VisitorManagment.Web.Pages.Admin.Performance
{
    [Authorize]
    public class IndexModel : PageModel
    {
        private readonly RequestMetricsStore _store;
        private static readonly PersianCalendar PersianCalendar = new PersianCalendar();

        public IndexModel(RequestMetricsStore store) { _store = store; }

        public string FromDate { get; private set; }
        public string ToDate { get; private set; }
        public string DateFilterError { get; private set; }
        public string CleanupMessage { get; private set; }
        public DateTime StartedAtUtc => _store.StartedAtUtc;
        public int SampleCount { get; private set; }
        public int ActiveRequests => _store.ActiveRequests;
        public int TotalRequests { get; private set; }
        public int FailedRequests { get; private set; }
        public int SlowRequests { get; private set; }
        public double AverageMilliseconds { get; private set; }
        public double P95Milliseconds { get; private set; }
        public double SqlAverageMilliseconds { get; private set; }
        public double SqlSharePercent { get; private set; }
        public List<EndpointMetricRow> Endpoints { get; private set; } = new List<EndpointMetricRow>();
        public List<EndpointMetricRow> AllEndpoints { get; private set; } = new List<EndpointMetricRow>();
        public List<TimelineMetricPoint> Timeline { get; private set; } = new List<TimelineMetricPoint>();
        public bool TimelineIsHourly { get; private set; }
        public int MaxTimelineRequests => Timeline.Count == 0 ? 1 : Math.Max(1, Timeline.Max(item => item.RequestCount));
        public double MaxEndpointTotalMilliseconds => Endpoints.Count == 0 ? 1 : Math.Max(1, Endpoints.Max(item => item.TotalMilliseconds));

        public IActionResult OnGet(string fromDate, string toDate)
        {
            if (!IsSystemAdministrator()) return Forbid();

            CleanupMessage = TempData["PerformanceCleanupMessage"] as string;
            var tehranNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, GetTehranTimeZone());
            var defaultDate = FormatPersianDate(tehranNow);
            FromDate = string.IsNullOrWhiteSpace(fromDate) ? FormatPersianDate(tehranNow.AddDays(-1)) : NormalizeDigits(fromDate);
            ToDate = string.IsNullOrWhiteSpace(toDate) ? defaultDate : NormalizeDigits(toDate);

            if (!TryParsePersianDate(FromDate, out var fromLocal) ||
                !TryParsePersianDate(ToDate, out var toLocal))
            {
                DateFilterError = "تاریخ را به شکل سال/ماه/روز شمسی وارد کنید؛ نمونه: ۱۴۰۵/۰۱/۰۱.";
                FromDate = FormatPersianDate(tehranNow.AddDays(-1));
                ToDate = defaultDate;
                TryParsePersianDate(FromDate, out fromLocal);
                TryParsePersianDate(ToDate, out toLocal);
            }
            else if (fromLocal.Date > toLocal.Date)
            {
                DateFilterError = "تاریخ شروع نمی‌تواند بعد از تاریخ پایان باشد.";
                FromDate = FormatPersianDate(tehranNow.AddDays(-1));
                ToDate = defaultDate;
                TryParsePersianDate(FromDate, out fromLocal);
                TryParsePersianDate(ToDate, out toLocal);
            }

            var fromUtc = LocalTehranToUtc(fromLocal.Date);
            var toUtcExclusive = LocalTehranToUtc(toLocal.Date.AddDays(1));
            var samples = _store.GetSnapshot(fromUtc, toUtcExclusive.AddTicks(-1));
            SampleCount = _store.SampleCount;
            TotalRequests = samples.Count;
            FailedRequests = samples.Count(item => item.StatusCode >= 500);
            SlowRequests = samples.Count(item => item.DurationMilliseconds >= 2000);
            AverageMilliseconds = samples.Count == 0 ? 0 : samples.Average(item => item.DurationMilliseconds);
            P95Milliseconds = Percentile(samples.Select(item => item.DurationMilliseconds), 0.95);
            var withSql = samples.Where(item => item.SqlCommandCount > 0).ToList();
            SqlAverageMilliseconds = withSql.Count == 0 ? 0 : withSql.Average(item => item.SqlDurationMilliseconds);
            var totalDuration = samples.Sum(item => item.DurationMilliseconds);
            SqlSharePercent = totalDuration <= 0 ? 0 : samples.Sum(item => item.SqlDurationMilliseconds) * 100d / totalDuration;

            TimelineIsHourly = (toLocal.Date - fromLocal.Date).TotalDays <= 2;
            Timeline = samples
                .GroupBy(item =>
                {
                    var local = TimeZoneInfo.ConvertTimeFromUtc(item.CompletedAtUtc, GetTehranTimeZone());
                    return TimelineIsHourly
                        ? new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0)
                        : local.Date;
                })
                .OrderBy(group => group.Key)
                .Select(group => new TimelineMetricPoint
                {
                    Label = TimelineIsHourly ? FormatPersianDateTime(group.Key) : FormatPersianDate(group.Key),
                    RequestCount = group.Count(),
                    AverageMilliseconds = group.Average(item => item.DurationMilliseconds)
                })
                .ToList();

            AllEndpoints = samples
                .GroupBy(item => item.Method + " " + item.Route)
                .Select(group =>
                {
                    var ordered = group.Select(item => item.DurationMilliseconds).OrderBy(value => value).ToArray();
                    return new EndpointMetricRow
                    {
                        Name = group.Key,
                        Count = group.Count(),
                        Errors = group.Count(item => item.StatusCode >= 500),
                        Slow = group.Count(item => item.DurationMilliseconds >= 2000),
                        AverageMilliseconds = ordered.Average(),
                        P95Milliseconds = Percentile(ordered, 0.95),
                        TotalMilliseconds = ordered.Sum(),
                        AverageSqlMilliseconds = group.Average(item => item.SqlDurationMilliseconds),
                        AverageSqlCommands = group.Average(item => (double)item.SqlCommandCount)
                    };
                })
                .OrderByDescending(item => item.TotalMilliseconds)
                .ToList();
            Endpoints = AllEndpoints.Take(25).ToList();

            return Page();
        }

        public IActionResult OnGetExport(string fromDate, string toDate)
        {
            if (!IsSystemAdministrator()) return Forbid();

            OnGet(fromDate, toDate);
            if (!string.IsNullOrWhiteSpace(DateFilterError))
                return BadRequest(DateFilterError);

            var csv = new StringBuilder();
            csv.AppendLine("sep=,");
            csv.AppendLine("نوع,مسیر یا شاخص,تعداد درخواست,خطا,کند بیش از ۲ ثانیه,میانگین زمان پاسخ (ms),صدک ۹۵ (ms),میانگین زمان SQL (ms),میانگین تعداد کوئری,بار تجمعی (ms)");
            csv.AppendLine(string.Join(",",
                Csv("شاخص کلی"),
                Csv("بازه " + FromDate + " تا " + ToDate),
                TotalRequests.ToString(CultureInfo.InvariantCulture),
                FailedRequests.ToString(CultureInfo.InvariantCulture),
                SlowRequests.ToString(CultureInfo.InvariantCulture),
                Number(AverageMilliseconds),
                Number(P95Milliseconds),
                Number(SqlAverageMilliseconds),
                "",
                Number(AllEndpoints.Sum(item => item.TotalMilliseconds))));

            foreach (var item in AllEndpoints)
            {
                csv.AppendLine(string.Join(",",
                    Csv("عملیات"),
                    Csv(item.Name),
                    item.Count.ToString(CultureInfo.InvariantCulture),
                    item.Errors.ToString(CultureInfo.InvariantCulture),
                    item.Slow.ToString(CultureInfo.InvariantCulture),
                    Number(item.AverageMilliseconds),
                    Number(item.P95Milliseconds),
                    Number(item.AverageSqlMilliseconds),
                    Number(item.AverageSqlCommands),
                    Number(item.TotalMilliseconds)));
            }

            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            var fileName = "Performance_" + FromDate.Replace('/', '-') + "_" + ToDate.Replace('/', '-') + ".csv";
            return File(bytes, "text/csv; charset=utf-8", fileName);
        }

        private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string Csv(string value)
        {
            value = value ?? string.Empty;
            var firstNonWhitespace = value.TrimStart();
            if (firstNonWhitespace.Length > 0 && "=+-@".IndexOf(firstNonWhitespace[0]) >= 0)
                value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public IActionResult OnPostClear(string fromDate, string toDate)
        {
            if (!IsSystemAdministrator()) return Forbid();
            _store.Clear();
            TempData["PerformanceCleanupMessage"] = "نمونه‌های ذخیره‌شدهٔ پایش پاک شدند.";
            return RedirectToPage(new { fromDate, toDate });
        }

        public string DurationLabel(double milliseconds) => milliseconds >= 1000
            ? (milliseconds / 1000d).ToString("N1") + " ثانیه"
            : milliseconds.ToString("N0") + " ms";

        public string EndpointStatus(EndpointMetricRow item)
        {
            if (item.Errors > 0) return "خطادار";
            if (item.Slow > 0 || item.AverageMilliseconds >= 2000) return "کند";
            if (item.AverageMilliseconds >= 1000 || item.P95Milliseconds >= 2000) return "نیازمند بررسی";
            return "عادی";
        }

        private bool IsSystemAdministrator() =>
            User.FindFirst("RoleTypeId")?.Value == SystemRoleTypes.SystemAdministrator.ToString();

        private static bool TryParsePersianDate(string value, out DateTime result)
        {
            result = default(DateTime);
            var parts = NormalizeDigits(value ?? string.Empty).Replace('-', '/').Split('/');
            if (parts.Length != 3 ||
                !int.TryParse(parts[0], out var year) ||
                !int.TryParse(parts[1], out var month) ||
                !int.TryParse(parts[2], out var day))
                return false;

            try
            {
                result = PersianCalendar.ToDateTime(year, month, day, 0, 0, 0, 0);
                return true;
            }
            catch (ArgumentOutOfRangeException) { return false; }
        }

        private static string NormalizeDigits(string value)
        {
            var chars = value.Trim().ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (chars[i] >= '\u06F0' && chars[i] <= '\u06F9')
                    chars[i] = (char)('0' + chars[i] - '\u06F0');
                else if (chars[i] >= '\u0660' && chars[i] <= '\u0669')
                    chars[i] = (char)('0' + chars[i] - '\u0660');
            }
            return new string(chars);
        }

        private static TimeZoneInfo GetTehranTimeZone()
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time"); }
            catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"); }
        }

        private static DateTime LocalTehranToUtc(DateTime value) =>
            TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), GetTehranTimeZone());

        private static string FormatPersianDate(DateTime value) =>
            PersianCalendar.GetYear(value).ToString("0000") + "/" +
            PersianCalendar.GetMonth(value).ToString("00") + "/" +
            PersianCalendar.GetDayOfMonth(value).ToString("00");

        private static string FormatPersianDateTime(DateTime value) =>
            FormatPersianDate(value) + " " + value.ToString("HH:mm");

        private static double Percentile(IEnumerable<double> values, double percentile)
        {
            var ordered = values as double[] ?? values.OrderBy(value => value).ToArray();
            if (ordered.Length == 0) return 0;
            var index = Math.Min(ordered.Length - 1, (int)Math.Ceiling(ordered.Length * percentile) - 1);
            return ordered[index];
        }
    }

    public sealed class EndpointMetricRow
    {
        public string Name { get; set; }
        public int Count { get; set; }
        public int Errors { get; set; }
        public int Slow { get; set; }
        public double AverageMilliseconds { get; set; }
        public double P95Milliseconds { get; set; }
        public double TotalMilliseconds { get; set; }
        public double AverageSqlMilliseconds { get; set; }
        public double AverageSqlCommands { get; set; }
    }

    public sealed class TimelineMetricPoint
    {
        public string Label { get; set; }
        public int RequestCount { get; set; }
        public double AverageMilliseconds { get; set; }
    }
}