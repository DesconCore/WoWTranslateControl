using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace WoWTranslateControl.Core;

/// <summary>
/// Idioma do programa (interface): só Português e English.
/// Os textos originais do XAML estão em pt-BR; em inglês, troca ao vivo
/// sem reiniciar. Textos dinâmicos usam T() nos pontos principais.
/// </summary>
public static class UiLocalizer
{
    public const string Portuguese = "pt-BR";
    public const string English = "en-US";
    public static string Current { get; private set; } = Portuguese;
    public static bool IsEnglish => Current == English;

    public static string Normalize(string? code) =>
        string.Equals(code?.Trim(), English, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(code?.Trim(), "en", StringComparison.OrdinalIgnoreCase)
            ? English : Portuguese;

    public static string T(string pt) =>
        IsEnglish && En.TryGetValue(pt, out var en) ? en : pt;

    private static readonly ConditionalWeakTable<object, Dictionary<string, string>> Originals = new();
    private static readonly HashSet<string> DynamicNames = new()
    {
        "TxtLanguagePairDetail", "TxtOutgoingLabel",
        "TxtHealthVerdict", "TxtHealthDll", "TxtHealthProxy", "TxtHealthService",
        "TxtHealthVersion", "TxtHealthTestResult",
        "ProxyStateText", "ProxyPortText", "UptimeText", "RunLocalVersion",
        "TxtDirectDisplayHint", "TxtDllStatus", "TxtUpdateStatus", "TxtCacheState",
        "TxtEditingName", "TxtType", "TxtDeepLPlan", "TxtMyMemoryQuota",
        "TxtDeepLTest", "TxtMyMemoryTest", "TxtLibreTest", "StatusText",
    };

    public static void Apply(Window window, string? code)
    {
        Current = Normalize(code);
        window.Title = Current == English
            ? window.Title.Replace("Tradução Direct DLL", "Direct DLL Translation")
                          .Replace("Serviço de tradução:", "Translation service:")
                          .Replace("Gerenciar serviços de tradução", "Manage translation services")
            : window.Title.Replace("Direct DLL Translation", "Tradução Direct DLL")
                          .Replace("Translation service:", "Serviço de tradução:")
                          .Replace("Manage translation services", "Gerenciar serviços de tradução");
        Walk(window);
    }

    private static string Original(object obj, string prop, string current)
    {
        var map = Originals.GetOrCreateValue(obj);
        if (!map.TryGetValue(prop, out var orig)) map[prop] = orig = current;
        return orig;
    }

    private static void Walk(DependencyObject root)
    {
        // Snapshot the whole logical tree BEFORE changing any text.
        // Setting TextBlock.Text replaces its Inlines collection; doing that
        // while LogicalTreeHelper.GetChildren is enumerating it throws
        // "collection was modified" (RangeContentEnumerator.MoveNext).
        var nodes = new List<DependencyObject>();
        Collect(root, nodes);
        foreach (var node in nodes)
        {
            try { Localize(node); }
            catch (InvalidOperationException) { /* detached/changed node: skip it, never crash the UI */ }
        }
    }

    private static void Collect(DependencyObject node, List<DependencyObject> nodes)
    {
        nodes.Add(node);
        List<object> children;
        try { children = LogicalTreeHelper.GetChildren(node).Cast<object>().ToList(); }
        catch (InvalidOperationException) { return; }
        foreach (var child in children)
            if (child is DependencyObject dep) Collect(dep, nodes);
    }

    private static void Localize(DependencyObject node)
    {
        if (node is FrameworkElement fe && DynamicNames.Contains(fe.Name)) return;
        if (node is TextBlock tb && tb.Inlines.Count <= 1)
            tb.Text = T(Original(tb, "Text", tb.Text));
        if (node is Run run)
            run.Text = T(Original(run, "Text", run.Text));
        if (node is ContentControl cc && cc.Content is string s && cc is not ComboBoxItem)
            cc.Content = T(Original(cc, "Content", s));
        if (node is ComboBoxItem item && item.Content is string cs)
            item.Content = T(Original(item, "Content", cs));
        if (node is HeaderedContentControl hc && hc.Header is string h)
            hc.Header = T(Original(hc, "Header", h));
        if (node is FrameworkElement fe2 && fe2.ToolTip is string tip)
            fe2.ToolTip = T(Original(fe2, "ToolTip", tip));
        if (node is DataGrid grid)
            foreach (var col in grid.Columns.ToList())
                if (col.Header is string ch)
                    col.Header = T(Original(col, "Header", ch));
    }

    private static readonly Dictionary<string, string> En = new()
    {
        ["Idioma"] = "Language",
        ["Idioma do programa"] = "Program language",
        ["Idiomas"] = "Languages",
        ["Idioma do servidor"] = "Server language",
        ["Meu idioma"] = "My language",
        ["Trocar o par vale com /reload no jogo."] = "Changing the pair takes effect with /reload in game.",
        ["Inglês (EUA)"] = "English (US)", ["Inglês (Reino Unido)"] = "English (UK)",
        ["Alemão"] = "German", ["Espanhol (Espanha)"] = "Spanish (Spain)",
        ["Espanhol (México)"] = "Spanish (Mexico)", ["Francês"] = "French",
        ["Italiano"] = "Italian", ["Coreano"] = "Korean", ["Turco"] = "Turkish",
        ["Português (Brasil)"] = "Portuguese (Brazil)", ["Russo"] = "Russian",
        ["Chinês simplificado"] = "Chinese (Simplified)", ["Chinês tradicional"] = "Chinese (Traditional)",
        ["Proxy de filtro"] = "Filter proxy", [" parado"] = " stopped", ["parado"] = "stopped",
        [" em execução"] = " running",
        ["O endpoint de tradução continua http://127.0.0.1:8080/v1/chat/completions."] =
            "The translation endpoint remains http://127.0.0.1:8080/v1/chat/completions.",
        ["Tempo em execução "] = "Uptime ",
        ["Está funcionando?"] = "Is it working?", ["Verificando…"] = "Checking…",
        ["verificando…"] = "checking…", ["DLL no jogo"] = "DLL in game",
        ["Proxy (console)"] = "Proxy (console)", ["Serviço"] = "Service",
        ["Versão"] = "Version", ["Testar tradução agora"] = "Test translation now",
        ["Manda uma frase de teste pro serviço de tradução e mostra a resposta aqui"] =
            "Sends a test sentence to the translation service and shows the reply here",
        ["O teste confirma o serviço; DLL + proxy verdes confirmam o jogo."] =
            "The test confirms the service; green DLL + proxy confirm the game.",
        ["Controle de serviços"] = "Service control",
        ["Serviço de tradução:"] = "Translation service:",
        ["Gerenciar…"] = "Manage…", ["Adicionar/editar/excluir DeepL ou MyMemory"] = "Add/edit/delete DeepL or MyMemory",
        ["Iniciar proxy de filtro"] = "Start filter proxy", ["Parar proxy de filtro"] = "Stop filter proxy",
        ["Iniciar tudo (proxy)"] = "Start everything (proxy)",
        ["Iniciar o proxy ao abrir o programa"] = "Start the proxy when the program opens",
        ["Minimizar/fechar para a bandeja (clique duplo restaura)"] = "Minimize/close to tray (double-click restores)",
        ["Log em arquivo proxy_traffic.log (controlado pelo parâmetro -Debug)"] = "File log proxy_traffic.log (controlled by the -Debug parameter)",
        ["Log da DLL WoWTranslateDirect.log (controlado pelo parâmetro -Debug)"] = "DLL log WoWTranslateDirect.log (controlled by the -Debug parameter)",
        ["Ativado pelo parâmetro -Debug; não dá para marcar aqui"] = "Enabled by the -Debug parameter; cannot be toggled here",
        ["Filtro por canal (C0-C8)"] = "Channel filter (C0-C8)",
        ["Canais desmarcados mostram o texto original, sem passar pelo serviço. A tag do canal vem do Lua com o prefixo \\1canal\\1 (confira a origem de cada mensagem na coluna “Canal” do tráfego em tempo real)."] =
            "Unchecked channels show the original text without using the service. The channel tag comes from Lua with the \\1channel\\1 prefix (check each message's origin in the “Channel” column of the live traffic).",
        ["Ativar filtro por canal"] = "Enable channel filter",
        ["Local"] = "Say", ["Gritar"] = "Yell", ["Sussurro"] = "Whisper", ["Grupo"] = "Party",
        ["Guilda"] = "Guild", ["Raide"] = "Raid", ["Campo de batalha"] = "Battleground",
        ["Outros personalizados"] = "Other custom", ["Sem tag"] = "Untagged",
        ["Números do canal geral (inclui mundo) — marcado = traduzir esse número:"] =
            "General channel numbers (includes world) — checked = translate that number:",
        ["Marque os números de canal personalizado que são “geral” no seu servidor; cada servidor define os números de um jeito"] =
            "Check the custom channel numbers that are “general” on your server; each server defines them differently",
        ["Cor da tradução do geral…"] = "General translation color…",
        ["Cor da tradução dos canais numerados (geral/mundo etc.); sem definir, a cor é automática por número"] =
            "Translation color for numbered channels (general/world etc.); if unset, color is automatic per number",
        ["Cor original"] = "Original color", ["Cor por número"] = "Color per number",
        ["Mostrar na cor original do canal (amarelo clássico)"] = "Show in the channel's original color (classic yellow)",
        ["As mudanças valem na hora."] = "Changes take effect immediately.",
        ["Ativar cache de respostas (absorve pedidos repetidos)"] = "Enable response cache (absorbs repeated requests)",
        ["Limpar cache"] = "Clear cache", ["Gerenciar glossário"] = "Manage glossary",
        ["Zerar contadores"] = "Reset counters",
        ["Opções de tradução Direct DLL (implantação automática)"] = "Direct DLL translation options (automatic deployment)",
        ["Os ajustes abaixo mudam a exibição e o envio; valem após /reload no jogo ou reiniciar o cliente."] =
            "The settings below change display and sending; they take effect after /reload in game or restarting the client.",
        ["O par de idiomas fica no cartão Idiomas, no topo do painel."] = "The language pair is in the Languages card at the top of the panel.",
        ["Exibição da tradução (Track B):"] = "Translation display (Track B):",
        ["Tradução substitui o original"] = "Translation replaces the original",
        ["Original + tradução (com prefixo)"] = "Original + translation (with prefix)",
        ["Prefixo"] = "Prefix",
        ["Desligado"] = "Off",
        ["Enviar só traduzido (se falhar, envia o original)"] = "Send translated only (if it fails, send the original)",
        ["Enviar original + traduzido"] = "Send original + translated",
        ["Canais de envio (marcado = traduzir o que você falar nesse canal):"] =
            "Sending channels (checked = translate what you say in that channel):",
        ["Dizer"] = "Say", ["Oficiais"] = "Officers", ["Aviso de raide"] = "Raid warning", ["Mundo"] = "World",
        ["Prefixos sem tradução no envio (um por linha; mensagem que começa com ele vai como está; . e 。 já valem sempre):"] =
            "Prefixes sent untranslated (one per line; a message starting with one goes as-is; . and 。 always apply):",
        ["O modo de exibição vai no WoWTranslateDirect.json da pasta do jogo, atualiza sozinho ao mudar e vale ao relogar."] =
            "The display mode goes in WoWTranslateDirect.json in the game folder, updates automatically when changed and applies on relog.",
        ["Pasta do jogo e implantação"] = "Game folder and deployment",
        ["Informe a pasta do jogo para implantar a DLL de tradução automaticamente (não confere Wow.exe / Data; funciona com cliente de servidor privado renomeado). Na primeira vez, faz backup das DLLs atuais em wtc_backup; depois sobrescreve."] =
            "Enter the game folder to deploy the translation DLL automatically (does not check Wow.exe / Data; works with a renamed private-server client). The first time it backs up current DLLs in wtc_backup; afterwards it overwrites.",
        ["Pasta do jogo"] = "Game folder", ["Procurar…"] = "Browse…",
        ["Aguardando verificação…"] = "Waiting for check…",
        ["Status da Direct DLL"] = "Direct DLL status", ["Detectando…"] = "Detecting…",
        ["Atualizar status"] = "Refresh status", ["Reimplantar Direct DLL"] = "Redeploy Direct DLL",
        ["Desinstalar Direct DLL"] = "Uninstall Direct DLL",
        ["Configuração"] = "Settings", ["Porta de escuta"] = "Listen port",
        ["DeepL e MyMemory traduzem; um é reserva do outro. Sem modelo local."] =
            "DeepL and MyMemory translate; each is the other's fallback. No local model.",
        ["Salvar configuração"] = "Save settings",
        ["Testar serviço de tradução atual"] = "Test current translation service",
        ["Atualizações e projeto"] = "Updates and project", ["Versão atual "] = "Current version ",
        ["Ainda não verificou atualizações."] = "Updates not checked yet.",
        ["Verificar atualizações"] = "Check for updates",
        ["⭐ Dar Star no GitHub"] = "⭐ Star on GitHub",
        ["Abrir a página do projeto e dar um Star de apoio"] = "Open the project page and give a supporting Star",
        ["Vale a versão mais recente das Releases do GitHub"] = "Uses the latest version from GitHub Releases",
        ["Tráfego em tempo real"] = "Live traffic", ["Filtro:"] = "Filter:", ["Todos"] = "All",
        ["Só chat de canal"] = "Channel chat only",
        ["Mostra só mensagens com tag de canal (dizer/guilda/grupo…); esconde log de combate, saque, mortes e outros avisos do sistema"] =
            "Shows only channel-tagged messages (say/guild/party…); hides combat log, loot, deaths and other system notices",
        ["Rolagem automática"] = "Auto-scroll", ["Limpar lista"] = "Clear list",
        ["Hora"] = "Time", ["Canal"] = "Channel", ["Tipo"] = "Type", ["Mensagem"] = "Message",
        ["Original:"] = "Original:", ["Tradução:"] = "Translation:", ["Erro"] = "Error",
        ["Tempo ms"] = "Time ms", ["Filtrado"] = "Filtered",
        ["Estatísticas"] = "Statistics", ["Estatísticas de tráfego"] = "Traffic statistics",
        ["Pedidos"] = "Requests", ["Total "] = "Total ", ["Cache "] = "Cache ",
        ["Serviço "] = "Service ", ["Filtrados "] = "Filtered ", ["Erros "] = "Errors ",
        ["Redução de carga do serviço"] = "Service load reduction", ["Redução de carga —"] = "Load reduction —",
        ["Parcela dos pedidos que não foram ao serviço. Linha de base do log: 609 de 680 pedidos (88,6%) eram ruído do sistema."] =
            "Share of requests that did not go to the service. Log baseline: 609 of 680 requests (88.6%) were system noise.",
        ["Estado do cache"] = "Cache state", ["Itens no cache: 0"] = "Items in cache: 0",
        ["Log de eventos"] = "Event log", ["Limpar"] = "Clear",
        // ProviderWindow
        ["Gerenciar serviços de tradução"] = "Manage translation services",
        ["Adicione aqui seu serviço de tradução (DeepL ou MyMemory gratuito):"] =
            "Add your translation service here (DeepL or free MyMemory):",
        ["Adicionar MyMemory gratuito…"] = "Add free MyMemory…",
        ["Adicionar DeepL…"] = "Add DeepL…", ["Excluir selecionado"] = "Delete selected",
        ["Editando:"] = "Editing:", ["(nenhum selecionado)"] = "(none selected)",
        ["Selecionar na lista carrega o item; depois de mudar, clique em “Salvar alterações” para gravar. Ao trocar o tipo, confira os campos abaixo antes de salvar."] =
            "Selecting in the list loads the item; after changing it, click “Save changes” to store it. When switching type, check the fields below before saving.",
        ["Nome:"] = "Name:", ["Tipo:"] = "Type:",
        ["MyMemory (gratuito, sem chave)"] = "MyMemory (free, no key)",
        ["MyMemory é gratuito e não precisa de chave nem cartão. Sem e-mail: 5.000 caracteres por dia. Com um e-mail de contato válido: 50.000 caracteres por dia. Se a cota acabar, o DeepL assume como reserva."] =
            "MyMemory is free and needs no key or card. Without email: 5,000 characters per day. With a valid contact email: 50,000 characters per day. If the quota runs out, DeepL takes over as fallback.",
        ["E-mail de contato (opcional, para a cota maior):"] = "Contact email (optional, for the larger quota):",
        ["Testar MyMemory"] = "Test MyMemory",
        ["Chave de API do DeepL (salva em texto puro neste PC):"] = "DeepL API key (saved in plain text on this PC):",
        ["DeepL pela API oficial, com a sua chave (crie em deepl.com/pro-api). Chave terminando em :fx é do plano Free e usa api-free.deepl.com; as outras usam api.deepl.com (Pro). Sem chave, o DeepL não traduz e o MyMemory assume como reserva."] =
            "DeepL via the official API, with your key (create one at deepl.com/pro-api). A key ending in :fx is the Free plan and uses api-free.deepl.com; others use api.deepl.com (Pro). Without a key, DeepL does not translate and MyMemory takes over as fallback.",
        ["Testar chave DeepL"] = "Test DeepL key",
        ["Adicione aqui seu serviço de tradução (DeepL, MyMemory gratuito ou LibreTranslate local):"] =
            "Add your translation service here (DeepL, free MyMemory or local LibreTranslate):",
        ["Adicionar LibreTranslate local…"] = "Add local LibreTranslate…",
        ["LibreTranslate (local, gratuito)"] = "LibreTranslate (local, free)",
        ["LibreTranslate roda no seu próprio PC: gratuito e sem limite de caracteres. Para usar, abra o arquivo start-libretranslate.bat (na mesma pasta do programa) com dois cliques e deixe a janela preta aberta enquanto joga (padrão http://localhost:5000). Se ele estiver fechado, o DeepL/MyMemory assume como reserva."] =
            "LibreTranslate runs on your own PC: free with no character limit. To use it, double-click start-libretranslate.bat (in the same folder as the program) and keep the black window open while playing (default http://localhost:5000). If it is closed, DeepL/MyMemory takes over as fallback.",
        ["URL do servidor local:"] = "Local server URL:",
        ["Chave de API (opcional, só se o seu servidor exigir):"] =
            "API key (optional, only if your server requires one):",
        ["Testar LibreTranslate"] = "Test LibreTranslate",
        ["Baixar / instalar o LibreTranslate…"] = "Download / install LibreTranslate…",
        ["Salvar alterações"] = "Save changes", ["Fechar"] = "Close",
        // GlossaryWindow
        ["Original (EN)"] = "Original (EN)", ["Tradução (pt-BR)"] = "Translation (pt-BR)",
        ["Categoria"] = "Category", ["Regra"] = "Rule",
        ["Adicionar"] = "Add", ["Atualizar selecionado"] = "Update selected",
        ["Importar CSV"] = "Import CSV", ["Exportar CSV"] = "Export CSV",
        ["Fala normal (/s)"] = "Normal speech (/s)",
        ["Antes de enviar ao modelo, os termos viram placeholders (⟦Gn⟧); na volta, são restaurados para o termo em pt-BR.&#x0a;Qualquer alteração invalida o cache relacionado automaticamente; o cache do addon no jogo precisa de /wt clearcache manual."] =
            "Before sending to the service, terms become placeholders (⟦Gn⟧); on return they are restored to the pt-BR term. Any change invalidates the related cache automatically; the in-game addon cache needs a manual /wt clearcache.",
    };
}
