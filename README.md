# WoWTranslateControl (pt-BR)

Tradutor de chat em tempo real para WoW 3.3.5, nos idiomas que o jogo
aceita: o chat do servidor aparece no seu idioma e o que você escreve sai
no idioma do servidor. Padrão: servidor em inglês (EUA), seu idioma
português (Brasil).

Sem IA: nada de modelo local nem OpenAI. Só dois serviços de tradução,
um de reserva do outro:

- **MyMemory** — gratuito, sem chave e sem cartão (5.000 caracteres/dia;
  50.000/dia com e-mail de contato). Já vem ativo.
- **DeepL** — API oficial com a sua chave (crie em deepl.com/pro-api).

## Idiomas suportados

Os 12 idiomas (locales) que o cliente WoW 3.3.5 aceita, mais turco:

| Idioma | Locale do jogo |
| --- | --- |
| Inglês (EUA) | enUS |
| Inglês (Reino Unido) | enGB |
| Alemão | deDE |
| Espanhol (Espanha) | esES |
| Espanhol (México) | esMX |
| Francês | frFR |
| Italiano | itIT |
| Coreano | koKR |
| Português (Brasil) | ptBR |
| Russo | ruRU |
| Chinês simplificado | zhCN |
| Chinês tradicional | zhTW |
| Turco | — (extra) |

### Como trocar o idioma

1. Abra o programa e, na tela principal, escolha **Idioma do servidor**
   (o idioma que o pessoal do servidor fala) e **Meu idioma** (o seu).
   Os dois não podem ser iguais.
2. No jogo, digite `/reload` para a troca valer.
3. Pronto: o chat que chega é traduzido para o seu idioma (com o prefixo
   do idioma, tipo `[PT]`) e o que você escreve sai no idioma do servidor.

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
