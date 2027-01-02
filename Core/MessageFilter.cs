using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using WoWTranslateControl.Models;

namespace WoWTranslateControl.Core;

/// <summary>过滤判定结果。</summary>
public sealed record FilterDecision(bool Filtered, string RuleId, string RuleName, string Detail);

/// <summary>
/// 消息过滤引擎（3.0：R1-R6 用户内容规则已随 GS 插件链路移除——
/// Direct 引擎只捕获玩家聊天事件，战斗/拾取等系统播报根本不会进请求）。
/// 保留 R0/R7/R8 内部质检规则与 C0-C8 频道过滤。
/// </summary>
public static class MessageFilter
{
    private static readonly Regex ReMarkupH = new(@"\|H[^|]*\|h", RegexOptions.Compiled);
    // ---- R7 乱码兜底：DLL 编码损坏把非 ASCII 逐字转成 '?'，连续 4+ 个 ? 即损坏文本 ----
    private static readonly Regex ReMangled = new(@"\?{4,}", RegexOptions.Compiled);
    private static readonly Regex ReMarkupT = new(@"\|T[^|]*\|t", RegexOptions.Compiled);
    private static readonly Regex ReMarkupColor = new(@"\|c[0-9a-fA-F]{8}|\|r|\|h", RegexOptions.Compiled);
    private static readonly Regex ReUrl = new(@"https?://\S+", RegexOptions.Compiled);
    // CJK só é usado na checagem de qualidade da saída (modelo devolveu chinês
    // numa tradução pt→en; a regra R8 de entrada é sobre português, não CJK.
    private static readonly Regex ReCjk = new(@"[\u4e00-\u9fff]", RegexOptions.Compiled);
    private static readonly Regex RePlaceholder = new(@"⟦[GP]\d+⟧", RegexOptions.Compiled);
    private static readonly Regex ReWord = new(@"[\p{L}']+", RegexOptions.Compiled);

    // ---- R8 / qualidade de saída: detecção de português (pt-BR) ----
    // Acentos fortes: ã/õ/ç praticamente só existem em português.
    // Acentos comuns: áàâéêíóôú também aparecem em espanhol/francês, valem menos.
    private const string StrongPtAccents = "ãõç";
    private const string CommonAccents = "áàâéêíóôú";

