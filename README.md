# WoWTranslateControl (pt-BR)

Tradutor de chat em tempo real para WoW 3.3.5: o chat em inglês aparece em
português brasileiro e o que você escreve em português sai em inglês.

## Como funciona

- Console WPF sobe o serviço de tradução local (llama.cpp + modelo gguf);
  o texto do chat não sai do seu PC no modo local.
- Na pasta do jogo vão `dinput8.dll` (proxy) e `WoWTranslateDirect.dll`
  (motor), que capturam e reescrevem o chat dentro do cliente.
- Provedores: **llama local** (padrão) ou qualquer serviço
  **compatível com OpenAI** que você adicionar em "Gerenciar…".
  Google Tradutor grátis e o preset da Bilibili foram removidos nesta
  versão pt-BR (o Google bloqueava com página anti-robô).

## Avisos

- É injeção/hook no cliente: teste no seu servidor, com cópia do cliente.
  Servidores de terceiros podem punir o uso.
- Projeto original sem licença; este fork é adaptação pessoal.
