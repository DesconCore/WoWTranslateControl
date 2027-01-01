# Tutorial de instalação — WoWTranslateControl (passo a passo)

Tradutor de chat do WoW 3.3.5: o chat do servidor (inglês) aparece no
seu idioma na sua tela, e o que você digita no seu idioma sai em
inglês para os outros. Sem IA e sem modelo local: usa **MyMemory**
(gratuito, sem chave), **DeepL** (com a sua chave) e
**LibreTranslate** (gratuito, roda no seu PC) — um é reserva do outro
se algum falhar.

**Você precisa de:** Windows, o cliente WoW 3.3.5 e internet (para
MyMemory/DeepL; o LibreTranslate traduz no próprio PC).

> **Aviso importante:** o programa injeta uma DLL no cliente do jogo.
> Teste no seu próprio servidor, com uma cópia do cliente, ou peça
> autorização da equipe do servidor. Servidores de terceiros podem
> punir o uso (inclusive banimento).

## Passo 1 — Baixar

1. Abra a página da
   [Release mais recente](https://github.com/DesconCore/WoWTranslateControl/releases/latest).
2. Em **Assets**, baixe o arquivo `WoWTranslateControl-vX.Y.Z.zip`
   (o download é público, não precisa logar no GitHub).

## Passo 2 — Extrair

1. Extraia o ZIP numa pasta própria, por exemplo
   `C:\WoWTranslateControl`.
2. **Não** extraia dentro da pasta do jogo.
3. Dentro da pasta ficam o `WoWTranslateControl.exe` e o
   `install-libretranslate.bat`, lado a lado.

## Passo 3 — Abrir o programa

1. **Feche o WoW completamente** (a DLL nova só carrega com o jogo
   fechado).
2. Dê dois cliques em `WoWTranslateControl.exe`.
3. Se o Windows SmartScreen perguntar, clique em **Mais informações →
   Executar assim mesmo** — só faça isso se o ZIP veio da página da
   Release acima.

## Passo 4 — Escolher os idiomas

1. Na tela principal, em **Idiomas**, escolha **Meu idioma** (o seu;
   o padrão é português (Brasil)).
2. **Idioma do servidor** é somente inglês (EUA) — é o idioma que os
   outros jogadores falam e para o qual suas mensagens são
   traduzidas.
3. O idioma da interface do programa pode ser português ou inglês,
   no seletor da mesma tela. Isso não muda o idioma da tradução.

## Passo 5 — Escolher o serviço de tradução

O **MyMemory** já vem ativo e gratuito, sem chave e sem cartão:
5.000 caracteres/dia. Para aumentar para 50.000/dia:

1. Clique em **Gerenciar serviços**.
2. Selecione o MyMemory e informe um e-mail de contato.
3. Feche salvando.

Opcionais (um vira reserva do outro se o principal falhar):

- **DeepL:** em **Gerenciar serviços → Adicionar DeepL…**, cole a
  **sua** chave da API oficial (crie em deepl.com/pro-api), clique em
  **Testar chave DeepL**, salve e selecione o DeepL. Nunca compartilhe
  a chave em chat ou foto — ela fica salva no `settings.json`.
- **LibreTranslate:** gratuito e sem limite de caracteres, rodando no
  seu PC. Veja o Passo 8.

## Passo 6 — Apontar para a pasta do jogo

1. No programa, em **Pasta do jogo e implantação**, selecione a pasta
   do seu WoW 3.3.5 (a pasta que contém o `Wow.exe`).
2. A DLL de tradução (`dinput8.dll` + `WoWTranslateDirect.dll`) é
   implantada automaticamente nessa pasta, com backup dos arquivos
   originais em `wtc_backup`.

## Passo 7 — Entrar no jogo e testar

1. Abra o WoW e entre no personagem.
2. Chat em inglês aparece traduzido no seu idioma, com o prefixo do
   idioma (ex.: `[PT]`). Isso vale só na sua tela.
3. O que você digita no seu idioma sai em inglês para os outros, com
   o prefixo `[EN]`.
4. Se trocar idioma ou canais com o jogo aberto, digite `/reload` no
   jogo para valer. Se o jogo já estava aberto quando você instalou,
   feche e abra de novo para a DLL nova carregar.
5. Algo estranho? Veja o painel **Está funcionando?** no programa
   (DLL, proxy e serviço) e clique em **Testar tradução agora**.

## Passo 8 — Opcional: LibreTranslate grátis e sem limite

1. Na pasta do programa, dê dois cliques em
   `install-libretranslate.bat`.
2. Na primeira vez ele instala sozinho o Python 3.12 (pelo Python
   Manager oficial) e o LibreTranslate — pode demorar alguns minutos
   e pedir permissão de administrador. Nas próximas vezes, ele só
   abre o servidor. As mensagens do instalador seguem o idioma do
   programa/Windows.
3. **Deixe a janela preta aberta enquanto joga.** Ela é o servidor de
   tradução (`http://localhost:5000`): fechar a janela (ou Ctrl+C)
   desliga o LibreTranslate; dar dois cliques no `.bat` de novo liga.
4. No programa, em **Gerenciar serviços**, adicione/teste o
   LibreTranslate e selecione ele como serviço ativo.

## Como atualizar

1. Feche o WoW e o programa.
2. Baixe o ZIP da Release nova e extraia **por cima** da pasta atual,
   mantendo o seu `settings.json` (configurações, chave do DeepL e
   e-mail do MyMemory ficam nele).
3. Abra o programa e depois o jogo. A pasta `llama.cpp` de versões
   muito antigas não é mais usada e pode ser apagada.

## Problemas comuns

- **Não traduz nada:** confira o painel **Está funcionando?** e o log
  do programa. Veja se o serviço certo está selecionado, se a pasta
  do jogo é a do `Wow.exe` e se você reabriu o jogo depois de
  instalar. Sem internet, MyMemory/DeepL não respondem e a mensagem
  sai no idioma original.
- **Cota do MyMemory acabou:** informe o e-mail de contato
  (50.000/dia), use o DeepL ou o LibreTranslate — a reserva assume
  sozinha quando o serviço principal falha.
- **DeepL recusou a chave:** gere outra chave no site do DeepL e cole
  de novo em **Gerenciar serviços**. Não cole a chave em chat.
- **LibreTranslate não responde:** a janela preta do
  `install-libretranslate.bat` precisa estar aberta; depois clique em
  **Testar LibreTranslate** em **Gerenciar serviços**.
- **Minha mensagem não aparece numa janela do chat:** isso costuma
  ser a configuração das janelas de chat daquele personagem (botão
  direito na aba da janela → Configurações, marque os canais que ela
  deve mostrar), não o tradutor.
- **Antivírus reclamou da DLL:** injeção de DLL pode gerar alerta.
  Só libere se o ZIP veio da página oficial da Release acima.

## Como remover

1. No programa, clique em **Desinstalar Direct DLL** — isso restaura
   os arquivos originais da pasta do jogo a partir do backup.
2. Feche a janela do LibreTranslate, se estiver aberta.
3. Apague a pasta do programa, se quiser. O Python instalado pelo
   `.bat` pode ficar no PC sem problema.