    // Palavras comuns e distintivas do português. Ficam FORA, de propósito:
    //  - ambíguas com inglês: a, no, do, me, as, um, ai;
    //  - iguais em espanhol (mensagem em espanhol DEVE ser traduzida p/ pt-BR):
    //    grupo, para, porque, ajuda, gente, favor, antes, sempre, nunca,
    //    vamos, tanque, dos, todo/toda, cada, sobre, entre, hora, semana.
    private static readonly HashSet<string> PtWords = new(StringComparer.Ordinal)
    {
        "você", "voce", "obrigado", "obrigada", "não", "nao", "então", "entao",
        "alguém", "alguem", "amanhã", "amanha", "missão", "missao", "guilda",
        "preciso", "precisa", "precisamos", "procurando", "procuro", "quero",
        "quer", "quem", "onde", "quando", "também", "tambem", "sim", "já",
        "isso", "esse", "essa", "esses", "essas", "agora", "hoje", "ontem",
        "qualquer", "quanto", "quantos", "muito", "pouco", "mais", "depois",
        "comigo", "com", "sem", "uma", "uns", "umas", "pelo", "pela", "pelos",
        "pelas", "das", "mas", "vem", "vou", "vai", "tem", "têm", "foi",
        "fazer", "jogar", "jogando", "curandeiro", "masmorra", "saque",
        "consegue", "posso", "pode", "valeu", "beleza", "galera", "pessoal",
        "ninguém", "ninguem", "tudo", "bem", "bom", "boa", "noite", "estou",
        "estão", "estao", "são", "sao", "ter", "chegar", "sair", "ficar",
        "falar", "dizer", "achar", "coisa", "vezes", "mesmo", "mesma", "outro",
        "outra", "algum", "alguma", "nenhum", "nenhuma", "até", "ate", "perto",
        "longe", "fora", "cima", "baixo", "atrás", "atras", "sozinho",
        "sozinha", "pronto", "pronta", "certo", "errado", "forte", "fraco",
        "pequeno", "novo", "nova", "velho", "primeiro", "melhor", "pior",
        "maior", "cheio", "vazio", "livre",
        "eai", "eae", "opa", "salve", "falae", "blz", "vlw", "obg", "pfv", "pq", "tbm", "hj", "agr", "dps", "qnd", "mt", "mto", "brigado", "brigada", "valeuu", "boraa", "oii", "oiii", "simm", "naoo", "ajudaa", "esperaa", "vemmm", "obrigadoo", "tchauu", "flw", "falou", "tmj", "show", "top", "massa", "legal", "tranquilo", "suave", "demorou", "fechou", "combinado", "entendido", "perfeito", "otimo", "ótimo", "excelente", "maravilha", "parabéns", "felicidades", "saudade", "saudades", "abraço", "abraco", "beijo", "beijos", "oi", "ola", "olá", "bora", "valeu", "obrigado", "obrigada", "sim", "nao", "não", "espera", "esperem", "vem", "venham", "vamos", "ajuda", "ajudem", "socorro", "cura", "puxa", "puxem", "mata", "matem", "convida", "chama", "tchau", "desculpa", "desculpe", "calma", "beleza", "galera", "pessoal", "pronto", "pronta", "cuidado", "parabens", "feliz", "entendi", "favor", "licenca", "licença",
        "quase", "morro", "morri", "morrendo", "morre", "morrem", "morra", "morrer", "morte", "morto", "morta", "mortos", "mortas", "vida", "vivo", "viva", "revive", "reviver", "revivam", "ressuscita", "ressuscitar", "ressuscitem", "ressurreicao", "ressurreição", "levanta", "levantem", "caido", "caído", "caida", "caída", "caiu", "apanhando", "fugindo", "foge", "fogem", "curar", "curando", "curado", "dano", "machucado", "ferido", "sangrando", "perigo",
        "sobe", "desce", "subir", "descer", "subindo", "descendo", "subam", "descam", "subiu", "desceu", "subimos", "descemos", "complicado", "complicada", "complicados", "complicadas", "difícil", "dificil", "difícilmente", "dificilmente", "fácil", "facil", "facilmente", "cansado", "cansada", "ocupado", "ocupada", "atrasado", "atrasada", "adiantado", "perdido", "perdida", "achou", "achei", "perdeu", "perdi", "ganhou", "ganhei", "vendeu", "comprou", "pegou", "peguei", "largou", "deixou", "deixa", "deixem", "segura", "segurem", "solta", "soltem", "abre", "abram", "fecha", "fechem", "tranca", "destranca", "entrarem", "sairem", "chegarem", "voltarem", "ficarem", "esperarem", "ajudarem", "matarem", "puxarem", "chegou", "saí", "sai", "saiu", "saímos", "saimos", "entraram", "voltaram", "ficaram", "esperaram", "estava", "estavam", "estou", "estás", "estas", "está", "esta", "estamos", "estão", "estao", "esteve", "estiveram", "tenho", "tens", "tinha", "tínhamos", "tinhamos", "tiveram", "tive", "teve", "temos", "tenham", "quero", "queres", "queria", "queríamos", "queriamos", "quiseram", "quis", "quisemos", "posso", "podes", "podia", "podíamos", "podiamos", "puderam", "pude", "pôde", "pode", "podemos", "possam", "sei", "sabes", "sabia", "sabíamos", "sabiamos", "souberam", "soube", "sabemos", "saibam", "faço", "faco", "fazes", "fazia", "fazíamos", "faziamos", "fizeram", "fiz", "fez", "fazemos", "façam", "facam", "vou", "vais", "ia", "íamos", "iamos", "foram", "fui", "foi", "vamos", "vão", "vao", "forem", "venho", "vens", "vinha", "vínhamos", "vinhamos", "vieram", "vim", "veio", "vimos", "venham", "digo", "dizes", "dizia", "dizíamos", "diziamos", "disseram", "disse", "dissemos", "digam", "vejo", "vês", "ves", "via", "víamos", "viamos", "viram", "vi", "viu", "vemos", "vejam", "dou", "dás", "das", "dava", "dávamos", "davamos", "deram", "dei", "deu", "damos", "deem", "peço", "peco", "pedes", "pedia", "pedíamos", "pediamos", "pediram", "pedi", "pediu", "pedimos", "peçam", "pecam", "traga", "trago", "trazes", "trazia", "trouxeram", "trouxe", "trouxemos", "tragam", "leva", "levo", "levas", "levava", "levaram", "levei", "levou", "levamos", "levem", "manda", "mando", "mandas", "mandava", "mandaram", "mandei", "mandou", "mandamos", "mandem", "chamou", "chamaram", "chamei", "chamamos", "convidou", "convidaram", "convidei", "convidamos", "ajudou", "ajudaram", "ajudei", "ajudamos", "curou", "curaram", "curei", "curamos", "matou", "mataram", "matei", "matamos", "puxou", "puxaram", "puxei", "puxamos", "morreu", "morreram", "morremos", "reviveu", "reviveram", "revivi", "revivemos", "ressuscitou", "ressuscitaram", "levantei", "levantou", "levantaram", "levantamos", "caiu", "caíram", "cairam", "caí", "cai", "caímos", "caimos", "fugiu", "fugiram", "fugi", "fugimos", "correu", "correram", "corri", "corremos", "parou", "pararam", "parei", "paramos", "andou", "andaram", "andei", "andamos", "ficou", "fiquei", "ficamos", "voltou", "voltei", "voltamos", "chegando", "saindo", "entrando", "voltando", "ficando", "esperando", "ajudando", "matando", "puxando", "curando", "morrendo", "revivendo", "levantando", "caindo", "fugindo", "correndo", "andando", "falando", "jogando", "farmando", "upando", "grindando", "looteando", "rollando", "tankando", "healando", "farma", "farmar", "farmou", "farmei", "upa", "upar", "upou", "upei", "loota", "lootar", "lootou", "lootei", "rolla", "rollar", "rollou", "rollei", "rola", "rolar", "rolou", "rolei", "stackar", "stackou", "tanka", "tankar", "tankou", "heala", "healar", "healou", "dpsa", "rusha", "rushar", "rushou", "wipou", "wipamos", "wipei", "resetou", "reseta", "resetar", "resetamos", "summona", "summonar", "summonou", "invocou", "invoca", "invocar", "buffa", "buffar", "buffou", "dispela", "dispelar", "dispelou", "interrupta", "interrompe", "interromper", "interrompeu", "silencia", "silenciar", "silenciou", "atordoa", "atordoar", "atordoou", "provoca", "provocar", "provocou", "agrupa", "agrupar", "agrupou", "espalha", "espalhar", "espalhou", "junta", "juntar", "juntou", "juntamos", "separa", "separar", "separou", "afasta", "afastar", "afastou", "aproxima", "aproximar", "aproximou", "encosta", "encostar", "encostou", "esconde", "esconder", "escondeu", "aparece", "aparecer", "apareceu", "some", "sumir", "sumiu", "procura", "procurar", "procurou", "procurei", "acha", "achar", "encontra", "encontrar", "encontrou", "perde", "perder", "ganha", "ganhar", "precisava", "precisavam", "precisei", "precisamos", "precisando", "querendo", "podendo", "sabendo", "fazendo", "dizendo", "vendo", "dando", "pedindo", "trazendo", "levando", "mandando", "chamando", "convidando", "pensando", "achando", "olhando", "escutando", "ouvindo", "olha", "olhem", "escuta", "escutem", "ouve", "ouvem", "pensa", "pensem", "achem", "acredita", "acredito", "acreditam", "entende", "entendem", "entendendo", "entendeu", "entenderam", "entendi", "entendemos", "conhece", "conhecem", "conhecendo", "conheceu", "conheci", "conhecemos", "lembra", "lembram", "lembrando", "lembrou", "lembrei", "lembramos", "esquece", "esquecem", "esquecendo", "esqueceu", "esqueci", "gosta", "gostam", "gostando", "gostou", "gostei", "gostamos", "odeia", "odeiam", "odiando", "odiou", "odiei", "ama", "amam", "amando", "amou", "amei", "adora", "adoram", "adorando", "adorou", "adorei", "prefere", "preferem", "preferindo", "preferiu", "preferi", "preferimos", "tentando", "tenta", "tentam", "tentou", "tentei", "tentamos", "consegue", "conseguem", "conseguindo", "conseguiu", "consegui", "conseguimos", "começa", "comeca", "começam", "comecam", "começando", "comecando", "começou", "comecou", "comecei", "começamos", "comecamos", "termina", "terminam", "terminando", "terminou", "terminei", "terminamos", "acaba", "acabam", "acabando", "acabou", "acabei", "acabamos", "continua", "continuam", "continuando", "continuou", "continuei", "continuamos", "para", "parem", "parando", "segue", "seguem", "seguindo", "seguiu", "segui", "seguimos", "volta", "voltem", "fica", "fiquem", "saiam", "entra", "entrem", "entrou", "entrei", "entramos", "sobem", "subi", "descem", "desci", "corre", "corram", "anda", "andem", "voam", "voando", "voou", "voei", "voamos", "nada", "nadam", "nadando", "nadou", "nadei", "nadamos", "monta", "montam", "montando", "montou", "montei", "montamos", "desmonta", "desmontar", "desmontou", "equipa", "equipar", "equipou", "equipei", "desequipa", "desequipar", "trocou", "troquei", "trocamos", "troca", "trocam", "trocando", "vende", "vendem", "vendendo", "vendi", "vendemos", "compra", "compram", "comprando", "comprei", "compramos", "paga", "pagam", "pagando", "pagou", "paguei", "pagamos", "custa", "custam", "custando", "custou", "custei", "vale", "valem", "valendo", "valeu", "valemos", "ganham", "ganhando", "ganhamos", "perdem", "perdendo", "perdemos", "empata", "empatar", "empatou", "empatamos", "mata", "matam", "morre", "morrem", "cura", "curam", "revivem", "ressuscita", "ressuscitam", "ressuscitando", "ressuscitei", "ressuscitamos", "levanta", "levantam", "caem", "foge", "fogem", "apanha", "apanham", "apanhando", "apanhou", "apanhei", "apanhamos", "bate", "batem", "batendo", "bateu", "bati", "batemos", "acerta", "acertam", "acertando", "acertou", "acertei", "acertamos", "erra", "erram", "errando", "errou", "errei", "erramos", "desvia", "desviar", "desviou", "bloqueia", "bloquear", "bloqueou", "defende", "defender", "defendeu", "defendi", "defendemos", "ataca", "atacar", "atacou", "ataquei", "atacamos", "protege", "proteger", "protegeu", "protegi", "protegemos", "escudo", "escudos", "armadura", "armaduras", "arma", "armas", "espada", "espadas", "machado", "machados", "adaga", "adagas", "cajado", "cajados", "arco", "arcos", "elmo", "elmos", "peitoral", "peitorais", "calça", "calca", "calças", "calcas", "bota", "botas", "luva", "luvas", "cinto", "cintos", "anel", "anéis", "aneis", "colar", "colares", "capa", "capas", "ombreira", "ombreiras", "bracelete", "braceletes", "pocao", "poções", "pocoes", "poção", "frasco", "frascos", "comida", "comidas", "bebida", "bebidas", "bandagem", "bandagens", "ouro", "pratas", "cobre", "moedas", "moeda", "preço", "preco", "preços", "precos", "desconto", "descontos", "barato", "barata", "caro", "cara", "grátis", "gratis", "gratuito", "gratuita", "trocas", "leilão", "leilao", "leilões", "leiloes", "banco", "bancos", "correio", "correios", "cidade", "cidades", "vila", "vilas", "aldeia", "aldeias", "castelo", "castelos", "torre", "torres", "ponte", "pontes", "estrada", "estradas", "caminho", "caminhos", "floresta", "florestas", "montanha", "montanhas", "rio", "rios", "lago", "lagos", "caverna", "cavernas", "masmorra", "masmorras", "raide", "raides", "chefe", "chefes", "chefão", "chefao", "chefões", "chefoes", "monstro", "monstros", "inimigo", "inimigos", "aliado", "aliados", "amigo", "amigos", "amiga", "amigas", "jogador", "jogadores", "jogadora", "grupo", "grupos", "guilda", "guildas", "clã", "cla", "clãs", "clas", "time", "times", "equipe", "equipes", "tanque", "tanques", "curandeiro", "curandeiros", "curandeira", "dano", "danos", "curas", "guerreiro", "guerreiros", "paladino", "paladinos", "caçador", "cacador", "caçadores", "cacadores", "ladino", "ladinos", "sacerdote", "sacerdotes", "xamã", "xama", "xamãs", "xamas", "mago", "magos", "bruxo", "bruxos", "druida", "druidas", "cavaleiro", "cavaleiros", "missão", "missao", "missões", "missoes", "tarefa", "tarefas", "objetivo", "objetivos", "recompensa", "recompensas", "saque", "saques", "tesouro", "tesouros", "chave", "chaves", "porta", "portas", "portão", "portao", "portões", "portoes", "baú", "bau", "baús", "baus", "nível", "nivel", "níveis", "niveis", "experiência", "experiencia", "ponto", "pontos", "talento", "talentos", "habilidade", "habilidades", "feitiço", "feitico", "feitiços", "feiticos", "magia", "magias", "vida", "vidas", "energia", "energias", "fúria", "furia", "raiva", "foco", "focos", "maldição", "maldicao", "maldições", "maldicoes", "veneno", "venenos", "doença", "doenca", "doenças", "doencas", "fogo", "fogos", "gelo", "gelos", "raio", "raios", "sombra", "sombras", "luz", "luzes", "natureza", "naturezas", "sagrado", "sagrada", "profano", "profana", "arcano", "arcana", "elementais", "critico", "criticos", "crítico", "críticos", "acerto", "acertos", "esquiva", "esquivas", "bloqueio", "bloqueios", "velocidade", "velocidades", "distância", "distancia", "distâncias", "distancias", "alcance", "alcances", "área", "áreas", "alvo", "alvos", "ameaça", "ameaca", "ameaças", "ameacas", "agro", "agros", "provocação", "provocacao", "provocações", "provocacoes", "interrupção", "interrupcao", "interrupções", "interrupcoes", "silêncio", "silencio", "silêncios", "silencios", "atordoamento", "atordoamentos", "medo", "medos", "enraizamento", "enraizamentos", "lentidão", "lentidao", "lentidões", "lentidoes", "limpeza", "limpezas", "purificação", "purificacao", "purificações", "purificacoes", "pronto", "prontos", "pronta", "prontas", "preparado", "preparados", "preparada", "preparadas", "cansados", "cansadas", "ocupados", "ocupadas", "livre", "livres", "cheia", "cheio", "cheios", "cheias", "vazio", "vazios", "vazia", "vazias", "forte", "fortes", "fraco", "fracos", "fraca", "fracas", "rápido", "rapido", "rápidos", "rapidos", "rápida", "rapida", "rápidas", "rapidas", "lento", "lentos", "lenta", "lentas", "grande", "grandes", "pequeno", "pequenos", "pequena", "pequenas", "enorme", "enormes", "gigante", "gigantes", "novo", "novos", "nova", "novas", "velho", "velhos", "velha", "velhas", "antigo", "antigos", "antiga", "antigas", "bom", "bons", "boa", "boas", "ruim", "ruins", "melhor", "melhores", "pior", "piores", "ótimo", "otimo", "ótimos", "otimos", "ótima", "otima", "ótimas", "otimas", "péssimo", "pessimo", "péssimos", "pessimos", "péssima", "pessima", "péssimas", "pessimas", "perfeito", "perfeitos", "perfeita", "perfeitas", "difíceis", "dificeis", "fáceis", "faceis", "simples", "possível", "possivel", "possíveis", "possiveis", "impossível", "impossivel", "impossíveis", "impossiveis", "provável", "provavel", "prováveis", "provaveis", "certo", "certos", "certa", "certas", "errado", "errados", "errada", "erradas", "verdadeiro", "verdadeira", "falso", "falsa", "feliz", "felizes", "triste", "tristes", "bravo", "bravos", "brava", "bravas", "calmo", "calmos", "calma", "calmas", "nervoso", "nervosos", "nervosa", "nervosas", "preocupado", "preocupados", "preocupada", "preocupadas", "confuso", "confusos", "confusa", "confusas", "perdidos", "perdidas", "sozinho", "sozinhos", "sozinha", "sozinhas", "junto", "juntos", "juntas", "separado", "separados", "perto", "longe", "dentro", "fora", "cima", "baixo", "frente", "trás", "tras", "esquerda", "direita", "norte", "sul", "leste", "oeste", "aqui", "ali", "lá", "la", "cá", "ca", "acolá", "acola", "distante", "distantes", "próximo", "proximo", "próximos", "proximos", "próxima", "proxima", "próximas", "proximas", "antes", "depois", "agora", "já", "ja", "ainda", "sempre", "nunca", "talvez", "quem", "sabe", "hoje", "ontem", "amanhã", "amanha", "anteontem", "cedo", "tarde", "noite", "manhã", "manha", "madrugada", "segunda", "terça", "terca", "quarta", "quinta", "sexta", "sábado", "sabado", "domingo", "semana", "semanas", "mês", "mes", "meses", "ano", "anos", "hora", "horas", "minuto", "minutos", "segundo", "segundos", "dia", "dias", "obrigado", "obrigada", "brigado", "brigada", "desculpa", "desculpe", "perdão", "perdao", "licença", "licenca", "parabéns", "parabens", "felicidades", "sorte", "azar", "sucesso", "fracasso", "vitória", "vitoria", "derrotas", "derrota", "bem-vindo", "bem-vinda", "bem-vindos", "bem-vindas", "adeus", "tchau", "até", "ate", "logo", "mais", "galera", "pessoal", "gente", "turma", "rapaziada", "molecada", "gurizada", "beleza", "blz", "tranquilo", "tranquila", "suave", "demorou", "fechou", "combinado", "massa", "caramba", "nossa", "eita", "opa", "ué", "ue", "hmm", "ahã", "aha", "aham", "tanto", "faz", "qualquer", "um", "pois", "né", "ne", "então", "entao", "tá", "ta", "tô", "to", "tava", "indo", "vindo", "preciso", "consigo", "volto", "espera", "aí", "ai", "pouco", "dois", "cadê", "cade", "onde", "como", "chega", "funciona", "por", "que", "porque", "pra", "quanto", "quantos", "quantas", "qual", "quais", "são", "sao", "tem", "vaga", "lugar", "espaço", "espaco", "falta", "faltam", "sobra", "sobram", "sobrando", "ir", "entrar", "participar", "chama", "convida", "eu", "ajuda", "não", "nao", "puxa", "puxar", "matar", "correr", "sair", "vem", "todo", "mundo", "todos", "ninguém", "ninguem", "vivo", "sem", "pouca", "muita", "morto", "caído", "caido", "foca", "da", "daí", "dai", "de", "atrás", "atras", "na", "comigo", "desse", "pegar", "pega", "você", "voce", "esse", "essa", "mim", "compro", "graça", "graca", "muito", "aceita", "prata", "jogo", "pela", "atraso", "cheguei", "demora", "dormir", "descansar", "comer", "tomar", "banho", "tu",
    };

