using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace WoWTranslateControl.Core;

/// <summary>
/// Idioma do programa (interface): Português, English e Türkçe.
/// Os textos originais do XAML estão em pt-BR; em inglês, troca ao vivo
/// sem reiniciar. Textos dinâmicos usam T() nos pontos principais.
/// </summary>
public static class UiLocalizer
{
    public const string Portuguese = "pt-BR";
    public const string English = "en-US";
    public const string Turkish = "tr-TR";
    public static string Current { get; private set; } = Portuguese;
    public static bool IsEnglish => Current == English;
    public static bool IsTurkish => Current == Turkish;

    public static string Normalize(string? code) =>
        string.Equals(code?.Trim(), English, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(code?.Trim(), "en", StringComparison.OrdinalIgnoreCase)
            ? English
            : string.Equals(code?.Trim(), Turkish, StringComparison.OrdinalIgnoreCase) ||
              string.Equals(code?.Trim(), "tr", StringComparison.OrdinalIgnoreCase)
                ? Turkish : Portuguese;

    public static string T(string pt) =>
        IsEnglish && En.TryGetValue(pt, out var en) ? en
        : IsTurkish && Tr.TryGetValue(pt, out var tr) ? tr : pt;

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
        // Normalize title to pt-BR first, then apply the chosen language.
        window.Title = window.Title
            .Replace("Direct DLL Translation", "Tradução Direct DLL")
            .Replace("Direct DLL Çevirisi", "Tradução Direct DLL")
            .Replace("Translation service:", "Serviço de tradução:")
            .Replace("Çeviri hizmeti:", "Serviço de tradução:")
            .Replace("Manage translation services", "Gerenciar serviços de tradução")
            .Replace("Çeviri hizmetlerini yönet", "Gerenciar serviços de tradução");
        if (Current == English)
            window.Title = window.Title.Replace("Tradução Direct DLL", "Direct DLL Translation")
                .Replace("Serviço de tradução:", "Translation service:")
                .Replace("Gerenciar serviços de tradução", "Manage translation services");
        else if (Current == Turkish)
            window.Title = window.Title.Replace("Tradução Direct DLL", "Direct DLL Çevirisi")
                .Replace("Serviço de tradução:", "Çeviri hizmeti:")
                .Replace("Gerenciar serviços de tradução", "Çeviri hizmetlerini yönet");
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
            ["implantada na pasta do jogo ✔"] = "installed in the game folder ✔",
        ["online na porta "] = "online on port ",
        ["parado — clique em “Iniciar tudo”"] = "stopped — click “Start everything”",
        [" ✔ (reserva automática)"] = " ✔ (automatic fallback)",
        ["nenhum serviço — abra Gerenciar…"] = "no service — open Manage…",
        ["DLL não implantada"] = "DLL not installed", ["proxy parado"] = "proxy stopped",
        ["sem serviço de tradução"] = "no translation service",
        ["🟢 Tudo ligado — fale algo no jogo para confirmar"] = "🟢 Everything on — say something in game to confirm",
        ["🟢 Tudo funcionando"] = "🟢 Everything working", ["🟠 Falta: "] = "🟠 Missing: ",
        ["Tradução de envio"] = "Outgoing translation",
    };

