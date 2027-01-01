# Servidor somente inglês (EUA)

Pedido do Alan (2027-01-01): na aba/seletor **Server language** deixar
somente **English (US)**.

- `LanguageCatalog.ServerOptions` tem uma única opção: en-US.
- O seletor **Meu idioma** continua com todas as 13 opções (12 locales
  do jogo + turco).
- Config antiga com outro idioma do servidor (ex.: turco) é migrada
  pra en-US em `NormalizeLanguages`; `ServerOrDefault` também sempre
  devolve en-US.
- Se o meu idioma salvo era en-US (igual ao servidor), volta pra
  pt-BR pra tradução continuar funcionando.
- Entrada em turco continua detectada e traduzida pro meu idioma
  (correção anterior); a saída vai em inglês.

Teste: abrir o programa, abrir o seletor Server language e confirmar
só English (US); abrir Meu idioma e confirmar as outras opções.
