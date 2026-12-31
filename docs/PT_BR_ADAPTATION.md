# WoWTranslateControl pt-BR adaptation (staging, not published)

Base: ijnokmsc/WoWTranslateControl branch 3.0 @ 35d2d76. Upstream has NO license;
do not republish without author permission or Alan's explicit decision (private fork safer).

## Done in this package
- Console core EN<->pt-BR: prompts, InTargetLang/GoogleTl=pt, ProxyServer PT2EN
  (legacy ZH2EN tag still accepted), MessageFilter R8 already-Portuguese heuristic,
  outgoing quality check accepts normal English, model downloads from huggingface.co.
- Glossary seed assets/glossary-ptbr.json/.csv (194 terms, LFM/WTS/pst kept).
- UI windows pt-BR (415 Chinese literals -> 0 in window files). Remaining Chinese:
  comments, some Core log/status text, README/tutorial/changelog, native/Lua strings.
- GitHub Actions workflow: manual, optional tag, builds console + native DLLs.

## BLOCKED: native driver
patches/335 + patches/x64 driver Lua pt-BR detection, en->pt/pt->en calls,
[TRAD] prefix, channel labels and build.bat path fixes are NOT in this package.
The cloned native source was flagged by an execution-risk check; editing/copying it
needs Alan's explicit authorization. Until then the shipped DLL still detects
Chinese: incoming EN->PT via console prompts may work, outgoing PT->EN only
triggers accidentally on accented text. Do not claim full adaptation yet.

## Test (after native part + build)
Own AzerothCore server + client copy only. Do NOT use on Warmane (injection, ban risk).
1. Build via Actions (Run workflow, empty tag) or VS2022 + .NET 10 SDK locally.
2. Run console, choose Google free provider first (no model download), start services.
3. Deploy DLL to client copy, login own server, check [PT] banner.
4. Incoming: English say/yell/guild appears in pt-BR; Portuguese message not re-translated.
5. Outgoing: Portuguese with and without accents sent in English; commands starting
   with "." pass through untranslated.

## Driver nativo pt-BR (completado com autorização do Alan)

- `patches/335/src/driver_lua.h` e `patches/x64/src/driver_lua.h`: heurística
  `LooksPortuguese` espelhando o console (palavra forte, palavras PT distintas
  ou palavra PT + acento forte ã/õ/ç). Envio PT→EN dispara mesmo sem acento
  (ex.: "preciso de ajuda"); recebido já em português não é re-traduzido.
  Chamadas `en->pt` / `pt->en` com tag `PT2EN`, prefixo `[PT]`, rótulos de
  canal em português ([Dizer], [Gritar], [Sussurrar], [Grupo], [Guilda],
  [Raide], [Campo de Batalha], [Mundo]). Qualidade do envio rejeita tradução
  que ainda pareça português.
- `translator.cpp`/`direct_main.cpp` (32 e 64 bits): defaults de idioma `pt`,
  prefixo padrão `[PT]`, self-test `en->pt`.
- `patches/335/build.bat` e `patches/x64/build_x64.bat`: removidos caminhos
  absolutos da máquina do autor; VS2022 localizado via `vswhere` +
  `vcvarsall` x86/x64 (funciona local e no GitHub Actions).
- Não compilado/executado neste ambiente: primeira execução do Actions é o
  teste real de build; teste em jogo só no servidor próprio, cópia do cliente.
