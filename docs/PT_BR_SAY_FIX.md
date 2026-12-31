# Correção do /s (fala normal) — envio pt-BR → inglês

## Sintoma

Falando normal pelo `/s`, a mensagem saía em português, sem traduzir.
Grupo (`/p`) e sussurro (`/w`) já tinham sido corrigidos antes.

## Causa

No WoW 3.3.5, a fala normal é o canal padrão: o cliente pode chamar
`SendChatMessage(msg)` **sem o tipo do canal** (`chatType` nil/vazio
significa SAY). Grupo e sussurro sempre passam o tipo explícito
(`PARTY`/`WHISPER`), por isso só o `/s` falhava.

O driver fazia:

```lua
if not chatType or not OUT_TYPES[chatType] then
  OutSkip("channel-type", chatType, msg)
  return origSend(...)  -- original em português
end
```

Ou seja: `/s` sem tipo caía no `channel-type` e era enviado como estava.

## Correção

Nos drivers Win32 e x64 (`patches/335/src/driver_lua.h` e
`patches/x64/src/driver_lua.h`), logo após normalizar o tipo:

```lua
if not chatType or chatType == "" then chatType = "SAY" end
```

Com isso o `/s` entra no mesmo caminho dos outros canais: respeita a
caixinha **Dizer** dos canais de envio (`outOff`), a detecção de
português e o modo de envio. Também entraram palavras de saudação
curtas na detecção (`dia`, `tarde`, `desculpe`, `licenca`,
`parabens`, `feliz`), típicas de fala normal.

## O que já estava certo (conferido, sem mudança)

- `OUT_TYPES` já incluía `SAY = true`.
- Caixinha de envio **Dizer** (`ChkOutSay`, Tag `SAY`) nasce marcada
  no XAML, tem handler de salvar e entra em `OutChannels()`.
- Padrões: `DirectOutgoingMode = "replace"`,
  `DirectOutgoingOffChannels = ""`, `ChannelSay = true`.
- A sincronização do `WoWTranslateDirect.json` na abertura (correção
  anterior) já impede `outOff` antigo na pasta do jogo.

## Alívio imediato (sem atualização)

Se a caixinha **Dizer** estiver desmarcada em "Canais de envio"
(configuração antiga salva pela metade), marcar de novo e dar
`/reload` no jogo. Conferir também no `settings.json`:
`"DirectOutgoingOffChannels"` sem `SAY` na lista.

## Teste após publicar/compilar

Baixar o artefato, extrair por cima mantendo `llama.cpp/` e as
configurações, reimplantar a DLL pelo console, entrar no jogo e:

1. Falar normal (só Enter) `preciso de ajuda` → sai em inglês com `[TR]`.
2. `/s bom dia pessoal` → sai em inglês.
3. Desmarcar **Dizer** nos canais de envio + `/reload` → `/s` volta a
   sair em português (confirma que o interruptor continua mandando).
