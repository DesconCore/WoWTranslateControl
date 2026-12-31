# pt-BR UI + glossary + build workflow (staging notes)

Base: `ijnokmsc/WoWTranslateControl` branch `3.0`, commit `35d2d76`.
Nothing here was published; these are staging files only.

## Glossary seed

- There is no seed file in the repo: the glossary is runtime state
  (`glossary.json` next to the exe, gitignored; the tutorial mentions a
  bundled 240+ term file that only exists in release zips). The on-disk
  format is `GlossaryStore.Dto` JSON: `{Version, NextId, Entries[{Id,From,To}]}`.
- `assets/glossary-ptbr.json` is a new seed in exactly that format:
  **194 EN -> pt-BR terms** (classes/races with official pt-BR names,
  tank/healer/dps and chat abbreviations like LFM/LFG/WTS/WTB/pst kept
  as-is so the placeholder mechanism protects them, dungeon/raid terms,
  stats, professions, PvP/reputation). `assets/glossary-ptbr.csv` is the
  same list for manual CSV import (`Original,Tradução` header; import
  also still accepts the legacy Chinese header).
- `Core/Glossary/GlossaryStore.cs`: `Load()` now falls back to
  `assets/glossary-ptbr.json` next to `glossary.json` **only when
  `glossary.json` does not exist yet**, and persists it as the user's
  glossary. Existing glossaries are never overwritten, so user
  edits/clears survive updates. Exception messages and the CSV export
  header are pt-BR.
- `WoWTranslateControl.csproj` copies the seed to
  `assets\glossary-ptbr.json` in the output/publish folder.

## UI strings

Translated to pt-BR (visible labels, buttons, titles, tooltips, dialogs,
tray menu, status/log lines produced by these files):

- `MainWindow.xaml` + `MainWindow.xaml.cs` (incl. traffic kind names
  `Filtrado/Cache/Modelo/Erro/Pedido inválido`, kept consistent between
  the XAML color triggers, the filter combo and `KindToName`/
  `MatchesFilter`; channel names; `[PT]` display prefix; tray icon "T")
- `SetupWizardWindow.xaml(.cs)`, `ProviderWindow.xaml(.cs)`,
  `GlossaryWindow.xaml(.cs)`, `App.xaml.cs` (startup/crash dialogs)
- Display strings feeding those windows: `Models/ProviderEntry.cs`
  (type label, free-API name, Google target default `pt-BR`),
  `Core/Providers/ProviderManager.cs` (active service name),
  `Core/Hardware/ModelAdvisor.cs` (model labels + recommendation text),
  `Models/AppConfig.cs` (**only** the `[PT]` prefix default and default
  provider names; system prompt and target language untouched)

Coverage: 415 Chinese string-literal occurrences in the 8 window files
-> 0. Font switched from Microsoft YaHei UI to Segoe UI.

### Still Chinese (out of this part's scope)

- All code comments and XML docs.
- Strings produced by Core and shown in the main window log/status:
  `Core/DllSwitcher.cs` (DLL status details, deploy/uninstall log lines,
  blacklist reasons), `Core/MessageFilter.cs` + pipeline stages (traffic
  "Categoria"/rule names), `Core/ProxyServer.cs`,
  `Core/LlamaServerManager.cs`, provider error messages
  (`Core/Providers/*Provider.cs`), `Core/Hardware/HardwareDetector.cs`.
- `Models/AppConfig.cs` system prompts, `InTargetLang`, rule catalog.
- Stored settings from an existing install keep their old values
  (provider names, `[译]` prefix, Google `zh-CN` target) until changed;
  the free-API entry is renamed automatically by endpoint migration.
- `使用教程.txt`, `更新日志.txt`, README (workflow ships the tutorial
  as-is), native DLL / in-game Lua strings.

## GitHub Actions workflow

`.github/workflows/build-wowtranslatecontrol.yml` — manual
`workflow_dispatch` with optional `tag` input:

- Empty tag: builds and uploads `WoWTranslateControl-dev-<sha>.zip` as
  an artifact only.
- `tag=vX.Y.Z`: validates the format, fails if the tag/release already
  exists, stamps the exe version from the tag, and creates the tag +
  GitHub Release with the zip attached.
- Runner `windows-latest`, .NET SDK `10.0.x` (csproj targets
  `net10.0-windows`, WPF + WinForms). Console is published single-file,
  self-contained `win-x64`, matching the upstream release shape.
- Native DLLs: `patches/335/build.bat` and `patches/x64/build_x64.bat`
  hardcode the author's local `E:\` toolchain, so CI replicates their
  exact `cl`/`ml64` commands (static CRT `/MT`, `/utf-8`, `winhttp`)
  using the runner's MSVC (x86 for 3.3.5, x64 + MASM detour for x64),
  writing into `assets\direct-dll{,-x64}` before publish so the zip
  contains freshly built DLLs plus the repo's json/txt assets.
- Not compile-tested here (no Windows/MSVC in the staging environment);
  YAML was validated with PyYAML and the XAML/csproj as XML.
