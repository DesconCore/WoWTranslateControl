# Tutorial — WoWTranslateControl (pt-BR, sem IA)

Tradutor de chat do WoW 3.3.5: inglês vira português brasileiro na tela e
o que você escreve em português sai em inglês. Sem modelo local e sem
OpenAI: só **MyMemory** (gratuito, sem chave) e **DeepL** (sua chave),
um de reserva do outro.

## 1. Baixar e extrair

Baixe o ZIP da Release mais recente e extraia numa pasta sua. Para
atualizar, extraia por cima mantendo `settings.json` (suas configurações,
chave do DeepL e e-mail do MyMemory ficam nele). A pasta `llama.cpp` de
versões antigas não é mais usada e pode ser apagada para liberar espaço.

## 2. Abrir e escolher o serviço

1. Abra `WoWTranslateControl.exe`. O proxy inicia sozinho.
2. Em **Controle de serviços**, o MyMemory já vem ativo e gratuito.
3. Quer DeepL? **Gerenciar… → Adicionar DeepL…**, cole sua chave
   (crie em deepl.com/pro-api), **Testar chave DeepL**, salve e selecione
   o DeepL na lista de serviços. Se ele falhar ou a cota acabar, o
   MyMemory assume sozinho — e vice-versa.
4. MyMemory com cota maior: **Gerenciar…**, selecione o MyMemory e
   informe um e-mail de contato (5.000 → 50.000 caracteres/dia).

## 3. Pasta do jogo e DLL

Informe a pasta do WoW em **Pasta do jogo e implantação**. A DLL de
tradução é implantada automaticamente (com backup em `wtc_backup`).
Entre no jogo: o painel **Está funcionando?** mostra DLL, proxy e
serviço. Use **Testar tradução agora** para confirmar o serviço.

## 4. No jogo

- Chat em inglês aparece em português (canais em **Filtro por canal**).
- Você escreve em português e sai em inglês (canais em **Canais de
  envio**). `/rw roll [item]` aparece também no `/raid`.
- Mudanças de exibição/envio valem após `/reload` ou relogar.

## Problemas comuns

- **Não traduz:** confira o painel **Está funcionando?** e o log. Sem
  internet, DeepL/MyMemory não respondem e a mensagem sai no original.
- **Cota do MyMemory acabou:** informe o e-mail de contato ou use o
  DeepL; a reserva assume sozinha.
- **DeepL recusou a chave:** gere outra chave no DeepL e cole de novo em
  **Gerenciar…** (não compartilhe a chave no chat).
- **Atualizar:** baixe a Release nova e extraia por cima mantendo
  `settings.json`.

## Remover

**Desinstalar Direct DLL** no console restaura os arquivos originais da
pasta do jogo. Depois apague a pasta do programa se quiser.
