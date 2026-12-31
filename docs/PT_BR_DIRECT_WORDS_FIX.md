# Palavras curtas (oi, bora) — tradução direta

"vamos" traduzia, mas "oi"/"bora" não: o modelo devolve a palavra única
igual e a checagem de qualidade rejeita a saída ainda em português,
enviando o original.

Correção: `Core/ShortPhraseTranslator.cs` traduz direto, sem modelo,
as palavras/frases curtas mais comuns de saída (oi→hi, bora→let's go,
valeu→thanks, obrigado→thank you, espera→wait, vem→come here,
ajuda→help, cura→heal me, quase morro→I almost died, bom dia→good
morning etc.), preservando pontuação e caixa (Oi! → Hi!, BORA →
LET'S GO). Só vale para a mensagem inteira; frase maior vai ao modelo.
Ligado no `ProxyServer` só para saída (PT2EN), antes de filtro/cache.

Teste: baixar artefato, extrair por cima mantendo `llama.cpp/` e
configurações (DLL não muda, não precisa reimplantar), falar "oi",
"bora", "valeu", "espera" no /s, /p e /w — sai em inglês na hora.
