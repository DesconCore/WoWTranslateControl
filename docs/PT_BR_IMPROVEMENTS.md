# WoWTranslateControl pt-BR — improvements round (staging, not published)

Base: fork `DesconCore/WoWTranslateControl` branch `3.0` with the pt-BR
adaptation + light-mode (GPU) fix already published. Alan confirmed chat
translation working in game and FPS much better; he asked what else can
improve. This package is that next step. Nothing here was published.

## Performance

- **Priority model queue** (`Core/ProxyServer.cs`): only one translation
  runs at a time (llama-server is `--parallel 1`); outgoing, whisper,
  party, guild and raid jump ahead of say/yell/battleground, which jump
  ahead of numbered/World channels. Low-priority excess beyond
  `MaxQueuedLowPriority` (default 12, settings.json) is shown in the
  original instead of arriving late behind a World flood. High priority
  is never shed.
- **In-flight coalescing**: identical simultaneous requests (same
  direction + same text after glossary placeholders) share one model call.
- **R9 trivial skip** (`Core/MessageFilter.cs`, `SkipTrivialMessages`
  default on): gg/lol/ty, abbreviation-only lines ("LFM ICC 25"),
  item-link-only, numbers/emoticons and repeated laughter show in the
  original without spending the model. Any real word outside the list
  still translates.
- Persistent cache already existed (`cache.json`, hot layer) — unchanged.

## Quality

- Glossary seed v2: 194 -> 250 terms (raid wings incl. spider wing =
  ala da aranha, loot ninja, summoning stone, full clear, saved/lockout,
  need tank/healer phrases, whisper me/invite me, etc.).
- **Seed merge** (`Core/Glossary/GlossaryStore.cs`): existing
  `glossary.json` receives only missing terms when `SeedVersion` bumps;
  user edits are kept, deleted terms stay deleted until the next seed
  bump, and the glossary version rises so stale cache entries die.
- Prompts (in and out) now pin more abbreviations (LF1M/WTT/ms/os/sr/hr/
  gdkp/pug), dungeon/raid names, item-link inner names, and slang sense
  (loot ninja, wing = ala, saved, full clear, fresh; valeu/galera/
  masmorra/guilda/saque on the way out). Settings still holding the exact
  previous default prompt migrate automatically; custom prompts untouched.

## UX

- Remaining Chinese log/rule strings in Core translated: proxy
  start/stop/cache/connection logs, traffic rule names (M1/Q1/Q2, R0/R7/R9,
  channel-off names), channel and rule catalogs, provider timeout/parse
  errors. Google free block page ("Sorry...") now reports a clear pt-BR
  message instead of dumping HTML. Code comments stay Chinese (not
  user-visible).

## Optional next (not in this package)

- UI fields for `MaxQueuedLowPriority` / `SkipTrivialMessages`
  (today: settings.json only).
- Translate remaining Core comments and the tutorial/README.
- Bigger model (7B) quality mode for strong GPUs; per-channel model
  bypass for trade spam patterns; outgoing slang dictionary.

## Test after publishing + Actions build

Download artifact, extract over the current folder keeping `llama.cpp/`,
`settings.json`, `glossary.json`, `cache.json`. In game (own server):
World flood should no longer delay whisper/party; "gg" and "LFM ICC 25"
appear untranslated instantly; "spider wing" reads "ala da aranha";
console log lines in Portuguese; glossary count grows to ~250.
