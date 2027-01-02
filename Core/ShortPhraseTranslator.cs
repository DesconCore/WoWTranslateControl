using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WoWTranslateControl.Core;

/// <summary>
/// Tradução determinística de palavras/frases curtas pt-BR → inglês.
///
/// Por que existe: palavra única ("oi", "bora") o modelo pequeno costuma
/// devolver igual, e a checagem de qualidade rejeita a saída ainda em
/// português, então o original saía sem traduzir. Frase um pouco maior
/// ("vamos") o modelo acerta. Aqui as curtas mais comuns traduzem direto,
/// sem gastar o modelo, sem cache e sem passar pela qualidade.
/// Só vale para a mensagem INTEIRA (com pontuação); frase maior com a
/// palavra no meio continua indo para o modelo normalmente.
/// </summary>
public static class ShortPhraseTranslator
{
    // Chaves sem acento, minúsculas, espaços simples.
    private static readonly Dictionary<string, string> Map = new(StringComparer.Ordinal)
    {
        // sobre o tradutor (pergunta real do Alan que caiu no Q1)
        ["que uso para traduzir o que voce fala"] = "what do I use to translate what you say",
        ["o que uso para traduzir o que voce fala"] = "what do I use to translate what you say",
        ["que programa uso para traduzir"] = "what program do I use to translate",
        ["e um programa"] = "it's a program",
        ["e um programa de traducao"] = "it's a translation program",
        ["uso um programa para traduzir"] = "I use a program to translate",
        ["uso um tradutor"] = "I use a translator",
        // saudações
        ["oi"] = "hi", ["oii"] = "hi", ["oiii"] = "hi", ["ola"] = "hello",
        ["eai"] = "hey", ["eae"] = "hey", ["opa"] = "hey", ["salve"] = "hey",
        ["falae"] = "hey", ["bom dia"] = "good morning",
        ["boa tarde"] = "good afternoon", ["boa noite"] = "good evening",
        ["tchau"] = "bye", ["flw"] = "bye", ["falou"] = "bye",
        ["ate mais"] = "see you later", ["ate logo"] = "see you soon",
        // agradecimento / cortesia
        ["valeu"] = "thanks", ["vlw"] = "thanks", ["obrigado"] = "thank you",
        ["obrigada"] = "thank you", ["brigado"] = "thanks",
        ["brigada"] = "thanks", ["obg"] = "thanks",
        ["por favor"] = "please", ["pfv"] = "please",
        ["desculpa"] = "sorry", ["desculpe"] = "sorry",
        ["com licenca"] = "excuse me", ["licenca"] = "excuse me",
        ["parabens"] = "congrats", ["boa sorte"] = "good luck",
        ["feliz aniversario"] = "happy birthday",
        // respostas curtas
        ["sim"] = "yes", ["simm"] = "yes", ["nao"] = "no", ["naoo"] = "no",
        ["beleza"] = "alright", ["blz"] = "alright", ["combinado"] = "deal",
        ["fechou"] = "deal", ["entendi"] = "got it", ["entendido"] = "got it",
        ["pronto"] = "ready", ["pronta"] = "ready", ["calma"] = "calm down",
        ["cuidado"] = "careful", ["galera"] = "guys", ["pessoal"] = "guys",
        // grupo / combate
        ["bora"] = "let's go", ["boraa"] = "let's go", ["vamos"] = "let's go",
        ["espera"] = "wait", ["esperem"] = "wait", ["espera ai"] = "wait a sec",
        ["vem"] = "come here", ["venham"] = "come here",
        ["ajuda"] = "help", ["ajudem"] = "help", ["socorro"] = "help me",
        ["preciso de ajuda"] = "I need help", ["me ajuda"] = "help me",
        ["cura"] = "heal me", ["me cura"] = "heal me",
        ["puxa"] = "pull", ["puxem"] = "pull", ["mata"] = "kill it",
        ["matem"] = "kill them", ["convida"] = "invite me",
        ["me convida"] = "invite me", ["chama"] = "call me",
        ["corre"] = "run", ["foge"] = "run away", ["fogem"] = "run away",
        ["volta"] = "come back", ["para"] = "stop", ["segue"] = "follow me",
        ["me segue"] = "follow me", ["fica aqui"] = "stay here",
        ["ja vou"] = "coming", ["estou chegando"] = "I'm coming",
        ["to chegando"] = "I'm coming", ["cheguei"] = "I'm here",
        ["quase morro"] = "I almost died", ["quase morri"] = "I almost died",
        ["morri"] = "I died", ["estou morrendo"] = "I'm dying",
        ["to morrendo"] = "I'm dying", ["me revive"] = "revive me",
        ["revive"] = "revive me", ["levanta"] = "get up",
        ["perigo"] = "danger", ["apanhando"] = "I'm getting beaten up",

        // ampliado: raid/loot/direcao/giria (sobe, desce, complicado...)
        ["sobe"] = "go up", ["desce"] = "go down",
        ["subir"] = "go up", ["descer"] = "go down",
        ["sobe aqui"] = "come up here", ["desce aqui"] = "come down here",
        ["sobe ai"] = "go up there", ["desce ai"] = "come down",
        ["subindo"] = "going up", ["descendo"] = "going down",
        ["subam"] = "go up", ["descam"] = "go down",
        ["complicado"] = "complicated", ["complicada"] = "complicated",
        ["ta complicado"] = "it's complicated", ["esta complicado"] = "it's complicated",
        ["muito complicado"] = "very complicated", ["dificil"] = "hard",
        ["ta dificil"] = "it's hard", ["esta dificil"] = "it's hard",
        ["muito dificil"] = "very hard", ["facil"] = "easy",
        ["ta facil"] = "it's easy", ["muito facil"] = "very easy",
        ["cansado"] = "I'm tired", ["cansada"] = "I'm tired",
        ["to cansado"] = "I'm tired", ["estou cansado"] = "I'm tired",
        ["ocupado"] = "I'm busy", ["ocupada"] = "I'm busy",
        ["to ocupado"] = "I'm busy", ["estou ocupado"] = "I'm busy",
        ["atrasado"] = "I'm late", ["atrasada"] = "I'm late",
        ["to atrasado"] = "I'm late", ["estou atrasado"] = "I'm late",
        ["cheguei atrasado"] = "sorry I'm late", ["desculpa o atraso"] = "sorry for being late",
        ["desculpa a demora"] = "sorry for the delay", ["perdido"] = "I'm lost",
        ["perdida"] = "I'm lost", ["to perdido"] = "I'm lost",
        ["estou perdido"] = "I'm lost", ["me perdi"] = "I got lost",
        ["espera um pouco"] = "wait a bit", ["um minuto"] = "one minute",
        ["dois minutos"] = "two minutes", ["ja volto"] = "brb",
        ["volto ja"] = "brb", ["estou indo"] = "I'm coming",
        ["to indo"] = "I'm coming", ["estou aqui"] = "I'm here",
        ["to aqui"] = "I'm here", ["cheguei agora"] = "just got here",
        ["onde voce esta"] = "where are you", ["onde voce ta"] = "where are you",
        ["cade voce"] = "where are you", ["onde fica"] = "where is it",
        ["como chega"] = "how do I get there", ["como faz"] = "how do you do it",
        ["como funciona"] = "how does it work", ["quem puxou"] = "who pulled",
        ["quem morreu"] = "who died", ["quem caiu"] = "who fell",
        ["quem ganhou"] = "who won", ["quem perdeu"] = "who lost",
        ["quem pegou"] = "who took it", ["todo mundo pronto"] = "everyone ready",
        ["todos prontos"] = "everyone ready", ["ninguem morreu"] = "nobody died",
        ["todo mundo vivo"] = "everyone alive", ["tem vaga"] = "any spot",
        ["tem lugar"] = "any spot", ["tem espaco"] = "any room",
        ["falta um"] = "we need one more", ["falta healer"] = "we need a healer",
        ["falta tank"] = "we need a tank", ["falta dps"] = "we need dps",
        ["falta um healer"] = "we need one more healer", ["falta um tank"] = "we need one more tank",
        ["falta um dps"] = "we need one more dps", ["precisamos de healer"] = "we need a healer",
        ["precisamos de tank"] = "we need a tank", ["precisamos de dps"] = "we need dps",
        ["posso ir"] = "can I join", ["posso entrar"] = "can I join",
        ["posso participar"] = "can I join", ["quero ir"] = "I want to join",
        ["quero entrar"] = "I want to join", ["quero participar"] = "I want to join",
        ["me chama"] = "invite me", ["chama eu"] = "invite me",
        ["convida eu"] = "invite me", ["ajuda eu"] = "help me",
        ["sem mana"] = "oom", ["estou sem mana"] = "I'm oom",
        ["to sem mana"] = "I'm oom", ["sem vida"] = "low health",
        ["pouca vida"] = "low health", ["pouca mana"] = "low mana",
        ["estou sem vida"] = "I'm low on health", ["to sem vida"] = "I'm low on health",
        ["estou vivo"] = "I'm alive", ["to vivo"] = "I'm alive",
        ["estou morto"] = "I'm dead", ["to morto"] = "I'm dead",
        ["estou caido"] = "I'm down", ["to caido"] = "I'm down",
        ["revive eu"] = "revive me", ["me levanta"] = "get me up",
        ["cura o tank"] = "heal the tank", ["cura o tanque"] = "heal the tank",
        ["mata o boss"] = "kill the boss", ["mata o chefe"] = "kill the boss",
        ["foca o boss"] = "focus the boss", ["foca o chefe"] = "focus the boss",
        ["sai da area"] = "get out of the area", ["sai dai"] = "move out of there",
        ["sai de perto"] = "move away", ["fica longe"] = "stay away",
        ["fica perto"] = "stay close", ["fica atras"] = "stay behind",
        ["fica na frente"] = "stay in front", ["vem aqui"] = "come here",
        ["vem comigo"] = "come with me", ["vem ca"] = "come here",
        ["volta aqui"] = "come back here", ["volta pra ca"] = "come back here",
        ["segue o tank"] = "follow the tank", ["segue o tanque"] = "follow the tank",
        ["espera o tank"] = "wait for the tank", ["espera o tanque"] = "wait for the tank",
        ["espera todo mundo"] = "wait for everyone", ["espera a galera"] = "wait for everyone",
        ["nao puxa"] = "don't pull", ["nao mata"] = "don't kill it",
        ["nao corre"] = "don't run", ["nao foge"] = "don't run away",
        ["nao entra"] = "don't go in", ["nao sai"] = "don't leave",
        ["nao sobe"] = "don't go up", ["nao desce"] = "don't go down",
        ["pode puxar"] = "you can pull", ["pode matar"] = "you can kill it",
        ["pode correr"] = "you can run", ["pode entrar"] = "you can go in",
        ["pode sair"] = "you can leave", ["pode subir"] = "you can go up",
        ["pode descer"] = "you can go down", ["puxa agora"] = "pull now",
        ["mata agora"] = "kill it now", ["corre agora"] = "run now",
        ["sobe agora"] = "go up now", ["desce agora"] = "go down now",
        ["vem agora"] = "come now", ["volta agora"] = "come back now",
        ["rolla"] = "roll", ["rola"] = "roll",
        ["pode rolar"] = "you can roll", ["pode rollar"] = "you can roll",
        ["rola ai"] = "roll", ["ganhei"] = "I won",
        ["perdi"] = "I lost", ["preciso desse item"] = "I need this item",
        ["preciso dessa"] = "I need this one", ["preciso desse"] = "I need this one",
        ["posso pegar"] = "can I take it", ["pega voce"] = "you take it",
        ["fica pra voce"] = "keep it", ["nao preciso"] = "I don't need it",
        ["ja tenho"] = "I already have it", ["quero esse"] = "I want this one",
        ["quero essa"] = "I want this one", ["troca comigo"] = "trade with me",
        ["quanto custa"] = "how much", ["quanto vale"] = "how much is it worth",
        ["vende pra mim"] = "sell it to me", ["compro"] = "I'll buy it",
        ["de graca"] = "for free", ["muito caro"] = "too expensive",
        ["ta caro"] = "that's expensive", ["faz desconto"] = "any discount",
        ["aceita troca"] = "do you accept trades", ["aceita ouro"] = "do you accept gold",
        ["boa raid"] = "good raid", ["bom jogo"] = "good game",
        ["boa noite galera"] = "good night everyone", ["bom dia galera"] = "good morning everyone",
        ["boa tarde galera"] = "good afternoon everyone", ["obrigado pela ajuda"] = "thanks for the help",
        ["valeu pela ajuda"] = "thanks for the help", ["obrigado pela raid"] = "thanks for the raid",
        ["valeu pela raid"] = "thanks for the raid", ["vou sair"] = "I have to go",
        ["preciso sair"] = "I have to go", ["vou dormir"] = "I'm going to sleep",
        ["vou descansar"] = "I'm going to rest", ["vou comer"] = "I'm going to eat",
        ["boa sorte galera"] = "good luck everyone", ["ta bom"] = "alright",
        ["ta certo"] = "alright", ["ta errado"] = "that's wrong",
        ["pois e"] = "yeah", ["sei la"] = "I don't know",
        ["tanto faz"] = "whatever", ["qualquer um"] = "anyone",
        ["caramba"] = "wow", ["nossa"] = "wow",
        ["eita"] = "whoa", ["ue"] = "huh",
        ["muito bom"] = "very good", ["muito bem"] = "very well",
        ["bem feito"] = "well done", ["boa"] = "nice",
        ["boa galera"] = "nice one guys", ["mandou bem"] = "well done",
        ["quase la"] = "almost there", ["quase pronto"] = "almost ready",
        ["quase pronta"] = "almost ready", ["falta pouco"] = "almost there",
        ["so mais um"] = "just one more", ["so mais uma"] = "just one more",
        ["ultimo boss"] = "last boss", ["ultimo chefe"] = "last boss",
        ["primeiro boss"] = "first boss", ["proximo boss"] = "next boss",
        ["proximo chefe"] = "next boss", ["quem sabe"] = "who knows",
        ["acho que sim"] = "I think so", ["acho que nao"] = "I think not",
        ["talvez"] = "maybe", ["com certeza"] = "for sure",
        ["sem duvida"] = "no doubt", ["verdade"] = "true",
        ["mentira"] = "that's a lie", ["serio"] = "really",
        ["serio mesmo"] = "really", ["entendeu"] = "got it",
        ["entenderam"] = "got it everyone", ["entendido galera"] = "got it everyone",
        ["pronto galera"] = "ready everyone", ["prontos"] = "ready",
        ["preparado"] = "ready", ["preparada"] = "ready",
        ["vamos nessa"] = "let's do this", ["vamos la"] = "let's go",
        ["bora la"] = "let's go", ["bora galera"] = "let's go guys",
        ["forca"] = "you got this", ["forca galera"] = "you got this guys",
        ["aguenta"] = "hold on", ["aguenta ai"] = "hold on",
        ["segura"] = "hold on", ["segurem"] = "hold on",
        ["soltem"] = "let go", ["abre"] = "open it",
        ["fecha"] = "close it", ["abram"] = "open it",
        ["fechem"] = "close it", ["entra ai"] = "go in",
        ["sai ai"] = "get out", ["fica ai"] = "stay there",
        ["espera aqui"] = "wait here", ["olha isso"] = "look at this",
        ["ve isso"] = "look at this", ["olha aqui"] = "look here",
        ["escuta"] = "listen", ["ouve"] = "listen",
        ["fala comigo"] = "talk to me", ["fala ai"] = "what's up",
        ["e ai galera"] = "hey everyone", ["oi galera"] = "hi everyone",
        ["ola galera"] = "hello everyone", ["tchau galera"] = "bye everyone",
        ["ate mais galera"] = "see you later everyone",
        // festas (frase real do Alan que caiu no Q1: "feliz natal tambem")
        ["feliz natal"] = "merry christmas",
        ["feliz natal tambem"] = "merry christmas too",
        ["feliz natal tbm"] = "merry christmas too",
        ["feliz natal pra voce"] = "merry christmas to you",
        ["feliz natal pra voce tambem"] = "merry christmas to you too",
        ["feliz natal para voce"] = "merry christmas to you",
        ["feliz natal para voce tambem"] = "merry christmas to you too",
        ["feliz natal galera"] = "merry christmas everyone",
        ["feliz natal pessoal"] = "merry christmas everyone",
        ["feliz natal a todos"] = "merry christmas everyone",
        ["feliz ano novo"] = "happy new year",
        ["feliz ano novo tambem"] = "happy new year too",
        ["feliz ano novo tbm"] = "happy new year too",
        ["feliz ano novo pra voce"] = "happy new year to you",
        ["feliz ano novo pra voce tambem"] = "happy new year to you too",
        ["feliz ano novo galera"] = "happy new year everyone",
        ["feliz ano novo a todos"] = "happy new year everyone",
        ["boas festas"] = "happy holidays",
        ["boas festas tambem"] = "happy holidays too",
        ["boas festas galera"] = "happy holidays everyone",
        ["feliz pascoa"] = "happy easter",
        ["feliz pascoa tambem"] = "happy easter too",
        ["feliz aniversario tambem"] = "happy birthday too",
        ["parabens tambem"] = "congrats too",
        ["boa semana"] = "have a good week",
        ["bom fim de semana"] = "have a good weekend", ["te amo"] = "I love you",
        ["saudades"] = "I miss you", ["saudade"] = "I miss you",
        ["abraco"] = "hugs", ["beijos"] = "kisses",
        ["beijo"] = "kiss",
    };

