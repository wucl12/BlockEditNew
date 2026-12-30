using System;

namespace PluginStats
{
    /// <summary>Configuration for <see cref="PluginStatsClient"/>. Values are copied when the client is created.</summary>
    public sealed class PluginStatsOptions
    {
        /// <summary>HTTPS base address, without the trailing <c>v1/ingest</c>. For example https://stats.wucl12.cn .</summary>
        public string Endpoint { get; set; }

        /// <summary>Stable lowercase plugin key, for example blockeditnew.</summary>
        public string PluginId { get; set; }

        /// <summary>Current plugin version.</summary>
        public string AppVersion { get; set; }

        /// <summary>Current Rhino version, or n/a for a non-Rhino plugin.</summary>
        public string RhinoVersion { get; set; }

        /// <summary>Short platform label, for example win-x64 or osx-arm64.</summary>
        public string Platform { get; set; }

        /// <summary>Optional value of the old UserID algorithm, unchanged. Omit for plugins without historical data.</summary>
        public string UserId { get; set; }

        /// <summary>Path of the tiny plain-text state file. Only the install UUID and notice version are stored.</summary>
        public string StateFilePath { get; set; }

        /// <summary>How often pending counters are sealed and sent. Defaults to five minutes.</summary>
        public TimeSpan FlushInterval { get; set; } = TimeSpan.FromMinutes(5);

        /// <summary>Maximum number of sealed batches kept in memory. Oldest batches are dropped when full.</summary>
        public int MaxQueuedBatches { get; set; } = 100;

        /// <summary>HTTP request timeout. Defaults to ten seconds.</summary>
        public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(10);
    }
}