    private static readonly Dictionary<string, string> Tr = new()
    {
        ["Idioma"] = "Dil",
        ["Idioma do programa"] = "Program dili",
        ["Idiomas"] = "Diller",
        ["Idioma do servidor"] = "Sunucu dili",
        ["Meu idioma"] = "Benim dilim",
        ["Trocar o par vale com /reload no jogo."] = "Çifti değiştirmek oyunda /reload ile geçerli olur.",
        ["Inglês (EUA)"] = "İngilizce (ABD)",
        ["Inglês (Reino Unido)"] = "İngilizce (Birleşik Krallık)",
        ["Alemão"] = "Almanca",
        ["Espanhol (Espanha)"] = "İspanyolca (İspanya)",
        ["Espanhol (México)"] = "İspanyolca (Meksika)",
        ["Francês"] = "Fransızca",
        ["Italiano"] = "İtalyanca",
        ["Coreano"] = "Korece",
        ["Turco"] = "Türkçe",
        ["Português (Brasil)"] = "Portekizce (Brezilya)",
        ["Russo"] = "Rusça",
        ["Chinês simplificado"] = "Çince (Basitleştirilmiş)",
        ["Chinês tradicional"] = "Çince (Geleneksel)",
        ["Proxy de filtro"] = "Filtre proxy'si",
        [" parado"] = " durdu",
        ["parado"] = "durdu",
        [" em execução"] = " çalışıyor",
        ["O endpoint de tradução continua http://127.0.0.1:8080/v1/chat/completions."] = "Çeviri uç noktası http://127.0.0.1:8080/v1/chat/completions olarak kalır.",
        ["Tempo em execução "] = "Çalışma süresi ",
        ["Está funcionando?"] = "Çalışıyor mu?",
        ["Verificando…"] = "Kontrol ediliyor…",
        ["verificando…"] = "kontrol ediliyor…",
        ["DLL no jogo"] = "Oyundaki DLL",
        ["Proxy (console)"] = "Proxy (konsol)",
        ["Serviço"] = "Hizmet",
        ["Versão"] = "Sürüm",
        ["Testar tradução agora"] = "Çeviriyi şimdi test et",
        ["Manda uma frase de teste pro serviço de tradução e mostra a resposta aqui"] = "Çeviri hizmetine bir test cümlesi gönderir ve yanıtı burada gösterir",
        ["O teste confirma o serviço; DLL + proxy verdes confirmam o jogo."] = "Test hizmeti doğrular; yeşil DLL + proxy oyunu doğrular.",
        ["Controle de serviços"] = "Hizmet kontrolü",
        ["Serviço de tradução:"] = "Çeviri hizmeti:",
        ["Gerenciar…"] = "Yönet…",
        ["Adicionar/editar/excluir DeepL ou MyMemory"] = "DeepL veya MyMemory ekle/düzenle/sil",
        ["Iniciar proxy de filtro"] = "Filtre proxy'sini başlat",
        ["Parar proxy de filtro"] = "Filtre proxy'sini durdur",
        ["Iniciar tudo (proxy)"] = "Her şeyi başlat (proxy)",
        ["Iniciar o proxy ao abrir o programa"] = "Program açıldığında proxy'yi başlat",
        ["Minimizar/fechar para a bandeja (clique duplo restaura)"] = "Tepsiye küçült/kapat (çift tıklama geri getirir)",
        ["Log em arquivo proxy_traffic.log (controlado pelo parâmetro -Debug)"] = "Dosya günlüğü proxy_traffic.log (-Debug parametresiyle kontrol edilir)",
        ["Log da DLL WoWTranslateDirect.log (controlado pelo parâmetro -Debug)"] = "DLL günlüğü WoWTranslateDirect.log (-Debug parametresiyle kontrol edilir)",
        ["Ativado pelo parâmetro -Debug; não dá para marcar aqui"] = "-Debug parametresiyle etkin; buradan işaretlenemez",
        ["Filtro por canal (C0-C8)"] = "Kanal filtresi (C0-C8)",
        ["Canais desmarcados mostram o texto original, sem passar pelo serviço. A tag do canal vem do Lua com o prefixo \\1canal\\1 (confira a origem de cada mensagem na coluna “Canal” do tráfego em tempo real)."] = "İşaretsiz kanallar hizmeti kullanmadan özgün metni gösterir. Kanal etiketi Lua'dan \\\\1kanal\\\\1 önekiyle gelir (her mesajın kaynağını canlı trafikteki “Kanal” sütunundan kontrol edin).",
        ["Ativar filtro por canal"] = "Kanal filtresini etkinleştir",
        ["Local"] = "Söyle",
        ["Gritar"] = "Bağır",
        ["Sussurro"] = "Fısıltı",
        ["Grupo"] = "Grup",
        ["Guilda"] = "Lonca",
        ["Raide"] = "Baskın",
        ["Campo de batalha"] = "Savaş alanı",
        ["Outros personalizados"] = "Diğer özel",
        ["Sem tag"] = "Etiketsiz",
        ["Números do canal geral (inclui mundo) — marcado = traduzir esse número:"] = "Genel kanal numaraları (dünya dahil) — işaretli = bu numarayı çevir:",
        ["Marque os números de canal personalizado que são “geral” no seu servidor; cada servidor define os números de um jeito"] = "Sunucunuzda “genel” olan özel kanal numaralarını işaretleyin; her sunucu numaraları farklı tanımlar",
        ["Cor da tradução do geral…"] = "Genel çeviri rengi…",
        ["Cor da tradução dos canais numerados (geral/mundo etc.); sem definir, a cor é automática por número"] = "Numaralı kanalların çeviri rengi (genel/dünya vb.); ayarlanmazsa renk numaraya göre otomatiktir",
        ["Cor original"] = "Özgün renk",
        ["Cor por número"] = "Numaraya göre renk",
        ["Mostrar na cor original do canal (amarelo clássico)"] = "Kanalın özgün renginde göster (klasik sarı)",
        ["As mudanças valem na hora."] = "Değişiklikler hemen geçerli olur.",
        ["Ativar cache de respostas (absorve pedidos repetidos)"] = "Yanıt önbelleğini etkinleştir (tekrarlanan istekleri emer)",
        ["Limpar cache"] = "Önbelleği temizle",
        ["Gerenciar glossário"] = "Sözlüğü yönet",
        ["Zerar contadores"] = "Sayaçları sıfırla",
        ["Opções de tradução Direct DLL (implantação automática)"] = "Direct DLL çeviri seçenekleri (otomatik kurulum)",
        ["Os ajustes abaixo mudam a exibição e o envio; valem após /reload no jogo ou reiniciar o cliente."] = "Aşağıdaki ayarlar görüntüleme ve göndermeyi değiştirir; oyunda /reload sonrası veya istemci yeniden başlatıldığında geçerli olur.",
        ["O par de idiomas fica no cartão Idiomas, no topo do painel."] = "Dil çifti panelin üstündeki Diller kartındadır.",
        ["Exibição da tradução (Track B):"] = "Çeviri görüntüleme (Track B):",
        ["Tradução substitui o original"] = "Çeviri özgünün yerini alır",
        ["Original + tradução (com prefixo)"] = "Özgün + çeviri (önekli)",
        ["Prefixo"] = "Önek",
        ["Desligado"] = "Kapalı",
        ["Enviar só traduzido (se falhar, envia o original)"] = "Yalnızca çevrilmiş gönder (başarısız olursa özgünü gönder)",
        ["Enviar original + traduzido"] = "Özgün + çevrilmiş gönder",
        ["Canais de envio (marcado = traduzir o que você falar nesse canal):"] = "Gönderme kanalları (işaretli = bu kanalda söylediklerinizi çevir):",
        ["Dizer"] = "Söyle",
        ["Oficiais"] = "Subaylar",
        ["Aviso de raide"] = "Baskın uyarısı",
        ["Mundo"] = "Dünya",
        ["Prefixos sem tradução no envio (um por linha; mensagem que começa com ele vai como está; . e 。 já valem sempre):"] = "Göndermede çevrilmeyen önekler (satır başına bir tane; onunla başlayan mesaj olduğu gibi gider; . ve 。 her zaman geçerlidir):",
        ["O modo de exibição vai no WoWTranslateDirect.json da pasta do jogo, atualiza sozinho ao mudar e vale ao relogar."] = "Görüntüleme modu oyun klasöründeki WoWTranslateDirect.json dosyasına gider, değiştiğinde otomatik güncellenir ve yeniden girişte geçerli olur.",
        ["Pasta do jogo e implantação"] = "Oyun klasörü ve kurulum",
        ["Informe a pasta do jogo para implantar a DLL de tradução automaticamente (não confere Wow.exe / Data; funciona com cliente de servidor privado renomeado). Na primeira vez, faz backup das DLLs atuais em wtc_backup; depois sobrescreve."] = "Çeviri DLL'sini otomatik kurmak için oyun klasörünü girin (Wow.exe / Data kontrol etmez; adı değiştirilmiş özel sunucu istemcisiyle çalışır). İlk seferde geçerli DLL'leri wtc_backup içinde yedekler; sonra üzerine yazar.",
        ["Pasta do jogo"] = "Oyun klasörü",
        ["Procurar…"] = "Gözat…",
        ["Aguardando verificação…"] = "Kontrol bekleniyor…",
        ["Status da Direct DLL"] = "Direct DLL durumu",
        ["Detectando…"] = "Algılanıyor…",
        ["Atualizar status"] = "Durumu yenile",
        ["Reimplantar Direct DLL"] = "Direct DLL'yi yeniden kur",
        ["Desinstalar Direct DLL"] = "Direct DLL'yi kaldır",
        ["Configuração"] = "Ayarlar",
        ["Porta de escuta"] = "Dinleme bağlantı noktası",
        ["DeepL e MyMemory traduzem; um é reserva do outro. Sem modelo local."] = "DeepL ve MyMemory çevirir; her biri diğerinin yedeğidir. Yerel model yok.",
        ["Salvar configuração"] = "Ayarları kaydet",
        ["Testar serviço de tradução atual"] = "Geçerli çeviri hizmetini test et",
        ["Atualizações e projeto"] = "Güncellemeler ve proje",
        ["Versão atual "] = "Geçerli sürüm ",
        ["Ainda não verificou atualizações."] = "Güncellemeler henüz kontrol edilmedi.",
        ["Verificar atualizações"] = "Güncellemeleri kontrol et",
        ["⭐ Dar Star no GitHub"] = "⭐ GitHub'da yıldız ver",
        ["Abrir a página do projeto e dar um Star de apoio"] = "Proje sayfasını aç ve destek yıldızı ver",
        ["Vale a versão mais recente das Releases do GitHub"] = "GitHub Releases'taki en son sürümü kullanır",
        ["Tráfego em tempo real"] = "Canlı trafik",
        ["Filtro:"] = "Filtre:",
        ["Todos"] = "Tümü",
        ["Só chat de canal"] = "Yalnızca kanal sohbeti",
        ["Mostra só mensagens com tag de canal (dizer/guilda/grupo…); esconde log de combate, saque, mortes e outros avisos do sistema"] = "Yalnızca kanal etiketli mesajları gösterir (söyle/lonca/grup…); savaş günlüğünü, ganimeti, ölümleri ve diğer sistem bildirimlerini gizler",
        ["Rolagem automática"] = "Otomatik kaydırma",
        ["Limpar lista"] = "Listeyi temizle",
        ["Hora"] = "Saat",
        ["Canal"] = "Kanal",
        ["Tipo"] = "Tür",
        ["Mensagem"] = "Mesaj",
        ["Original:"] = "Özgün:",
        ["Tradução:"] = "Çeviri:",
        ["Erro"] = "Hata",
        ["Tempo ms"] = "Süre ms",
        ["Filtrado"] = "Filtrelendi",
        ["Estatísticas"] = "İstatistikler",
        ["Estatísticas de tráfego"] = "Trafik istatistikleri",
        ["Pedidos"] = "İstekler",
        ["Total "] = "Toplam ",
        ["Cache "] = "Önbellek ",
        ["Serviço "] = "Hizmet ",
        ["Filtrados "] = "Filtrelenenler ",
        ["Erros "] = "Hatalar ",
        ["Redução de carga do serviço"] = "Hizmet yükü azaltma",
        ["Redução de carga —"] = "Yük azaltma —",
        ["Parcela dos pedidos que não foram ao serviço. Linha de base do log: 609 de 680 pedidos (88,6%) eram ruído do sistema."] = "Hizmete gitmeyen isteklerin payı. Günlük temeli: 680 isteğin 609'u (%88,6) sistem gürültüsüydü.",
        ["Estado do cache"] = "Önbellek durumu",
        ["Itens no cache: 0"] = "Önbellekteki öğeler: 0",
        ["Log de eventos"] = "Olay günlüğü",
        ["Limpar"] = "Temizle",
        ["Gerenciar serviços de tradução"] = "Çeviri hizmetlerini yönet",
        ["Adicione aqui seu serviço de tradução (DeepL ou MyMemory gratuito):"] = "Çeviri hizmetinizi buraya ekleyin (DeepL veya ücretsiz MyMemory):",
        ["Adicionar MyMemory gratuito…"] = "Ücretsiz MyMemory ekle…",
        ["Adicionar DeepL…"] = "DeepL ekle…",
        ["Excluir selecionado"] = "Seçileni sil",
        ["Editando:"] = "Düzenleniyor:",
        ["(nenhum selecionado)"] = "(seçili yok)",
        ["Selecionar na lista carrega o item; depois de mudar, clique em “Salvar alterações” para gravar. Ao trocar o tipo, confira os campos abaixo antes de salvar."] = "Listeden seçmek öğeyi yükler; değiştirdikten sonra kaydetmek için “Değişiklikleri kaydet”e tıklayın. Türü değiştirirken kaydetmeden önce aşağıdaki alanları kontrol edin.",
        ["Nome:"] = "Ad:",
        ["Tipo:"] = "Tür:",
        ["MyMemory (gratuito, sem chave)"] = "MyMemory (ücretsiz, anahtarsız)",
        ["MyMemory é gratuito e não precisa de chave nem cartão. Sem e-mail: 5.000 caracteres por dia. Com um e-mail de contato válido: 50.000 caracteres por dia. Se a cota acabar, o DeepL assume como reserva."] = "MyMemory ücretsizdir ve anahtar veya kart gerektirmez. E-postasız: günde 5.000 karakter. Geçerli bir iletişim e-postasıyla: günde 50.000 karakter. Kota biterse DeepL yedek olarak devreye girer.",
        ["E-mail de contato (opcional, para a cota maior):"] = "İletişim e-postası (isteğe bağlı, daha büyük kota için):",
        ["Testar MyMemory"] = "MyMemory'yi test et",
        ["Chave de API do DeepL (salva em texto puro neste PC):"] = "DeepL API anahtarı (bu bilgisayarda düz metin kaydedilir):",
        ["DeepL pela API oficial, com a sua chave (crie em deepl.com/pro-api). Chave terminando em :fx é do plano Free e usa api-free.deepl.com; as outras usam api.deepl.com (Pro). Sem chave, o DeepL não traduz e o MyMemory assume como reserva."] = "DeepL resmi API üzerinden, anahtarınızla (deepl.com/pro-api adresinde oluşturun). :fx ile biten anahtar Ücretsiz plandır ve api-free.deepl.com kullanır; diğerleri api.deepl.com (Pro) kullanır. Anahtarsız DeepL çevirmez ve MyMemory yedek olarak devreye girer.",
        ["Testar chave DeepL"] = "DeepL anahtarını test et",
        ["Adicione aqui seu serviço de tradução (DeepL, MyMemory gratuito ou LibreTranslate local):"] = "Çeviri hizmetinizi buraya ekleyin (DeepL, ücretsiz MyMemory veya yerel LibreTranslate):",
        ["Adicionar LibreTranslate local…"] = "Yerel LibreTranslate ekle…",
        ["LibreTranslate (local, gratuito)"] = "LibreTranslate (yerel, ücretsiz)",
        ["LibreTranslate roda no seu próprio PC: gratuito e sem limite de caracteres. Para usar, abra o arquivo start-libretranslate.bat (na mesma pasta do programa) com dois cliques e deixe a janela preta aberta enquanto joga (padrão http://localhost:5000). Se ele estiver fechado, o DeepL/MyMemory assume como reserva."] = "LibreTranslate kendi bilgisayarınızda çalışır: ücretsiz ve karakter sınırı yok. Kullanmak için start-libretranslate.bat dosyasına (programla aynı klasörde) çift tıklayın ve oynarken siyah pencereyi açık tutun (varsayılan http://localhost:5000). Kapalıysa DeepL/MyMemory yedek olarak devreye girer.",
        ["URL do servidor local:"] = "Yerel sunucu URL'si:",
        ["Chave de API (opcional, só se o seu servidor exigir):"] = "API anahtarı (isteğe bağlı, yalnızca sunucunuz isterse):",
        ["Testar LibreTranslate"] = "LibreTranslate'i test et",
        ["Baixar / instalar o LibreTranslate…"] = "LibreTranslate'i indir / kur…",
        ["Salvar alterações"] = "Değişiklikleri kaydet",
        ["Fechar"] = "Kapat",
        ["Original (EN)"] = "Özgün (EN)",
        ["Tradução (pt-BR)"] = "Çeviri (pt-BR)",
        ["Categoria"] = "Kategori",
        ["Regra"] = "Kural",
        ["Adicionar"] = "Ekle",
        ["Atualizar selecionado"] = "Seçileni güncelle",
        ["Importar CSV"] = "CSV içe aktar",
        ["Exportar CSV"] = "CSV dışa aktar",
        ["Fala normal (/s)"] = "Normal konuşma (/s)",
        ["Antes de enviar ao modelo, os termos viram placeholders (⟦Gn⟧); na volta, são restaurados para o termo em pt-BR.&#x0a;Qualquer alteração invalida o cache relacionado automaticamente; o cache do addon no jogo precisa de /wt clearcache manual."] = "Hizmete göndermeden önce terimler yer tutucu olur (⟦Gn⟧); dönüşte pt-BR terimine geri yüklenir. Herhangi bir değişiklik ilgili önbelleği otomatik geçersiz kılar; oyun içi eklenti önbelleği elle /wt clearcache gerektirir.",
        ["implantada na pasta do jogo ✔"] = "oyun klasörüne kuruldu ✔",
        ["online na porta "] = "bağlantı noktasında çevrimiçi ",
        ["parado — clique em “Iniciar tudo”"] = "durdu — “Her şeyi başlat”a tıklayın",
        [" ✔ (reserva automática)"] = " ✔ (otomatik yedek)",
        ["nenhum serviço — abra Gerenciar…"] = "hizmet yok — Yönet…'i açın",
        ["DLL não implantada"] = "DLL kurulu değil", ["proxy parado"] = "proxy durdu",
        ["sem serviço de tradução"] = "çeviri hizmeti yok",
        ["🟢 Tudo ligado — fale algo no jogo para confirmar"] = "🟢 Her şey açık — doğrulamak için oyunda bir şey söyleyin",
        ["🟢 Tudo funcionando"] = "🟢 Her şey çalışıyor", ["🟠 Falta: "] = "🟠 Eksik: ",
        ["Tradução de envio"] = "Giden çeviri",
    };
}
