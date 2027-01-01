# Icone: handler de idiomas restaurado

O staging do icone partiu de um MainWindow.xaml.cs anterior ao seletor de
idiomas e apagou LoadLanguageCombos/CmbLanguage_SelectionChanged, quebrando
o build (run 45). Este arquivo restaura o MainWindow da versao idiomas
mantendo o icone de bandeja novo (assets/app.ico, reserva "A").