    private static readonly Regex ReCore = new(
        @"^(?<lead>[\s\p{P}]*)(?<core>[\p{L}][\p{L}\s']*?)(?<trail>[\s\p{P}]*)$",
        RegexOptions.Compiled);

    /// <summary>
    /// Se a mensagem inteira é uma palavra/frase curta conhecida, devolve a
    /// tradução preservando pontuação e caixa (Oi! → Hi!, BORA → LET'S GO).
    /// </summary>
    public static bool TryTranslate(string? text, out string translated)
    {
        translated = string.Empty;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var m = ReCore.Match(text.Trim());
        if (!m.Success) return false;
        var core = m.Groups["core"].Value.Trim();
        var key = Normalize(core);
        if (!Map.TryGetValue(key, out var en))
        {
            // Composição: frase conhecida + "tambem"/"tbm" no fim vira
            // "<tradução> too" ("feliz natal tambem" → "merry christmas
            // too"), sem precisar cadastrar cada combinação no mapa.
            string? baseKey = null;
            if (key.EndsWith(" tambem", StringComparison.Ordinal))
                baseKey = key[..^" tambem".Length];
            else if (key.EndsWith(" tbm", StringComparison.Ordinal))
                baseKey = key[..^" tbm".Length];
            if (baseKey == null || !Map.TryGetValue(baseKey, out var baseEn))
                return false;
            en = baseEn + " too";
        }

        // Caixa: TUDO MAIÚSCULO vira maiúsculo; Primeira maiúscula capitaliza.
        if (core.Length > 1 && core == core.ToUpperInvariant())
            en = en.ToUpperInvariant();
        else if (char.IsUpper(core[0]))
            en = char.ToUpperInvariant(en[0]) + en[1..];

        translated = m.Groups["lead"].Value + en + m.Groups["trail"].Value;
        return true;
    }


