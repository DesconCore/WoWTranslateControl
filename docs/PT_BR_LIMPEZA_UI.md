# Limpeza da interface (botão Fechar, sem última tradução, sem cabeçalho do par)

Base: `5e5eccf` (branch `3.0`). Três pedidos do Alan num pacote só:

1. **Botão Fechar/Close** — o botão principal da janela "Gerenciar
   serviços de tradução" (`ProviderWindow.xaml`) mostra somente
   **Fechar** em português e **Close** em inglês, conforme o idioma
   do programa. O comportamento não muda: o clique continua chamando
   `BtnOk_Click`, que salva as alterações e fecha a janela.
2. **Sem "Última tradução"** — removida a linha do painel
   "Está funcionando?" (`TxtHealthLast`), que nem atualizava.
   A linha "Versão" sobe para o lugar dela. O registro interno
   `_lastTranslationAt` fica, porque o veredito do painel usa ele
   ("Tudo ligado" → "Tudo funcionando"); o texto morto
   `_lastTranslationInfo`/`AgoText` foi removido junto.
3. **Sem cabeçalho do par** — removida a linha grande
   "English (US) → Portuguese (Brazil)" (`TxtLanguagePair`) do cartão
   Idiomas. A frase explicativa abaixo dela e os seletores ficam.

Entradas mortas do `Core/UiLocalizer.cs` (nomes dinâmicos e traduções
das linhas removidas) foram limpas junto, e o texto do teste de
tradução não cita mais a "última tradução".
