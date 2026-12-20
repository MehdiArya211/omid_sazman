using System;

namespace VisitorManagment.Web.Services.Monitoring
{
    public sealed class RequestMetric
    {
        public DateTime CompletedAtUtc { get; set; }
        public string Route { get; set; }
        public string Method { get; set; }
        public int StatusCode { get; set; }
        public double DurationMilliseconds { get; set; }
        public int SqlCommandCount { get; set; }
        public double SqlDurationMilliseconds { get; set; }
    }

    public sealed class RequestSqlMetrics
    {
        private int _commandCount;
        private long _durationTicks;

        public void Add(double milliseconds)
        {
            System.Threading.Interlocked.Increment(ref _commandCount);
            var ticks = (long)(Math.Max(0, milliseconds) * TimeSpan.TicksPerMillisecond);
            System.Threading.Interlocked.Add(ref _durationTicks, ticks);
        }

        public int CommandCount => System.Threading.Interlocked.CompareExchange(ref _commandCount, 0, 0);
        public double DurationMilliseconds =>
            (double)System.Threading.Interlocked.Read(ref _durationTicks) / TimeSpan.TicksPerMillisecond;
    }
}