    // Anuncio de grupo en -> pt-BR ("LF1M naxx 10 heal"): abreviacao
    // pura o servico devolve igual e a regra trivial (R9) pulava, entao
    // saia sem traduzir. Traduz direto, sem servico/cache. So aceita
    // tokens conhecidos (raid/tamanho/papel); token estranho = servico.
    private static readonly Dictionary<string, string> RaidNames = new(StringComparer.Ordinal)
    {
        ["naxx"] = "Naxx", ["icc"] = "ICC", ["toc"] = "ToC",
        ["ulduar"] = "Ulduar", ["voa"] = "VoA", ["rs"] = "RS",
        ["eoe"] = "EoE", ["ony"] = "Onyxia", ["kara"] = "Karazhan",
        ["os"] = "OS", ["bt"] = "BT", ["swp"] = "SWP",
        ["daily"] = "diária", ["weekly"] = "semanal",
        ["heroic"] = "heroico", ["hc"] = "heroico",
        ["normal"] = "normal", ["nm"] = "normal", ["hm"] = "hardmode",
        ["raid"] = "raid", ["dungeon"] = "masmorra",
    };
    private static readonly Dictionary<string, string> RoleNames = new(StringComparer.Ordinal)
    {
        ["heal"] = "curandeiro", ["healer"] = "curandeiro",
        ["healers"] = "curandeiros", ["tank"] = "tanque",
        ["tanks"] = "tanques", ["dps"] = "DPS",
        ["mdps"] = "DPS corpo a corpo", ["rdps"] = "DPS à distância",
        ["melee"] = "corpo a corpo", ["ranged"] = "à distância",
        ["caster"] = "conjurador",
    };

