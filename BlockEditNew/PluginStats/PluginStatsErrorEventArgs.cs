using System;

namespace PluginStats
{
    /// <summary>Diagnostic callback payload. Hosts should log it and never let it block Rhino.</summary>
    public sealed class PluginStatsErrorEventArgs : EventArgs
    {
        public PluginStatsErrorEventArgs(string operation, Exception exception)
        {
            Operation = operation;
            Exception = exception;
        }

        /// <summary>Short operation name such as count, state, flush, or http.</summary>
        public string Operation { get; }

        public Exception Exception { get; }
    }
}
