# Sem IA: só DeepL + MyMemory

Removidos o modelo local (llama-server/gguf), o provedor compatível com
OpenAI, o assistente de download de modelo, a detecção de hardware, os
prompts e os parâmetros de inferência. DeepL e MyMemory são reserva um
do outro; sem nenhum serviço cadastrado, o MyMemory gratuito entra
ativo. Configurações antigas são limpas na abertura (chave do DeepL e
e-mail do MyMemory preservados). A pasta `llama.cpp` antiga pode ser
apagada pelo usuário para liberar espaço.

## Arquivos para excluir do repositório

- Core/LlamaServerManager.cs
- Core/Providers/LlamaCppUpstreamProvider.cs
- Core/Providers/OpenAiCompatProvider.cs
- Core/TranslationOutputCleaner.cs
- Core/Hardware/Downloader.cs
- Core/Hardware/HardwareDetector.cs
- Core/Hardware/ModelAdvisor.cs
- SetupWizardWindow.xaml
- SetupWizardWindow.xaml.cs
- tests/WoWTranslateControl.Tests/ModelAdvisorTests.cs
- tools/WoWTranslateControlSmoke/Program.cs
- tools/WoWTranslateControlSmoke/WoWTranslateControlSmoke.csproj
- tools/WoWTranslateControlSmoke/shots/01_main.png
- tools/WoWTranslateControlSmoke/shots/01_main_dllcard.png
- tools/WoWTranslateControlSmoke/shots/02_glossary.png
- tools/WoWTranslateControlSmoke/shots/03_wizard.png
- tools/WoWTranslateControlSmoke/shots/04_dropdown.png
- assets/glossary-ptbr.csv
- docs/ARCHITECTURE_V2.md
- docs/PT_BR_*.md históricos (todos, exceto este PT_BR_SEM_IA.md)

## Mantidos de propósito

DLL Direct (335 + x64), proxy/fila/cache/glossário/filtro de canais,
frases curtas diretas, painel de status, bandeja, atualizações e o
formato local chat/completions que a DLL espera do proxy.

## Build antes das exclusões

O `WoWTranslateControl.csproj` exclui explicitamente os 47 arquivos mortos (`Compile`/`Page`/`ApplicationDefinition`/`None`/`Content`/`EmbeddedResource Remove`), então o build passa mesmo com eles ainda no repositório. Depois que as exclusões forem aplicadas, as linhas `Remove` podem sair.
