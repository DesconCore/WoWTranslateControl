# Correção: prefixo "Aqui está a tradução" vazando/repetindo

Causa: o modelo local pequeno às vezes responde com prefixo de assistente
e pode entrar em loop repetindo só o prefixo. Não havia limpeza da saída
antes de exibir no jogo e gravar no cache (o cache repetia o erro).

Correção em 3 camadas:
1. Prompts (entrada e saída) proíbem explicitamente qualquer prefixo e
   pedem uma única linha. Settings com o prompt padrão anterior migram.
2. `Core/TranslationOutputCleaner.cs`: remove prefixos PT/EN conhecidos,
   colapsa linhas repetidas do loop e rejeita saída só com prefixo
   (mostra o original, sem gravar no cache). Aplicado também na leitura
   do cache, então cache antigo envenenado se limpa sozinho.
3. llama-server recebe `repeat_penalty` 1.18, que quebra o loop de
   repetição na origem.

Teste: mensagem que antes gerava "Aqui está a tradução." repetido deve
chegar traduzida uma vez, sem prefixo; repetir a mesma mensagem (cache)
também vem limpa.
