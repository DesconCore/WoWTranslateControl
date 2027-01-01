# Turco de entrada nao traduzia

Gente falando turco nao era traduzida para o meu idioma (ingles/portugues):
a entrada entrava com a origem forcada do seletor (ex. servidor EN) e o
servico devolvia o texto igual. Alem disso o "c cedilha" turco contava
como acento forte portugues no detector (console e DLL).

Correcao:
- `MessageFilter.LooksTurkish`: caracteres exclusivos (g/s turcos, i sem
  ponto) ou 2+ palavras turcas comuns.
- Entrada detectada em turco: origem vira tr-TR, destino continua o meu
  idioma do seletor (log no console registra a troca).
- Veto turco no `LooksPortuguese` do console e da DLL (335+x64): turco
  nunca e tratado como "ja em portugues".

Teste: com servidor ingles e meu idioma ingles/portugues, mensagem em
turco no chat traduz; log mostra "Mensagem de entrada em turco".