    // Palavras que sozinhas já denunciam português (não existem em EN/ES).
    private static readonly HashSet<string> StrongPtWords = new(StringComparer.Ordinal)
    {
        "você", "voce", "obrigado", "obrigada", "não", "nao", "então", "entao",
        "alguém", "alguem", "amanhã", "amanha", "missão", "missao", "guilda",
        "ninguém", "ninguem", "masmorra", "curandeiro",
        // Curtas/saudação/gíria: sozinhas já são pt-BR (oi, bora, valeu...).
        // Fora de propósito as ambíguas com inglês (a, no, do, me, as, ai).
        "oi", "oii", "oiii", "ola", "olá", "eai", "eae", "opa", "salve", "falae", "bora", "boraa", "valeu", "vlw", "obrigado", "obrigada", "obrigadoo", "brigado", "brigada", "obg", "sim", "simm", "nao", "não", "naoo", "espera", "esperaa", "esperem", "vem", "venham", "vamos", "ajuda", "ajudaa", "ajudem", "socorro", "cura", "puxa", "puxem", "mata", "matem", "convida", "chama", "tchau", "tchauu", "flw", "falou", "desculpa", "desculpe", "calma", "beleza", "blz", "galera", "pessoal", "pronto", "pronta", "cuidado", "parabens", "parabéns", "feliz", "entendi", "entendido", "combinado", "fechou", "demorou", "tmj", "pfv", "favor", "licenca", "licença", "saudade", "saudades",
        "quase", "morro", "morri", "morrendo", "morre", "morrem", "morra", "morrer", "morte", "morto", "morta", "mortos", "mortas", "vida", "vivo", "viva", "revive", "reviver", "revivam", "ressuscita", "ressuscitar", "ressuscitem", "ressurreicao", "ressurreição", "levanta", "levantem", "caido", "caído", "caida", "caída", "caiu", "apanhando", "fugindo", "foge", "fogem", "curar", "curando", "curado", "dano", "machucado", "ferido", "sangrando", "perigo",
        "sobe", "desce", "subir", "descer", "subindo", "descendo", "subam", "descam", "subiu", "desceu", "subimos", "descemos", "complicado", "complicada", "complicados", "complicadas", "difícil", "dificil", "difícilmente", "dificilmente", "fácil", "facil", "facilmente", "cansado", "cansada", "ocupado", "ocupada", "atrasado", "atrasada", "adiantado", "perdido", "perdida", "achou", "achei", "perdeu", "perdi", "ganhou", "ganhei", "vendeu", "comprou", "pegou", "peguei", "largou", "deixou", "deixa", "deixem", "segura", "segurem", "solta", "soltem", "abre", "abram", "fecha", "fechem", "tranca", "destranca", "entrarem", "sairem", "chegarem", "voltarem", "ficarem", "esperarem", "ajudarem", "matarem", "puxarem", "chegou", "saí", "sai", "saiu", "saímos", "saimos", "entraram", "voltaram", "ficaram", "esperaram", "estava", "estavam", "estou", "estás", "estas", "está", "esta", "estamos", "estão", "estao", "esteve", "estiveram", "tenho", "tens", "tinha", "tínhamos", "tinhamos", "tiveram", "tive", "teve", "temos", "tenham", "quero", "queres", "queria", "queríamos", "queriamos", "quiseram", "quis", "quisemos", "posso", "podes", "podia", "podíamos", "podiamos", "puderam", "pude", "pôde", "pode", "podemos", "possam", "sei", "sabes", "sabia", "sabíamos", "sabiamos", "souberam", "soube", "sabemos", "saibam", "faço", "faco", "fazes", "fazia", "fazíamos", "faziamos", "fizeram", "fiz", "fez", "fazemos", "façam", "facam", "vou", "vais", "ia", "íamos", "iamos", "foram", "fui", "foi", "vamos", "vão", "vao", "forem", "venho", "vens", "vinha", "vínhamos", "vinhamos", "vieram", "vim", "veio", "vimos", "venham", "digo", "dizes", "dizia", "dizíamos", "diziamos", "disseram", "disse", "dissemos", "digam", "vejo", "vês", "ves", "via", "víamos", "viamos", "viram", "vi", "viu", "vemos", "vejam", "dou", "dás", "das", "dava", "dávamos", "davamos", "deram", "dei", "deu", "damos", "deem", "peço", "peco", "pedes", "pedia", "pedíamos", "pediamos", "pediram", "pedi", "pediu", "pedimos", "peçam", "pecam", "traga", "trago", "trazes", "trazia", "trouxeram", "trouxe", "trouxemos", "tragam", "leva", "levo", "levas", "levava", "levaram", "levei", "levou", "levamos", "levem", "manda", "mando", "mandas", "mandava", "mandaram", "mandei", "mandou", "mandamos", "mandem", "chamou", "chamaram", "chamei", "chamamos", "convidou", "convidaram", "convidei", "convidamos", "ajudou", "ajudaram", "ajudei", "ajudamos", "curou", "curaram", "curei", "curamos", "matou", "mataram", "matei", "matamos", "puxou", "puxaram", "puxei", "puxamos", "morreu", "morreram", "morremos", "reviveu", "reviveram", "revivi", "revivemos", "ressuscitou", "ressuscitaram", "levantei", "levantou", "levantaram", "levantamos", "caiu", "caíram", "cairam", "caí", "cai", "caímos", "caimos", "fugiu", "fugiram", "fugi", "fugimos", "correu", "correram", "corri", "corremos", "parou", "pararam", "parei", "paramos", "andou", "andaram", "andei", "andamos", "ficou", "fiquei", "ficamos", "voltou", "voltei", "voltamos", "chegando", "saindo", "entrando", "voltando", "ficando", "esperando", "ajudando", "matando", "puxando", "curando", "morrendo", "revivendo", "levantando", "caindo", "fugindo", "correndo", "andando", "falando", "jogando", "farmando", "upando", "grindando", "looteando", "rollando", "tankando", "healando", "farma", "farmar", "farmou", "farmei", "upa", "upar", "upou", "upei", "loota", "lootar", "lootou", "lootei", "rolla", "rollar", "rollou", "rollei", "rola", "rolar", "rolou", "rolei", "stackar", "stackou", "tanka", "tankar", "tankou", "heala", "healar", "healou", "dpsa", "rusha", "rushar", "rushou", "wipou", "wipamos", "wipei", "resetou", "reseta", "resetar", "resetamos", "summona", "summonar", "summonou", "invocou", "invoca", "invocar", "buffa", "buffar", "buffou", "dispela", "dispelar", "dispelou", "interrupta", "interrompe", "interromper", "interrompeu", "silencia", "silenciar", "silenciou", "atordoa", "atordoar", "atordoou", "provoca", "provocar", "provocou", "agrupa", "agrupar", "agrupou", "espalha", "espalhar", "espalhou", "junta", "juntar", "juntou", "juntamos", "separa", "separar", "separou", "afasta", "afastar", "afastou", "aproxima", "aproximar", "aproximou", "encosta", "encostar", "encostou", "esconde", "esconder", "escondeu", "aparece", "aparecer", "apareceu", "some", "sumir", "sumiu", "procura", "procurar", "procurou", "procurei", "acha", "achar", "encontra", "encontrar", "encontrou", "perde", "perder", "ganha", "ganhar", "precisava", "precisavam", "precisei", "precisamos", "precisando", "querendo", "podendo", "sabendo", "fazendo", "dizendo", "vendo", "dando", "pedindo", "trazendo", "levando", "mandando", "chamando", "convidando", "pensando", "achando", "olhando", "escutando", "ouvindo", "olha", "olhem", "escuta", "escutem", "ouve", "ouvem", "pensa", "pensem", "achem", "acredita", "acredito", "acreditam", "entende", "entendem", "entendendo", "entendeu", "entenderam", "entendi", "entendemos", "conhece", "conhecem", "conhecendo", "conheceu", "conheci", "conhecemos", "lembra", "lembram", "lembrando", "lembrou", "lembrei", "lembramos", "esquece", "esquecem", "esquecendo", "esqueceu", "esqueci", "gosta", "gostam", "gostando", "gostou", "gostei", "gostamos", "odeia", "odeiam", "odiando", "odiou", "odiei", "ama", "amam", "amando", "amou", "amei", "adora", "adoram", "adorando", "adorou", "adorei", "prefere", "preferem", "preferindo", "preferiu", "preferi", "preferimos", "tentando", "tenta", "tentam", "tentou", "tentei", "tentamos", "consegue", "conseguem", "conseguindo", "conseguiu", "consegui", "conseguimos", "começa", "comeca", "começam", "comecam", "começando", "comecando", "começou", "comecou", "comecei", "começamos", "comecamos", "termina", "terminam", "terminando", "terminou", "terminei", "terminamos", "acaba", "acabam", "acabando", "acabou", "acabei", "acabamos", "continua", "continuam", "continuando", "continuou", "continuei", "continuamos", "para", "parem", "parando", "segue", "seguem", "seguindo", "seguiu", "segui", "seguimos", "volta", "voltem", "fica", "fiquem", "saiam", "entra", "entrem", "entrou", "entrei", "entramos", "sobem", "subi", "descem", "desci", "corre", "corram", "anda", "andem", "voam", "voando", "voou", "voei", "voamos", "nada", "nadam", "nadando", "nadou", "nadei", "nadamos", "monta", "montam", "montando", "montou", "montei", "montamos", "desmonta", "desmontar", "desmontou", "equipa", "equipar", "equipou", "equipei", "desequipa", "desequipar", "trocou", "troquei", "trocamos", "troca", "trocam", "trocando", "vende", "vendem", "vendendo", "vendi", "vendemos", "compra", "compram", "comprando", "comprei", "compramos", "paga", "pagam", "pagando", "pagou", "paguei", "pagamos", "custa", "custam", "custando", "custou", "custei", "vale", "valem", "valendo", "valeu", "valemos", "ganham", "ganhando", "ganhamos", "perdem", "perdendo", "perdemos", "empata", "empatar", "empatou", "empatamos", "mata", "matam", "morre", "morrem", "cura", "curam", "revivem", "ressuscita", "ressuscitam", "ressuscitando", "ressuscitei", "ressuscitamos", "levanta", "levantam", "caem", "foge", "fogem", "apanha", "apanham", "apanhando", "apanhou", "apanhei", "apanhamos", "bate", "batem", "batendo", "bateu", "bati", "batemos", "acerta", "acertam", "acertando", "acertou", "acertei", "acertamos", "erra", "erram", "errando", "errou", "errei", "erramos", "desvia", "desviar", "desviou", "bloqueia", "bloquear", "bloqueou", "defende", "defender", "defendeu", "defendi", "defendemos", "ataca", "atacar", "atacou", "ataquei", "atacamos", "protege", "proteger", "protegeu", "protegi", "protegemos", "escudo", "escudos", "armadura", "armaduras", "arma", "armas", "espada", "espadas", "machado", "machados", "adaga", "adagas", "cajado", "cajados", "arco", "arcos", "elmo", "elmos", "peitoral", "peitorais", "calça", "calca", "calças", "calcas", "bota", "botas", "luva", "luvas", "cinto", "cintos", "anel", "anéis", "aneis", "colar", "colares", "capa", "capas", "ombreira", "ombreiras", "bracelete", "braceletes", "pocao", "poções", "pocoes", "poção", "frasco", "frascos", "comida", "comidas", "bebida", "bebidas", "bandagem", "bandagens", "ouro", "pratas", "cobre", "moedas", "moeda", "preço", "preco", "preços", "precos", "desconto", "descontos", "barato", "barata", "caro", "cara", "grátis", "gratis", "gratuito", "gratuita", "trocas", "leilão", "leilao", "leilões", "leiloes", "banco", "bancos", "correio", "correios", "cidade", "cidades", "vila", "vilas", "aldeia", "aldeias", "castelo", "castelos", "torre", "torres", "ponte", "pontes", "estrada", "estradas", "caminho", "caminhos", "floresta", "florestas", "montanha", "montanhas", "rio", "rios", "lago", "lagos", "caverna", "cavernas", "masmorra", "masmorras", "raide", "raides", "chefe", "chefes", "chefão", "chefao", "chefões", "chefoes", "monstro", "monstros", "inimigo", "inimigos", "aliado", "aliados", "amigo", "amigos", "amiga", "amigas", "jogador", "jogadores", "jogadora", "grupo", "grupos", "guilda", "guildas", "clã", "cla", "clãs", "clas", "time", "times", "equipe", "equipes", "tanque", "tanques", "curandeiro", "curandeiros", "curandeira", "dano", "danos", "curas", "guerreiro", "guerreiros", "paladino", "paladinos", "caçador", "cacador", "caçadores", "cacadores", "ladino", "ladinos", "sacerdote", "sacerdotes", "xamã", "xama", "xamãs", "xamas", "mago", "magos", "bruxo", "bruxos", "druida", "druidas", "cavaleiro", "cavaleiros", "missão", "missao", "missões", "missoes", "tarefa", "tarefas", "objetivo", "objetivos", "recompensa", "recompensas", "saque", "saques", "tesouro", "tesouros", "chave", "chaves", "porta", "portas", "portão", "portao", "portões", "portoes", "baú", "bau", "baús", "baus", "nível", "nivel", "níveis", "niveis", "experiência", "experiencia", "ponto", "pontos", "talento", "talentos", "habilidade", "habilidades", "feitiço", "feitico", "feitiços", "feiticos", "magia", "magias", "vida", "vidas", "energia", "energias", "fúria", "furia", "raiva", "foco", "focos", "maldição", "maldicao", "maldições", "maldicoes", "veneno", "venenos", "doença", "doenca", "doenças", "doencas", "fogo", "fogos", "gelo", "gelos", "raio", "raios", "sombra", "sombras", "luz", "luzes", "natureza", "naturezas", "sagrado", "sagrada", "profano", "profana", "arcano", "arcana", "elementais", "critico", "criticos", "crítico", "críticos", "acerto", "acertos", "esquiva", "esquivas", "bloqueio", "bloqueios", "velocidade", "velocidades", "distância", "distancia", "distâncias", "distancias", "alcance", "alcances", "área", "áreas", "alvo", "alvos", "ameaça", "ameaca", "ameaças", "ameacas", "agro", "agros", "provocação", "provocacao", "provocações", "provocacoes", "interrupção", "interrupcao", "interrupções", "interrupcoes", "silêncio", "silencio", "silêncios", "silencios", "atordoamento", "atordoamentos", "medo", "medos", "enraizamento", "enraizamentos", "lentidão", "lentidao", "lentidões", "lentidoes", "limpeza", "limpezas", "purificação", "purificacao", "purificações", "purificacoes", "pronto", "prontos", "pronta", "prontas", "preparado", "preparados", "preparada", "preparadas", "cansados", "cansadas", "ocupados", "ocupadas", "livre", "livres", "cheia", "cheio", "cheios", "cheias", "vazio", "vazios", "vazia", "vazias", "forte", "fortes", "fraco", "fracos", "fraca", "fracas", "rápido", "rapido", "rápidos", "rapidos", "rápida", "rapida", "rápidas", "rapidas", "lento", "lentos", "lenta", "lentas", "grande", "grandes", "pequeno", "pequenos", "pequena", "pequenas", "enorme", "enormes", "gigante", "gigantes", "novo", "novos", "nova", "novas", "velho", "velhos", "velha", "velhas", "antigo", "antigos", "antiga", "antigas", "bom", "bons", "boa", "boas", "ruim", "ruins", "melhor", "melhores", "pior", "piores", "ótimo", "otimo", "ótimos", "otimos", "ótima", "otima", "ótimas", "otimas", "péssimo", "pessimo", "péssimos", "pessimos", "péssima", "pessima", "péssimas", "pessimas", "perfeito", "perfeitos", "perfeita", "perfeitas", "difíceis", "dificeis", "fáceis", "faceis", "simples", "possível", "possivel", "possíveis", "possiveis", "impossível", "impossivel", "impossíveis", "impossiveis", "provável", "provavel", "prováveis", "provaveis", "certo", "certos", "certa", "certas", "errado", "errados", "errada", "erradas", "verdadeiro", "verdadeira", "falso", "falsa", "feliz", "felizes", "triste", "tristes", "bravo", "bravos", "brava", "bravas", "calmo", "calmos", "calma", "calmas", "nervoso", "nervosos", "nervosa", "nervosas", "preocupado", "preocupados", "preocupada", "preocupadas", "confuso", "confusos", "confusa", "confusas", "perdidos", "perdidas", "sozinho", "sozinhos", "sozinha", "sozinhas", "junto", "juntos", "juntas", "separado", "separados", "perto", "longe", "dentro", "fora", "cima", "baixo", "frente", "trás", "tras", "esquerda", "direita", "norte", "sul", "leste", "oeste", "aqui", "ali", "lá", "la", "cá", "ca", "acolá", "acola", "distante", "distantes", "próximo", "proximo", "próximos", "proximos", "próxima", "proxima", "próximas", "proximas", "antes", "depois", "agora", "já", "ja", "ainda", "sempre", "nunca", "talvez", "quem", "sabe", "hoje", "ontem", "amanhã", "amanha", "anteontem", "cedo", "tarde", "noite", "manhã", "manha", "madrugada", "segunda", "terça", "terca", "quarta", "quinta", "sexta", "sábado", "sabado", "domingo", "semana", "semanas", "mês", "mes", "meses", "ano", "anos", "hora", "horas", "minuto", "minutos", "segundo", "segundos", "dia", "dias", "obrigado", "obrigada", "brigado", "brigada", "desculpa", "desculpe", "perdão", "perdao", "licença", "licenca", "parabéns", "parabens", "felicidades", "sorte", "azar", "sucesso", "fracasso", "vitória", "vitoria", "derrotas", "derrota", "bem-vindo", "bem-vinda", "bem-vindos", "bem-vindas", "adeus", "tchau", "até", "ate", "logo", "mais", "galera", "pessoal", "gente", "turma", "rapaziada", "molecada", "gurizada", "beleza", "blz", "tranquilo", "tranquila", "suave", "demorou", "fechou", "combinado", "massa", "caramba", "nossa", "eita", "opa", "ué", "ue", "hmm", "ahã", "aha", "aham", "tanto", "faz", "qualquer", "um", "pois", "né", "ne", "então", "entao", "tá", "ta", "tô", "to", "tava", "indo", "vindo", "preciso", "consigo", "volto", "espera", "aí", "ai", "pouco", "dois", "cadê", "cade", "onde", "como", "chega", "funciona", "por", "que", "porque", "pra", "quanto", "quantos", "quantas", "qual", "quais", "são", "sao", "tem", "vaga", "lugar", "espaço", "espaco", "falta", "faltam", "sobra", "sobram", "sobrando", "ir", "entrar", "participar", "chama", "convida", "eu", "ajuda", "não", "nao", "puxa", "puxar", "matar", "correr", "sair", "vem", "todo", "mundo", "todos", "ninguém", "ninguem", "vivo", "sem", "pouca", "muita", "morto", "caído", "caido", "foca", "da", "daí", "dai", "de", "atrás", "atras", "na", "comigo", "desse", "pegar", "pega", "você", "voce", "esse", "essa", "mim", "compro", "graça", "graca", "muito", "aceita", "prata", "jogo", "pela", "atraso", "cheguei", "demora", "dormir", "descansar", "comer", "tomar", "banho", "tu",
    };

