using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PluginStats
{
    /// <summary>Plain-text state: install UUID and notice version. It never stores counters.</summary>
    internal sealed class StateStore
    {
        private readonly object _gate = new object();
        private readonly string _path;
        private readonly Func<Guid> _newGuid;
        private string _installId;
        private int _noticeVersion;

        public StateStore(string path, Func<Guid> newGuid)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("StateFilePath is required.", nameof(path));
            _path = Path.GetFullPath(path);
            _newGuid = newGuid ?? Guid.NewGuid;
            LoadOrCreate();
        }

        public string InstallId
        {
            get { lock (_gate) return _installId; }
        }

        public bool NeedsNotice
        {
            get { lock (_gate) return _noticeVersion < PluginStatsAgreement.Version; }
        }

        public bool TryMarkNoticeShown(out Exception error)
        {
            lock (_gate)
            {
                int old = _noticeVersion;
                _noticeVersion = PluginStatsAgreement.Version;
                try
                {
                    SaveLocked();
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    _noticeVersion = old;
                    error = ex;
                    return false;
                }
            }
        }

        private void LoadOrCreate()
        {
            string text = null;
            try
            {
                if (File.Exists(_path)) text = File.ReadAllText(_path, Encoding.UTF8);
            }
            catch
            {
                // A damaged or unreadable state file is replaced by a fresh local identity.
            }

            Guid parsedId;
            int parsedNotice = 0;
            bool validId = false;
            if (!string.IsNullOrEmpty(text))
            {
                foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim();
                    string value = raw.Substring(eq + 1).Trim();
                    if (key == "install_id" && Guid.TryParse(value, out parsedId))
                    {
                        _installId = parsedId.ToString("D");
                        validId = true;
                    }
                    else if (key == "notice_version")
                    {
                        if (!int.TryParse(value, out parsedNotice) || parsedNotice < 0) parsedNotice = 0;
                    }
                }
            }

            if (!validId) _installId = _newGuid().ToString("D");
            _noticeVersion = parsedNotice;
            SaveLocked();
        }

        private void SaveLocked()
        {
            string directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string text = "install_id=" + _installId + "\nnotice_version=" + _noticeVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n";
            string temp = _path + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(_path)) File.Delete(_path);
            File.Move(temp, _path);
        }
    }
}
