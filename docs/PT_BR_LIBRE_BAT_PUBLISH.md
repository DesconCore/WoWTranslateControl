# install-libretranslate.bat no zip publicado

Base: 5217a38 (Add LibreTranslate installer), branch 3.0.

## Verificação

- O workflow zipa só a pasta `publish\` (`Compress-Archive -Path "publish\*"`).
- Os assets atuais do csproj (app.ico, glossary-ptbr.json, direct-dll) usam
  `None` + `CopyToOutputDirectory` apenas; o próprio workflow comenta que
  `dotnet publish` NÃO copia esses itens None pro publish (por isso copia as
  pastas direct-dll na mão).
- O .bat estava num `Content` em `Directory.Build.props` com
  `CopyToPublishDirectory=Always`. Isso tende a funcionar no projeto
  principal, mas o props vale pra todos os projetos da raiz (tests/ e
  tools/ também receberiam o .bat) e mistura com o glob padrão None do SDK.

## Correção

- Item explícito em `WoWTranslateControl.csproj`, junto dos outros assets:
  `None Include="install-libretranslate.bat"` com
  `CopyToOutputDirectory=PreserveNewest`,
  `CopyToPublishDirectory=Always` e `Link`.
- `Directory.Build.props` esvaziado (só comentário explicando a mudança),
  pra não duplicar o item nem vazar pros outros projetos. O arquivo fica no
  repo porque o publish por arquivos não apaga; vazio ele não faz nada.

## Prova

Publicar em DesconCore/WoWTranslateControl branch 3.0, rodar o workflow
(tag vazia) e conferir `install-libretranslate.bat` na raiz do zip do
artefato, ao lado do WoWTranslateControl.exe. Sem compilar neste ambiente
(sem .NET/Windows aqui).