    // Palavras EN/ES ambiguas: presenca veta o "ja em portugues" (R8),
    // senao "need dps top show" / "what time" / "para el grupo" eram
    // filtrados como pt-BR. Portugues inconfundivel desliga o veto.
    private static readonly HashSet<string> AmbiguousVeto = new(StringComparer.Ordinal)
    { "some", "revive", "to", "time", "logo", "ai", "um", "da", "na", "de", "por", "que", "como", "para", "dps", "show", "top", "legal", "sim", "favor", "pronto", "feliz", "vida", "morte", "cura", "dano", "calma", "tranquilo", "suave", "gente", "grupo", "ajuda", "vamos", "sempre", "nunca", "antes", "hora", "semana", "todo", "todos", "cada", "sobre", "entre", "dia", "tarde", "grande", "lento", "rapido", "triste", "bravo", "falso", "confuso", "preocupado", "ocupado", "cansado", "perdido", "complicado", "dificil", "facil", "estava", "esta", "estamos", "queria", "podia", "sabia", "ia", "fui", "vi", "vimos", "damos", "pedimos", "traga", "trago", "manda", "mata", "espera", "preciso", "consigo", "funciona", "lugar", "falta", "ir", "entrar", "participar", "matar", "correr", "mundo", "vivo", "morto", "caido", "tu", "compro", "demora", "dormir", "descansar", "comer", "tomar", "segundo", "minuto", "mes", "ano", "domingo", "sabado", "sexta", "quinta", "segunda", "norte", "oeste", "frente", "dentro", "sabe", "tanto", "normal", "come", "data", "base", "area", "solo", "total", "final", "casa", "fala", "luta", "massa" };
    private static readonly HashSet<string> UltraPtWords = new(StringComparer.Ordinal)
    { "você", "voce", "obrigado", "obrigada", "não", "nao", "então", "entao", "alguém", "alguem", "amanhã", "amanha", "missão", "missao", "guilda", "ninguém", "ninguem", "masmorra", "curandeiro", "bora", "valeu", "tchau", "galera", "beleza", "blz", "vlw", "salve", "eai", "eae", "falae", "opa", "desculpa", "desculpe", "parabens", "parabéns", "saudade", "saudades", "licenca", "licença", "entendi", "combinado", "fechou", "demorou", "socorro", "convida", "puxa", "caiu", "morri", "sobe", "desce", "chegou", "saiu", "estou", "tenho", "quero", "posso", "sei", "vou", "foi", "vem", "oi", "ola", "olá", "tbm", "hj", "agr", "qnd", "mt", "mto", "brigado", "brigada", "flw", "tmj", "pfv", "obg" };

