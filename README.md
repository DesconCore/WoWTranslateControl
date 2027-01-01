# WoWTranslateControl (pt-BR)

Tradutor de chat em tempo real para WoW 3.3.5: o chat em inglês aparece em
português brasileiro e o que você escreve em português sai em inglês.

Sem IA: nada de modelo local nem OpenAI. Só dois serviços de tradução,
um de reserva do outro:

- **MyMemory** — gratuito, sem chave e sem cartão (5.000 caracteres/dia;
  50.000/dia com e-mail de contato). Já vem ativo.
- **DeepL** — API oficial com a sua chave (crie em deepl.com/pro-api).

## Tutorial

Passo a passo em [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

## Como funciona

- Console WPF com proxy local de filtro/cache/glossário na porta 8080.
- Na pasta do jogo vão `dinput8.dll` (proxy) e `WoWTranslateDirect.dll`
  (motor), que capturam e reescrevem o chat dentro do cliente.
- O texto do chat vai para o DeepL/MyMemory pela internet.

## Avisos

- É injeção/hook no cliente: teste no seu servidor, com cópia do cliente.
  Servidores de terceiros podem punir o uso.
- Projeto original sem licença; este fork é adaptação pessoal.
