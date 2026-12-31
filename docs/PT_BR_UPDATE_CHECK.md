# Verificação de atualização

Ao abrir, o console verifica em segundo plano a Release mais recente de
**DesconCore/WoWTranslateControl** e compara com a versão do programa
(título da janela e cartão "Atualizações e projeto").

- Nova versão: aviso com opção de abrir o download (ZIP da Release).
- Sem internet ou ainda sem Release publicada: silêncio na abertura.
- Botão "Verificar atualizações": verificação manual a qualquer hora;
  vira "Baixar nova versão" quando há atualização.

Versão: o Actions carimba a tag da Release (ex.: `v3.4.0`) no programa
e confere o exe antes de publicar. Compilando local no Visual Studio,
vale a tag mais nova do clone Git, nunca abaixo do fallback `3.3.1`
do csproj. Para a verificação avisar os usuários, publique uma Release
com tag `vX.Y.Z` pelo campo tag do Actions.
