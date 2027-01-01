# Saída com prefixo [EN] (não [TR])

Sintoma: com "meu idioma" = Turco e servidor English (US), a saída
traduzida aparecia como `[TR] English language` / `[TR] space`.
A direção estava certa (tr-TR -> en-US no ProxyServer: saída =
meu idioma -> servidor); o problema era o marcador fixo da DLL:
`[TR]` significava "translated", mas colide com o prefixo do
turco `[TR]`, então a frase em inglês parecia turco/falha.

Correção (driver Lua 335 + x64):
- Marcador de saída traduzida vira `[EN]` (servidor é inglês).
- `[TR]` legado de versões antigas continua reconhecido na
  entrada (não retraduz), exceto quando é o prefixo do meu
  idioma turco, caso já coberto pelo marcador de exibição.
- Detecção de "já traduzido" só no início da mensagem, não em
  qualquer posição (antes `[TR]` no meio descartava a mensagem).
- Saída já começando com `[EN]` passa direto, sem prefixo duplo.
- Prefixo local de entrada continua o do meu idioma ([TR] para
  turco, [PT] para português): só aparece na tela do Alan.
