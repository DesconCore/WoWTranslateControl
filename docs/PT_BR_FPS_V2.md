# FPS v2 (pt-BR)

Base: adaptação pt-BR + modo leve GPU + melhorias (fila prioritária).
Sem publicar; primeira compilação real é o Actions.

## Mudanças
- llama-server em prioridade BelowNormal e afinidade na metade superior
  dos núcleos lógicos (16 lógicos: núcleos 8–15; primeiros livres pro WoW).
- `-b 256 -ub 128` (padrão 512): fatias menores, picos mais suaves.
- `--no-mmap`: modelo na RAM, sem page fault no meio da tradução
  (~1,1GB RAM; subida um pouco mais lenta).
- KV cache quantizado q8_0 disponível via `LlamaKvCacheQuant` no
  settings.json, desligado: exige flash-attn, arriscado em Pascal/GTX 1060.
- World: fila 12 → 6 e debounce de 120ms pra coalescer repetição do flood.
  Sussurro/grupo/guilda/raide/saída não mudam.
- Assistente: Qwen2.5 1.5B marcado como alternativa leve pra FPS;
  recomendação 3GB sugere -ngl 16–24 se engasgar em cidade/raid.

## Ajustes no settings.json (sem recompilar, após publicar)
LlamaBelowNormalPriority, LlamaCpuAffinityUpperHalf, LlamaBatchSize,
LlamaUBatchSize, LlamaNoMmap, LlamaKvCacheQuant, LowPriorityDebounceMs,
MaxQueuedLowPriority.

## Esperado (honesto)
Ganho principal é suavidade: menos disputa de CPU e picos menores por
mensagem do World. FPS médio pode subir pouco; queda por mensagem deve
diminuir. Não é milagre: modelo continua na mesma GPU do jogo.
