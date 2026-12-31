# Item link sumindo no /rw

Relato do Alan (2026-12-31): item linkado no raid warning (/rw) não aparece.

## Causa

O link nunca vai cru pro modelo: o `GlossaryApplier` troca
`|cff...|Hitem:...|h[Nome]|h|r` pelo placeholder `⟦P0⟧` e restaura depois.
Dois furos faziam o link sumir:

1. **Modelo engole o placeholder.** Modelo pequeno às vezes devolve a
   tradução sem o `⟦P0⟧`, e o `Restore` desistia em silêncio — tradução
   saía sem o item, sem deixar rastro.
2. **Cache colidia entre itens.** A chave do cache usava o texto já com
   placeholder (`roll ⟦P0⟧`), então a mesma frase com itens diferentes
   reaproveitava a primeira tradução: link do item anterior, ou nenhum
   link se a primeira tradução o perdeu. Como /rw de loot repete o formato,
   o problema ficava permanente.

## Correção

- `Core/Glossary/GlossaryApplier.cs`: placeholder deformado pelo modelo
  (`[P0]`, `【P0】`) também é restaurado; proteção `⟦Pn⟧` que sumiu é
  recolocada no início da tradução (início pra não cair no corte de
  tamanho do chat). Termo de glossário `⟦Gn⟧` perdido continua sendo
  descartado, pra não poluir a frase.
- `Core/Pipeline/CacheStage.cs`: chave do cache pelo texto original
  (com o link de verdade), versão da chave `kv4` → `kv5` pra aposentar
  as entradas envenenadas sem apagar o arquivo de cache.
- `Core/ProxyServer.cs`: log no console quando um placeholder precisou
  ser recuperado.

Vale pros dois sentidos: /rw que o Alan manda (saída PT→EN) e raid
warning que ele recebe (entrada EN→PT), e pra qualquer canal com link
de item/spell/quest.

## Teste depois de publicar/compilar

1. Baixar o artefato, extrair por cima mantendo `llama.cpp/` e as
   configurações, abrir o console novo.
2. No jogo, mandar `/rw` com item linkado e texto em português
   (ex.: `/rw pega o [item] rápido`) — o link tem que aparecer clicável
   na mensagem traduzida.
3. Repetir com outro item e a mesma frase — tem que vir o item certo,
   não o anterior.
4. Receber raid warning com link — tradução no chat com o link clicável.
