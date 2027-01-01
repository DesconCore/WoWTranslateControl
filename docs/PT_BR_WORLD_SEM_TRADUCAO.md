# World: mensagens sem tradução e sem log

Sintoma: algumas mensagens do canal World não traduziam e nem apareciam
no log do console. Se a mensagem chegasse ao proxy, mesmo filtrada
(R8/R9/canal/fila cheia) ela gerava linha no log — logo o descarte era
antes, dentro da DLL (driver Lua), em três pontos silenciosos:

1. **Falso "já em português" na DLL**: as listas PT da DLL contêm palavras
   inglesas/espanholas (`to`, `time`, `logo`, `dps`, `show`, `top`,
   `legal`, `sim`, `favor`, `para`, `que`, `como`, `grupo`, `ajuda`...).
   "what time is the raid", "LFM need dps top show gs" e mensagens em
   espanhol caíam no `LooksPortuguese` e eram descartadas sem enviar ao
   console. Correção: veto de palavras ambíguas EN/ES em
   `LooksPortuguese` (Lua 335+x64 e `Core/MessageFilter.cs` R8): havendo
   palavra ambígua, sem português inconfundível (você, obrigado, não,
   bora, valeu, galera...) e sem acento forte (ã/õ/ç), não é pt-BR e a
   mensagem é traduzida. Trade-off aceito: português só com palavras
   ambíguas ("preciso de ajuda para o grupo") agora também vai ao
   serviço e volta parecido, em vez de ser pulado.
2. **Repetição idêntica em 60s**: o dedup da DLL descartava a mesma
   mensagem do mesmo jogador por 60s — o spam de LFM repetido no World
   sumia sem log. Janela reduzida para 4s (só o disparo duplo
   filtro+evento, que é instantâneo). Repetição depois disso traduz de
   novo, normalmente cache hit no console.
3. **Teto de fila da DLL em 24**: no flood do World, com 24 pendentes a
   DLL descartava as novas sem enviar ao console (e ainda marcava como
   vistas, bloqueando a repetição). Teto elevado para 60 (a fila nativa
   aceita 64) e a marca de "vista" só é feita depois de passar no teto.

Não mexido: filtro de canal, trivial R9 e fila do proxy já geram log
quando descartam. Se mesmo assim o flood atrasar, o próximo passo seria
paralelizar o worker nativo (hoje 1 thread serial) e a fila do proxy —
não incluído aqui para não gastar cota do serviço sem necessidade.