    /// <summary>
    /// O texto (já sem marcações do WoW) parece português? Conta palavras
    /// portuguesas distintas e acentos. Critério (minWords = limiar do R8):
    /// palavra forte sozinha, OU ≥ minWords palavras PT, OU ≥1 palavra PT com
    /// acento forte (ã/õ/ç), OU ≥1 palavra PT com ≥2 acentos comuns.
    /// Inglês normal ("LFM ICC 25 need tank, pst", "don't", "can't") não tem
    /// nenhuma dessas palavras/acentos e nunca é barrado aqui.
    /// </summary>
    // ---- Turco de entrada: caracteres exclusivos (ğ/ş/İ/ı) ou palavras
    // turcas comuns. Sem isso, turco num servidor ingles entrava com
    // origem forcada EN (servico devolve igual) e ainda podia cair no
    // detector de portugues pelo "ç" (acento forte pt, comum em turco).
    private static readonly HashSet<string> TurkishWords = new(StringComparer.Ordinal)
    {
        "bir","çok","cok","için","icin","değil","degil","merhaba","selam",
        "teşekkür","tesekkur","ederim","nasılsın","nasilsin","iyiyim","evet",
        "hayır","hayir","tamam","lütfen","lutfen","arkadaş","arkadas",
        "arkadaşlar","arkadaslar","gel","gelin","gidiyoruz","bekle","bekleyin",
        "yardım","yardim","istiyorum","istiyor","lazım","lazim","var","yok",
        "şimdi","simdi","sonra","önce","once","bugün","bugun","yarın","yarin",
        "nerede","neden","nasıl","nasil","hangi","kaç","kac","kim","sen","ben",
        "biz","siz","onlar","ama","çünkü","cunku","veya","hem","daha","en",
        "güzel","guzel","iyi","kötü","kotu","hızlı","hizli","yavaş","yavas",
        "öldüm","oldum","ölüyorum","canım","canim","başlıyoruz","basliyoruz",
        "hazır","hazir","hazırız","haziriz","katıl","katil","davet","grup",
        "zindan","görev","gorev","altın","altin","para","satıyorum","satiyorum",
        "alıyorum","aliyorum","fiyat","ucuz","pahalı","pahali","görüşürüz",
        "gorusuruz","günaydın","gunaydin","akşamlar","aksamlar","kolay","gelsin",
    };

