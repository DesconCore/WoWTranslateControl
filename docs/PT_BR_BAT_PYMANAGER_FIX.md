# Bat: achar o Python Manager apos o MSI

Base b11342f. O MSI instala em C:\Program Files\PyManager (nao Python), caminho que faltava. Agora procura PyManager, WindowsApps, App Paths no registro, relê PATH do registro, instala 3.12 com --yes, msiexec /passive com retry elevado e loop de tentativas.
