# Saída português → inglês

Se o par do seletor estiver invertido (servidor pt-BR, meu idioma inglês),
a tradução de envio ia na direção errada e o personagem falava português
no servidor inglês. Agora texto de saída que parece português, com inglês
em qualquer lado do par, traduz pt-BR → inglês mesmo assim, e o console
registra o par invertido no log. Palavra curta direta e controle de
qualidade passam a olhar a direção efetiva da mensagem.
