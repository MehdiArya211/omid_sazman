using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace VisitorManagment.Web.Services.Monitoring
{
    /// <summary>Aggregates SQL count/time for the current HTTP request without storing SQL text or parameters.</summary>
    public sealed class RequestSqlMetricsInterceptor : DbCommandInterceptor
    {
        private const string SqlMetricsItemKey = "__request_sql_metrics";
        private readonly IHttpContextAccessor _httpContextAccessor;

        public RequestSqlMetricsInterceptor(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        private void Record(double milliseconds)
        {
            var context = _httpContextAccessor.HttpContext;
            if (context?.Items[SqlMetricsItemKey] is RequestSqlMetrics metrics)
                metrics.Add(milliseconds);
        }

        public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
        {
            Record(eventData.Duration.TotalMilliseconds);
            return result;
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default(CancellationToken))
        {
            Record(eventData.Duration.TotalMilliseconds);
            return new ValueTask<DbDataReader>(result);
        }

        public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
        {
            Record(eventData.Duration.TotalMilliseconds);
            return result;
        }

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default(CancellationToken))
        {
            Record(eventData.Duration.TotalMilliseconds);
            return new ValueTask<int>(result);
        }

        public override object ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object result)
        {
            Record(eventData.Duration.TotalMilliseconds);
            return result;
        }

        public override ValueTask<object> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object result, CancellationToken cancellationToken = default(CancellationToken))
        {
            Record(eventData.Duration.TotalMilliseconds);
            return new ValueTask<object>(result);
        }

        public override void CommandFailed(DbCommand command, CommandErrorEventData eventData)
        {
            Record(eventData.Duration.TotalMilliseconds);
        }

        public override Task CommandFailedAsync(DbCommand command, CommandErrorEventData eventData, CancellationToken cancellationToken = default(CancellationToken))
        {
            Record(eventData.Duration.TotalMilliseconds);
            return Task.CompletedTask;
        }
    }
}