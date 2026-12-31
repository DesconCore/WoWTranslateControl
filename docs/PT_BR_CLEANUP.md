# Limpeza pt-BR — remoção de provedores mortos

## Removido
- **Google Tradutor grátis** (`GoogleFreeProvider`, tipo `google`): bloqueado
  pelo anti-robô do Google ("Sorry..."). Saem o provedor, o painel de par de
  idiomas no diálogo de serviços e os campos `GoogleSl/GoogleTl`.
- **Preset API grátis Bilibili** (`FreeApi*`/`CreateFreeApi`, botão e
  auto-inclusão na lista): serviço chinês sem uso no pt-BR.
- Auto-inclusão dos dois na lista a cada abertura (`EnsureDefaultProviders`)
  virou `RemoveDeadProviders`: entradas antigas somem do `settings.json` e,
  se o serviço ativo era um deles, volta pro **llama local**. Serviços
  OpenAI-compatíveis do usuário ficam intactos.
- Migração legada: `ProviderMode=google` antigo cai no llama local; endpoint
  Bilibili antigo não vira mais entrada.
- Textos de UI que anunciavam Google/Bilibili inclusos; workflow não copia
  mais o tutorial em chinês pro pacote; README reescrito em pt-BR.
- Padrão `GameDir` do autor (`D:\Games\TriumvirateWoW`) virou vazio
  (a UI já guia a escolher a pasta). Quem já tem pasta salva não muda.

## Arquivos para deletar no repo (DELETE-FILES.txt)
`Core/Providers/GoogleFreeProvider.cs`, `使用教程.txt`, `更新日志.txt`.
Publicação por push de arquivos não deleta; usar `git rm` ou a web do GitHub.

## Mantido de propósito (não é morto / é segurança)
- Blacklist Grimfall/Arden no `DllSwitcher` (aviso de ban/não suportado).
- Modelos locais Index-Translate no assistente (rodam offline, úteis);
  só saiu a menção à API oficial. Remover os modelos é opcional.
- `Type` em `ProviderEntry` (sempre "openai") pra `settings.json` antigo
  carregar sem erro; chaves antigas `GoogleSl/GoogleTl` são ignoradas pelo JSON.
- Prefixo de comando `.`/`。` e comentários em chinês no código (invisíveis).

## Pendência conhecida
- `tests/WoWTranslateControl.Tests/ChannelFilterTests.cs` ainda referencia
  `GoogleFreeProvider.ParseGoogleResponse` e o tipo `google`: remover os dois
  testes `GoogleResponse*` e o trecho google de `ProviderActiveSelection`
  antes de rodar a suíte de testes (o workflow de build não roda testes).
  O mesmo teste espera `ActiveDisplayName` em chinês ("t（OpenAI 兼容）"),
  já desatualizado desde a UI pt-BR; atualizar pra "t（Compatível com OpenAI）".
