# Changelog

All notable changes to this project are documented here.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project
uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.9.8] - 2026-12-02

### Changed
- Settings window redesign (presentation only; `settings.json` is unchanged): sidebar items have
  colored icon squares, and the sidebar can be collapsed to icons with a button above the content
  (not remembered after closing). Sections are cards with a small heading above and thin separators
  between rows. Explanatory hints are now a "?" next to the label that shows the text on hover or
  keyboard focus; warnings stay visible. A new Home page summarizes each service's last reading
  (no network calls) with shortcuts. "Advanced" left the sidebar and opens from a row at the bottom
  of Updates, with a Back link. Theme and widget mode are picked with thumbnail tiles.

## [0.9.7] - 2026-12-02

### Added
- Website: privacy policy (`/privacy`) and code signing policy (`/code-signing`), in English and
  Portuguese, linked from the home page.

### Changed
- The executable's Company/Authors field now reads "nowrap, kimmansur".
- Compact notch: the pill is now easy to find. It is 18 × 72 px (was 7 × 44), near-black with a grey
  outline on its outer sides and the Gaugely logo in the middle; the outline brightens while the
  open delay runs. With "Reserve the edge" on, the reservation follows the new thickness (18 px).

## [0.9.6] - 2026-12-02

### Added
- Notch mode, "Compact mode" (`widget.compacto`, off by default): the widget collapses into a thin
  black pill on its edge and opens only when the mouse rests on the pill for a configurable delay
  (`widget.compactoAtrasoMs`, 500-1000 ms, 700 by default). Passing over it quickly does not open it.
  It closes about 0.4 s after the mouse leaves, and never while the context menu, the hover card or
  the details panel is open. With "Reserve the edge" on, only the pill's thickness is reserved: the
  open widget floats over windows, and opening or closing it never changes the reservation.
  Clicking the pill opens it at once; a press that starts on the pill never also opens the
  details panel. The mouse can move from the open widget onto its hover card without it collapsing.
  Switching to Floating and back always starts again from the pill. Settings -> Widget, 11 languages.

## [0.9.5] - 2026-11-07

### Changed
- Notch mode, "Reserve the edge": the reservation applies again anywhere along the edge, not only
  with the widget in a corner, so maximized windows stop before a widget that sits in the middle of
  an edge. The corner-only behaviour of 0.9.1 is now the option "Only with the widget in a corner"
  (`widget.reservaModo`: `Sempre` by default, `SoNoCanto`). Settings files without the key load as
  "anywhere".

### Added
- Settings → Widget: "Reserve mode" choice next to "Reserve the edge" (enabled only when that
  toggle is on).
- Settings → Tray: saving no longer overwrites a "Start with Windows" change made from the tray menu
  while Settings was open (it is written only if the switch itself was changed). The tray menu
  checkbox is refreshed each time the menu opens, so both show the registry.

## [0.9.4] - 2026-11-02

### Fixed
- The details fly-out no longer cuts off services when they do not fit the screen height: it opens
  more columns, as many as the screen width allows, and scrolls with the mouse wheel if that is
  still not enough.

## [0.9.3] - 2026-11-01

### Added
- Experiential Labs: credit balance of the account, and what the key spent today, this week and
  this month. Add an `xpl_` key in Settings → Services.

## [0.9.2] - 2026-10-31

### Fixed
- A settings.json that existed but could not be loaded (invalid JSON, unreadable) was overwritten
  with the defaults by the first automatic save — the icons discovered on the first poll, a dragged
  strip. Automatic saves are now refused ("save blocked" notice) until the file is valid again; the
  file watcher then applies it. Saving from the settings window still asks and overwrites. A file
  that was only locked at startup (antivirus, sync client) is re-read automatically until it can be
  applied.
- Claude token refresh (`claude.autoRefreshToken`) could lose the new token pair: once the token
  endpoint has answered 200 the old refresh token is spent, but the poll deadline could still
  cancel reading the reply, and a credentials file briefly locked by Claude Code or an antivirus
  made the write fail — logging out Claude Code as well. The reply is now read under its own
  deadline, and the write is retried (3 attempts, 200 ms apart).