    public static bool TryTranslateGroupAnnouncement(string? text, out string translated)
    {
        translated = string.Empty;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var tokens = Regex.Matches(text.ToLowerInvariant(), @"[\p{L}0-9]+")
            .Select(m => m.Value).ToList();
        if (tokens.Count < 2) return false;
        var head = Regex.Match(tokens[0], @"^lf(g|m|(\d+)m)?$");
        if (!head.Success) return false;

        var where = new List<string>();
        var roles = new List<string>();
        foreach (var w in tokens.Skip(1))
        {
            if (w.All(char.IsDigit)) { where.Add(w); continue; }
            var fused = Regex.Match(w, @"^(naxx|icc|toc|voa|rs|eoe|ony|os)(10|25)$");
            if (fused.Success)
            {
                where.Add(RaidNames[fused.Groups[1].Value]);
                where.Add(fused.Groups[2].Value);
                continue;
            }
            if (RaidNames.TryGetValue(w, out var raid)) { where.Add(raid); continue; }
            if (RoleNames.TryGetValue(w, out var role)) { roles.Add(role); continue; }
            return false;
        }
        if (where.Count == 0 && roles.Count == 0) return false;

        string opening;
        if (head.Groups[2].Success)
        {
            var n = head.Groups[2].Value;
            opening = $"Procurando {n} {(n == "1" ? "jogador" : "jogadores")}";
        }
        else if (head.Groups[1].Value == "g") opening = "Procurando grupo";
        else if (head.Groups[1].Value == "m") opening = "Procurando jogadores";
        else opening = "Procurando";

        translated = opening;
        if (where.Count > 0) translated += " para " + string.Join(" ", where);
        if (roles.Count > 0)
            translated += " — precisa de " + string.Join(" e ", roles);
        return true;
    }

    private static string Normalize(string s)
    {
        var decomposed = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) ==
                UnicodeCategory.NonSpacingMark)
                continue; // tira acento: olá -> ola, não -> nao
            sb.Append(ch);
        }
        return Regex.Replace(sb.ToString().Trim(), @"\s+", " ");
    }
}
