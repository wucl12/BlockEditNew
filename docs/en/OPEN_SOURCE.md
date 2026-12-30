# Open source and network behaviour

**English** | [中文](../zh/OPEN_SOURCE.md)

This plug-in is open-sourced under the [MIT License](../../LICENSE), and its network behaviour is explicit in the source and documentation. This page describes the current implementation.

## 1. Network modules and startup flow

| Location | Role | Protocol |
| --- | --- | --- |
| `Helper/Usage/` + `PluginStats/` | Usage statistics: button/command counts and daily activity | HTTPS + gzip JSON, `https://stats.wucl12.cn/v1/ingest` |
| `Helper/UpdateCheck/` | Version checks and notices | HTTPS GET `https://wucl12.cn/BlockEditNew/update.json`, with no identifier, Cookie or request body |
| `Helper/Usage.cs`, `IUsageSink.cs`, `MachineId.cs`, `Verify.cs`, `AttentionRaiser.cs` | Shared layer: statistics facade, sink interface, device identifier, version state, notices | No network requests; `MachineId` only reads local system information |

- `BlockEditNew_Plugin.OnLoad`: only enables `MouseClickWatcher` and calls `UsageBootstrap.Install()` to register the first-idle check; it does not start networking directly.
- On the first `Idle` after Rhino starts, `UsageBootstrap` reads `usage-consent.state`:
  - agreed to the current agreement version: starts the statistics client and `UpdateChecker`;
  - no choice, damaged file or changed agreement version: shows the consent window, and starts services only after "Agree and Continue" or "Agree and Close" is confirmed and `consent=agreed` is saved successfully;
  - already declined: stays off and does not prompt again.
- Declining does not block local editing, and later launches do not prompt again. The dialog appears again on a later launch only if `usage-consent.state` is deleted or the agreement version changes.
- `OnShutdown`: `UpdateChecker.Stop()` and `UsageBootstrap.Shutdown()`; stops timers, waits up to 3 seconds to send the last statistics batch, then disposes the client.

## 2. Usage statistics

### 2.1 When data is sent

- Buttons/commands call `Usage.Mark(ButtonType)` (71 call sites in 64 files: 70 directly reference a `ButtonType` member and one uses the `invokeType` variable); when `Usage.Sink` points to `UsageSink`, the call reaches `PluginStatsClient.CountFeature(ushort)` and is only counted in process memory.
- The first count on each local calendar day adds one `active` and immediately tries to send; after that, accumulated increments are sealed into a batch and sent every 15 minutes; on exit the plug-in waits up to 3 seconds for `FlushAsync`. A crash or forced termination loses unsent in-memory batches.
- Each batch carries a random `batch` UUID; on failure the same batch is retried next time (the queue holds at most 100 batches), and the server de-duplicates by `batch`.

### 2.2 What is and is not sent

**Sent**: plug-in key `blockeditnew`, random install UUID (`install_id`), optional device identifier (`user_id`, a 64-character hexadecimal SHA-256 value derived from device information; the raw information is not sent and the field is omitted if unavailable), plug-in version (`Version.version`), Rhino major/minor version, platform (`win-x64` / `win-arm64` / `osx-x64` / `osx-arm64`, etc.), local date `day`, `batch` UUID, and `items` (`{"n":"active","c":1}` plus per-feature `{"i":<ButtonType value>,"c":<count>}`). The `tags` field is not used.

**Not sent**: user name, time zone, UI language, model, file names, command arguments, geometry or any free text. The server maintains the mapping from feature ids to names; after decompression the request body is limited to 32 KiB.

### 2.3 State files and agreement text

- `usage-consent.state`: `version=<PluginStatsAgreement.Version>` and `consent=agreed|declined`, in the BlockEditNew settings directory (Windows: `%APPDATA%\McNeel\Rhinoceros\BlockEditNew\`; macOS: `~/Library/Application Support/McNeel/Rhinoceros/BlockEditNew/`). A missing, mismatched or damaged file counts as no choice.
- `pluginstats.state`: same directory; stores only `install_id=<uuid>` and `notice_version=<n>`. It is created or updated by the statistics client after consent and holds no counters.
- The consent window title, short title, full notice and button labels are defined in `PluginStats/PluginStatsAgreement.cs` and `Helper/Localize.cs`; the current notice has 11 sections and is effective 2026-12-30. The full notice is scrollable, has no default button, and closing the window opens a "close means consent" confirmation first.
- Changing outbound fields, agreement content or major wording requires updating the agreement text, this page and `Version` together.

### 2.4 How to disable or remove

- There is currently no in-app withdrawal entry: delete `usage-consent.state` and restart Rhino to be asked again, or edit/remove the network code under the MIT licence.
- **Remove statistics and consent entirely**: delete the `Helper/Usage/` folder, drop `UsageBootstrap.Install();` from `BlockEditNew_Plugin.OnLoad` and `UsageBootstrap.Shutdown();` from `OnShutdown`. Because `UpdateChecker.Start()` is currently called by `UsageBootstrap` after consent, call `UpdateChecker.Start()` yourself in `OnLoad` if you still want version checks. `Usage.Sink` remains `null`; `PluginStats/` and shared files such as `Helper/Usage.cs` may be kept or removed as well (removing the facade/interface requires updating the 71 call sites).
- **Remove only version checks**: delete `Helper/UpdateCheck/` and drop `UpdateChecker.Stop();` from `OnShutdown` (`Verify` version state is still read by the UI and must stay).

## 3. Version checks and notices

- Code: `Helper/UpdateCheck/UpdateChecker.cs`, `NetInfo.cs`. URL: `https://wucl12.cn/BlockEditNew/update.json`; this public static file is maintained by the plug-in author.
- Starts only after user consent: first check about one minute after start and then every 30 minutes; `HttpClient.GetAsync` with a 10-second timeout; no installation id, device identifier, Cookie, Authorization, request body or user-identifying headers; response limit 64 KiB; non-2xx responses, malformed JSON and invalid fields are ignored silently.
- Manifest fields (`DataContractJsonSerializer`):
  - `plugin`: string, expected to be `blockeditnew`; a mismatch is ignored (an absent value is not checked);
  - `latest`: 15-character `yyyy.MM.dd.HHmm`; a valid value sets `CheckedNewVersion`, and a value newer than the current `Version.version` sets `HasNewVersion`;
  - `notice`: optional single global notice `{id, zh, en, url}`; `zh`/`en` is selected by UI language (falling back to the other); `url` must be an absolute https URL or it is dropped.
- The same notice text is de-duplicated by MD5 within one Rhino session; it is a single global notice, not targeted per user, with no read counting.

## 4. Security boundaries

- The repository contains no secrets or credentials, only server addresses and protocol constants.
- Both statistics and update requests use HTTPS; neither sends user names, time zones or UI language.
- Notice content comes from a public file maintained by the author; `notice.url` is validated as https both when parsed and before `AttentionRaiser.RaiseWithURL` calls `Process.Start`. There is currently no domain allow-list.
- The statistics server is an anonymous endpoint with no application-level authentication and currently no rate limit. The statistics database does not store IP addresses; the server may keep standard access logs for security, troubleshooting and operations, handled separately from the statistics database.

## 5. Related files

- `PluginStats/PluginStatsClient.cs` (client and protocol constants), `PluginStats/PluginStatsAgreement.cs` (consent notice text), `PluginStats/README.md`.
- Related docs: [ARCHITECTURE](ARCHITECTURE.md) 4.10, [CHANGELOG](../../CHANGELOG.md).
