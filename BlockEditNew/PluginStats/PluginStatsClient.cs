using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PluginStats
{
    /// <summary>
    /// Small, dependency-free telemetry client. Count in memory; flush in small HTTPS batches.
    /// The client never performs an update check and never handles notices other than the embedded agreement.
    /// </summary>
    public sealed class PluginStatsClient : IDisposable
    {
        private const int MaxItemsPerBatch = 100;
        private const long MaxItemCount = 1000000;

        private readonly object _sync = new object();
        private readonly SemaphoreSlim _flushGate = new SemaphoreSlim(1, 1);
        private readonly HttpClient _http;
        private readonly StateStore _state;
        private readonly Func<DateTime> _localNow;
        private readonly Func<Guid> _newGuid;
        private readonly bool _enableBackgroundFlushes;
        private readonly Uri _ingestUri;
        private readonly string _pluginId;
        private readonly string _appVersion;
        private readonly string _rhinoVersion;
        private readonly string _platform;
        private readonly string _userId;
        private readonly TimeSpan _flushInterval;
        private readonly int _maxQueuedBatches;
        private readonly Dictionary<string, DayPending> _pendingByDay = new Dictionary<string, DayPending>(StringComparer.Ordinal);
        private readonly HashSet<string> _activeDays = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<OutgoingBatch> _queue = new Queue<OutgoingBatch>();
        private Timer _timer;
        private bool _started;
        private int _disposed;

        /// <summary>Creates a client. Configuration errors throw ArgumentException; network work is always deferred.</summary>
        public PluginStatsClient(PluginStatsOptions options)
            : this(options, new HttpClientHandler(), () => DateTime.Now, true)
        {
        }

        internal PluginStatsClient(PluginStatsOptions options, HttpMessageHandler handler, Func<DateTime> localNow, bool enableBackgroundFlushes)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            ValidatePluginId(options.PluginId);
            ValidateText(options.AppVersion, "AppVersion", 64);
            ValidateText(options.RhinoVersion, "RhinoVersion", 64);
            ValidateText(options.Platform, "Platform", 64);
            ValidateUserId(options.UserId);
            if (options.FlushInterval <= TimeSpan.Zero || options.FlushInterval > TimeSpan.FromDays(30)) throw new ArgumentOutOfRangeException(nameof(options.FlushInterval));
            if (options.RequestTimeout <= TimeSpan.Zero || options.RequestTimeout > TimeSpan.FromDays(1)) throw new ArgumentOutOfRangeException(nameof(options.RequestTimeout));
            if (options.MaxQueuedBatches < 1) throw new ArgumentOutOfRangeException(nameof(options.MaxQueuedBatches));
            if (localNow == null) throw new ArgumentNullException(nameof(localNow));

            _pluginId = options.PluginId;
            _appVersion = options.AppVersion;
            _rhinoVersion = options.RhinoVersion;
            _platform = options.Platform;
            _userId = string.IsNullOrWhiteSpace(options.UserId) ? null : options.UserId;
            _flushInterval = options.FlushInterval;
            _maxQueuedBatches = options.MaxQueuedBatches;
            _localNow = localNow;
            _newGuid = Guid.NewGuid;
            _enableBackgroundFlushes = enableBackgroundFlushes;
            _ingestUri = BuildIngestUri(options.Endpoint);
            _state = new StateStore(options.StateFilePath, _newGuid);
            _http = new HttpClient(handler, true);
            _http.Timeout = options.RequestTimeout;
        }

        /// <summary>True until the host has shown the current bilingual usage notice.</summary>
        public bool NeedsNotice
        {
            get { return _state.NeedsNotice; }
        }

        /// <summary>Call only after showing the full notice (or its current version).</summary>
        public void MarkNoticeShown()
        {
            try
            {
                Exception error;
                if (!_state.TryMarkNoticeShown(out error) && error != null) ReportError("state", error);
            }
            catch (Exception ex)
            {
                ReportError("state", ex);
            }
        }

        /// <summary>Starts the periodic flush timer. Idempotent; no network request occurs without pending data.</summary>
        public void Start()
        {
            lock (_sync)
            {
                if (_started || Volatile.Read(ref _disposed) != 0) return;
                _started = true;
                _timer = new Timer(OnTimer, null, _flushInterval, _flushInterval);
            }
        }

        /// <summary>
        /// Adds one use of a feature. The logical name is lowercase, without the feature. prefix.
        /// The first call for an installation on a local day also records active and requests an immediate flush.
        /// Invalid input is reported through Error and never throws.
        /// </summary>
        public void CountFeature(string featureName, IReadOnlyDictionary<string, string> tags = null)
        {
            try
            {
                string fullName = BuildFeatureName(featureName);
                string tagsJson = ProtocolJson.BuildTagsJson(tags);
                string day = FormatDay(_localNow());
                bool firstActive = false;
                lock (_sync)
                {
                    if (Volatile.Read(ref _disposed) != 0) return;
                    DayPending dayCounts;
                    if (!_pendingByDay.TryGetValue(day, out dayCounts))
                    {
                        dayCounts = new DayPending();
                        _pendingByDay.Add(day, dayCounts);
                    }
                    if (_activeDays.Add(day))
                    {
                        AddCountLocked(dayCounts, "active", 1, null);
                        firstActive = true;
                    }
                    AddCountLocked(dayCounts, fullName, 1, tagsJson);
                }
                if (firstActive) BeginBackgroundFlush();
            }
            catch (Exception ex)
            {
                ReportError("count", ex);
            }
        }

        /// <summary>
        /// Adds one use of a numeric feature id (1..65535; BlockEditNew uses its legacy
        /// ButtonType ushort values). The first call for an installation on a local day
        /// also records active and requests an immediate flush. Invalid input is
        /// reported through Error and never throws.
        /// </summary>
        public void CountFeature(ushort featureId, IReadOnlyDictionary<string, string> tags = null)
        {
            try
            {
                if (featureId == 0) throw new ArgumentException("Feature id must be between 1 and 65535.", nameof(featureId));
                string tagsJson = ProtocolJson.BuildTagsJson(tags);
                string day = FormatDay(_localNow());
                bool firstActive = false;
                lock (_sync)
                {
                    if (Volatile.Read(ref _disposed) != 0) return;
                    DayPending dayCounts;
                    if (!_pendingByDay.TryGetValue(day, out dayCounts))
                    {
                        dayCounts = new DayPending();
                        _pendingByDay.Add(day, dayCounts);
                    }
                    if (_activeDays.Add(day))
                    {
                        AddCountLocked(dayCounts, "active", 1, null);
                        firstActive = true;
                    }
                    AddCountLocked(dayCounts, featureId, 1, tagsJson);
                }
                if (firstActive) BeginBackgroundFlush();
            }
            catch (Exception ex)
            {
                ReportError("count", ex);
            }
        }

        /// <summary>
        /// Seals all pending counters and sends queued batches in order. Never throws.
        /// Network errors leave the batch queued for an identical retry; other 4xx responses discard it.
        /// </summary>
        public async Task FlushAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            if (Volatile.Read(ref _disposed) != 0) return;
            try
            {
                await _flushGate.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    lock (_sync)
                    {
                        if (Volatile.Read(ref _disposed) != 0) return;
                        SealAllPendingLocked();
                    }

                    while (true)
                    {
                        OutgoingBatch batch;
                        lock (_sync)
                        {
                            if (_queue.Count == 0) break;
                            batch = _queue.Peek();
                        }

                        SendResult result = await SendBatchAsync(batch, cancellationToken).ConfigureAwait(false);
                        if (result.IsSuccess)
                        {
                            lock (_sync) RemoveHeadLocked(batch.BatchId);
                            continue;
                        }
                        if (result.Permanent)
                        {
                            lock (_sync) RemoveHeadLocked(batch.BatchId);
                            ReportError("http", new HttpRequestException("Server rejected a telemetry batch (HTTP " + result.StatusCode.ToString(CultureInfo.InvariantCulture) + ")."));
                            continue;
                        }
                        if (result.Error != null) ReportError("http", result.Error);
                        break;
                    }
                }
                finally
                {
                    _flushGate.Release();
                }
            }
            catch (OperationCanceledException)
            {
                // Cancellation is a caller decision; queued data remains in memory for a later flush.
            }
            catch (Exception ex)
            {
                ReportError("flush", ex);
            }
        }

        /// <summary>Diagnostic callback. Exceptions thrown by subscribers are ignored.</summary>
        public event EventHandler<PluginStatsErrorEventArgs> Error;

        private async Task<SendResult> SendBatchAsync(OutgoingBatch batch, CancellationToken cancellationToken)
        {
            try
            {
                using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, _ingestUri))
                using (ByteArrayContent content = BuildGzipContent(batch.Payload))
                {
                    request.Content = content;
                    using (HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                    {
                        int code = (int)response.StatusCode;
                        if (code >= 200 && code < 300) return SendResult.Ok();
                        if (code == 408 || code == 429 || code >= 500) return SendResult.Transient(new HttpRequestException("Telemetry request failed with HTTP " + code.ToString(CultureInfo.InvariantCulture) + "."), code);
                        if (code >= 400 && code < 500) return SendResult.PermanentFailure(code);
                        return SendResult.Transient(new HttpRequestException("Unexpected telemetry HTTP status " + code.ToString(CultureInfo.InvariantCulture) + "."), code);
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return SendResult.Transient(ex, 0);
            }
        }

        private static ByteArrayContent BuildGzipContent(string payload)
        {
            byte[] raw = Encoding.UTF8.GetBytes(payload);
            byte[] compressed;
            using (MemoryStream output = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(output, CompressionMode.Compress, true))
                {
                    gzip.Write(raw, 0, raw.Length);
                }
                compressed = output.ToArray();
            }
            ByteArrayContent content = new ByteArrayContent(compressed);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
            content.Headers.ContentEncoding.Add("gzip");
            return content;
        }

        private void BeginBackgroundFlush()
        {
            if (!_enableBackgroundFlushes || Volatile.Read(ref _disposed) != 0) return;
            Task.Run(async delegate
            {
                await FlushAsync(CancellationToken.None).ConfigureAwait(false);
            });
        }

        private void OnTimer(object state)
        {
            if (Volatile.Read(ref _disposed) != 0) return;
            Task.Run(async delegate { await FlushAsync(CancellationToken.None).ConfigureAwait(false); });
        }

        private void SealAllPendingLocked()
        {
            if (_pendingByDay.Count == 0) return;
            List<string> days = new List<string>(_pendingByDay.Keys);
            days.Sort(StringComparer.Ordinal);
            foreach (string day in days)
            {
                DayPending dayCounts = _pendingByDay[day];
                List<PendingCounter> counters = new List<PendingCounter>(dayCounts.Items.Values);
                counters.Sort(delegate(PendingCounter a, PendingCounter b)
                {
                    int byId = a.FeatureId.CompareTo(b.FeatureId);
                    if (byId != 0) return byId;
                    int byName = string.CompareOrdinal(a.Name, b.Name);
                    return byName != 0 ? byName : string.CompareOrdinal(a.TagsJson ?? "", b.TagsJson ?? "");
                });
                for (int offset = 0; offset < counters.Count; offset += MaxItemsPerBatch)
                {
                    int take = Math.Min(MaxItemsPerBatch, counters.Count - offset);
                    List<BatchItem> items = new List<BatchItem>(take);
                    for (int i = offset; i < offset + take; i++)
                    {
                        PendingCounter c = counters[i];
                        items.Add(new BatchItem { FeatureID = c.FeatureId, Name = c.Name, Count = c.Count, TagsJson = c.TagsJson });
                    }
                    string batchId = _newGuid().ToString("D");
                    string payload = ProtocolJson.BuildPayload(_pluginId, _state.InstallId, _userId, _appVersion, _rhinoVersion, _platform, batchId, day, items);
                    EnqueueLocked(new OutgoingBatch { BatchId = batchId, Day = day, Payload = payload });
                }
                _pendingByDay.Remove(day);
            }
        }

        private void EnqueueLocked(OutgoingBatch batch)
        {
            while (_queue.Count >= _maxQueuedBatches) _queue.Dequeue();
            _queue.Enqueue(batch);
        }

        private void RemoveHeadLocked(string batchId)
        {
            if (_queue.Count > 0 && _queue.Peek().BatchId == batchId) _queue.Dequeue();
        }

        private static void AddCountLocked(DayPending dayCounts, string name, long amount, string tagsJson)
        {
            AddCountLocked(dayCounts, 0, name, amount, tagsJson);
        }

        private static void AddCountLocked(DayPending dayCounts, ushort featureId, long amount, string tagsJson)
        {
            AddCountLocked(dayCounts, (int)featureId, null, amount, tagsJson);
        }

        private static void AddCountLocked(DayPending dayCounts, int featureId, string name, long amount, string tagsJson)
        {
            string key = (featureId > 0 ? "#" + featureId.ToString(CultureInfo.InvariantCulture) : name) + "\0" + (tagsJson ?? "");
            PendingCounter counter;
            if (!dayCounts.Items.TryGetValue(key, out counter))
            {
                counter = new PendingCounter { FeatureId = featureId, Name = name, TagsJson = tagsJson, Count = 0 };
                dayCounts.Items.Add(key, counter);
            }
            if (counter.Count > MaxItemCount - amount) throw new InvalidOperationException("A feature counter exceeded the per-batch protocol limit.");
            checked { counter.Count += amount; }
        }

        private void ReportError(string operation, Exception error)
        {
            EventHandler<PluginStatsErrorEventArgs> handlers = Error;
            if (handlers == null || error == null) return;
            Delegate[] list = handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                try
                {
                    ((EventHandler<PluginStatsErrorEventArgs>)list[i])(this, new PluginStatsErrorEventArgs(operation, error));
                }
                catch
                {
                    // A logging callback must never break telemetry or the host.
                }
            }
        }

        private static string BuildFeatureName(string featureName)
        {
            const string prefix = "feature.";
            if (featureName == null) throw new ArgumentNullException(nameof(featureName));
            if (featureName.Length < 1 || prefix.Length + featureName.Length > 64) throw new ArgumentException("Invalid feature name length.", nameof(featureName));
            for (int i = 0; i < featureName.Length; i++)
            {
                char c = featureName[i];
                bool lower = c >= 'a' && c <= 'z';
                bool digit = c >= '0' && c <= '9';
                bool punctuation = i > 0 && (c == '_' || c == '.' || c == '-');
                if (!(lower || digit || punctuation)) throw new ArgumentException("Feature names must be lowercase stable identifiers.", nameof(featureName));
            }
            return prefix + featureName;
        }

        private static void ValidatePluginId(string value)
        {
            if (value == null || value.Length < 1 || value.Length > 64) throw new ArgumentException("PluginId is required and must be at most 64 characters.", "options");
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool lower = c >= 'a' && c <= 'z';
                bool digit = c >= '0' && c <= '9';
                bool punctuation = i > 0 && (c == '_' || c == '.' || c == '-');
                if (!(lower || digit || punctuation)) throw new ArgumentException("PluginId must be a lowercase stable identifier.", "options");
            }
        }

        private static void ValidateText(string value, string name, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength) throw new ArgumentException(name + " is required and must be at most " + maxLength + " characters.");
        }

        private static void ValidateUserId(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            if (value.Length > 64) throw new ArgumentException("UserId must be at most 64 characters.");
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool letterOrDigit = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
                bool punctuation = i > 0 && (c == '_' || c == '.' || c == ':' || c == '-');
                if (!(letterOrDigit || punctuation)) throw new ArgumentException("UserId must be an ASCII token of at most 64 characters.");
            }
        }

        private static Uri BuildIngestUri(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint)) throw new ArgumentException("Endpoint is required.");
            Uri baseUri;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out baseUri) || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps)) throw new ArgumentException("Endpoint must be an absolute URL.");
            if (baseUri.Scheme == Uri.UriSchemeHttp && !baseUri.IsLoopback) throw new ArgumentException("Endpoint must use HTTPS. HTTP is allowed only for loopback local testing.");
            if (!string.IsNullOrEmpty(baseUri.Query) || !string.IsNullOrEmpty(baseUri.Fragment)) throw new ArgumentException("Endpoint must not contain a query or fragment.");
            string trimmed = baseUri.AbsoluteUri.TrimEnd('/');
            return new Uri(trimmed + "/v1/ingest", UriKind.Absolute);
        }

        private static string FormatDay(DateTime localTime)
        {
            return localTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>Stops timers and HTTP work. It does not flush: call FlushAsync first during a graceful shutdown.</summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            Timer timer;
            lock (_sync)
            {
                timer = _timer;
                _timer = null;
            }
            if (timer != null) timer.Dispose();
            _http.Dispose();
            // The semaphore is intentionally left undisposed: an in-flight timer callback may still release it.
        }

        private sealed class DayPending
        {
            public readonly Dictionary<string, PendingCounter> Items = new Dictionary<string, PendingCounter>(StringComparer.Ordinal);
        }

        private sealed class PendingCounter
        {
            public int FeatureId;
            public string Name;
            public string TagsJson;
            public long Count;
        }

        private sealed class SendResult
        {
            public bool IsSuccess;
            public bool Permanent;
            public int StatusCode;
            public Exception Error;

            public static SendResult Ok() { return new SendResult { IsSuccess = true }; }
            public static SendResult Transient(Exception error, int statusCode) { return new SendResult { Error = error, StatusCode = statusCode }; }
            public static SendResult PermanentFailure(int statusCode) { return new SendResult { Permanent = true, StatusCode = statusCode }; }
        }
    }
}
