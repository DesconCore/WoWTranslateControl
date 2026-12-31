# Botão DeepL visível em Gerenciar serviços

Problema (foto do Alan): o rótulo e os três botões ficavam numa única
linha horizontal mais larga que a janela. Só aparecia o botão
"Adicionar compatível com OpenA…" cortado; "Adicionar DeepL…" e
"Excluir selecionado" ficavam fora da janela.

Correção só de layout em `ProviderWindow.xaml` (base deepl), sem mudar
nome, handler ou função:

- Rótulo em linha própria, com quebra de linha.
- Botões em grade de 3 colunas iguais: **Adicionar DeepL…** primeiro e
  em destaque (`PrimaryBtn`), depois OpenAI e Excluir. Texto dos botões
  quebra linha em vez de cortar.
- Janela 680×640 com mínimo 560×560; lista ocupa o espaço restante.
- Formulário responsivo: Nome em largura total, Tipo em linha própria,
  chave/modelo em duas colunas flexíveis, rodapé com dica que quebra
  linha e "Salvar e fechar" sempre visível.

Teste após publicar/compilar: baixar artefato, extrair por cima
mantendo `llama.cpp/` e configurações, abrir Gerenciar serviços e
conferir os três botões inteiros; clicar em "Adicionar DeepL…", colar a
chave (não compartilhar a chave no chat), Testar chave, Salvar
alterações e Salvar e fechar.
