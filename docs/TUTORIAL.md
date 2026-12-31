# Tutorial — WoWTranslateControl (pt-BR)

Tradutor de chat em tempo real para WoW 3.3.5 (build 12340): o chat que
chega em inglês aparece em português brasileiro, e o que você escreve em
português sai em inglês. A tradução roda no seu próprio PC (modelo local),
então o texto do chat não sai da sua máquina.

> ⚠️ **Aviso importante antes de começar**
> Este programa injeta DLLs no cliente do jogo e faz hook no chat. Em
> servidores de terceiros (Warmane, ChromieCraft e outros) isso pode ser
> tratado como programa de terceiros modificando o cliente e resultar em
> **ban da conta**, mesmo a intenção sendo só traduzir. O uso seguro é no
> **seu próprio servidor**, numa **cópia do cliente**, ou em servidor que
> autorize por escrito. A decisão e o risco são seus.

## O que você precisa

- Windows 10 ou mais novo
- Cliente WoW 3.3.5a (build 12340), 32 ou 64 bits
- Cerca de 2 GB livres em disco (programa + modelo de tradução ~1,1 GB)
- Uma placa de vídeo ajuda muito no FPS, mas não é obrigatória
- Conta no GitHub só para baixar o pacote de teste (artefato); a Release
  pública baixa sem login

## 1. Baixar o programa

Há dois jeitos:

**Release (recomendado quando existir)**
1. Entre no repositório `DesconCore/WoWTranslateControl` no GitHub.
2. Clique em **Releases** (lado direito da página) e baixe o arquivo
   `.zip` da versão mais recente. Não precisa estar logado.

**Pacote de teste (artefato do Actions)**
1. Entre no repositório e clique na aba **Actions**.
2. Clique em **Build WoWTranslateControl** e depois na execução mais
   recente com o símbolo verde ✅.
3. Role até **Artifacts** e baixe o arquivo `.zip`.
   Baixar artefato exige estar logado no GitHub (conta gratuita serve).

## 2. Extrair