    public static bool LooksTurkish(string plain)
    {
        if (string.IsNullOrWhiteSpace(plain)) return false;
        var lower = plain.ToLowerInvariant();
        // ğ/ş/İ/ı nao existem em pt/en/es: um basta.
        if (lower.IndexOfAny(new[] { 'ğ', 'ş', 'ı', 'İ' }) >= 0) return true;
        var hits = 0;
        foreach (Match m in ReWord.Matches(lower))
        {
            var w = m.Value.Trim('\'');
            if (TurkishWords.Contains(w) && ++hits >= 2) return true;
        }
        return false;
    }

    /// <summary>
    /// O texto parece ingles? 2+ palavras inglesas comuns (lista
    /// EnglishWords, a mesma da qualidade da saida), sem ser turco nem
    /// portugues inconfundivel. Usado na entrada bidirecional EN&lt;-&gt;TR:
    /// ingles de entrada vira turco, turco de entrada vira ingles.
    /// </summary>
    public static bool LooksEnglish(string plain)
    {
        if (string.IsNullOrWhiteSpace(plain)) return false;
        if (LooksTurkish(plain)) return false;
        var hits = 0;
        foreach (Match m in ReWord.Matches(plain.ToLowerInvariant()))
        {
            var w = m.Value.Trim('\'');
            if (EnglishWords.Contains(w) && ++hits >= 2) return true;
        }
        return false;
    }


    // ---- Espanhol de entrada: no servidor ingles, gente falando
    // espanhol no World entrava com origem forcada EN (servico devolve
    // igual ou traduz mal) e ainda podia cair no detector de portugues
    // (muitas palavras iguais). Detecta pelo "n com til" / sinais
    // invertidos (nao existem em pt/en), palavra espanhola
    // inconfundivel sozinha (hola/gracias/necesito...) ou 2+ palavras
    // espanholas com pelo menos 1 inconfundivel. Palavra compartilhada
    // com portugues (grupo/ayuda/vamos/estamos...) sozinha nunca
    // dispara, para nao roubar mensagem em portugues.
    private static readonly HashSet<string> SpanishStrong = new(StringComparer.Ordinal)
    {
        "hola","gracias","adiós","adios","buenas","noches","días","necesito","necesitamos","necesita","necesitan",
        "buscamos","busco","alguien","nadie","mañana","manana","hermandad",
        "mazmorra","curandero","sanador","invítame","invitame","ayúdame",
        "ayudame","entonces","también","tambien","donde","dónde","cuando",
        "cuándo","quien","quién","cuanto","cuánto","mucho","mucha","muchos",
        "muchas","pero","sin","los","las","del","estoy","están","estan",
        "soy","eres","tengo","tienes","tiene","tenemos","tienen",
        "quiero","quieres","quiere","queremos","puedo","puedes","puede",
        "pueden","hacer","hago","haces","hace","hacemos","hacen","jugar",
        "oye","mira","escucha","dime","dice","dicen","voy","vas","va","van",
        "venir","vengo","vienes","viene","vienen","salir","salgo","sales",
        "sale","llegar","llego","llega","llegamos","quedar","quedo","queda",
        "sigo","sigue","volver","vuelvo","vuelve","volvemos",
        "morir","muero","muere","morimos","revivir","resucitar","huir",
        "daño","dano","peligro","pequeño","pequeno","nuevo","viejo",
        "primero","mejor","peor","lleno","vacío","vacio","listo","lista",
        "bueno","buena","buenos","buenas","saludos","porfa","venga","dale",
        "botín","botin","invitar","invita","inviten","ayudar",
        "esperen","vengan","maten","cuidado","perdón","perdon","felicidades",
        "hasta","luego","nosotros","vosotros","ellos","ellas","usted",
        "ustedes","esto","eso","aquí","aqui","allí","alli","ahora","hoy",
        "ayer","siempre","nunca","también","tampoco","muy","más","mas",
        "bien","mal","sí","si","no","porque","para","con","una",
        "unos","unas","el","la","lo","en","de","que","es","se","me","te",
        "nos","mi","tu","su","al","como","pero","ya","esta","estos",
        "estas","ese","esa","esos","esas","todo","toda","todos","todas",
        "otro","otra","otros","otras","mismo","misma","cada","sobre",
        "entre","antes","después","despues","durante","mientras","aunque",
        "grupo","ayuda","vamos","estamos","tanque","hora","semana","dia",
        "tarde","noche","gente","favor","pronto","feliz","vida","muerte",
        "cura","calma","tranquilo","espera","preciso","funciona","lugar",
        "falta","mundo","vivo","muerto","casa","come","solo","total",
        "final","normal","grande","lento","triste","falso","confuso",
        "ocupado","cansado","perdido","complicado","difícil","dificil",
        "fácil","facil","estaba","esta","queria","podia","sabia","fui",
        "vimos","damos","manda","mata","compro","demora","dormir","comer",
        "tomar","segundo","minuto","mes","ano","año","domingo","sábado",
        "sabado","viernes","jueves","miércoles","miercoles","martes",
        "lunes","norte","sur","oeste","frente","dentro","fuera",
        "arriba","abajo","izquierda","derecha","cerca","lejos","junto",
        "juntos","separado","amiga","amigos","jugador","jugadores",
        "guerrero","paladín","paladin","cazador","pícaro","picaro",
        "chamán","chaman","mago","brujo","druida","caballero",
        "misión","mision","tarea","objetivo","tesoro","llave",
        "puerta","punto","puntos","habilidad",
        "hechizo","magia","energía","rabia","foco",
        "maldición","maldicion","veneno","enfermedad","fuego","hielo",
        "rayo","luz","naturaleza","sagrado","profano","arcano",
        "crítico","esquiva","bloqueo","velocidad",
        "distancia","área","area","objetivo","amenaza","agro",
        "provocación","provocacion","interrupción","interrupcion",
        "miedo","raíz","lentitud","limpieza","preparado",
        "libre","rápido","rapido","lento",
        "enorme","gigante","antiguo","bueno","malo","óptimo","optimo",
        "pésimo","pesimo","perfecto","simple","posible","imposible",
        "probable","cierto","errado","verdadero","falso","triste","bravo",
        "calmo","preocupado","confuso","suerte",
        "éxito","exito","fracaso","bienvenido",
        "bienvenida","chao","cuídate","cuidate","ánimo","animo","vamos",
        "órale","orale","ándale","andale","sale","órale","che","tío","tio",
        "tía","tia","guay","mola","venga","hala","ea","bah","uf",
    };
    // Inconfundiveis: sozinhas ja denunciam espanhol (nao sao pt/en).
    private static readonly HashSet<string> SpanishUltra = new(StringComparer.Ordinal)
    {
        "hola","gracias","adiós","adios","noches","días","necesito","necesitamos","necesita","necesitan","buscamos",
        "alguien","nadie","mañana","hermandad","mazmorra","curandero",
        "sanador","invítame","invitame","ayúdame","ayudame","entonces",
        "también","tambien","dónde","cuándo","quién","cuánto","donde","cuando","quien","cuanto","necesita","necesitan","mucho",
        "pero","los","las","del","estoy","están","estan","soy","eres",
        "tengo","tienes","tiene","tenemos","tienen","quiero",
        "quieres","quiere","queremos","puedo","puedes","puede","pueden",
        "hacer","hago","haces","hace","hacemos","hacen","jugar","oye",
        "mira","escucha","dime","dice","dicen","voy","vas","van","venir",
        "vengo","vienes","viene","vienen","salir","salgo","sales","sale",
        "llegar","llego","llega","llegamos","quedar","quedo","queda",
        "sigo","sigue","volver","vuelvo","vuelve","volvemos",
        "morir","muero","muere","morimos","revivir","resucitar","huir",
        "daño","pequeño","pequeno","nuevo","viejo","primero","mejor",
        "peor","lleno","vacío","vacio","listo","bueno","buena","buenos",
        "saludos","porfa","venga","botín","botin","invitar",
        "invita","inviten","ayudar","esperen","vengan","maten","perdón",
        "perdon","hasta","luego","nosotros","vosotros","ellos","ellas",
        "usted","ustedes","esto","eso","aquí","allí","alli","ahora","hoy",
        "ayer","tampoco","muy","más","bien","sí","año","viernes",
        "jueves","miércoles","miercoles","martes","lunes","sur",
        "fuera","arriba","abajo","izquierda","derecha","cerca","lejos",
        "jugador","jugadores","guerrero","paladín","cazador",
        "pícaro","picaro","chamán","chaman","brujo","caballero",
        "misión","mision","tarea","tesoro","llave","puerta",
        "punto","habilidad","hechizo",
        "energía","rabia","maldición","maldicion",
        "enfermedad","fuego","hielo","rayo","naturaleza",
        "crítico","bloqueo","velocidad",
        "amenaza","provocación","interrupción","miedo","raíz",
        "lentitud","limpieza","suerte","éxito","exito","fracaso",
        "bienvenido","bienvenida","cuídate","cuidate","ánimo",
        "órale","orale","ándale","andale","tío","tio","guay","mola",
    };

