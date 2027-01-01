# Q1 saída reprovada (1586ms) — "vou testar aqui pra ver se deu certo o seu idioma"

Foto do Alan 2027-01-01 12:16: linha Erro Q1 PT2EN, 1586ms, frase acima
saiu em português. Auditoria:

- Qualidade pt→en (`IsAcceptableOutgoingEnglish`) tinha lista EN curta
  (76 palavras, sem test/see/if/language/worked) e limiar duro
  (inglês>=3 e português<=1, contando "to" como português). Tradução boa
  tipo "I'll test here to see if your language worked" podia reprovar.
- Pior: o retry da qualidade chamava o MESMO serviço ativo, que devolve
  o mesmo texto reprovado; no fim enviava o original em português.

Correção:
- Lista EN ampliada (verbos/substantivos comuns), "to/time/..." ambíguas
  não contam como português, limiar inglês dominante: >=2 e > português.
- Retry da qualidade usa o serviço RESERVA (DeepL↔MyMemory) primeiro
  (`ProviderManager.TranslateAlternateAsync`).
- Se os dois reprovarem mas a tradução difere do original (sem CJK),
  envia a melhor tradução sem gravar no cache, em vez do original.
- Original em português continua reprovando (inglês=0); só sai se nenhum
  serviço traduzir nada diferente dele.

Base f0ffbc4 (turco). Prova: Actions + Alan repetir a frase no jogo;
esperado sair em inglês, sem linha Q1.