1. Extraia o `.zip` numa pasta sua, por exemplo
   `C:\WoWTranslateControl\`. Evite pastas do sistema.
2. Dentro ficam o console (`WoWTranslateControl.exe` ou similar), a pasta
   `assets\direct-dll\` com as DLLs do jogo e os arquivos de configuração.
3. Ao atualizar para uma versão nova, extraia **por cima** da pasta atual
   mantendo as pastas/arquivos `llama.cpp\` (modelo já baixado),
   `settings.json`, `glossary.json` e `cache.json` — assim você não baixa
   o modelo de novo nem perde suas configurações.

## 3. Baixar o motor de tradução (llama.cpp + modelo)

Na primeira abertura o console ainda não tem o modelo. Faça assim:

1. Abra o console.
2. Clique em **Assistente de ambiente e download (llama / modelo)**.
3. O assistente detecta sua placa de vídeo e memória e recomenda a
   versão certa. Se o **llama.cpp** ainda não existir na pasta, baixe
   pelo botão dele.
4. Em **Modelo de tradução**, baixe o **Hy-MT2 1.8B** (~1,1 GB,
   recomendado, melhor qualidade). É o download mais demorado; espere
   terminar.
   - PC fraco ou FPS apertado: o **Qwen2.5 1.5B** é a alternativa leve
     (traduz um pouco pior, mas gera mais rápido).
5. Quando terminar, clique em **Usar este modelo** e feche o assistente.

## 4. Iniciar os serviços

1. Na tela principal, deixe o **Serviço de tradução** em
   **llama-server local (IA local)**.
2. Clique em **Salvar configuração**.
3. Clique em **Iniciar tudo (serviço + proxy)**.
4. Espere os dois indicadores no topo ficarem verdes:
   **llama-server em execução** e **Proxy de filtro em execução**.
5. Clique em **Testar serviço de tradução**. Se aparecer
   `✅ Teste do serviço OK`, está tudo pronto.

> O Google Tradutor grátis **não existe mais** nesta versão: ele bloqueava
> a tradução automática com página anti-robô ("Sorry..."). Use o modelo
> local, ou cadastre um serviço compatível com OpenAI em **Gerenciar…**
> se tiver uma chave.

## 5. Implantar a DLL no cliente

1. Faça uma **cópia da pasta do seu cliente** WoW 3.3.5 e use essa cópia
   para testar. Não misture com outro proxy `dinput8.dll`/`d3d9.dll` de
   outro mod na mesma pasta.
2. No console, use a opção de implantar/instalar a DLL (Direct DLL) e
   aponte para a pasta da cópia do cliente. O console copia
   `dinput8.dll` e `WoWTranslateDirect.dll` para lá, com backup do que
   já existia.
3. Se aparecer erro de **assets/DLL faltando**
   (`assets\direct-dll` sem `dinput8.dll`/`WoWTranslateDirect.dll`), o
   pacote baixado veio incompleto: baixe de novo a execução mais recente
   do Actions ou a Release mais nova.

## 6. Entrar no jogo e usar

1. Com os serviços rodando no console (não feche o console), abra o
   `Wow.exe` da cópia do cliente e entre no jogo.
2. Ao entrar no mundo, deve aparecer o banner do tradutor com o prefixo
   **`[PT]`**. Mensagem traduzida também vem com `[PT]` na frente.
3. **Chat recebido:** inglês vira português automaticamente nos canais
   ligados. Termos do jogo como `LFM`, `WTS`, `pst`, links de item e
   requisitos tipo `G110` são preservados.
4. **Chat enviado:** escreva em português, com ou sem acento
   (ex.: `preciso de ajuda`), e a mensagem sai em inglês.
   Comando de servidor começando com `.` passa sem traduzir.
5. **Canais:** no console, em **Filtro por canal**, marque o que quer
   traduzir (Local, Gritar, Sussurrar, Grupo, Guilda, Raide, Campo de
   Batalha, Outros personalizados = canais como World). Canal
   desmarcado mostra o texto original.
6. Mensagem já em português não é re-traduzida, e mensagem trivial
   (`gg`, `LFM ICC 25`, só link de item) aparece no original sem gastar
   o modelo.
7. Se o World floodar, sussurro/grupo/guilda/raide e a sua saída furam a
   fila; o excesso do World pode aparecer no original em vez de chegar
   atrasado. Isso é normal.

## 7. Modo leve e FPS

O padrão já vem leve: tradução na placa de vídeo quando há build CUDA,
4 threads, contexto 1024 e limite de 128 tokens. Se o FPS ainda cair:

- **Threads:** 4 → 2
- **Contexto:** 1024 → 512
- **Limite de tokens:** 128 → 96
- Depois de mudar, clique em **Salvar configuração** e reinicie o
  llama-server.
- Engasgo em cidade cheia ou raid (memória de vídeo apertada): baixe
  **Camadas GPU -ngl** para um valor parcial, tipo **16–24**. A tradução
  fica um pouco mais lenta, mas libera a placa pro jogo.
- Horário de pico: desmarcar **Outros personalizados** no filtro por
  canal pausa só a tradução do World; o resto continua.
- Modelo menor (Qwen2.5 1.5B) também alivia, com qualidade um pouco
  menor.

## 8. Problemas comuns

**"Nenhuma conexão pôde ser feita... (127.0.0.1:8081)"**
O llama-server está desligado ou o modelo não foi baixado. Abra o
assistente, baixe llama.cpp + modelo, clique em **Usar este modelo**,
depois **Iniciar tudo** e teste de novo. Confira se o campo
**Modelo llama** não está vazio.

**Teste do serviço falhou com página "Sorry..." do Google**
Versão antiga com Google Tradutor grátis, que bloqueava. Atualize para
esta versão pt-BR e use o modelo local.

**llama-server sai com erro / `invalid argument: --no-mmap`**
Versões antigas do pacote enviavam um parâmetro que o llama-server atual
rejeita. Atualize o pacote. Alívio imediato sem atualizar: no
`settings.json` ao lado do console, troque `"LlamaNoMmap": true` para
`false`, salve e reinicie o llama-server.

**DLL faltando / não implanta no cliente**
Pacote incompleto. Baixe a execução mais recente do Actions (ou a
Release) e extraia por cima mantendo `llama.cpp\` e suas configurações.
Confira se existe `assets\direct-dll\dinput8.dll` e
`WoWTranslateDirect.dll`.

**FPS cai muito a cada mensagem**
Veja a seção **Modo leve e FPS**. O erro clássico é tradução só no
processador: confira no log de subida do llama-server se aparece
`-ngl 99` (GPU ligada) e `-t 4`.

**Aviso de JSON vazio no log do llama-server**
`parse error ... attempting to parse an empty input` é só uma chamada de
verificação vazia registrada no log. Se o teste do serviço passa e o
chat traduz, pode ignorar.

**Tradução estranha em algum termo**
O glossário tem 250 termos de WoW em pt-BR e pode ser editado/importado
por CSV no console. Termo que sair errado pode ser corrigido lá.

## 9. Remover / desinstalar

1. Feche o jogo e pare os serviços no console.
2. Use a opção de desinstalar/remover a DLL no console, que restaura o
   backup da pasta do cliente. Manualmente, apagar `dinput8.dll` e
   `WoWTranslateDirect.dll` da pasta do cliente também remove o tradutor.
3. Apague a pasta do programa se quiser remover tudo, incluindo o modelo
   baixado em `llama.cpp\`.

## Resumo rápido

Baixar → extrair → assistente baixa llama + modelo → **Iniciar tudo** →
testar serviço → implantar DLL na cópia do cliente → entrar no jogo →
chat em português com `[PT]`, sua escrita em português saindo em inglês.
