# DeepL no WoWTranslateControl

O DeepL entra como serviço de tradução pela **API oficial**
(developers.deepl.com), com a chave do próprio usuário. Não é o site
deepl.com: nada de scraping nem contorno de anti-bot. Sem chave de API,
o DeepL não traduz.

## Como usar

1. Crie uma conta/chave da API DeepL em deepl.com/pro-api
   (plano Free tem cota mensal gratuita; a chave dele termina em `:fx`).
2. No console, **Gerenciar serviços → Adicionar DeepL…**
3. Cole a chave, clique em **Testar chave DeepL** (traduz uma frase de
   teste e mostra o plano detectado) e em **Salvar alterações**.
4. Selecione o DeepL no serviço de tradução do console.

## Endpoint automático

| Chave | Plano | Endpoint |
|---|---|---|
| termina em `:fx` | Free | `api-free.deepl.com/v2/translate` |
| qualquer outra | Pro | `api.deepl.com/v2/translate` |

Autenticação: cabeçalho `Authorization: DeepL-Auth-Key <chave>`.
A chave fica salva em texto puro no `settings.json` deste PC, igual à
dos serviços compatíveis com OpenAI — não compartilhe esse arquivo.

## Direções e placeholders

- Entrada (chat dos outros): EN → PT-BR.
- Saída (o que você fala): PT → EN-US.
- Link de item protegido (`⟦Pn⟧`) e termo do glossário (`⟦Gn⟧`) viram
  tags XML `<wtcPn/>` com `tag_handling=xml`, que o DeepL preserva, e
  voltam ao formato original na resposta.

## Reserva (fallback)

Se o DeepL falhar — sem chave, chave inválida (403), cota esgotada
(456), limite de requisições (429) ou rede — o console tenta o
**llama local** em seguida e registra o motivo no log. Pra reserva
funcionar, deixe o llama-server ligado. Se os dois falharem, a
mensagem aparece no original, sem travar o chat.

## Arquivos

- `Core/Providers/DeepLProvider.cs` — provedor novo (API oficial).
- `Core/Providers/ProviderManager.cs` — rota `Type="deepl"` + fallback.
- `Models/ProviderEntry.cs` — rótulo/resumo do tipo DeepL.
- `ProviderWindow.xaml(.cs)` — botão Adicionar DeepL, campo da chave,
  plano detectado e teste da chave.