    public static bool LooksSpanish(string plain)
    {
        if (string.IsNullOrWhiteSpace(plain)) return false;
        if (LooksTurkish(plain)) return false;
        var lower = plain.ToLowerInvariant();
        // n com til e sinais invertidos nao existem em pt/en: um basta.
        if (lower.IndexOfAny(new[] { 'ñ', '¿', '¡' }) >= 0) return true;
        var hits = new HashSet<string>(StringComparer.Ordinal);
        var ultra = false;
        foreach (Match m in ReWord.Matches(lower))
        {
            var w = m.Value.Trim('\'');
            if (SpanishStrong.Contains(w)) hits.Add(w);
            if (SpanishUltra.Contains(w)) ultra = true;
        }
        // "hola"/"gracias" sozinhos traduzem; frase espanhola comum
        // precisa de 2+ palavras com 1 inconfundivel, senao portugues
        // com palavra compartilhada (grupo/ayuda/vamos) era roubado.
        if (hits.Count == 1 && ultra &&
            (hits.Contains("hola") || hits.Contains("gracias") ||
             hits.Contains("adiós") || hits.Contains("adios") ||
             hits.Contains("necesito") || hits.Contains("buscamos") ||
             hits.Contains("alguien") || hits.Contains("nadie") ||
             hits.Contains("hermandad") || hits.Contains("mazmorra")))
            return true;
        return ultra && hits.Count >= 2;
    }

