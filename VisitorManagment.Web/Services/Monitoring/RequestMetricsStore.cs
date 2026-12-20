using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace VisitorManagment.Web.Services.Monitoring
{
    /// <summary>
    /// Bounded in-memory telemetry. It never writes request telemetry to the application database.
    /// </summary>
    public sealed class RequestMetricsStore
    {
        public const int MaximumSamples = 15000;
        private static readonly TimeSpan Retention = TimeSpan.FromHours(24);
        private readonly object _gate = new object();
        private readonly Queue<RequestMetric> _samples = new Queue<RequestMetric>();
        private int _activeRequests;
        private DateTime _startedAtUtc = DateTime.UtcNow;

        public DateTime StartedAtUtc { get { lock (_gate) return _startedAtUtc; } }
        public int ActiveRequests => Volatile.Read(ref _activeRequests);
        public void RequestStarted() => Interlocked.Increment(ref _activeRequests);
        public void RequestFinished() => Interlocked.Decrement(ref _activeRequests);

        public void Record(RequestMetric metric)
        {
            lock (_gate)
            {
                var cutoff = DateTime.UtcNow.Subtract(Retention);
                while (_samples.Count > 0 && _samples.Peek().CompletedAtUtc < cutoff)
                    _samples.Dequeue();

                _samples.Enqueue(metric);
                while (_samples.Count > MaximumSamples)
                    _samples.Dequeue();
            }
        }

        public List<RequestMetric> GetSnapshot(DateTime fromUtc, DateTime toUtc)
        {
            lock (_gate)
            {
                return _samples
                    .Where(item => item.CompletedAtUtc >= fromUtc && item.CompletedAtUtc <= toUtc)
                    .ToList();
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _samples.Clear();
                _startedAtUtc = DateTime.UtcNow;
            }
        }

        public int SampleCount
        {
            get { lock (_gate) return _samples.Count; }
        }
    }
}