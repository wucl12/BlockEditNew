using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PluginStats
{
    internal sealed class BatchItem
    {
        public int FeatureID;
        public string Name;
        public long Count;
        public string TagsJson;
    }

    internal sealed class OutgoingBatch
    {
        public string BatchId;
        public string Day;
        public string Payload;
    }

    internal static class ProtocolJson
    {
        public static string BuildPayload(
            string plugin, string installId, string userId, string appVersion, string rhinoVersion,
            string platform, string batchId, string day, IList<BatchItem> items)
        {
            StringBuilder sb = new StringBuilder(384 + items.Count * 48);
            sb.Append("{\"v\":1,\"plugin\":");
            AppendString(sb, plugin);
            sb.Append(",\"install\":");
            AppendString(sb, installId);
            if (!string.IsNullOrEmpty(userId))
            {
                sb.Append(",\"user_id\":");
                AppendString(sb, userId);
            }
            sb.Append(",\"app\":");
            AppendString(sb, appVersion);
            sb.Append(",\"rhino\":");
            AppendString(sb, rhinoVersion);
            sb.Append(",\"platform\":");
            AppendString(sb, platform);
            sb.Append(",\"batch\":");
            AppendString(sb, batchId);
            sb.Append(",\"day\":");
            AppendString(sb, day);
            sb.Append(",\"items\":[");
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(',');
                BatchItem item = items[i];
                if (item.FeatureID > 0)
                {
                    sb.Append("{\"i\":");
                    sb.Append(item.FeatureID.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append("{\"n\":");
                    AppendString(sb, item.Name);
                }
                sb.Append(",\"c\":");
                sb.Append(item.Count.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(item.TagsJson))
                {
                    sb.Append(",\"tags\":");
                    sb.Append(item.TagsJson);
                }
                sb.Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        /// <summary>Canonical JSON for validated tags, or null when there are none.</summary>
        public static string BuildTagsJson(IReadOnlyDictionary<string, string> tags)
        {
            if (tags == null || tags.Count == 0) return null;
            if (tags.Count > 3) throw new ArgumentException("At most three tags are allowed.");
            StringBuilder sb = new StringBuilder();
            sb.Append('{');
            SortedDictionary<string, string> sorted = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in tags)
            {
                if (pair.Key == null || pair.Value == null) throw new ArgumentException("Tag keys and values must not be null.");
                ValidateTagPart(pair.Key, 32, "tag key");
                ValidateTagPart(pair.Value, 64, "tag value");
                sorted.Add(pair.Key, pair.Value);
            }
            bool first = true;
            foreach (KeyValuePair<string, string> pair in sorted)
            {
                if (!first) sb.Append(',');
                first = false;
                AppendString(sb, pair.Key);
                sb.Append(':');
                AppendString(sb, pair.Value);
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static void ValidateTagPart(string value, int maxLength, string label)
        {
            if (value.Length < 1 || value.Length > maxLength) throw new ArgumentException("Invalid " + label + " length.");
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == ':' || c == '-';
                if (!ok) throw new ArgumentException("Invalid character in " + label + ".");
            }
        }

        public static void AppendString(StringBuilder sb, string value)
        {
            sb.Append('"');
            if (value != null)
            {
                foreach (char c in value)
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            else sb.Append(c);
                            break;
                    }
                }
            }
            sb.Append('"');
        }
    }
}
