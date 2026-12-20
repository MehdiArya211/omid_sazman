using System;
using System.Collections.Generic;
using System.Linq;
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

        public IndexModel(RequestMetricsStore store) { _store = store; }

        public DateTime FromDate { get; private set; }
        public DateTime ToDate { get; private set; }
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
        public double MaxEndpointTotalMilliseconds => Endpoints.Count == 0 ? 1 : Math.Max(1, Endpoints.Max(item => item.TotalMilliseconds));

        public IActionResult OnGet(DateTime? fromDate, DateTime? toDate)
        {
            var roleType = User.FindFirst("RoleTypeId")?.Value;
            if (roleType != SystemRoleTypes.SystemAdministrator.ToString())
                return Forbid();

            var utcToday = DateTime.UtcNow.Date;
            FromDate = fromDate?.Date ?? utcToday.AddDays(-1);
            ToDate = toDate?.Date ?? utcToday;
            if (ToDate < FromDate) ToDate = FromDate;
            var endExclusiveUtc = ToDate.AddDays(1);

            var samples = _store.GetSnapshot(FromDate, endExclusiveUtc.AddTicks(-1));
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

            Endpoints = samples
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
                .Take(25)
                .ToList();

            return Page();
        }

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
}