    public static bool LooksPortuguese(string plain, int minWords, out string detail)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        var strongWord = false;
        var ambig = 0;
        var ultra = false;
        foreach (Match m in ReWord.Matches(plain ?? string.Empty))
        {
            var w = m.Value.Trim('\'').ToLowerInvariant();
            if (AmbiguousVeto.Contains(w)) ambig++;
            if (UltraPtWords.Contains(w)) ultra = true;
            if (w.Length < 2) continue;
            if (PtWords.Contains(w)) words.Add(w);
            if (StrongPtWords.Contains(w)) strongWord = true;
        }
        var strongAccents = 0;
        var commonAccents = 0;
        foreach (var ch in (plain ?? string.Empty).ToLowerInvariant())
        {
            if (StrongPtAccents.IndexOf(ch) >= 0) strongAccents++;
            else if (CommonAccents.IndexOf(ch) >= 0) commonAccents++;
        }
        if (LooksTurkish(plain ?? string.Empty)) { detail = "turco (veto)"; return false; }
        if (LooksSpanish(plain ?? string.Empty)) { detail = "espanhol (veto)"; return false; }
        detail = $"palavras PT={words.Count}, acentos fortes(ãõç)={strongAccents}, " +
                 $"acentos comuns={commonAccents}, ambiguas EN/ES={ambig}";
        if (ambig > 0 && !ultra && strongAccents == 0) return false;
        if (strongWord) return true;
        if (words.Count >= Math.Max(1, minWords)) return true;
        if (words.Count >= 1 && strongAccents >= 1) return true;
        if (words.Count >= 1 && commonAccents >= 2) return true;
        return false;
    }

    /// <summary>
    /// Qualidade da tradução de SAÍDA (pt-BR → inglês): aceita inglês normal,
    /// inclusive apóstrofos/contrações (don't, can't, it's) e as abreviações
    /// do WoW (LFM/WTS/pst); rejeita se o modelo devolveu texto ainda em
    /// português (mesmos marcadores do R8), chinês/CJK, ou vazio. Rejeitar
    /// aqui faz o ProxyServer enviar o original em vez de uma "tradução"
    /// que continua em português — e não grava isso no cache.
    /// </summary>
    // Palavras inglesas comuns: presença forte indica saída já em inglês.
    private static readonly HashSet<string> EnglishWords = new(StringComparer.Ordinal)
    {
        "the","you","your","what","do","does","did","use","using","used","to",
        "translate","say","says","said","speak","speaking","program","how",
        "why","when","where","who","is","are","was","were","i","me","my",
        "we","they","he","she","it","this","that","with","for","and","or",
        "not","can","could","would","should","please","thanks","thank","need",
        "want","go","going","come","here","there","now","just","like","know",
        "merry","christmas","happy","new","year","too","birthday","holidays",
        "good","morning","night","luck","congrats","everyone","guys","all",
        // Verbos/substantivos comuns da saída ("vou testar aqui pra ver se
        // deu certo o seu idioma" -> "I'll test here to see if your
        // language worked"): sem eles o inglês dominante não era contado
        // e a qualidade reprovava tradução boa (Q1, saía o original).
        "test","testing","try","trying","see","if","language","worked","sure","idk","tho","noise","have","has","talking",
        "working","works","right","correct","let","will","going","check",
        "whether","out","fine","ok","okay","well","really","very","much",
        "also","then","than","because","but","about","into","over","after",
        "before","again","still","already","yet","even","only","own",
        "same","other","another","thing","things","way","time","day",
        "people","man","woman","friend","friends","help","wait","look",
        "looking","come","coming","get","got","make","made","take","give",
        "find","tell","work","call","feel","become","leave","put","mean",
        "keep","begin","seem","talk","turn","start","show","hear","play",
        "run","move","live","bring","happen","write","sit","stand","lose",
        "pay","meet","continue","learn","change","lead","understand",
        "watch","follow","stop","create","speak","read","allow","add",
        "spend","grow","open","walk","win","teach","offer","remember",
        "consider","appear","buy","serve","die","send","build","stay",
        "fall","cut","reach","kill","remain","suggest","raise","pass",
        "sell","require","report","decide","pull","return","explain",
        "hope","develop","carry","break","receive","agree","support",
        "hit","produce","eat","cover","catch","draw","choose","cause",
        "point","listen","realize","place","close","involve","seek",
        "throw","experience","identify","prepare","succeed","suffer",
        "join","finish","throw","answer","question","problem","idea",
        "word","words","name","part","place","case","week","company",
        "system","program","group","number","night","point","home",
        "water","room","mother","area","money","story","fact","month",
        "lot","right","study","book","eye","job","business","issue",
        "side","kind","head","house","service","friend","father","power",
        "hour","game","line","end","member","law","car","city",
        "community","name","team","minute","kid","body","information",
        "back","parent","face","others","level","office","door","health",
        "person","art","war","history","party","result","change",
        "morning","reason","research","girl","boy","moment","air",
        "teacher","force","education","love","human","nature","music",
    };
    // Existem em inglês E português: sozinhas não denunciam português.
    private static readonly HashSet<string> AmbiguousEnPt = new(StringComparer.Ordinal)
    {
        "some","revive","via","show","top","legal","sim","para","dano","cura","normal","morte",
        "casa","come","luta","fala","data","base","area","solo","total","final",
        // "to"/"time" são inglês comum (e "tô"/"time" em pt): contar como
        // português barrava "I'll test here to see..." no Q1.
        "to","time","logo","ai","um","da","na","de","por","que","como",
        "dps","favor","pronto","feliz","vida","calma","gente","grupo",
        "ajuda","vamos","hora","semana","todo","todos","cada","sobre",
        "entre","dia","tarde","grande","triste","bravo","falso","espera",
        "preciso","funciona","lugar","falta","mundo","vivo","morto","tu",
    };

    public static bool IsAcceptableOutgoingEnglish(string? translated, out string reason)
    {
        var plain = RePlaceholder.Replace(StripWoWMarkup(translated ?? string.Empty),
            string.Empty);
        if (string.IsNullOrWhiteSpace(plain))
        {
            reason = "tradução vazia";
            return false;
        }
        if (ReCjk.IsMatch(plain))
        {
            reason = "tradução contém caracteres CJK (modelo respondeu em chinês)";
            return false;
        }
        if (LooksPortuguese(plain, minWords: 2, out var detail))
        {
            // Inglês dominante com 1 palavra ambígua (via/show/top/legal/sim/
            // para existem nos dois idiomas) não é português: ex. "what do
            // you use to translate what you say" não pode cair no Q1.
            var enHits = 0; var ptHits = 0;
            foreach (Match m in ReWord.Matches(plain))
            {
                var w = m.Value.Trim('\'').ToLowerInvariant();
                if (EnglishWords.Contains(w)) enHits++;
                if (PtWords.Contains(w) && !AmbiguousEnPt.Contains(w)) ptHits++;
            }
            // Inglês dominante basta: 2+ palavras inglesas e mais inglês
            // que português inconfundível. O limiar antigo (>=3 e pt<=1,
            // com lista EN curta) reprovava tradução boa e o personagem
            // falava o original em português (caso Q1 "vou testar aqui
            // pra ver se deu certo o seu idioma").
            if (enHits >= 2 && enHits > ptHits)
            {
                reason = "";
                return true;
            }
            reason = $"tradução ainda parece português ({detail}, inglês={enHits})";
            return false;
        }
        reason = "";
        return true;
    }

    // ---- 频道标签：插件 Lua 补丁在文本前加 \1<频道>\1，控制台无条件剥离并据此过滤 ----
    // [A-Z0-9_]：外发翻译用 PT2EN 作频道名（含数字；旧 ZH2EN ainda é aceito no ProxyServer)
    private static readonly Regex ReChannelTag =
        new(@"^\x01([A-Z0-9_:]+)\x01", RegexOptions.Compiled);

    /// <summary>
    /// 解析并剥离频道标签前缀（\1CH\1）。无论频道过滤开关与否都必须剥离——
    /// 标签是控制台内部协议，绝不能进模型、进缓存、进游戏。
    /// </summary>
    /// <returns>频道名（如 GUILD）；无标签返回 null。</returns>
    public static string? ParseChannelTag(string content, out string stripped)
    {
        content ??= string.Empty;
        var m = ReChannelTag.Match(content);
        if (m.Success)
        {
            stripped = content[m.Length..];
            return m.Groups[1].Value;
        }
        stripped = content ?? string.Empty;
        return null;
    }

    /// <summary>
    /// 频道过滤判定（C0-C8）。命中关闭的频道返回"已过滤"决策，放行返回 null。
    /// 在内部质检规则（R0/R7/R8）之前执行：频道不要的消息连内容判定都不必做。
    /// </summary>
    public static FilterDecision? CheckChannel(string? channel, AppConfig cfg)
    {
        if (!cfg.ChannelFilterEnabled) return null;
        // Aviso de raide segue a chave do canal Raide (C6).
        if (channel == "RAID_WARNING") channel = "RAID";

        if (channel == null)
        {
            return cfg.ChannelUntagged ? null : new FilterDecision(
                true, "C0", "sem tag de canal",
                "pedido sem tag de canal (Lua antigo ou tradução de saída), pulado pela regra de canal sem tag");
        }

        // 自定义频道按编号归类（v46 驱动上报 CHANNEL:编号）：综合（含世界）/
        // 本地防务/其他自定义。无编号的旧式 CHANNEL 归其他自定义。
        if (channel.StartsWith("CHANNEL", StringComparison.Ordinal))
        {
            var numText = channel.Length > 7 ? channel[8..] : "";
            var hasNum = int.TryParse(numText, out var num);
            if (hasNum && NumListContains(cfg.ChannelSynthNums, num))
                return cfg.ChannelSynth ? null : new FilterDecision(
                    true, "C9", "canal geral/world desligado",
                    $"canal personalizado {num} (geral/world) com tradução desligada, mostrando o original");
            return cfg.ChannelWorld ? null : new FilterDecision(
                true, "C8", "outros canais personalizados desligados",
                $"canal personalizado {(numText == "" ? "(número não identificado)" : numText)} com tradução desligada, mostrando o original");
        }

        foreach (var (ruleId, wowName, cnName, cfgKey) in AppConfig.ChannelCatalog)
        {
            if (ruleId == "C0" || wowName != channel) continue;
            var enabled = cfgKey switch
            {
                "ChannelSay" => cfg.ChannelSay,
                "ChannelYell" => cfg.ChannelYell,
                "ChannelWhisper" => cfg.ChannelWhisper,
                "ChannelParty" => cfg.ChannelParty,
                "ChannelGuild" => cfg.ChannelGuild,
                "ChannelRaid" => cfg.ChannelRaid,
                "ChannelBattleground" => cfg.ChannelBattleground,
                "ChannelWorld" => cfg.ChannelWorld,
                _ => true,
            };
            return enabled ? null : new FilterDecision(
                true, ruleId, $"canal {cnName} desligado",
                $"canal {wowName} com tradução desligada, mostrando o original");
        }

        // 未知频道名（插件新增事件映射）默认放行，交内容规则处理
        return null;
    }

    /// <summary>"2,7" 式编号列表是否包含 n（中英文逗号均可，容忍空白）。</summary>
    private static bool NumListContains(string list, int n)
    {
        foreach (var part in (list ?? "").Split(',', '，'))
            if (int.TryParse(part.Trim(), out var v) && v == n) return true;
        return false;
    }

    /// <summary>
    /// 剥离所有魔兽标记，只留下可能需要翻译的自然语言文本。
    /// 反复迭代以处理嵌套链接（插件正是因为处理不了嵌套才泄漏标记的）。
    /// </summary>
    public static string StripWoWMarkup(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var s = text;
        for (var i = 0; i < 8; i++)
        {
            var before = s;
            s = ReMarkupT.Replace(s, string.Empty);
            s = ReMarkupH.Replace(s, string.Empty);
            s = ReMarkupColor.Replace(s, string.Empty);
            s = ReUrl.Replace(s, string.Empty);
            if (s == before) break;
        }
        return s;
    }

    /// <summary>
    /// 判定一条待译文本是否属于系统噪音。
    /// 规则按"最具体 → 最宽泛"顺序短路，命中即返回。
    /// </summary>
    public static FilterDecision Classify(string content, AppConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(content))
            return new FilterDecision(true, "R0", "mensagem vazia", "conteúdo vazio, sem necessidade de tradução");

        // R7 放最前：乱码文本连内容判定都没意义
        if (cfg.RuleMangled)
        {
            var m7 = ReMangled.Match(content);
            if (m7.Success)
                return new FilterDecision(true, "R7", "texto corrompido",
                    $"sequência de {m7.Value.Length} '?' (texto corrompido pela codificação da DLL, tradução sem sentido)");
        }

        // R8 já em português: a mensagem de entrada já está em pt-BR (outro
        // brasileiro no canal, aviso de addon em português — traduzir para
        // pt-BR seria só gastar o modelo. Inglês/espanhol não batem nos
        // marcadores (ver LooksPortuguese) e seguem para tradução.
        // Detecção "já em português" só quando meu idioma é pt-BR;
        // com outro idioma ela barraria a tradução errada.
        if (cfg.RulePortuguesePresent &&
            LanguageCatalog.MineOrDefault(cfg.MyLanguage).Code == "pt-BR")
        {
            var plain = StripWoWMarkup(content);
            if (LooksPortuguese(plain, cfg.PortuguesePresentMinWords, out var detail))
                return new FilterDecision(true, "R8", "já em português",
                    $"mensagem já parece pt-BR ({detail}), sem necessidade de tradução");
        }

        // R9 trivial: gg/lol/ty, só abreviações ("LFM ICC 25"), só link de
        // item, só números/emoticon — o original já é compreensível e gastar
        // o modelo nisso só atrasa a fila no flood do World.
        if (cfg.SkipTrivialMessages && IsTrivial(content, out var trivialDetail))
            return new FilterDecision(true, "R9", "mensagem trivial", trivialDetail);

        return new FilterDecision(false, "-", "traduzir", "chat de jogador, encaminhando ao modelo");
    }

    // ---- R9: mensagens triviais que não precisam do modelo ----
    private static readonly HashSet<string> TrivialWords = new(StringComparer.Ordinal)
    {
        "gg", "wp", "gz", "gratz", "lol", "lmao", "rofl", "haha", "hahaha",
        "hehe", "xd", "ty", "thx", "thanks", "np", "ok", "okay", "yes", "no",
        "yep", "nope", "sure", "hi", "hello", "hey", "bye", "cya", "afk",
        "brb", "omw", "inc", "oom", "gl", "hf", "glhf", "rip", "f", "o7",
        "lfm", "lfg", "lf", "lf1m", "lf2m", "lf3m", "wts", "wtb", "wtt",
        "pst", "dps", "tank", "healer", "heal", "gs", "ilvl", "ms", "os",
        "sr", "hr", "gdkp", "pug", "icc", "toc", "ulduar", "naxx", "os25",
        "voa", "rs", "eoe", "ony", "kara", "bt", "swp", "heroic", "hc",
        "nm", "hm", "normal", "raid", "dungeon", "daily", "weekly",
    };

    /// <summary>
    /// A mensagem é trivial a ponto de o original já bastar? Verdadeiro para:
    /// vazio depois de tirar marcações/links (só link de item), só
    /// números/pontuação/emoticon, risada repetida, ou todos os tokens sendo
    /// abreviações/números conhecidos ("LFM ICC 25"). Qualquer palavra de
    /// verdade fora da lista manda traduzir.
    /// </summary>
    public static bool IsTrivial(string content, out string detail)
    {
        var plain = StripWoWMarkup(content ?? string.Empty).Trim();
        if (plain.Length == 0)
        {
            detail = "só link/marcação, sem texto para traduzir";
            return true;
        }
        var tokens = Regex.Matches(plain.ToLowerInvariant(), @"[\p{L}0-9']+")
            .Select(m => m.Value.Trim('\''))
            .Where(w => w.Length > 0)
            .ToList();
        if (tokens.Count == 0)
        {
            detail = "só números/pontuação/emoticon";
            return true;
        }
        // Anuncio de grupo (LF1M/LFM/LFG + raid/papel) NAO e trivial:
        // "LF1M naxx 10 heal" caia no R9 e saia sem traduzir. Quem
        // traduz e o caminho direto en->pt do ProxyServer.
        if (Regex.IsMatch(tokens[0], @"^lf(g|m|\d+m)?$"))
        {
            detail = "";
            return false;
        }
        if (tokens.All(w => w.All(char.IsDigit) || TrivialWords.Contains(w) ||
                            Regex.IsMatch(w, @"^(ha|he|rs)+$")))
        {
            detail = $"só abreviações/números ({string.Join(" ", tokens.Take(6))})";
            return true;
        }
        if (plain.Length <= 2)
        {
            detail = "mensagem curtíssima";
            return true;
        }
        detail = "";
        return false;
    }
}
