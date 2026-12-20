using System;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace VisitorManagment.Web.Services.Monitoring
{
    public sealed class RequestMetricsMiddleware
    {
        private const string SqlMetricsItemKey = "__request_sql_metrics";
        private static readonly Regex NumericPathSegment = new Regex(@"(?<=/)[0-9]+(?=/|$)", RegexOptions.Compiled);
        private readonly RequestDelegate _next;
        private readonly RequestMetricsStore _store;

        public RequestMetricsMiddleware(RequestDelegate next, RequestMetricsStore store)
        {
            _next = next;
            _store = store;
        }

        private static readonly string[] LongLivedSignalRGetPaths =
        {
            "/supporthub",
            "/onlineUsersHub",
            "/chathub",
            "/NezRTCHub"
        };

        public async Task InvokeAsync(HttpContext context)
        {
            // SignalR GET requests hold a WebSocket/SSE/long-poll connection open.
            // Their duration is connection lifetime, not HTTP response latency.
            if (IsLongLivedSignalRGet(context))
            {
                await _next(context);
                return;
            }

            var startedAt = Stopwatch.GetTimestamp();
            var sqlMetrics = new RequestSqlMetrics();
            context.Items[SqlMetricsItemKey] = sqlMetrics;
            _store.RequestStarted();

            try
            {
                await _next(context);
            }
            finally
            {
                var elapsed = (Stopwatch.GetTimestamp() - startedAt) * 1000d / Stopwatch.Frequency;
                var endpointName = context.GetEndpoint()?.DisplayName;
                var route = string.IsNullOrWhiteSpace(endpointName)
                    ? NumericPathSegment.Replace(context.Request.Path.Value ?? "/", "/{id}")
                    : endpointName;
                if (route.Length > 180) route = route.Substring(0, 180);

                _store.Record(new RequestMetric
                {
                    CompletedAtUtc = DateTime.UtcNow,
                    Route = route,
                    Method = context.Request.Method,
                    StatusCode = context.Response.StatusCode,
                    DurationMilliseconds = elapsed,
                    SqlCommandCount = sqlMetrics.CommandCount,
                    SqlDurationMilliseconds = sqlMetrics.DurationMilliseconds
                });
                _store.RequestFinished();
            }
        }

        private static bool IsLongLivedSignalRGet(HttpContext context)
        {
            if (!HttpMethods.IsGet(context.Request.Method)) return false;

            var path = (context.Request.Path.Value ?? string.Empty).TrimEnd('/');
            return LongLivedSignalRGetPaths.Any(hubPath =>
                string.Equals(path, hubPath, StringComparison.OrdinalIgnoreCase));
        }
    }
}