- "Reserve the edge": whether the notch strip sits in a corner no longer depends on resolution,
  scale or the number of groups. A strip dropped within 8 px (at 96 dpi, scaled with DPI) of the
  start or end of the work area is stored at exactly 0 or 1 along the edge, and only those
  positions count as a corner. Before, the same saved position was measured in pixels on every
  layout and could be a corner on one monitor and not on another, so the reservation switched on
  or off by itself. A position saved by 0.9.1 or earlier that was a corner is converted once, on
  the first layout in notch mode that already has the groups to measure the strip with (new setting
  `widget.fracaoExata` records that it happened).

## [0.9.1] - 2026-10-20

### Changed
- "Reserve the edge" now only reserves while the notch strip sits in a screen corner — its start
  or end within 8 px (at 96 dpi, scaled with DPI) of the start or end of the edge, measured
  against the monitor or the work area (so a taskbar on the neighbouring edge still counts). In
  the middle of an edge nothing is reserved and other windows keep their size. Re-evaluated when
  the strip is dragged, its position along the edge, scale or monitor change; adding or removing
  the reservation never moves the position along the edge, so the decision does not flip-flop.

### Fixed
- Dragging the strip and releasing the cursor on the same spot of the strip was taken as a click
  (the offset was measured in the strip's own coordinates, which follow the cursor): no snap, and
  a strip dragged out of a corner kept the edge reserved. Click versus drag is now measured in
  screen coordinates against the system drag threshold (`SystemInformation.DragSize`).
- With "Reserve the edge" on, the strip stays registered as an app bar in the middle of an edge as
  well, asking the shell for a zero-thickness rectangle flush with the edge, which leaves the work
  area untouched. It therefore keeps receiving full-screen notifications wherever it sits: a strip
  outside a corner goes to the bottom when an app enters full screen and returns on top when it
  leaves, and moving the strip between corner and middle while an app is full screen never brings
  it above that app. No polling of the foreground window. The zero-thickness rectangle never
  positions the strip: outside a corner it sits against the work area read fresh from Windows,
  which already excludes a taskbar on the same edge, exactly as without the reservation.

## [0.9.0] - 2026-10-20

### Added
- Notch mode can reserve its screen edge (Settings → Widget → "Reserve the edge", off by default):
  the strip registers as an AppBar, so maximized windows stop before it instead of going under
  it. The whole edge is reserved, not just the part the strip covers. The reservation follows
  edge and monitor changes, is re-registered when Explorer restarts, steps aside for full-screen
  apps and is released when the strip leaves notch mode or closes.

## [0.7.1] - 2026-10-02

### Fixed
- Claude token renewal (`claude.autoRefreshToken`) now records the new refresh token's validity
  (`refresh_token_expires_in` → `refreshTokenExpiresAt`), as Claude Code does. Before, the file
  kept the old date and renewal stopped once it passed, even with a good refresh token.
- Renewal takes the same lock Claude Code uses (the `.claude.lock` directory next to the
  credentials folder) and re-reads the file under it, so the two never spend the same refresh
  token; if Claude Code already renewed, its token is used and nothing is sent.

### Changed
- The token endpoint is now `https://platform.claude.com/v1/oauth/token`, the one current Claude
  Code uses. A saved `console.anthropic.com` URL is moved to it by FORK-1.

## [0.7.0] - 2026-09-23

### Added
- Gaugely's own mark: a G that is also a gauge. The app icon, the settings window and the tray's
  neutral icon all come from one drawing in code (`Ui/GaugelyMark.cs`); `Gaugely.exe
  --render-icon <file.ico>` writes the icon, and `tools/New-AppIcon.ps1` calls it.
- Three dial shapes for the floating strip — G gauge (default), semicircle and segmented — under
  Settings → Floating widget, with a live preview. Stored as `widget.dial`.

### Changed
- The app icon no longer shows RateTray's two level bars.

## [0.6.1] - 2026-09-23

### Fixed
- Settings window on narrow screens or at high display scaling (found in a remote-desktop
  session, 832 px wide at 200 %): row labels disappeared next to wide controls, a fixed minimum
  width forced horizontal scrolling and cut the service cards, and the scroll bar stayed light in
  the dark theme. Controls now take at most half a row, the service cards drop to one column when
  two do not fit, and scroll bars follow the theme.
- Colour codes in the Arabic settings read `D97757#`; they are now always left to right.
- A failed save at start-up is announced like any other failed save.

### Changed
- READMEs (the German one rewritten from scratch), SECURITY.md and the contributor notes now
  describe the API track, the settings window and the languages. The screenshot script uses the
  new `--render-ui` mode.

## [0.6.0] - 2026-09-23

### Added
- New settings window: sidebar with Services, Tray, Floating widget, Appearance, Alerts, Updates
  and Advanced; light and dark themes; right-to-left layout for Arabic. Every option in
  `settings.json` can now be changed in the window, and `settings.json` stays available.
- API track next to each subscription: spending and token use for the **Anthropic API** and the
  **OpenAI API** (Admin keys), balance for the **Kimi platform** and **DeepSeek**. Keys are pasted
  in the window, stored only in Windows Credential Manager, and can be tested on the spot.
- Edits to `settings.json` are picked up while the app runs; an invalid file is ignored until it is
  valid again.
- Languages: English and German rewritten; Portuguese (Brazil), Spanish, French, Italian, Russian,
  Arabic, Chinese (Simplified), Japanese and Korean added.

### Changed
- `codex.executablePath` is gone (it had been ignored since 0.5.0); old files still load.
- The longest pause after failures now applies without restarting.
- Dates are always shown in the Gregorian calendar.

### Fixed
- The notch items in the tray menu showed raw text keys instead of labels.

## [0.5.0] - 2026-09-23

First release as **Gaugely**, a fork of RateTray 0.3.2.

### Added
- Kimi Code, OpenRouter and Google Antigravity providers; API keys live in the Windows Credential
  Manager.
- One tray icon per service, and a floating strip of rings with a notch mode.
- Updates from this repository's releases: daily check (off by default), notification, and a
  **Download and install** button that verifies asset origin, SHA256 and embedded version before a
  single `ReplaceFile` swap.
- Migration from RateTray: settings, saved keys and the *Start with Windows* entry are carried over.

### Security
- FORK-1/2/3: the settings file can no longer redirect the Claude token or choose which `codex.exe`
  runs; token refresh is opt-in and pinned to the official host.
- Release workflow: the tag reaches the build through an environment variable instead of being
  interpolated into the script, and every third-party action is pinned to a commit.
- Release assets now include `LICENSE.txt` and `THIRD-PARTY-NOTICES.md` next to the binary.

## [0.3.2] - 2026-08-19

A patch release for two things one screenshot showed at once: a rate limit the tray had been
earning for itself, and two Codex rows that read alike because one of them was missing its name.

### Fixed

- The usage endpoint is asked at most once every five minutes, whatever the refresh interval is
  set to. A weekly window does not move in ninety seconds, and the tray is not the only client
  spending the account's request quota — so polling that bought nothing was earning the 429 that
  then froze the display for a quarter of an hour at a time. `claude.minIntervalSeconds` sets the
  floor and the settings dialog exposes it; the menu's refresh command ignores it, because
  someone asking for numbers now is entitled to the request. Codex is unaffected: it is a local
  process with nothing to spend.
- A Codex plan with a per-model quota says which model each limit belongs to. Two weekly windows
  both read "Codex · Week", so the model's own limit — sitting at 0 % until that model runs —
  looked like the account's limit had stopped filling. The model's window is now labelled after
  it, the way Claude's per-model window already was, and only the account-wide window keeps the
  "active" dot: whether a model is the one currently running is not something the server says.
- The account-wide Codex bucket is recognised by the id the payload states rather than by the
  literal "codex". Accounts have reported `premium` under that key as well, and under that name
  the one limit would have been listed twice — once from `rateLimits`, once from
  `rateLimitsByLimitId` — as two rows nothing tells apart.

## [0.3.1] - 2026-08-18

A patch release for three things that were wrong in plain sight: a limit that was full without
saying so, an error message that took the panel down with it, and a sign-in called valid while
the server was refusing it.

### Fixed

- A full limit shows **100** in its tray icon. It used to stop at 99, on the assumption that three
  digits do not fit — they do, the renderer scales them down — so the one reading that has to be
  right was the one disagreeing with the details window and the hover card.
- A failed poll no longer paints the server's answer across the panel. Codex hands the upstream HTTP
  body back verbatim, several lines of JSON, and every line after the first was drawn over the
  readings below it. An error is now a single line wherever it is shown, cut with an ellipsis where
  it does not fit — as is every other string the app does not write itself.
- A Codex sign-in the server refuses is reported as expired, instead of "valid until" a date days
  away. The access token in `auth.json` can be revoked long before the expiry it carries; when the
  server answers `token_expired`, that answer wins, and the error says to run `codex login`.

## [0.3.0] - 2026-08-07

Polish where it shows and reach where it counts. The tray numbers read cleaner, the hover card
behaves itself, and each icon is now a first-class Windows tray citizen you can show or hide on its
own — plus an About box with a built-in update check.

### Added

- An About dialog (right-click → *About RateTray*): version, copyright, a link to the repository, a
  nudge to star it, and a *Check for updates* button. It can also check once a day on start-up —
  **off by default, opt-in from the dialog** — and marks the About entry when a newer version
  exists. Either way the check only reads the repository's tag list from GitHub: no token, nothing
  about you, a short timeout, and silent on any failure.
- A stable Windows identity per icon. Each limit's icon registers through `Shell_NotifyIcon` with
  its own GUID, so Windows lists them as separate entries under *Other system tray icons* that can
  be shown or hidden individually — and the choice survives a restart. Until now every icon
  collapsed into one shared entry, the way WinForms registers them, so a single show/hide toggle hit
  them all. **After updating, the icons appear once behind the `^` overflow arrow** — Windows treats
  the new per-icon identities as new icons and hides them — until you drag them onto the taskbar
  again; from then on Windows remembers each one.

### Changed

- The tray numbers line up. Every value is scaled from one reference and centred on its actual
  painted pixels, so a one- and a two-digit number share a size and a baseline instead of each being
  fitted to its own box; they also sit a little more quietly, sized to leave a margin rather than
  fill the icon edge to edge.
- The hover card holds still. It no longer flickers while the pointer rests on an icon, anchors to
  the taskbar edge on the bar and to the top of the overflow flyout inside the `^` popup, and stays
  out of the way while the details window or the context menu is open.
- About and Settings are limited to one open dialog at a time; asking for one while the other is up
  brings the existing window forward rather than stacking a second.

### Fixed

- A second click on a tray icon closes the details window instead of reopening it — the click had
  been dismissing and immediately re-showing it — and a click inside the window dismisses it.

## [0.2.0] - 2026-08-06

Hardening at the edges the app does not control: a file someone edited by hand, a cache someone
changed, an endpoint that accepts a connection and then says nothing. Found by an independent
review of the 0.1.0 code, none of it reachable on the default path.

A minor version rather than a patch for one reason worth stating plainly: a configuration that
worked before can now fail on purpose. An endpoint set to plain `http` is refused instead of
being used, because that is a credential going out in clear.

### Fixed

- A hand-edited `settings.json` no longer decides whether the app starts. Values that are valid
  JSON but not valid settings — `"icons": null`, `"theme": null`, a refresh interval large enough
  to overflow the poll timer — are normalised on load, and the repaired file is written back.
- A cache entry that is valid JSON but unusable — `{"Claude": null}`, or one whose readings are
  null — is dropped instead of throwing during start-up. `UsageCache.Load` documents itself as
  never throwing; now that also holds for the file being semantically empty rather than malformed.
- The Claude token refresh runs under the same deadline as the usage request it precedes. It was
  given only the shutdown token, and the shared `HttpClient` has no timeout of its own, so a token
  endpoint that stopped responding blocked polling until the app was restarted — the manual
  refresh included, since it waits behind the same guard. Reachable only with
  `claude.autoRefreshToken` enabled, which is off by default.
- Restored readings age out. The two-day limit applied only when the cache was read from disk, so
  an app left running for days with one provider down kept showing numbers that a restart would
  have discarded.

### Changed

- The details window footer shows the oldest of the values on display instead of the newest. A
  provider polling normally could otherwise put its own timestamp under numbers another one had
  been serving from cache for hours.

### Security

- `SECURITY.md` claimed the Claude token goes to exactly one address. `claude.usageUrl` and
  `claude.tokenUrl` are settings, so that was true of the shipped configuration and not of the
  program. The section now says which it is, and what follows from it.
- A credential is only sent over https. Both URLs stay settings — correcting a moved endpoint
  without a rebuild is the reason they exist — but a plain-http value now fails the poll before a
  connection is opened, with loopback excepted so a local mock still works.
- An endpoint whose host is not the shipped one is named in the details window and in `--once`.
  Pointing the tray somewhere else stays a deliberate choice; it stops being an invisible one.

## [0.1.0] - 2026-08-05

First release.

### Added

- Tray icons rendering each usage limit as a number, Core Temp style, one `NotifyIcon` per limit.
- Claude limits via the OAuth usage endpoint, using the token Claude Code maintains on disk.
- Codex limits via `codex app-server` JSON-RPC (`account/rateLimits/read`) — live values at no
  token cost.
- Icon set discovered from the account on first run, so per-model windows such as Fable appear
  without being hardcoded.
- Details fly-out with a progress bar, reset time and sign-in validity per service, placed in
  the taskbar corner and sized from the target monitor's DPI.
- Hover card showing the service mark alongside the value, replacing the 63-character Windows
  tooltip.
- Settings dialog covering every option, with a live preview of the tray icons.
- Colour system: service colour below the warning threshold, severity colour above it, with
  warning, critical and neutral derived from the service colours in HSL. Limits of the same
  service are shaded apart by lightness; shading stops at the warning threshold so amber and
  crimson keep one meaning.
- Failed polls keep the last readings on screen and back that provider off exponentially,
  capped at 15 minutes, honouring a server-stated `Retry-After` when there is one; the menu's
  refresh command clears the backoff. A rate limit takes the full pause on the first refusal
  rather than climbing to it, since retrying a spent quota only spends more of it.
- Strip along the bottom of the details window counting down to the next refresh, and a
  "next attempt in …" note beside the error while a provider is backed off.
- Poll interval, backoff ceiling and per-service request timeouts are all configurable;
  `settings.json` gains any option a newer version adds, on the next start.
- Poll interval defaults to 90 s with a floor of 30 s — the windows being watched move in hours
  and days, and the usage endpoint rate-limits a tight loop.
- Readings cached to `cache.json`, so a restart shows numbers before the first poll returns.
- Application icon generated from the palette by `tools/New-AppIcon.ps1`.
- English and German, discovered from embedded JSON files; switchable at runtime.
- Threshold notifications, once per reset window.
- Autostart via the per-user Run key.
- `--once`, `--details` and `--settings` diagnostic modes.

[Unreleased]: https://github.com/nowrap/rate-tray/compare/v0.3.2...HEAD
[0.3.2]: https://github.com/nowrap/rate-tray/compare/v0.3.1...v0.3.2
[0.3.1]: https://github.com/nowrap/rate-tray/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/nowrap/rate-tray/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/nowrap/rate-tray/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/nowrap/rate-tray/releases/tag/v0.1.0
