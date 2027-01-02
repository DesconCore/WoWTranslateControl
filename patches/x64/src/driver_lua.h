// driver_lua.h — 内嵌驱动 Lua（v28 过滤式捕获）
//
// 经 FrameScript_Execute(0x819210) 一次性注入到全局 Lua 状态。
// v28 架构：用官方 ChatFrame_AddMessageEventFilter 拦截聊天消息——任何聊天 UI
// （巨龙UI/EUI/原生）都走这条标准链，不再依赖 AddMessage 钩子与头格式猜测。
// filter 直接拿到纯消息正文与发送者，replace 模式 return true 压住原文。
//
// Lua 内容里的反斜杠一律用 @BS@ 类占位符由 _gen_driver2.py 生成，禁止手写。
#pragma once

#include <string>

namespace wt {

// Lua 字符串字面量转义（单引号包裹）：反斜杠/引号/换行/回车/控制符
inline std::string LuaEscape(const std::string& s)
{
    static const char* hex = "0123456789ABCDEF";
    std::string out;
    out.reserve(s.size() + 8);
    for (size_t i = 0; i < s.size(); ++i)
    {
        unsigned char c = (unsigned char)s[i];
        switch (c)
        {
            case '\\': out += "\\\\"; break;
            case '\'': out += "\\'";  break;
            case '\n': out += "\\n";  break;
            case '\r': out += "\\r";  break;
            case '\t': out += "\\t";  break;
            default:
                if (c < 0x20 || c == 0x7F)
                {
                    out += "\\x";
                    out += hex[(c >> 4) & 0xF];
                    out += hex[c & 0xF];
                }
                else
                {
                    out += (char)c;
                }
        }
    }
    return out;
}

inline const char* DriverLuaCode()
{
    return R"WTCDRIVER(


-- v31 捕获：隐藏事件帧 RegisterEvent(CHAT_MSG_*)——事件由引擎直接派发，
-- 任何聊天 UI（EUI/巨龙UI/原生）都无法拦截或改道；事件参数即纯正文与发送者。
-- （v28 过滤器、v29 OnEvent/AddMessage 钩子在该客户端+聊天插件组合下均不触发。）
-- 就绪门禁：FrameXML 未加载完时静默返回，C++ 侧 500ms 后重试。
if not (not WTC_DRIVER_LOADED and NUM_CHAT_WINDOWS and DEFAULT_CHAT_FRAME and ChatFrame_OnEvent and ChatFrame1) then
  -- v39 门禁探针：只写全局变量（纯 Lua），由引擎在块返回后 getfield 裸读。
  -- ⚠ 严禁在这里调 WoWTranslate_Diag：Grimfall 客户端校验嵌套 FrameScript_Execute
  --   期间的 C 函数调用（ERROR #134 Invalid function pointer，v38 实测崩溃）。
  WTC_GATE_INFO = "loaded=" .. tostring(WTC_DRIVER_LOADED ~= nil) ..
    " ncw=" .. tostring(NUM_CHAT_WINDOWS) ..
    " dcf=" .. tostring(DEFAULT_CHAT_FRAME ~= nil) ..
    " cfoe=" .. tostring(ChatFrame_OnEvent ~= nil) ..
    " cf1=" .. tostring(ChatFrame1 ~= nil)
elseif WoWTranslate_Diag == nil or WoWTranslate_Translate == nil or WoWTranslate_Poll == nil then
  -- v42 API 注册校验：登录期 Lua 状态多次切换，注册 C 函数的状态与脚本执行
  -- （FrameScript_Execute 内部走 *globalLPtr）的状态可能错位，驱动会"活着但
  -- API 为 nil"——过滤器照常注册并吞消息、每条聊天抛 attempt to call global
  -- 'WoWTranslate_Diag' (a nil value)（Frostmourne 实测）。
  -- 此处不置 WTC_DRIVER_LOADED、不注册过滤器；引擎读到未加载 → 重试，
  -- 当前全局状态的 gettop 走切换分支重注册后干净重注入。
  WTC_GATE_INFO = "api-missing diag=" .. tostring(WoWTranslate_Diag ~= nil) ..
    " tr=" .. tostring(WoWTranslate_Translate ~= nil) ..
    " poll=" .. tostring(WoWTranslate_Poll ~= nil)
else
WTC_DRIVER_LOADED = true
WTC_GATE_INFO = "st1:main-enter"

local function WTC_MAIN()

-- ---- 中和旧 WoWTranslate 插件（其 API 层依赖 GS DLL 的 UnitXP 桥）----
if UnitXP == nil then
  UnitXP = function() return nil end
end

local WTC_CFG = WTC or {}
local displayMode = tostring(WTC_CFG.displayMode or "replace")
local dispPrefix = tostring(WTC_CFG.prefix or "[PT]")
local outgoingMode = tostring(WTC_CFG.outgoing or "off")
local serverLanguage = tostring(WTC_CFG.serverLanguage or "en-US")
local myLanguage = tostring(WTC_CFG.myLanguage or "pt-BR")
local isPtMine = (myLanguage == "pt-BR" or myLanguage == "pt")
local isEnServer = (serverLanguage == "en" or serverLanguage:sub(1, 3) == "en-")
-- Prefixo/idioma dinamicos: a DLL atualiza a tabela global WTC quando o
-- WoWTranslateDirect.json muda (troca de idioma no console), sem /reload.
-- Os locals acima sao so o valor inicial da injecao; ler deles deixava o
-- prefixo velho ([TR]) depois de trocar turco -> portugues.
local function DispPrefix() return tostring((WTC and WTC.prefix) or dispPrefix) end
local function MyLanguage() return tostring((WTC and WTC.myLanguage) or myLanguage) end
local function IsPtMine() local m = MyLanguage() return m == "pt-BR" or m == "pt" end
local function DisplayMode() return tostring((WTC and WTC.displayMode) or displayMode) end
local function OutgoingMode() return tostring((WTC and WTC.outgoing) or outgoingMode) end
local outTimeout = tonumber(WTC_CFG.outTimeout or 25)
-- v48：综合(自定义编号)频道译文颜色——控制台可配置（customR/G/B 0-1，
-- <0 = 未配置，按编号调色板取色）
local customColorR = tonumber(WTC_CFG.customR or -1)
local customColorG = tonumber(WTC_CFG.customG or -1)
local customColorB = tonumber(WTC_CFG.customB or -1)

local pending, counter = {}, 0
local outPending, outCounter = {}, 0
local origSend = SendChatMessage
local dbg = { raw = 0, own = 0, ok = 0, terr = 0, to = 0, oto = 0, chatEvt = 0 }

-- 断线熔断：网络类错误后冷却期内不捕获不压制，聊天原生显示（频道/ID 完整）
local deadUntil = 0
local BREAKER_COOLDOWN = 15

-- UTF-8 文本的 CJK 检测（外发译文质检：翻译后的"英文"必须纯 ASCII 安全）
local function HasCJKUtf8(t)
  for i = 1, string.len(t) - 2 do
    local b = string.byte(t, i)
    if b >= 0xE4 and b <= 0xE9
      and string.byte(t, i + 1) >= 0x80 and string.byte(t, i + 2) >= 0x80 then
      return true
    end
  end
  return false
end

local function HasCJK(t)
  -- GBK 与 UTF-8 的中文首字节均 >= 0x81，命中即视为含中文
  for i = 1, string.len(t) do
    if string.byte(t, i) >= 0x81 then return true end
  end
  return false
end

-- pt-BR detection (mirrors console MessageFilter.LooksPortuguese):
-- strong PT word alone (incl. short greetings/slang: oi, bora, valeu,
-- obrigado, sim, nao, espera, vem, vamos, ajuda, cura, puxa), or
-- >=minWords distinct PT words, or 1 PT word
-- plus a strong accent (ã/õ/ç). Works without accents via word list,
-- so outgoing "preciso de ajuda" triggers PT->EN.
local PT_WORDS = { ["você"]=true, ["voce"]=true, ["obrigado"]=true, ["obrigada"]=true, ["não"]=true, ["nao"]=true, ["então"]=true, ["entao"]=true, ["alguém"]=true, ["alguem"]=true, ["amanhã"]=true, ["amanha"]=true, ["missão"]=true, ["missao"]=true, ["guilda"]=true, ["preciso"]=true, ["precisa"]=true, ["precisamos"]=true, ["procurando"]=true, ["procuro"]=true, ["quero"]=true, ["quer"]=true, ["quem"]=true, ["onde"]=true, ["quando"]=true, ["também"]=true, ["tambem"]=true, ["sim"]=true, ["já"]=true, ["isso"]=true, ["esse"]=true, ["essa"]=true, ["esses"]=true, ["essas"]=true, ["agora"]=true, ["hoje"]=true, ["ontem"]=true, ["qualquer"]=true, ["quanto"]=true, ["quantos"]=true, ["muito"]=true, ["pouco"]=true, ["mais"]=true, ["depois"]=true, ["comigo"]=true, ["com"]=true, ["sem"]=true, ["uma"]=true, ["uns"]=true, ["umas"]=true, ["pelo"]=true, ["pela"]=true, ["pelos"]=true, ["pelas"]=true, ["das"]=true, ["mas"]=true, ["vem"]=true, ["vou"]=true, ["vai"]=true, ["tem"]=true, ["têm"]=true, ["foi"]=true, ["fazer"]=true, ["jogar"]=true, ["jogando"]=true, ["curandeiro"]=true, ["masmorra"]=true, ["saque"]=true, ["consegue"]=true, ["posso"]=true, ["pode"]=true, ["valeu"]=true, ["beleza"]=true, ["galera"]=true, ["pessoal"]=true, ["ninguém"]=true, ["ninguem"]=true, ["tudo"]=true, ["bem"]=true, ["bom"]=true, ["boa"]=true, ["noite"]=true, ["estou"]=true, ["estão"]=true, ["estao"]=true, ["são"]=true, ["sao"]=true, ["ter"]=true, ["chegar"]=true, ["sair"]=true, ["ficar"]=true, ["falar"]=true, ["dizer"]=true, ["achar"]=true, ["coisa"]=true, ["vezes"]=true, ["mesmo"]=true, ["mesma"]=true, ["outro"]=true, ["outra"]=true, ["algum"]=true, ["alguma"]=true, ["nenhum"]=true, ["nenhuma"]=true, ["até"]=true, ["ate"]=true, ["perto"]=true, ["longe"]=true, ["fora"]=true, ["cima"]=true, ["baixo"]=true, ["atrás"]=true, ["atras"]=true, ["sozinho"]=true, ["sozinha"]=true, ["pronto"]=true, ["pronta"]=true, ["certo"]=true, ["errado"]=true, ["forte"]=true, ["fraco"]=true, ["pequeno"]=true, ["novo"]=true, ["nova"]=true, ["velho"]=true, ["primeiro"]=true, ["melhor"]=true, ["pior"]=true, ["maior"]=true, ["cheio"]=true, ["vazio"]=true, ["livre"]=true, ["ajuda"]=true, ["grupo"]=true, ["favor"]=true, ["gente"]=true, ["vamos"]=true, ["tanque"]=true, ["hora"]=true, ["bora"]=true, ["espera"]=true, ["esperem"]=true, ["puxa"]=true, ["puxem"]=true, ["cura"]=true, ["mata"]=true, ["matem"]=true, ["vem"]=true, ["venham"]=true, ["eu"]=true, ["ele"]=true, ["ela"]=true, ["para"]=true, ["pra"]=true, ["que"]=true, ["desculpa"]=true, ["aqui"]=true, ["ali"]=true, ["dentro"]=true, ["esquerda"]=true, ["direita"]=true, ["frente"]=true, ["juntos"]=true, ["junto"]=true, ["todos"]=true, ["todo"]=true, ["toda"]=true, ["assim"]=true, ["porque"]=true, ["ainda"]=true, ["sempre"]=true, ["nunca"]=true, ["talvez"]=true, ["verdade"]=true, ["calma"]=true, ["rapido"]=true, ["rápido"]=true, ["devagar"]=true, ["cuidado"]=true, ["perigo"]=true, ["morto"]=true, ["morta"]=true, ["vivo"]=true, ["vida"]=true, ["grande"]=true, ["ultimo"]=true, ["último"]=true, ["proximo"]=true, ["próximo"]=true, ["antes"]=true, ["durante"]=true, ["enquanto"]=true, ["como"]=true, ["oi"]=true, ["ola"]=true, ["olá"]=true, ["tchau"]=true, ["fala"]=true, ["falem"]=true, ["olha"]=true, ["veja"]=true, ["segue"]=true, ["sigam"]=true, ["volta"]=true, ["voltem"]=true, ["fica"]=true, ["fiquem"]=true, ["sai"]=true, ["entra"]=true, ["entrem"]=true, ["corre"]=true, ["corram"]=true, ["para"]=true, ["parem"]=true, ["ajudem"]=true, ["socorro"]=true, ["ajudar"]=true, ["convida"]=true, ["convidar"]=true, ["convite"]=true, ["chama"]=true, ["chamar"]=true, ["posso"]=true, ["consegue"]=true, ["queria"]=true, ["gostaria"]=true, ["sabe"]=true, ["entendi"]=true, ["entendeu"]=true, ["esperando"]=true, ["chegando"]=true, ["indo"]=true, ["volto"]=true, ["minuto"]=true, ["minutos"]=true, ["pergunta"]=true, ["duvida"]=true, ["dúvida"]=true, ["precisamos"]=true, ["dia"]=true, ["tarde"]=true, ["desculpe"]=true, ["licenca"]=true, ["parabens"]=true, ["feliz"]=true, ["eai"]=true, ["eae"]=true, ["opa"]=true, ["salve"]=true, ["falae"]=true, ["blz"]=true, ["vlw"]=true, ["obg"]=true, ["pfv"]=true, ["pq"]=true, ["tbm"]=true, ["hj"]=true, ["agr"]=true, ["dps"]=true, ["qnd"]=true, ["mt"]=true, ["mto"]=true, ["brigado"]=true, ["brigada"]=true, ["valeuu"]=true, ["boraa"]=true, ["oii"]=true, ["oiii"]=true, ["simm"]=true, ["naoo"]=true, ["ajudaa"]=true, ["esperaa"]=true, ["vemmm"]=true, ["obrigadoo"]=true, ["tchauu"]=true, ["flw"]=true, ["falou"]=true, ["tmj"]=true, ["show"]=true, ["top"]=true, ["massa"]=true, ["legal"]=true, ["tranquilo"]=true, ["suave"]=true, ["demorou"]=true, ["fechou"]=true, ["combinado"]=true, ["entendido"]=true, ["perfeito"]=true, ["otimo"]=true, ["ótimo"]=true, ["excelente"]=true, ["maravilha"]=true, ["parabéns"]=true, ["felicidades"]=true, ["saudade"]=true, ["saudades"]=true, ["abraço"]=true, ["abraco"]=true, ["beijo"]=true, ["beijos"]=true, ["licença"]=true,  ["quase"]=true, ["morro"]=true, ["morri"]=true, ["morrendo"]=true, ["morre"]=true, ["morrem"]=true, ["morra"]=true, ["morrer"]=true, ["morte"]=true, ["mortos"]=true, ["mortas"]=true, ["viva"]=true, ["revive"]=true, ["reviver"]=true, ["revivam"]=true, ["ressuscita"]=true, ["ressuscitar"]=true, ["ressuscitem"]=true, ["ressurreicao"]=true, ["ressurreição"]=true, ["levanta"]=true, ["levantem"]=true, ["caido"]=true, ["caído"]=true, ["caida"]=true, ["caída"]=true, ["caiu"]=true, ["apanhando"]=true, ["fugindo"]=true, ["foge"]=true, ["fogem"]=true, ["curar"]=true, ["curando"]=true, ["curado"]=true, ["dano"]=true, ["machucado"]=true, ["ferido"]=true, ["sangrando"]=true,}
local PT_STRONG = { ["você"]=true, ["voce"]=true, ["obrigado"]=true, ["obrigada"]=true, ["não"]=true, ["nao"]=true, ["então"]=true, ["entao"]=true, ["alguém"]=true, ["alguem"]=true, ["amanhã"]=true, ["amanha"]=true, ["missão"]=true, ["missao"]=true, ["guilda"]=true, ["ninguém"]=true, ["ninguem"]=true, ["masmorra"]=true, ["curandeiro"]=true, ["preciso"]=true, ["procurando"]=true, ["oi"]=true, ["oii"]=true, ["oiii"]=true, ["ola"]=true, ["olá"]=true, ["eai"]=true, ["eae"]=true, ["opa"]=true, ["salve"]=true, ["falae"]=true, ["bora"]=true, ["boraa"]=true, ["valeu"]=true, ["vlw"]=true, ["obrigadoo"]=true, ["brigado"]=true, ["brigada"]=true, ["obg"]=true, ["sim"]=true, ["simm"]=true, ["naoo"]=true, ["espera"]=true, ["esperaa"]=true, ["esperem"]=true, ["vem"]=true, ["venham"]=true, ["vamos"]=true, ["ajuda"]=true, ["ajudaa"]=true, ["ajudem"]=true, ["socorro"]=true, ["cura"]=true, ["puxa"]=true, ["puxem"]=true, ["mata"]=true, ["matem"]=true, ["convida"]=true, ["chama"]=true, ["tchau"]=true, ["tchauu"]=true, ["flw"]=true, ["falou"]=true, ["desculpa"]=true, ["desculpe"]=true, ["calma"]=true, ["beleza"]=true, ["blz"]=true, ["galera"]=true, ["pessoal"]=true, ["pronto"]=true, ["pronta"]=true, ["cuidado"]=true, ["parabens"]=true, ["parabéns"]=true, ["feliz"]=true, ["entendi"]=true, ["entendido"]=true, ["combinado"]=true, ["fechou"]=true, ["demorou"]=true, ["tmj"]=true, ["pfv"]=true, ["favor"]=true, ["licenca"]=true, ["licença"]=true, ["saudade"]=true, ["saudades"]=true,  ["quase"]=true, ["morro"]=true, ["morri"]=true, ["morrendo"]=true, ["morre"]=true, ["morrem"]=true, ["morra"]=true, ["morrer"]=true, ["morte"]=true, ["morto"]=true, ["morta"]=true, ["mortos"]=true, ["mortas"]=true, ["vida"]=true, ["vivo"]=true, ["viva"]=true, ["revive"]=true, ["reviver"]=true, ["revivam"]=true, ["ressuscita"]=true, ["ressuscitar"]=true, ["ressuscitem"]=true, ["ressurreicao"]=true, ["ressurreição"]=true, ["levanta"]=true, ["levantem"]=true, ["caido"]=true, ["caído"]=true, ["caida"]=true, ["caída"]=true, ["caiu"]=true, ["apanhando"]=true, ["fugindo"]=true, ["foge"]=true, ["fogem"]=true, ["curar"]=true, ["curando"]=true, ["curado"]=true, ["dano"]=true, ["machucado"]=true, ["ferido"]=true, ["sangrando"]=true, ["perigo"]=true,}

-- Vocabulario pt-BR ampliado (raid/loot/giria/formas verbais, com e sem acento).
for _, w in ipairs({
  "sobe", "desce", "subir", "descer", "subindo", "descendo", "subam", "descam",
  "subiu", "desceu", "subimos", "descemos", "complicado", "complicada", "complicados", "complicadas",
  "difícil", "dificil", "difícilmente", "dificilmente", "fácil", "facil", "facilmente", "cansado",
  "cansada", "ocupado", "ocupada", "atrasado", "atrasada", "adiantado", "perdido", "perdida",
  "achou", "achei", "perdeu", "perdi", "ganhou", "ganhei", "vendeu", "comprou",
  "pegou", "peguei", "largou", "deixou", "deixa", "deixem", "segura", "segurem",
  "solta", "soltem", "abre", "abram", "fecha", "fechem", "tranca", "destranca",
  "entrarem", "sairem", "chegarem", "voltarem", "ficarem", "esperarem", "ajudarem", "matarem",
  "puxarem", "chegou", "saí", "sai", "saiu", "saímos", "saimos", "entraram",
  "voltaram", "ficaram", "esperaram", "estava", "estavam", "estou", "estás", "estas",
  "está", "esta", "estamos", "estão", "estao", "esteve", "estiveram", "tenho",
  "tens", "tinha", "tínhamos", "tinhamos", "tiveram", "tive", "teve", "temos",
  "tenham", "quero", "queres", "queria", "queríamos", "queriamos", "quiseram", "quis",
  "quisemos", "posso", "podes", "podia", "podíamos", "podiamos", "puderam", "pude",
  "pôde", "pode", "podemos", "possam", "sei", "sabes", "sabia", "sabíamos",
  "sabiamos", "souberam", "soube", "sabemos", "saibam", "faço", "faco", "fazes",
  "fazia", "fazíamos", "faziamos", "fizeram", "fiz", "fez", "fazemos", "façam",
  "facam", "vou", "vais", "ia", "íamos", "iamos", "foram", "fui",
  "foi", "vamos", "vão", "vao", "forem", "venho", "vens", "vinha",
  "vínhamos", "vinhamos", "vieram", "vim", "veio", "vimos", "venham", "digo",
  "dizes", "dizia", "dizíamos", "diziamos", "disseram", "disse", "dissemos", "digam",
  "vejo", "vês", "ves", "via", "víamos", "viamos", "viram", "vi",
  "viu", "vemos", "vejam", "dou", "dás", "das", "dava", "dávamos",
  "davamos", "deram", "dei", "deu", "damos", "deem", "peço", "peco",
  "pedes", "pedia", "pedíamos", "pediamos", "pediram", "pedi", "pediu", "pedimos",
  "peçam", "pecam", "traga", "trago", "trazes", "trazia", "trouxeram", "trouxe",
  "trouxemos", "tragam", "leva", "levo", "levas", "levava", "levaram", "levei",
  "levou", "levamos", "levem", "manda", "mando", "mandas", "mandava", "mandaram",
  "mandei", "mandou", "mandamos", "mandem", "chamou", "chamaram", "chamei", "chamamos",
  "convidou", "convidaram", "convidei", "convidamos", "ajudou", "ajudaram", "ajudei", "ajudamos",
  "curou", "curaram", "curei", "curamos", "matou", "mataram", "matei", "matamos",
  "puxou", "puxaram", "puxei", "puxamos", "morreu", "morreram", "morremos", "reviveu",
  "reviveram", "revivi", "revivemos", "ressuscitou", "ressuscitaram", "levantei", "levantou", "levantaram",
  "levantamos", "caiu", "caíram", "cairam", "caí", "cai", "caímos", "caimos",
  "fugiu", "fugiram", "fugi", "fugimos", "correu", "correram", "corri", "corremos",
  "parou", "pararam", "parei", "paramos", "andou", "andaram", "andei", "andamos",
  "ficou", "fiquei", "ficamos", "voltou", "voltei", "voltamos", "chegando", "saindo",
  "entrando", "voltando", "ficando", "esperando", "ajudando", "matando", "puxando", "curando",
  "morrendo", "revivendo", "levantando", "caindo", "fugindo", "correndo", "andando", "falando",
  "jogando", "farmando", "upando", "grindando", "looteando", "rollando", "tankando", "healando",
  "farma", "farmar", "farmou", "farmei", "upa", "upar", "upou", "upei",
  "loota", "lootar", "lootou", "lootei", "rolla", "rollar", "rollou", "rollei",
  "rola", "rolar", "rolou", "rolei", "stackar", "stackou", "tanka", "tankar",
  "tankou", "heala", "healar", "healou", "dpsa", "rusha", "rushar", "rushou",
  "wipou", "wipamos", "wipei", "resetou", "reseta", "resetar", "resetamos", "summona",
  "summonar", "summonou", "invocou", "invoca", "invocar", "buffa", "buffar", "buffou",
  "dispela", "dispelar", "dispelou", "interrupta", "interrompe", "interromper", "interrompeu", "silencia",
  "silenciar", "silenciou", "atordoa", "atordoar", "atordoou", "provoca", "provocar", "provocou",
  "agrupa", "agrupar", "agrupou", "espalha", "espalhar", "espalhou", "junta", "juntar",
  "juntou", "juntamos", "separa", "separar", "separou", "afasta", "afastar", "afastou",
  "aproxima", "aproximar", "aproximou", "encosta", "encostar", "encostou", "esconde", "esconder",
  "escondeu", "aparece", "aparecer", "apareceu", "some", "sumir", "sumiu", "procura",
  "procurar", "procurou", "procurei", "acha", "achar", "encontra", "encontrar", "encontrou",
  "perde", "perder", "ganha", "ganhar", "precisava", "precisavam", "precisei", "precisamos",
  "precisando", "querendo", "podendo", "sabendo", "fazendo", "dizendo", "vendo", "dando",
  "pedindo", "trazendo", "levando", "mandando", "chamando", "convidando", "pensando", "achando",
  "olhando", "escutando", "ouvindo", "olha", "olhem", "escuta", "escutem", "ouve",
  "ouvem", "pensa", "pensem", "achem", "acredita", "acredito", "acreditam", "entende",
  "entendem", "entendendo", "entendeu", "entenderam", "entendi", "entendemos", "conhece", "conhecem",
  "conhecendo", "conheceu", "conheci", "conhecemos", "lembra", "lembram", "lembrando", "lembrou",
  "lembrei", "lembramos", "esquece", "esquecem", "esquecendo", "esqueceu", "esqueci", "gosta",
  "gostam", "gostando", "gostou", "gostei", "gostamos", "odeia", "odeiam", "odiando",
  "odiou", "odiei", "ama", "amam", "amando", "amou", "amei", "adora",
  "adoram", "adorando", "adorou", "adorei", "prefere", "preferem", "preferindo", "preferiu",
  "preferi", "preferimos", "tentando", "tenta", "tentam", "tentou", "tentei", "tentamos",
  "consegue", "conseguem", "conseguindo", "conseguiu", "consegui", "conseguimos", "começa", "comeca",
  "começam", "comecam", "começando", "comecando", "começou", "comecou", "comecei", "começamos",
  "comecamos", "termina", "terminam", "terminando", "terminou", "terminei", "terminamos", "acaba",
  "acabam", "acabando", "acabou", "acabei", "acabamos", "continua", "continuam", "continuando",
  "continuou", "continuei", "continuamos", "para", "parem", "parando", "segue", "seguem",
  "seguindo", "seguiu", "segui", "seguimos", "volta", "voltem", "fica", "fiquem",
  "saiam", "entra", "entrem", "entrou", "entrei", "entramos", "sobem", "subi",
  "descem", "desci", "corre", "corram", "anda", "andem", "voam", "voando",
  "voou", "voei", "voamos", "nada", "nadam", "nadando", "nadou", "nadei",
  "nadamos", "monta", "montam", "montando", "montou", "montei", "montamos", "desmonta",
  "desmontar", "desmontou", "equipa", "equipar", "equipou", "equipei", "desequipa", "desequipar",
  "trocou", "troquei", "trocamos", "troca", "trocam", "trocando", "vende", "vendem",
  "vendendo", "vendi", "vendemos", "compra", "compram", "comprando", "comprei", "compramos",
  "paga", "pagam", "pagando", "pagou", "paguei", "pagamos", "custa", "custam",
  "custando", "custou", "custei", "vale", "valem", "valendo", "valeu", "valemos",
  "ganham", "ganhando", "ganhamos", "perdem", "perdendo", "perdemos", "empata", "empatar",
  "empatou", "empatamos", "mata", "matam", "morre", "morrem", "cura", "curam",
  "revivem", "ressuscita", "ressuscitam", "ressuscitando", "ressuscitei", "ressuscitamos", "levanta", "levantam",
  "caem", "foge", "fogem", "apanha", "apanham", "apanhando", "apanhou", "apanhei",
  "apanhamos", "bate", "batem", "batendo", "bateu", "bati", "batemos", "acerta",
  "acertam", "acertando", "acertou", "acertei", "acertamos", "erra", "erram", "errando",
  "errou", "errei", "erramos", "desvia", "desviar", "desviou", "bloqueia", "bloquear",
  "bloqueou", "defende", "defender", "defendeu", "defendi", "defendemos", "ataca", "atacar",
  "atacou", "ataquei", "atacamos", "protege", "proteger", "protegeu", "protegi", "protegemos",
  "escudo", "escudos", "armadura", "armaduras", "arma", "armas", "espada", "espadas",
  "machado", "machados", "adaga", "adagas", "cajado", "cajados", "arco", "arcos",
  "elmo", "elmos", "peitoral", "peitorais", "calça", "calca", "calças", "calcas",
  "bota", "botas", "luva", "luvas", "cinto", "cintos", "anel", "anéis",
  "aneis", "colar", "colares", "capa", "capas", "ombreira", "ombreiras", "bracelete",
  "braceletes", "pocao", "poções", "pocoes", "poção", "frasco", "frascos", "comida",
  "comidas", "bebida", "bebidas", "bandagem", "bandagens", "ouro", "pratas", "cobre",
  "moedas", "moeda", "preço", "preco", "preços", "precos", "desconto", "descontos",
  "barato", "barata", "caro", "cara", "grátis", "gratis", "gratuito", "gratuita",
  "trocas", "leilão", "leilao", "leilões", "leiloes", "banco", "bancos", "correio",
  "correios", "cidade", "cidades", "vila", "vilas", "aldeia", "aldeias", "castelo",
  "castelos", "torre", "torres", "ponte", "pontes", "estrada", "estradas", "caminho",
  "caminhos", "floresta", "florestas", "montanha", "montanhas", "rio", "rios", "lago",
  "lagos", "caverna", "cavernas", "masmorra", "masmorras", "raide", "raides", "chefe",
  "chefes", "chefão", "chefao", "chefões", "chefoes", "monstro", "monstros", "inimigo",
  "inimigos", "aliado", "aliados", "amigo", "amigos", "amiga", "amigas", "jogador",
  "jogadores", "jogadora", "grupo", "grupos", "guilda", "guildas", "clã", "cla",
  "clãs", "clas", "time", "times", "equipe", "equipes", "tanque", "tanques",
  "curandeiro", "curandeiros", "curandeira", "dano", "danos", "curas", "guerreiro", "guerreiros",
  "paladino", "paladinos", "caçador", "cacador", "caçadores", "cacadores", "ladino", "ladinos",
  "sacerdote", "sacerdotes", "xamã", "xama", "xamãs", "xamas", "mago", "magos",
  "bruxo", "bruxos", "druida", "druidas", "cavaleiro", "cavaleiros", "missão", "missao",
  "missões", "missoes", "tarefa", "tarefas", "objetivo", "objetivos", "recompensa", "recompensas",
  "saque", "saques", "tesouro", "tesouros", "chave", "chaves", "porta", "portas",
  "portão", "portao", "portões", "portoes", "baú", "bau", "baús", "baus",
  "nível", "nivel", "níveis", "niveis", "experiência", "experiencia", "ponto", "pontos",
  "talento", "talentos", "habilidade", "habilidades", "feitiço", "feitico", "feitiços", "feiticos",
  "magia", "magias", "vida", "vidas", "energia", "energias", "fúria", "furia",
  "raiva", "foco", "focos", "maldição", "maldicao", "maldições", "maldicoes", "veneno",
  "venenos", "doença", "doenca", "doenças", "doencas", "fogo", "fogos", "gelo",
  "gelos", "raio", "raios", "sombra", "sombras", "luz", "luzes", "natureza",
  "naturezas", "sagrado", "sagrada", "profano", "profana", "arcano", "arcana", "elementais",
  "critico", "criticos", "crítico", "críticos", "acerto", "acertos", "esquiva", "esquivas",
  "bloqueio", "bloqueios", "velocidade", "velocidades", "distância", "distancia", "distâncias", "distancias",
  "alcance", "alcances", "área", "áreas", "alvo", "alvos", "ameaça", "ameaca",
  "ameaças", "ameacas", "agro", "agros", "provocação", "provocacao", "provocações", "provocacoes",
  "interrupção", "interrupcao", "interrupções", "interrupcoes", "silêncio", "silencio", "silêncios", "silencios",
  "atordoamento", "atordoamentos", "medo", "medos", "enraizamento", "enraizamentos", "lentidão", "lentidao",
  "lentidões", "lentidoes", "limpeza", "limpezas", "purificação", "purificacao", "purificações", "purificacoes",
  "pronto", "prontos", "pronta", "prontas", "preparado", "preparados", "preparada", "preparadas",
  "cansados", "cansadas", "ocupados", "ocupadas", "livre", "livres", "cheia", "cheio",
  "cheios", "cheias", "vazio", "vazios", "vazia", "vazias", "forte", "fortes",
  "fraco", "fracos", "fraca", "fracas", "rápido", "rapido", "rápidos", "rapidos",
  "rápida", "rapida", "rápidas", "rapidas", "lento", "lentos", "lenta", "lentas",
  "grande", "grandes", "pequeno", "pequenos", "pequena", "pequenas", "enorme", "enormes",
  "gigante", "gigantes", "novo", "novos", "nova", "novas", "velho", "velhos",
  "velha", "velhas", "antigo", "antigos", "antiga", "antigas", "bom", "bons",
  "boa", "boas", "ruim", "ruins", "melhor", "melhores", "pior", "piores",
  "ótimo", "otimo", "ótimos", "otimos", "ótima", "otima", "ótimas", "otimas",
  "péssimo", "pessimo", "péssimos", "pessimos", "péssima", "pessima", "péssimas", "pessimas",
  "perfeito", "perfeitos", "perfeita", "perfeitas", "difíceis", "dificeis", "fáceis", "faceis",
  "simples", "possível", "possivel", "possíveis", "possiveis", "impossível", "impossivel", "impossíveis",
  "impossiveis", "provável", "provavel", "prováveis", "provaveis", "certo", "certos", "certa",
  "certas", "errado", "errados", "errada", "erradas", "verdadeiro", "verdadeira", "falso",
  "falsa", "feliz", "felizes", "triste", "tristes", "bravo", "bravos", "brava",
  "bravas", "calmo", "calmos", "calma", "calmas", "nervoso", "nervosos", "nervosa",
  "nervosas", "preocupado", "preocupados", "preocupada", "preocupadas", "confuso", "confusos", "confusa",
  "confusas", "perdidos", "perdidas", "sozinho", "sozinhos", "sozinha", "sozinhas", "junto",
  "juntos", "juntas", "separado", "separados", "perto", "longe", "dentro", "fora",
  "cima", "baixo", "frente", "trás", "tras", "esquerda", "direita", "norte",
  "sul", "leste", "oeste", "aqui", "ali", "lá", "la", "cá",
  "ca", "acolá", "acola", "distante", "distantes", "próximo", "proximo", "próximos",
  "proximos", "próxima", "proxima", "próximas", "proximas", "antes", "depois", "agora",
  "já", "ja", "ainda", "sempre", "nunca", "talvez", "quem", "sabe",
  "hoje", "ontem", "amanhã", "amanha", "anteontem", "cedo", "tarde", "noite",
  "manhã", "manha", "madrugada", "segunda", "terça", "terca", "quarta", "quinta",
  "sexta", "sábado", "sabado", "domingo", "semana", "semanas", "mês", "mes",
  "meses", "ano", "anos", "hora", "horas", "minuto", "minutos", "segundo",
  "segundos", "dia", "dias", "obrigado", "obrigada", "brigado", "brigada", "desculpa",
  "desculpe", "perdão", "perdao", "licença", "licenca", "parabéns", "parabens", "felicidades",
  "sorte", "azar", "sucesso", "fracasso", "vitória", "vitoria", "derrotas", "derrota",
  "bem-vindo", "bem-vinda", "bem-vindos", "bem-vindas", "adeus", "tchau", "até", "ate",
  "logo", "mais", "galera", "pessoal", "gente", "turma", "rapaziada", "molecada",
  "gurizada", "beleza", "blz", "tranquilo", "tranquila", "suave", "demorou", "fechou",
  "combinado", "massa", "caramba", "nossa", "eita", "opa", "ué", "ue",
  "hmm", "ahã", "aha", "aham", "tanto", "faz", "qualquer", "um",
  "pois", "né", "ne", "então", "entao", "tá", "ta", "tô",
  "to", "tava", "indo", "vindo", "preciso", "consigo", "volto", "espera",
  "aí", "ai", "pouco", "dois", "cadê", "cade", "onde", "como",
  "chega", "funciona", "por", "que", "porque", "pra", "quanto", "quantos",
  "quantas", "qual", "quais", "são", "sao", "tem", "vaga", "lugar",
  "espaço", "espaco", "falta", "faltam", "sobra", "sobram", "sobrando", "ir",
  "entrar", "participar", "chama", "convida", "eu", "ajuda", "não", "nao",
  "puxa", "puxar", "matar", "correr", "sair", "vem", "todo", "mundo",
  "todos", "ninguém", "ninguem", "vivo", "sem", "pouca", "muita", "morto",
  "caído", "caido", "foca", "da", "daí", "dai", "de", "atrás",
  "atras", "na", "comigo", "desse", "pegar", "pega", "você", "voce",
  "esse", "essa", "mim", "compro", "graça", "graca", "muito", "aceita",
  "prata", "jogo", "pela", "atraso", "cheguei", "demora", "dormir", "descansar",
  "comer", "tomar", "banho", "tu",
}) do PT_WORDS[w] = true; PT_STRONG[w] = true end

-- Ingles claro de raid/chat: saida assim passa direto, sem traduzir.
local EN_WORDS = {}
for _, w in ipairs({
  "the", "and", "you", "your", "yours", "we", "our", "they",
  "them", "he", "she", "his", "her", "it", "its", "this",
  "that", "these", "those", "need", "needs", "needed", "want", "wants",
  "looking", "look", "lf", "lfm", "lfg", "lf1m", "lf2m", "lf3m",
  "wts", "wtb", "wtt", "pst", "whisper", "me", "tank", "tanks",
  "healer", "healers", "heal", "dps", "damage", "roll", "rolls", "rolled",
  "loot", "loots", "boss", "bosses", "raid", "raids", "dungeon", "dungeons",
  "group", "groups", "party", "guild", "invite", "invites", "invited", "join",
  "joined", "leave", "left", "kick", "kicked", "come", "coming", "go",
  "going", "wait", "waiting", "ready", "check", "pull", "pulling", "pulled",
  "kill", "killing", "killed", "die", "died", "dead", "alive", "revive",
  "revived", "rez", "rezzed", "stack", "stacks", "spread", "spreads", "move",
  "moving", "run", "running", "stop", "stopping", "follow", "following", "stay",
  "staying", "here", "there", "where", "when", "why", "how", "what",
  "who", "which", "can", "could", "should", "would", "please", "thanks",
  "thank", "sorry", "yes", "no", "ok", "okay", "sure", "maybe",
  "idk", "tho", "talk", "talking", "noise", "have", "has", "if",
  "later", "now", "today", "tomorrow", "yesterday", "good", "great", "nice",
  "awesome", "perfect", "congrats", "grats", "gg", "wp", "gl", "hf",
  "bye", "hello", "hi", "hey", "welcome", "more", "less", "much",
  "many", "few", "all", "everyone", "everybody", "some", "carry", "carries", "someone", "anyone", "nobody",
  "somebody", "anybody", "up", "down", "right", "front", "back", "behind",
  "near", "far", "inside", "outside", "above", "below", "over", "under",
  "mana", "health", "life", "energy", "buff", "buffs", "debuff", "debuffs",
  "curse", "poison", "disease", "magic", "spell", "spells", "interrupt", "interrupts",
  "silence", "silenced", "stun", "stunned", "fear", "feared", "root", "rooted",
  "slow", "slowed", "dispel", "dispels", "cleanse", "cleansed", "purge", "purged",
  "shield", "shields", "armor", "weapon", "weapons", "sword", "swords", "gold",
  "silver", "copper", "coin", "coins", "price", "prices", "discount", "discounts",
  "cheap", "expensive", "free", "trade", "trades", "auction", "auctions", "bank",
  "banks", "mail", "city", "cities", "town", "towns", "village", "villages",
  "castle", "castles", "quest", "quests", "mission", "missions", "reward", "rewards",
  "treasure", "treasures", "key", "keys", "door", "doors", "level", "levels",
  "experience", "point", "points", "talent", "talents", "ability", "abilities", "fire",
  "frost", "ice", "lightning", "shadow", "holy", "nature", "arcane", "elemental",
  "critical", "crit", "dodge", "block", "parry", "speed", "speeds", "distance",
  "distances", "range", "ranges", "area", "areas", "target", "targets", "threat",
  "threats", "aggro", "full", "empty", "strong", "weak", "fast", "big",
  "small", "huge", "giant", "new", "old", "ancient", "best", "worst",
  "better", "hard", "easy", "difficult", "complicated", "simple", "possible", "impossible",
  "true", "false", "wrong", "happy", "sad", "angry", "calm", "nervous",
  "worried", "confused", "lost", "alone", "together", "morning", "afternoon", "evening",
  "night", "early", "late", "monday", "tuesday", "wednesday", "thursday", "friday",
  "saturday", "sunday", "week", "weeks", "month", "months", "year", "years",
  "hour", "hours", "minute", "minutes", "second", "seconds", "day", "days",
  "item", "items", "gear", "drop", "drops", "dropped", "win", "won",
  "lose", "winner", "winners", "greed", "pass", "passed", "main", "spec",
  "offspec", "ms", "os", "sr", "hr", "gdkp", "pug", "heroic",
  "normal", "hardmode", "icc", "toc", "ulduar", "naxx", "voa", "rs",
  "eoe", "ony", "kara", "bt", "swp", "daily", "weekly", "afk",
  "brb", "omw", "inc", "oom", "rip", "cya", "lol", "lmao",
  "rofl", "haha", "hehe", "xd", "ty", "thx", "np", "yep",
  "nope", "stacka", "add", "adds", "phase", "phases", "wipe", "wipes",
  "wiped", "reset", "resets", "summon", "summons", "summoned", "portal", "portals",
  "entrance", "entrances", "exit", "exits", "bridge", "bridges", "road", "roads",
  "path", "paths", "forest", "forests", "mountain", "mountains", "river", "rivers",
  "lake", "lakes", "cave", "caves", "monster", "monsters", "enemy", "enemies",
  "ally", "allies", "friend", "friends", "player", "players", "warrior", "warriors",
  "paladin", "paladins", "hunter", "hunters", "rogue", "rogues", "priest", "priests",
  "shaman", "shamans", "mage", "mages", "warlock", "warlocks", "druid", "druids",
  "knight", "knights", "deathknight", "deathknights",
}) do EN_WORDS[w] = true end
local function LooksEnglish(t)
  if not t or t == "" then return false end
  local lower = string.lower(t)
  -- tira links do WoW (|cff..|Hitem:..|h[Nome]|h|r): nome do item em
  -- ingles nao decide o idioma da frase ("sobe [item]" e portugues).
  lower = string.gsub(lower, "|c%x%x%x%x%x%x%x%x", " ")
  lower = string.gsub(lower, "|H[^|]*|h%[[^%]]*%]|h", " ")
  lower = string.gsub(lower, "|r", " ")
  for w in string.gmatch(lower, "[%a']+") do
    w = string.gsub(w, "^'+", ""); w = string.gsub(w, "'+$", "")
    if EN_WORDS[w] then return true end
  end
  return false
end
-- Palavras que existem em ingles/espanhol: sozinhas nao provam pt-BR.
-- Sem este veto, "what time...", "need dps top show", "para el grupo"
-- caiam no LooksPortuguese da DLL e sumiam sem traduzir e sem log.
local PT_AMBIG = { ["some"]=true, ["revive"]=true, ["to"]=true, ["time"]=true, ["logo"]=true, ["ai"]=true, ["um"]=true, ["da"]=true, ["na"]=true, ["de"]=true, ["por"]=true, ["que"]=true, ["como"]=true, ["para"]=true, ["dps"]=true, ["show"]=true, ["top"]=true, ["legal"]=true, ["sim"]=true, ["favor"]=true, ["pronto"]=true, ["feliz"]=true, ["vida"]=true, ["morte"]=true, ["cura"]=true, ["dano"]=true, ["calma"]=true, ["tranquilo"]=true, ["suave"]=true, ["gente"]=true, ["grupo"]=true, ["ajuda"]=true, ["vamos"]=true, ["sempre"]=true, ["nunca"]=true, ["antes"]=true, ["hora"]=true, ["semana"]=true, ["todo"]=true, ["todos"]=true, ["cada"]=true, ["sobre"]=true, ["entre"]=true, ["dia"]=true, ["tarde"]=true, ["grande"]=true, ["lento"]=true, ["rapido"]=true, ["triste"]=true, ["bravo"]=true, ["falso"]=true, ["confuso"]=true, ["preocupado"]=true, ["ocupado"]=true, ["cansado"]=true, ["perdido"]=true, ["complicado"]=true, ["dificil"]=true, ["facil"]=true, ["estava"]=true, ["esta"]=true, ["estamos"]=true, ["queria"]=true, ["podia"]=true, ["sabia"]=true, ["ia"]=true, ["fui"]=true, ["vi"]=true, ["vimos"]=true, ["damos"]=true, ["pedimos"]=true, ["traga"]=true, ["trago"]=true, ["manda"]=true, ["mata"]=true, ["espera"]=true, ["preciso"]=true, ["consigo"]=true, ["funciona"]=true, ["lugar"]=true, ["falta"]=true, ["ir"]=true, ["entrar"]=true, ["participar"]=true, ["matar"]=true, ["correr"]=true, ["mundo"]=true, ["vivo"]=true, ["morto"]=true, ["caido"]=true, ["tu"]=true, ["compro"]=true, ["demora"]=true, ["dormir"]=true, ["descansar"]=true, ["comer"]=true, ["tomar"]=true, ["segundo"]=true, ["minuto"]=true, ["mes"]=true, ["ano"]=true, ["domingo"]=true, ["sabado"]=true, ["sexta"]=true, ["quinta"]=true, ["segunda"]=true, ["norte"]=true, ["oeste"]=true, ["frente"]=true, ["dentro"]=true, ["sabe"]=true, ["tanto"]=true, ["normal"]=true, ["come"]=true, ["data"]=true, ["base"]=true, ["area"]=true, ["solo"]=true, ["total"]=true, ["final"]=true, ["casa"]=true, ["fala"]=true, ["luta"]=true, ["massa"]=true }
-- Portugues inconfundivel: mantem o veto desligado.
local PT_ULTRA = { ["você"]=true, ["voce"]=true, ["obrigado"]=true, ["obrigada"]=true, ["não"]=true, ["nao"]=true, ["então"]=true, ["entao"]=true, ["alguém"]=true, ["alguem"]=true, ["amanhã"]=true, ["amanha"]=true, ["missão"]=true, ["missao"]=true, ["guilda"]=true, ["ninguém"]=true, ["ninguem"]=true, ["masmorra"]=true, ["curandeiro"]=true, ["bora"]=true, ["valeu"]=true, ["tchau"]=true, ["galera"]=true, ["beleza"]=true, ["blz"]=true, ["vlw"]=true, ["salve"]=true, ["eai"]=true, ["eae"]=true, ["falae"]=true, ["opa"]=true, ["desculpa"]=true, ["desculpe"]=true, ["parabens"]=true, ["parabéns"]=true, ["saudade"]=true, ["saudades"]=true, ["licenca"]=true, ["licença"]=true, ["entendi"]=true, ["combinado"]=true, ["fechou"]=true, ["demorou"]=true, ["socorro"]=true, ["convida"]=true, ["puxa"]=true, ["caiu"]=true, ["morri"]=true, ["sobe"]=true, ["desce"]=true, ["chegou"]=true, ["saiu"]=true, ["estou"]=true, ["tenho"]=true, ["quero"]=true, ["posso"]=true, ["sei"]=true, ["vou"]=true, ["foi"]=true, ["vem"]=true, ["oi"]=true, ["ola"]=true, ["olá"]=true, ["tbm"]=true, ["hj"]=true, ["agr"]=true, ["qnd"]=true, ["mt"]=true, ["mto"]=true, ["brigado"]=true, ["brigada"]=true, ["flw"]=true, ["tmj"]=true, ["pfv"]=true, ["obg"]=true }
local function LooksPortuguese(t, minWords)
  if not t or t == "" then return false end
  local lower = string.lower(t)
  -- Veto turco: g/s com breve/cedilha e i sem ponto (UTF-8 C4/C5) nao
  -- existem em pt-BR; sem veto o "c cedilha" turco caia como acento
  -- forte portugues e a mensagem sumia sem traduzir.
  if string.find(lower, "\196\159", 1, true) or string.find(lower, "\196\158", 1, true)
      or string.find(lower, "\197\159", 1, true) or string.find(lower, "\197\158", 1, true)
      or string.find(lower, "\196\177", 1, true) or string.find(lower, "\196\176", 1, true) then
    return false
  end
  local seen, count, strong = {}, 0, false
  local ambig, ultra = 0, false
  for w in string.gmatch(lower, "[%a\128-\255']+") do
    w = string.gsub(w, "^'+", ""); w = string.gsub(w, "'+$", "")
    if PT_AMBIG[w] then ambig = ambig + 1 end
    if PT_ULTRA[w] then ultra = true end
    if string.len(w) >= 2 and PT_WORDS[w] and not seen[w] then
      seen[w] = true; count = count + 1
      if PT_STRONG[w] then strong = true end
    end
  end
  -- Veto ambiguo: palavra EN/ES presente, sem portugues inconfundivel e
  -- sem acento forte (a/o/c com til/cedilha) -> nao e pt-BR, traduz.
  if ambig > 0 and not ultra
      and not (string.find(lower, "\195\163", 1, true)
        or string.find(lower, "\195\181", 1, true)
        or string.find(lower, "\195\167", 1, true)) then
    return false
  end
  if strong then return true end
  if count >= (minWords or 2) then return true end
  if count >= 1 and (string.find(lower, "ã", 1, true) or string.find(lower, "õ", 1, true)
      or string.find(lower, "ç", 1, true) or string.find(lower, "á", 1, true)
      or string.find(lower, "é", 1, true) or string.find(lower, "í", 1, true)
      or string.find(lower, "ó", 1, true) or string.find(lower, "ú", 1, true)
      or string.find(lower, "â", 1, true) or string.find(lower, "ê", 1, true)
      or string.find(lower, "ô", 1, true) or string.find(lower, "à", 1, true)) then return true end
  return false
end


-- Turco de entrada (espelha MessageFilter.LooksTurkish do console):
-- caracteres exclusivos (UTF-8 C4/C5) ou 2+ palavras turcas comuns.
local TR_WORDS = { ["bir"]=true, ["çok"]=true, ["cok"]=true, ["için"]=true,
  ["icin"]=true, ["merhaba"]=true, ["selam"]=true, ["teşekkür"]=true,
  ["tesekkur"]=true, ["ederim"]=true, ["evet"]=true, ["hayır"]=true,
  ["hayir"]=true, ["tamam"]=true, ["lütfen"]=true, ["lutfen"]=true,
  ["arkadaşlar"]=true, ["arkadaslar"]=true, ["gelin"]=true, ["bekleyin"]=true,
  ["yardım"]=true, ["yardim"]=true, ["istiyorum"]=true, ["lazım"]=true,
  ["lazim"]=true, ["şimdi"]=true, ["simdi"]=true, ["sonra"]=true,
  ["bugün"]=true, ["bugun"]=true, ["yarın"]=true, ["yarin"]=true,
  ["nerede"]=true, ["neden"]=true, ["nasıl"]=true, ["nasil"]=true,
  ["çünkü"]=true, ["cunku"]=true, ["güzel"]=true, ["guzel"]=true,
  ["hazırız"]=true, ["haziriz"]=true, ["katıl"]=true, ["katil"]=true,
  ["davet"]=true, ["zindan"]=true, ["görev"]=true, ["gorev"]=true,
  ["altın"]=true, ["altin"]=true, ["satıyorum"]=true, ["satiyorum"]=true,
  ["görüşürüz"]=true, ["gorusuruz"]=true, ["günaydın"]=true,
  ["gunaydin"]=true, ["kolay"]=true, ["gelsin"]=true }
local function LooksTurkish(t)
  if not t or t == "" then return false end
  local lower = string.lower(t)
  if string.find(lower, "\196\159", 1, true) or string.find(lower, "\196\158", 1, true)
      or string.find(lower, "\197\159", 1, true) or string.find(lower, "\197\158", 1, true)
      or string.find(lower, "\196\177", 1, true) or string.find(lower, "\196\176", 1, true) then
    return true
  end
  local hits = 0
  for w in string.gmatch(lower, "[%a\128-\255']+") do
    w = string.gsub(w, "^'+", ""); w = string.gsub(w, "'+$", "")
    if TR_WORDS[w] then
      hits = hits + 1
      if hits >= 2 then return true end
    end
  end
  return false
end
-- Espanhol de entrada (espelha MessageFilter.LooksSpanish do console):
-- n com til / sinais invertidos (UTF-8 C3 B1 / C2 BF / C2 A1), palavra
-- inconfundivel sozinha (hola/gracias/necesito...) ou 2+ palavras
-- espanholas com 1 inconfundivel. Compartilhada com pt (grupo/ayuda/
-- vamos) sozinha nunca dispara.
local ES_WORDS = { ["hola"]=true, ["gracias"]=true, ["adiós"]=true, ["adios"]=true,
  ["buenas"]=true, ["noches"]=true, ["días"]=true, ["necesito"]=true, ["necesitamos"]=true, ["necesita"]=true, ["necesitan"]=true, ["buscamos"]=true,
  ["busco"]=true, ["alguien"]=true, ["nadie"]=true, ["mañana"]=true,
  ["hermandad"]=true, ["mazmorra"]=true, ["curandero"]=true, ["sanador"]=true,
  ["invítame"]=true, ["invitame"]=true, ["ayúdame"]=true, ["ayudame"]=true,
  ["entonces"]=true, ["también"]=true, ["tambien"]=true, ["donde"]=true,
  ["dónde"]=true, ["cuando"]=true, ["cuándo"]=true, ["quien"]=true,
  ["quién"]=true, ["cuanto"]=true, ["cuánto"]=true, ["mucho"]=true,
  ["mucha"]=true, ["muchos"]=true, ["muchas"]=true, ["pero"]=true,
  ["sin"]=true, ["los"]=true, ["las"]=true, ["del"]=true, ["estoy"]=true,
  ["están"]=true, ["estan"]=true, ["soy"]=true, ["eres"]=true, 
  ["tengo"]=true, ["tienes"]=true, ["tiene"]=true, ["tenemos"]=true,
  ["tienen"]=true, ["quiero"]=true, ["quieres"]=true, ["quiere"]=true,
  ["queremos"]=true, ["puedo"]=true, ["puedes"]=true, ["puede"]=true,
  ["pueden"]=true, ["hacer"]=true, ["hago"]=true, ["haces"]=true,
  ["hace"]=true, ["hacemos"]=true, ["hacen"]=true, ["jugar"]=true,
  ["oye"]=true, ["mira"]=true, ["escucha"]=true, ["dime"]=true,
  ["dice"]=true, ["dicen"]=true, ["voy"]=true, ["vas"]=true, ["va"]=true,
  ["van"]=true, ["venir"]=true, ["vengo"]=true, ["vienes"]=true,
  ["viene"]=true, ["vienen"]=true, ["salir"]=true, ["salgo"]=true,
  ["sales"]=true, ["sale"]=true, ["llegar"]=true, ["llego"]=true,
  ["llega"]=true, ["llegamos"]=true, ["quedar"]=true, ["quedo"]=true,
  ["queda"]=true, ["sigo"]=true, ["sigue"]=true,
  ["volver"]=true, ["vuelvo"]=true, ["vuelve"]=true, ["volvemos"]=true,
  ["morir"]=true, ["muero"]=true, ["muere"]=true, ["morimos"]=true,
  ["revivir"]=true, ["resucitar"]=true, ["huir"]=true, ["daño"]=true,
  ["peligro"]=true, ["pequeño"]=true, ["pequeno"]=true, ["nuevo"]=true,
  ["viejo"]=true, ["primero"]=true, ["mejor"]=true, ["peor"]=true,
  ["lleno"]=true, ["vacío"]=true, ["vacio"]=true, ["listo"]=true,
  ["lista"]=true, ["bueno"]=true, ["buena"]=true, ["buenos"]=true,
  ["saludos"]=true, ["porfa"]=true, ["venga"]=true, ["dale"]=true,
  ["botín"]=true, ["botin"]=true, ["invitar"]=true,
  ["invita"]=true, ["inviten"]=true, ["ayudar"]=true, ["esperen"]=true,
  ["vengan"]=true, ["maten"]=true, ["perdón"]=true, ["perdon"]=true,
  ["hasta"]=true, ["luego"]=true, ["nosotros"]=true, ["vosotros"]=true,
  ["ellos"]=true, ["ellas"]=true, ["usted"]=true, ["ustedes"]=true,
  ["esto"]=true, ["eso"]=true, ["aquí"]=true, ["aqui"]=true, ["allí"]=true,
  ["alli"]=true, ["ahora"]=true, ["hoy"]=true, ["ayer"]=true,
  ["siempre"]=true, ["nunca"]=true, ["tampoco"]=true, ["muy"]=true,
  ["más"]=true, ["mas"]=true, ["bien"]=true, ["sí"]=true,
  ["porque"]=true, ["para"]=true, ["con"]=true, ["una"]=true, ["unos"]=true,
  ["unas"]=true, ["el"]=true, ["la"]=true, ["lo"]=true, ["en"]=true,
  ["de"]=true, ["que"]=true, ["es"]=true, ["se"]=true, ["me"]=true,
  ["te"]=true, ["nos"]=true, ["mi"]=true, ["tu"]=true, ["su"]=true,
  ["al"]=true, ["como"]=true, ["ya"]=true, ["esta"]=true,
  ["estos"]=true, ["estas"]=true, ["ese"]=true, ["esa"]=true, ["esos"]=true,
  ["esas"]=true, ["todo"]=true, ["toda"]=true, ["todos"]=true, ["todas"]=true,
  ["otro"]=true, ["otra"]=true, ["otros"]=true, ["otras"]=true,
  ["mismo"]=true, ["misma"]=true, ["cada"]=true, ["sobre"]=true,
  ["entre"]=true, ["antes"]=true, ["después"]=true, ["despues"]=true,
  ["durante"]=true, ["mientras"]=true, ["aunque"]=true, ["grupo"]=true,
  ["ayuda"]=true, ["vamos"]=true, ["estamos"]=true, ["tanque"]=true,
  ["hora"]=true, ["semana"]=true, ["dia"]=true, ["tarde"]=true,
  ["noche"]=true, ["gente"]=true, ["favor"]=true, ["feliz"]=true,
  ["vida"]=true, ["muerte"]=true, ["cura"]=true, ["calma"]=true,
  ["tranquilo"]=true, ["espera"]=true, ["preciso"]=true, ["funciona"]=true,
  ["lugar"]=true, ["falta"]=true, ["mundo"]=true, ["vivo"]=true,
  ["muerto"]=true, ["casa"]=true, ["come"]=true, ["solo"]=true,
  ["total"]=true, ["final"]=true, ["normal"]=true, ["grande"]=true,
  ["lento"]=true, ["triste"]=true, ["falso"]=true, ["confuso"]=true,
  ["ocupado"]=true, ["cansado"]=true, ["perdido"]=true, ["complicado"]=true,
  ["difícil"]=true, ["dificil"]=true, ["fácil"]=true, ["facil"]=true,
  ["estaba"]=true, ["queria"]=true, ["podia"]=true, ["sabia"]=true,
  ["fui"]=true, ["vimos"]=true, ["damos"]=true, ["manda"]=true,
  ["mata"]=true, ["compro"]=true, ["demora"]=true, ["dormir"]=true,
  ["comer"]=true, ["tomar"]=true, ["segundo"]=true, ["minuto"]=true,
  ["mes"]=true, ["ano"]=true, ["año"]=true, ["domingo"]=true,
  ["sábado"]=true, ["sabado"]=true, ["viernes"]=true, ["jueves"]=true,
  ["miércoles"]=true, ["miercoles"]=true, ["martes"]=true, ["lunes"]=true,
  ["norte"]=true, ["sur"]=true, ["oeste"]=true,
  ["frente"]=true, ["dentro"]=true, ["fuera"]=true, ["arriba"]=true,
  ["abajo"]=true, ["izquierda"]=true, ["derecha"]=true, ["cerca"]=true,
  ["lejos"]=true, ["junto"]=true, ["juntos"]=true, 
  ["amiga"]=true, ["amigos"]=true, ["jugador"]=true, ["jugadores"]=true,
  ["guerrero"]=true, ["paladín"]=true, ["paladin"]=true, ["cazador"]=true,
  ["pícaro"]=true, ["picaro"]=true, ["chamán"]=true,
  ["chaman"]=true, ["mago"]=true, ["brujo"]=true, ["druida"]=true,
  ["caballero"]=true, ["misión"]=true, ["mision"]=true, ["tarea"]=true,
  ["objetivo"]=true, ["tesoro"]=true, ["llave"]=true,
  ["puerta"]=true, ["punto"]=true,
  ["puntos"]=true, ["habilidad"]=true, ["hechizo"]=true,
  ["magia"]=true, ["energía"]=true, 
  ["rabia"]=true, ["foco"]=true, ["maldición"]=true, ["maldicion"]=true,
  ["veneno"]=true, ["enfermedad"]=true, ["fuego"]=true, ["hielo"]=true,
  ["rayo"]=true, ["luz"]=true, ["naturaleza"]=true,
  ["sagrado"]=true, ["profano"]=true, ["arcano"]=true, ["crítico"]=true,
  ["esquiva"]=true, ["bloqueo"]=true,
  ["velocidad"]=true, ["distancia"]=true, ["área"]=true,
  ["area"]=true, ["amenaza"]=true, ["agro"]=true, ["provocación"]=true,
  ["provocacion"]=true, ["interrupción"]=true, ["interrupcion"]=true,
  ["miedo"]=true, ["raíz"]=true, 
  ["lentitud"]=true, ["limpieza"]=true, ["preparado"]=true, ["libre"]=true,
  ["rápido"]=true, ["rapido"]=true, ["enorme"]=true, ["gigante"]=true,
  ["antiguo"]=true, ["malo"]=true, ["óptimo"]=true, ["optimo"]=true,
  ["pésimo"]=true, ["pesimo"]=true, ["perfecto"]=true, ["simple"]=true,
  ["posible"]=true, ["imposible"]=true, ["probable"]=true, ["cierto"]=true,
  ["errado"]=true, ["verdadero"]=true, ["bravo"]=true, ["calmo"]=true,
  ["preocupado"]=true, ["suerte"]=true, ["éxito"]=true, ["exito"]=true,
  ["fracaso"]=true, 
  ["bienvenido"]=true, ["bienvenida"]=true, ["chao"]=true,
  ["cuídate"]=true, ["cuidate"]=true, ["ánimo"]=true, ["animo"]=true,
  ["órale"]=true, ["orale"]=true, ["ándale"]=true, ["andale"]=true,
  ["tío"]=true, ["tio"]=true, ["tía"]=true, ["tia"]=true, ["guay"]=true,
  ["mola"]=true, ["hala"]=true }
local ES_ULTRA = { ["noches"]=true, ["días"]=true, ["hola"]=true, ["gracias"]=true, ["adiós"]=true, ["adios"]=true,
  ["necesito"]=true, ["necesitamos"]=true, ["necesita"]=true, ["necesitan"]=true, ["buscamos"]=true, ["alguien"]=true,
  ["nadie"]=true, ["mañana"]=true, ["hermandad"]=true, ["mazmorra"]=true,
  ["curandero"]=true, ["sanador"]=true, ["invítame"]=true, ["invitame"]=true,
  ["ayúdame"]=true, ["ayudame"]=true, ["entonces"]=true, ["también"]=true,
  ["tambien"]=true, ["dónde"]=true, ["cuándo"]=true, ["quién"]=true, ["donde"]=true, ["cuando"]=true, ["quien"]=true, ["cuanto"]=true, ["necesita"]=true, ["necesitan"]=true,
  ["cuánto"]=true, ["mucho"]=true, ["pero"]=true, ["los"]=true, ["las"]=true,
  ["del"]=true, ["estoy"]=true, ["están"]=true, ["estan"]=true, ["soy"]=true,
  ["eres"]=true, ["tengo"]=true, ["tienes"]=true,
  ["tiene"]=true, ["tenemos"]=true, ["tienen"]=true, ["quiero"]=true,
  ["quieres"]=true, ["quiere"]=true, ["queremos"]=true, ["puedo"]=true,
  ["puedes"]=true, ["puede"]=true, ["pueden"]=true, ["hacer"]=true,
  ["hago"]=true, ["haces"]=true, ["hace"]=true, ["hacemos"]=true,
  ["hacen"]=true, ["jugar"]=true, ["oye"]=true, ["mira"]=true,
  ["escucha"]=true, ["dime"]=true, ["dice"]=true, ["dicen"]=true,
  ["voy"]=true, ["vas"]=true, ["van"]=true, ["venir"]=true, ["vengo"]=true,
  ["vienes"]=true, ["viene"]=true, ["vienen"]=true, ["salir"]=true,
  ["salgo"]=true, ["sales"]=true, ["sale"]=true, ["llegar"]=true,
  ["llego"]=true, ["llega"]=true, ["llegamos"]=true, ["quedar"]=true,
  ["quedo"]=true, ["queda"]=true, ["sigo"]=true,
  ["sigue"]=true, ["volver"]=true, ["vuelvo"]=true, ["vuelve"]=true,
  ["volvemos"]=true, ["morir"]=true, ["muero"]=true, ["muere"]=true,
  ["morimos"]=true, ["revivir"]=true, ["resucitar"]=true, ["huir"]=true,
  ["daño"]=true, ["pequeño"]=true, ["pequeno"]=true, ["nuevo"]=true,
  ["viejo"]=true, ["primero"]=true, ["mejor"]=true, ["peor"]=true,
  ["lleno"]=true, ["vacío"]=true, ["vacio"]=true, ["listo"]=true,
  ["bueno"]=true, ["buena"]=true, ["buenos"]=true, ["saludos"]=true,
  ["porfa"]=true, ["venga"]=true, ["botín"]=true,
  ["botin"]=true, ["invitar"]=true, ["invita"]=true, ["inviten"]=true,
  ["ayudar"]=true, ["esperen"]=true, ["vengan"]=true, ["maten"]=true,
  ["perdón"]=true, ["perdon"]=true, ["hasta"]=true, ["luego"]=true,
  ["nosotros"]=true, ["vosotros"]=true, ["ellos"]=true, ["ellas"]=true,
  ["usted"]=true, ["ustedes"]=true, ["esto"]=true, ["eso"]=true,
  ["aquí"]=true, ["allí"]=true, ["alli"]=true, ["ahora"]=true, ["hoy"]=true,
  ["ayer"]=true, ["tampoco"]=true, ["muy"]=true, ["más"]=true,
  ["bien"]=true, ["sí"]=true, ["año"]=true, ["viernes"]=true,
  ["jueves"]=true, ["miércoles"]=true, ["miercoles"]=true, ["martes"]=true,
  ["lunes"]=true, ["sur"]=true, ["fuera"]=true,
  ["arriba"]=true, ["abajo"]=true, ["izquierda"]=true, ["derecha"]=true,
  ["cerca"]=true, ["lejos"]=true, ["jugador"]=true,
  ["jugadores"]=true, ["guerrero"]=true, ["paladín"]=true, ["cazador"]=true,
  ["pícaro"]=true, ["picaro"]=true, ["chamán"]=true,
  ["chaman"]=true, ["brujo"]=true, ["caballero"]=true, ["misión"]=true,
  ["mision"]=true, ["tarea"]=true, ["tesoro"]=true,
  ["llave"]=true, ["puerta"]=true, 
  ["punto"]=true, ["habilidad"]=true, ["hechizo"]=true,
  ["energía"]=true, ["rabia"]=true,
  ["maldición"]=true, ["maldicion"]=true, ["enfermedad"]=true,
  ["fuego"]=true, ["hielo"]=true, ["rayo"]=true, 
  ["naturaleza"]=true, ["crítico"]=true, 
  ["bloqueo"]=true, ["velocidad"]=true, ["amenaza"]=true,
  ["provocación"]=true, ["interrupción"]=true, 
  ["miedo"]=true, ["raíz"]=true, ["lentitud"]=true, ["limpieza"]=true,
  ["suerte"]=true, ["éxito"]=true, ["exito"]=true, ["fracaso"]=true,
  ["bienvenido"]=true,
  ["bienvenida"]=true, ["cuídate"]=true, ["cuidate"]=true, ["ánimo"]=true,
  ["órale"]=true, ["orale"]=true, ["ándale"]=true, ["andale"]=true,
  ["tío"]=true, ["tio"]=true, ["guay"]=true, ["mola"]=true, ["vale"]=true }
local function LooksSpanish(t)
  if not t or t == "" then return false end
  if LooksTurkish(t) then return false end
  local lower = string.lower(t)
  if string.find(lower, "\195\177", 1, true) or string.find(lower, "\195\145", 1, true)
      or string.find(lower, "\194\191", 1, true)
      or string.find(lower, "\194\161", 1, true) then
    return true
  end
  local seen, count, ultra, single = {}, 0, false, nil
  for w in string.gmatch(lower, "[%a\128-\255']+") do
    w = string.gsub(w, "^'+", ""); w = string.gsub(w, "'+$", "")
    if ES_WORDS[w] and not seen[w] then
      seen[w] = true; count = count + 1; single = w
    end
    if ES_ULTRA[w] then ultra = true end
  end
  if count == 1 and ultra and (single == "hola" or single == "gracias"
      or single == "adiós" or single == "adios" or single == "necesito"
      or single == "buscamos" or single == "alguien" or single == "nadie"
      or single == "hermandad" or single == "mazmorra") then
    return true
  end
  return ultra and count >= 2
end
-- Prefixo da traducao de entrada: no modo EN<->TR (meu idioma turco ou
-- ingles) o destino depende da origem detectada: turco vira ingles
-- [EN], ingles vira turco [TR]. Fora desse modo, prefixo do meu idioma.
local function IncomingPrefix(orig)
  local mine = MyLanguage()
  if mine == "tr-TR" or mine == "tr"
      or string.sub(mine, 1, 3) == "en-" then
    if LooksTurkish(orig) then return "[EN]" end
    if LooksSpanish(orig) then return DispPrefix() end
    if LooksPortuguese(orig, 2) then return DispPrefix() end
    return "[TR]"
  end
  return DispPrefix()
end

-- ---- 消息事件 → 频道标签 ----
local EVENTS = {
  CHAT_MSG_SAY = "SAY", CHAT_MSG_YELL = "YELL", CHAT_MSG_WHISPER = "WHISPER",
  CHAT_MSG_PARTY = "PARTY", CHAT_MSG_PARTY_LEADER = "PARTY",
  CHAT_MSG_GUILD = "GUILD", CHAT_MSG_OFFICER = "GUILD",
  CHAT_MSG_RAID = "RAID", CHAT_MSG_RAID_LEADER = "RAID", CHAT_MSG_RAID_WARNING = "RAID_WARNING",
  CHAT_MSG_BATTLEGROUND = "BATTLEGROUND", CHAT_MSG_BATTLEGROUND_LEADER = "BATTLEGROUND",
  CHAT_MSG_CHANNEL = "CHANNEL",
}
local CHAT_TYPE = {
  SAY = "SAY", YELL = "YELL", WHISPER = "WHISPER", PARTY = "PARTY",
  GUILD = "GUILD", RAID = "RAID", RAID_WARNING = "RAID_WARNING", BATTLEGROUND = "BATTLEGROUND", CHANNEL = "CHANNEL",
}

-- DLL Poll 返回 {"id":"..","translation":"..","error":".."} 的最小 JSON 字符串读取
local function JsonGetString(json, key)
  if not json or not key then return nil end
  local ks, ke = string.find(json, '"' .. key .. '"', 1, true)
  if not ks then return nil end
  local colon = string.find(json, ":", ke + 1, true)
  if not colon then return nil end
  local i = colon + 1
  while i <= string.len(json) do
    local ch = string.sub(json, i, i)
    if ch ~= " " and ch ~= "\t" and ch ~= "\n" and ch ~= "\r" then break end
    i = i + 1
  end
  if string.sub(json, i, i) ~= '"' then return nil end
  local out, j = "", i + 1
  while j <= string.len(json) do
    local ch = string.sub(json, j, j)
    if ch == "\\" and j < string.len(json) then
      local nc = string.sub(json, j + 1, j + 1)
      if nc == '"' then out = out .. '"'
      elseif nc == "\\" then out = out .. "\\"
      elseif nc == "/" then out = out .. "/"
      elseif nc == "n" then out = out .. "\n"
      elseif nc == "r" then out = out .. "\r"
      elseif nc == "t" then out = out .. "\t"
      elseif nc == "u" then
        local cp = tonumber(string.sub(json, j + 2, j + 5), 16)
        if cp and cp >= 32 then
          if cp < 0x80 then out = out .. string.char(cp)
          elseif cp < 0x800 then
            out = out .. string.char(0xC0 + math.floor(cp / 64), 0x80 + cp % 64)
          else
            out = out .. string.char(0xE0 + math.floor(cp / 4096),
              0x80 + math.floor(cp / 64) % 64, 0x80 + cp % 64)
          end
        end
        j = j + 4
      else out = out .. nc end
      j = j + 2
    elseif ch == '"' then
      return out
    else
      out = out .. ch
      j = j + 1
    end
  end
  return out
end

-- ---- 译文显示：统一走 DEFAULT_CHAT_FRAME（带玩家链接头，显示期拼装）----
local EnsureLinks  -- definido abaixo (links); EchoOriginal usa via upvalue
-- Roteamento por frame: a traducao tem que aparecer na MESMA janela de
-- chat onde o original apareceria (guilda/raide em janela separada nao
-- pode cair no General/DEFAULT_CHAT_FRAME). O filtro de supressao e
-- chamado por frame (chatFrame) para cada janela que exibiria a
-- mensagem; registramos esses frames na entrada pendente e exibimos
-- neles. Sem registro (captura pelo frame de eventos), calculamos as
-- janelas pelo tipo de mensagem/canal configurados (GetChatWindow*).
local function RecordFrame(p, frame)
  if not p or not frame then return end
  p.frames = p.frames or {}
  p.frameSet = p.frameSet or {}
  if not p.frameSet[frame] then
    p.frameSet[frame] = true
    table.insert(p.frames, frame)
  end
end
local function FramesForMessage(tag, chatType, chanName)
  local frames = {}
  if not GetChatWindowMessages then return frames end
  local want = chatType or CHAT_TYPE[tag] or tag
  if tag and string.sub(tag, 1, 8) == "CHANNEL:" then want = "CHANNEL" end
  local chanNum = tag and tonumber(string.match(tag, "^CHANNEL:(%d+)"))
  local chanBase = chanName and string.match(tostring(chanName), "^%d+%.%s*(.+)$")
    or chanName
  for i = 1, (NUM_CHAT_WINDOWS or 10) do
    local frame = getglobal("ChatFrame" .. i)
    if frame then
      local match = false
      for _, mt in ipairs({ GetChatWindowMessages(i) }) do
        if mt == want then match = true end
        -- Aviso de raide tambem mora na janela da raide
        if want == "RAID_WARNING" and mt == "RAID" then match = true end
      end
      if match and want == "CHANNEL" and GetChatWindowChannels then
        match = false
        local chans = { GetChatWindowChannels(i) }
        for j = 1, #chans do
          local v = chans[j]
          if type(v) == "number" and chanNum and v == chanNum then
            match = true
          elseif type(v) == "string" and chanBase
              and string.lower(v) == string.lower(tostring(chanBase)) then
            match = true
          end
        end
      end
      if match then table.insert(frames, frame) end
    end
  end
  return frames
end
local function ResolveFrames(p)
  if p and p.frames and #p.frames > 0 then return p.frames end
  if p then
    local frames = FramesForMessage(p.tag, p.chatType, p.chanName)
    if #frames > 0 then p.frames = frames return frames end
  end
  return nil
end
local function DisplayLine(text, r, g, b, p)
  local frames = ResolveFrames(p)
  if frames and #frames > 0 then
    for _, frame in ipairs(frames) do
      frame:AddMessage(text, r, g, b)
    end
    return
  end
  if DEFAULT_CHAT_FRAME then
    DEFAULT_CHAT_FRAME:AddMessage(text, r, g, b)
  end
end

-- 翻译失败/超时兜底：回显原文并重建头部（频道标签+玩家链接），不再只显正文
local function EchoOriginal(p)
  local line = ""
  if p.chanLabel ~= "" then line = line .. p.chanLabel .. " " end
  -- v49：原色模式整行走频道色（TryCapture 已按 customR 取好）；
  -- 回显与译文同色，[译] 前缀的有无区分是否真的翻译了
  local lr, lg, lb = p.r or 1, p.g or 0.4, p.b or 0.4
  if p.sender ~= "" then
    line = line .. "|Hplayer:" .. p.sender .. "|h[" .. p.sender .. "]|h： "
  end
  DisplayLine(line .. p.text, lr, lg, lb, p)
end

-- ---- 捕获去重查询：只查不标（标记由 TryCapture 负责）----
-- v33 修复：SeenMark 先标后查会自吞事件帧自己的捕获（说/团队零捕获根因）
local seen = {}
local function SeenCheck(ch, sender, msg)
  if ch == "RAID_WARNING" then ch = "RAID" end  -- espelho /rw+/raid = 1 msg
  local key = ch .. "|" .. tostring(sender) .. "|" .. msg
  return seen[key] and GetTime() - seen[key] < 4
end

-- 捕获主体：入队翻译。返回 "queued"（首次）或 "dup"（重复）。
-- v47：自定义频道按编号取色——ChatTypeInfo.CHANNEL 是所有自定义频道共用
-- 的一个颜色，CHANNEL:n 编号查表得 nil 后全部回退白色，综合/本地无法区分。
-- 编号 1-10 各配一色（深色聊天背景可读），超出按 10 取模循环。
local CHAN_NUM_COLORS = {
  {1, .72, .35}, {.55, 1, .55}, {.45, .75, 1}, {1, .55, .55}, {1, .9, .4},
  {.7, .6, 1}, {.4, 1, .9}, {1, .6, .85}, {.85, .85, .5}, {.6, .85, 1},
}
local function ChanNumColor(num)
  local c = CHAN_NUM_COLORS[((num - 1) % #CHAN_NUM_COLORS) + 1]
  return c[1], c[2], c[3]
end

local function TryCapture(ch, msg, sender, chanLabel, isRaidWarning, chatType, chanName)
  local keyCh = (ch == "RAID_WARNING") and "RAID" or ch
  local key = keyCh .. "|" .. tostring(sender) .. "|" .. msg
  if seen[key] and GetTime() - seen[key] < 4 then
    return "dup"
  end

  if dbg.raw < 30 then
    dbg.raw = dbg.raw + 1
    WoWTranslate_Diag("WTC_RAW #" .. dbg.raw .. " ch=" .. ch ..
      " sender=" .. tostring(sender) .. " text=" .. string.sub(msg, 1, 160))
  end

  -- 消息风暴限流：待翻译积压过多时放弃新消息（原文自然显示，防显示风暴）
  local backlog = 0
  for _, p in pairs(pending) do backlog = backlog + 1 end
  if backlog >= 60 and not isRaidWarning then
    WoWTranslate_Diag("WTC_STORM skip (backlog=" .. backlog .. ")")
    return "queued"
  end
  seen[key] = GetTime()
  counter = counter + 1
  local mid = "m" .. counter
  local r, g, b
  if string.sub(ch, 1, 8) == "CHANNEL:" then
    if customColorR >= 0 then
      r, g, b = customColorR, customColorG, customColorB
    else
      -- 原色(-2)与按编号(-1)都以 ChatTypeInfo.CHANNEL 为准（经典频道黄）
      local ci = ChatTypeInfo.CHANNEL
      r, g, b = ci and ci.r or 1, ci and ci.g or .8, ci and ci.b or .5
    end
  else
    local ci = ChatTypeInfo[CHAT_TYPE[ch]]
    r, g, b = ci and ci.r, ci and ci.g, ci and ci.b
  end
  pending[mid] = { sender = tostring(sender or ""), text = msg, rw = isRaidWarning or false,
                   chanLabel = chanLabel or "", suppressed = false,
                   tag = ch, chatType = chatType, chanName = chanName,
                   frames = {}, frameSet = {},
                   r = r, g = g, b = b,
                   t = GetTime(), done = false }
  local ok = pcall(function()
    local rr = WoWTranslate_Translate("\1" .. ch .. "\1" .. msg, "en", "pt", mid)
    if rr ~= "ok" then
      WoWTranslate_Diag("WTC_QUEUERR " .. tostring(rr))
    end
  end)
  if not ok then
    pending[mid] = nil
  end
  return "queued"
end

-- 频道显示标签：自定义频道用事件给出的频道名，标准频道用固定中文
local CHAN_PT = { SAY = "[Dizer]", YELL = "[Gritar]", WHISPER = "[Sussurrar]", PARTY = "[Grupo]",
  GUILD = "[Guilda]", RAID = "[Raide]", RAID_WARNING = "[Aviso de Raide]", BATTLEGROUND = "[Campo de Batalha]" }
local function ChanLabel(ch, event, ...)
  if ch == "CHANNEL" then
    local nm = select(2, ...)   -- CHAT_MSG_CHANNEL: msg, sender, lang, channelName
    if nm and nm ~= "" then return "[" .. tostring(nm) .. "]" end
    return "[Mundo]"
  end
  if event == "CHAT_MSG_RAID_WARNING" then return "[Aviso de Raide]" end
  return CHAN_PT[ch] or ""
end

-- v46：自定义频道按编号上报（CHANNEL:编号）——控制台据此归类
-- （综合含世界 / 本地防务 / 其他自定义），编号取自频道名前缀（如 "2. 综合"）
local function ChannelTag(ch, ...)
  if ch ~= "CHANNEL" then return ch end
  local nm = select(2, ...)
  local num = nm and string.match(tostring(nm), "^(%d+)")
  return num and ("CHANNEL:" .. num) or "CHANNEL"
end


-- 消息是否应送翻（频道已知 + 非空 + 非自己发言 + 非中文 + 非已译标识）
-- 中文判定（编码无关）：任一字节 >= 0x81 即含 CJK（GBK 双字节首位/UTF-8 首字节均为高位）
-- ——事件参数是纯正文（无头污染），该判定不再误伤"中文 ID 玩家的英文消息"
-- Marcador da saida traduzida: o servidor e ingles, entao [EN].
-- Antes era [TR] (translated), que colidia com o prefixo do turco
-- [TR] quando "meu idioma" = Turco: a saida em ingles parecia turco.
local OUTGOING_MARK = "[EN]"
local LEGACY_OUTGOING_MARK = "[TR]"
local function StartsWithMark(msg, mark)
  local t = string.gsub(tostring(msg or ""), "^%s+", "")
  return string.sub(t, 1, string.len(mark)) == mark
end
local function ShouldTranslate(event, msg, sender)
  local ch = EVENTS[event]
  if not ch or not msg or msg == "" then return nil end
  if GetTime() < deadUntil then return nil end   -- 熔断冷却：放行原文
  local me = UnitName and UnitName("player")
  if me and me ~= "" and sender == me then return nil end
  local mark = DispPrefix()
  if StartsWithMark(msg, mark) then return nil end   -- ja traduzido (meu idioma)
  if StartsWithMark(msg, OUTGOING_MARK) then return nil end    -- saida traduzida [EN]
  if StartsWithMark(msg, LEGACY_OUTGOING_MARK) and mark ~= LEGACY_OUTGOING_MARK then return nil end -- legado [TR]
  if IsPtMine() and LooksPortuguese(msg, 2) and not LooksSpanish(msg) then return nil end   -- já no meu idioma (pt-BR)   -- 中文消息不送翻（双方都装软件时的重复根源）
  return ch
end

-- ---- 压制过滤器（方案 1：replace 模式压住原文，译文由轮询显示）----
-- ChatFrame_AddMessageEventFilter(event, filter)：按事件全局注册。
-- 实测若该客户端过滤器链不回调（v28 疑似），压制退化为追加显示，无损。
local suppressCount = 0
local function WTCSuppressFilter(chatFrame, event, msg, sender, ...)
  local ch = ShouldTranslate(event, msg, sender)
  if not ch then return false end
  TryCapture(ChannelTag(ch, ...), msg, sender, ChanLabel(ch, event, ...),
    event == "CHAT_MSG_RAID_WARNING", string.sub(event, 10),
    ch == "CHANNEL" and select(2, ...) or nil)
  -- queued 与 dup 统一处理：dup = 事件帧先入队（派发顺序竞争），条目已在
  -- pending 里——匹配同发送者最新未完成条目标记压制。只处理 queued 会让
  -- dup 时过滤器放行 → 原文漏网 + 译文追加 = 双行显示（小队/团队漏替根因）。
  local snd = tostring(sender or "")
  local newest, newestT
  for _, p in pairs(pending) do
    if p.sender == snd and p.text == msg and not p.done and (newestT == nil or p.t > newestT) then
      newest, newestT = p, p.t
    end
  end
  if not newest then return false end   -- 无条目（风暴丢弃）→ 放行原文
  -- Este frame exibiria o original: a traducao vai para ele (mesma
  -- janela de guilda/raide/grupo), nao para o General.
  RecordFrame(newest, chatFrame)
  -- 仅 replace 模式压制原文；both 模式放行（原文照显，译文由轮询追加）
  if DisplayMode() ~= "replace" then return false end
  newest.suppressed = true
  suppressCount = suppressCount + 1
  if suppressCount <= 3 then
    WoWTranslate_Diag("WTC_FILTERCAP #" .. suppressCount .. " ch=" .. ch ..
      " sender=" .. tostring(sender) .. " mode=" .. DisplayMode())
  end
  return true
end

for ev in pairs(EVENTS) do
  ChatFrame_AddMessageEventFilter(ev, WTCSuppressFilter)
end
-- v50-x64：chunk 执行期严禁调用注册的 C 函数（Grimfall v38 教训：
-- 嵌套 FrameScript_Execute 期间客户端校验 C 函数指针）。改写纯 Lua 标记，
-- 由引擎在块返回后裸读 WTC_GATE_INFO。
WTC_GATE_INFO = "st2:filters-reg"

-- ---- 引擎级事件帧（兜底捕获：过滤器链不回调的客户端由此入队，无压制）----
local ef = CreateFrame("Frame")
local evlist = {}
for ev in pairs(EVENTS) do table.insert(evlist, ev) end
for _, ev in ipairs(evlist) do ef:RegisterEvent(ev) end
-- v33 诊断：事件帧收到的所有事件（前 12 个），区分"引擎未派发"与"处理分支问题"
local dbgEv, evCount = {}, 0
ef:SetScript("OnEvent", function(self, event, msg, sender, ...)
  if evCount < 12 then
    evCount = evCount + 1
    WoWTranslate_Diag("WTC_EVT #" .. evCount .. " ev=" .. tostring(event) ..
      " msg=" .. string.sub(tostring(msg), 1, 40) ..
      " sender=" .. tostring(sender))
  end
  local ch = ShouldTranslate(event, msg, sender)
  if not ch then return end
  -- 自己的消息回显不处理
  local me = UnitName and UnitName("player")
  if me and me ~= "" and sender == me then return end

  -- 过滤器已捕获过的（60s 窗口）→ 跳过
  if SeenCheck(ch, tostring(sender or ""), msg) then return end
  TryCapture(ChannelTag(ch, ...), msg, sender, ChanLabel(ch, event, ...),
    event == "CHAT_MSG_RAID_WARNING", string.sub(event, 10),
    ch == "CHANNEL" and select(2, ...) or nil)
end)

-- v33 探针：包装前 3 个聊天框的 OnEvent 脚本（EUI/巨龙UI 若替换了脚本，
-- 此探针能看到聊天框实际收到的事件）——仅诊断，不影响显示
for i = 1, 3 do
  local f = getglobal("ChatFrame" .. i)
  if f then
    local prev = f:GetScript("OnEvent")
    f:SetScript("OnEvent", function(fs, event, ...)
      if dbg.chatEvt < 8 then
        dbg.chatEvt = dbg.chatEvt + 1
        WoWTranslate_Diag("WTC_CF" .. i .. " #" .. dbg.chatEvt .. " ev=" .. tostring(event) ..
          " msg=" .. string.sub(tostring(msg), 1, 40))
      end
      if prev then return prev(fs, event, ...) end
    end)
  end
end


-- Garante link de item na SAIDA: o que a outra pessoa ve precisa conter o
-- link valido do original. Se a traducao voltou sem algum link (placeholder
-- engolido/deformado) ou com placeholder cru, recoloca o link original no
-- inicio (longe do corte de 255 do chat) e registra o texto final no diag.
local function ExtractLinks(s)
  local links, seen = {}, {}
  for link in string.gmatch(s or "", "|c%x%x%x%x%x%x%x%x|H.-|h.-|h|r") do
    if not seen[link] then seen[link] = true; table.insert(links, link) end
  end
  local stripped = string.gsub(s or "", "|c%x%x%x%x%x%x%x%x|H.-|h.-|h|r", "")
  for link in string.gmatch(stripped, "|H.-|h.-|h") do
    if not seen[link] then seen[link] = true; table.insert(links, link) end
  end
  return links
end
EnsureLinks = function(orig, tr)
  local links = ExtractLinks(orig)
  if #links == 0 then return tr, 0 end
  -- placeholder cru que vazou nao pode ir pro chat dos outros
  tr = string.gsub(tr, "\226\159\166[GP]%d+\226\159\167", " ")
  local missing = {}
  for _, link in ipairs(links) do
    if not string.find(tr, link, 1, true) then table.insert(missing, link) end
  end
  if #missing > 0 then
    tr = table.concat(missing, " ") .. " " .. string.gsub(tr, "^%s+", "")
  end
  return tr, #missing
end
local EnsureOutgoingLinks = EnsureLinks
local function HasLink(s) return #ExtractLinks(s) > 0 end

-- ---- 轮询帧：Poll 译文 + 显示 + 超时兜底 ----
-- （MSVC 单个原始字符串字面量上限：此处拆分为两个相邻字面量拼接）
)WTCDRIVER"
R"WTCDRIVER(
local pollAcc = 0
local pollFrame = CreateFrame("Frame")
pollFrame:SetScript("OnUpdate", function(self, elapsed)
  pollAcc = pollAcc + elapsed
  if pollAcc < 0.1 then return end
  pollAcc = 0

  for _ = 1, 16 do
    local ok, j = pcall(WoWTranslate_Poll)
    if not ok or not j or j == "" then break end
    local id = JsonGetString(j, "id")
    local tr = JsonGetString(j, "translation") or ""
    local er = JsonGetString(j, "error") or ""
    local otxt = JsonGetString(j, "orig") or ""
    -- Resultado de saida (out_N): envia a traducao em ingles com [EN];
    -- 译文缺失/仍含中文（模型方向失控）→ 回退发原文
    if id and string.sub(id, 1, 4) == "out_" then
      local o = outPending[id]
      if o then
        outPending[id] = nil
        local trOk = (er == "" and tr ~= "" and
          not (isEnServer and HasCJKUtf8(tr)) and
          not (IsPtMine() and not isEnServer and LooksPortuguese(tr, 2)))
        if trOk then
          local fixedTr, relinked = EnsureOutgoingLinks(o.msg, tr)
          tr = fixedTr
          WoWTranslate_Diag("WTC_OUTLINK id=" .. id .. " relinked=" .. relinked ..
            " final=" .. string.sub(OUTGOING_MARK .. " " .. tr, 1, 200))
          pcall(function() origSend(OUTGOING_MARK .. " " .. tr, o.chatType, o.language, o.channel) end)
          if o.chatType == "RAID_WARNING" and not o.mirrored and HasLink(o.msg) then
            -- /rw so aparece no centro (link nao clicavel); copia no /raid
            -- pro pessoal ver o item e dar roll (padrao de loot)
            pcall(function() origSend(OUTGOING_MARK .. " " .. tr, "RAID") end)
            WoWTranslate_Diag("WTC_RW_MIRROR id=" .. id .. " raid copy sent")
          end
        else
          pcall(function() origSend(o.msg, o.chatType, o.language, o.channel) end)
          if o.chatType == "RAID_WARNING" and not o.mirrored and HasLink(o.msg) then
            pcall(function() origSend(o.msg, "RAID") end)
            WoWTranslate_Diag("WTC_RW_MIRROR id=" .. id .. " raid copy sent (fallback)")
          end
        end
        dbg.ok = dbg.ok + 1
        if dbg.ok <= 3 then
          WoWTranslate_Diag("WTC_OUTOK id=" .. id .. " ok=" .. tostring(trOk) ..
            " send=" .. string.sub(trOk and (OUTGOING_MARK .. " " .. tr) or o.msg, 1, 60))
        end
      end
    else
    local p = id and pending[id] or nil
    if p and not p.done then
      p.done = true
      pending[id] = nil
      if er ~= "" then
        dbg.terr = dbg.terr + 1
        if dbg.terr <= 3 then
          WoWTranslate_Diag("WTC_TRANSERR id=" .. id .. " err=" .. string.sub(er, 1, 80))
        end
        -- 网络类错误（控制台未启动/端口拒绝）→ 打开熔断，冷却期内放行原文
        if string.find(er, "network", 1, true) and GetTime() >= deadUntil then
          deadUntil = GetTime() + BREAKER_COOLDOWN
          WoWTranslate_Diag("WTC_BREAKER open (cooldown " .. BREAKER_COOLDOWN .. "s)")
        end
        -- 失败回显原文（重建头部，保持聊天观感）
        if not p.echoed then EchoOriginal(p) end
      else
        dbg.ok = dbg.ok + 1
        if dbg.ok <= 3 then
          WoWTranslate_Diag("WTC_TRANSOK id=" .. id)
        end
        -- 译文显示行：标识统一紧贴正文前方（[chanLabel] [sender]： [译] 译文）
        if tr == "" then
          if not p.echoed then EchoOriginal(p) end
        elseif tr ~= "" and (tr == otxt or tr == p.text) and (not p.suppressed or p.echoed) then
          -- skip（未压制：原文已自然显示）
        elseif tr ~= "" and (tr == otxt or tr == p.text) then
          -- 译文=原文（该频道被过滤/控制台放行原文）且原文已压制：
          -- 按纯原文回显，不带 [译] 前缀——否则看起来像"还在被翻译"
          EchoOriginal(p)
        else
          local line = ""
          if p.chanLabel ~= "" then line = p.chanLabel .. " " end
          local lr, lg, lb = p.r, p.g, p.b
          -- v49：配置色（customR>=0）优先；原色/按编号在捕获时已取频道色
          if p.tag and string.sub(p.tag, 1, 8) == "CHANNEL:" and customColorR >= 0 then
            lr, lg, lb = customColorR, customColorG, customColorB
          end
          line = line
          if p.sender ~= "" then
            line = line .. "|Hplayer:" .. p.sender .. "|h[" .. p.sender .. "]|h： "
          end
          if p.rw then tr = EnsureLinks(p.text, tr) end  -- espelho no chat da raide: link clicavel
          local inPrefix = IncomingPrefix(p.text)
          line = line .. inPrefix .. " " .. tr
          if DisplayMode() == "both" then
            DisplayLine(inPrefix .. line, lr, lg, lb, p)
          else
            DisplayLine(line, lr, lg, lb, p)
          end
        end
      end
      end
    end
  end

  local now = GetTime()
  for mid, p in pairs(pending) do
    -- Aviso de raide com link: espelho imediato do original no chat da
    -- raide (link clicavel pro roll sem esperar a traducao); a traducao
    -- chega depois como segunda linha. So quando a linha original foi
    -- suprimida, pra nao duplicar.
    if p.rw and p.suppressed and not p.echoed and HasLink(p.text) then
      p.echoed = true
      EchoOriginal(p)
    end
    -- Aviso de raide nunca some: 8s sem traducao -> original com link.
    -- Demais canais: 60s (fila do World).
    if now - p.t > (p.rw and 8 or 60) then
      pending[mid] = nil
      dbg.to = dbg.to + 1
      if dbg.to <= 3 or p.rw then
        WoWTranslate_Diag("WTC_TIMEOUT id=" .. mid .. " rw=" .. tostring(p.rw))
      end
      if not p.echoed then EchoOriginal(p) end
    end
  end
  -- 外发超时：replace 模式发原文兜底（both 已发过原文）
  for oid, o in pairs(outPending) do
    if now - o.t > outTimeout then
      outPending[oid] = nil
      if OutgoingMode() == "replace" then
        pcall(function() origSend("[WTC]: translation failed", o.chatType, o.language, o.channel) end)
        if o.chatType == "RAID_WARNING" and not o.mirrored and HasLink(o.msg) then
          pcall(function() origSend(o.msg, "RAID") end)
        end
      end
      dbg.oto = dbg.oto + 1
      if dbg.oto <= 3 then
        WoWTranslate_Diag("WTC_OUTTIMEOUT id=" .. oid)
      end
    end
  end
end)

-- ---- 外发翻译：钩 SendChatMessage，中文 → 英文（\1ZH2EN\1 标签）----
local OUT_TYPES = {
  SAY = true, YELL = true, WHISPER = true, PARTY = true, GUILD = true,
  OFFICER = true, RAID = true, RAID_WARNING = true, BATTLEGROUND = true,
  CHANNEL = true,
}
-- v41 发送消息过滤器：外发频道开关（outoff="WHISPER,CHANNEL"）——关闭的频道原样放行
local OUT_OFF = {}
for offch in string.gmatch(tostring(WTC_CFG.outoff or ""), "[^,%s]+") do
  OUT_OFF[offch] = true
end
-- v41 免翻译前缀规则（outfilter 多行，每行一条）：消息以任一规则开头 → 原样放行。
-- 另内置恒生效：首字符为半角句点或全角句号（. / 。，U+3002 = UTF-8 E3 80 82）
-- ——私服命令即便后跟中文也不送翻，防止命令被翻译损坏。
local OUT_RULES = {}
for rule in string.gmatch(tostring(WTC_CFG.outfilter or ""), "[^\r\n]+") do
  rule = string.match(rule, "^%s*(.-)%s*$")
  if rule ~= "" then table.insert(OUT_RULES, rule) end
end
local function ShouldSkipOutgoing(msg)
  if StartsWithMark(msg, OUTGOING_MARK) then return "already-en" end
  local b1, b2, b3 = string.byte(msg, 1, 3)
  if b1 == 0x2E or (b1 == 0xE3 and b2 == 0x80 and b3 == 0x82) then
    return "dot"
  end
  for _, rule in ipairs(OUT_RULES) do
    if string.sub(msg, 1, string.len(rule)) == rule then return "rule" end
  end
  return nil
end
local outSkipDiag = 0
local function OutSkip(why, chatType, msg)
  outSkipDiag = outSkipDiag + 1
  if outSkipDiag <= 50 then
    WoWTranslate_Diag("WTC_OUTSKIP why=" .. why .. " type=" .. tostring(chatType) ..
      " mode=" .. OutgoingMode() .. " msg=" .. string.sub(tostring(msg), 1, 50))
  end
end
-- /rw com link de item: alem do aviso central, copia identica no /raid
-- (chat da raide) onde o link e clicavel e fica no historico pro roll.
-- Sem link nao espelha (sem spam duplicado em aviso comum).
local function SendPassthrough(msg, chatType, language, channel)
  local r = origSend(msg, chatType, language, channel)
  if chatType == "RAID_WARNING" and msg and HasLink(msg) then
    pcall(function() origSend(msg, "RAID") end)
    WoWTranslate_Diag("WTC_RW_MIRROR passthrough raid copy sent")
  end
  return r
end
SendChatMessage = function(msg, chatType, language, channel)
  -- Whisper: 4th arg is the target player name; preserve it through the
  -- async translation. Some whisper paths (reply/context menu) may pass
  -- it empty, so fall back to the editbox tell target / last tell target.
  if chatType then chatType = string.upper(tostring(chatType)) end
  -- Fala normal (/s ou só Enter): o cliente pode chamar sem tipo
  -- (chatType nil/vazio = SAY no WoW). Sem isto, o /s caía no
  -- channel-type e saía em português sem traduzir.
  if not chatType or chatType == "" then chatType = "SAY" end
  if chatType == "WHISPER" and (not channel or channel == "") then
    local eb = _G and _G.ChatFrameEditBox
    if eb and eb.GetAttribute then
      local okT, tt = pcall(function() return eb:GetAttribute("tellTarget") end)
      if okT and tt and tt ~= "" then channel = tt end
    end
    if (not channel or channel == "") and _G and _G.LAST_TELL_TARGET then
      channel = _G.LAST_TELL_TARGET
    end
  end
  if not msg or msg == "" then
    return SendPassthrough(msg, chatType, language, channel)
  end
  if OutgoingMode() == "off" then
    OutSkip("mode-off", chatType, msg)
    return SendPassthrough(msg, chatType, language, channel)
  end
  if not chatType or not OUT_TYPES[chatType] then
    OutSkip("channel-type", chatType, msg)
    return SendPassthrough(msg, chatType, language, channel)
  end
  if OUT_OFF[chatType] then
    OutSkip("channel-off", chatType, msg)
    return SendPassthrough(msg, chatType, language, channel)
  end
  local skipWhy = ShouldSkipOutgoing(msg)
  if skipWhy then
    OutSkip(skipWhy, chatType, msg)
    return SendPassthrough(msg, chatType, language, channel)
  end
  -- Saida assume portugues: palavra desconhecida ("sobe", "complicado")
  -- vai pro modelo. So passa direto ingles claro (LFM/roll/need tank...,
  -- link de item sozinho) sem nenhuma palavra portuguesa na frase.
  if isEnServer and not LooksPortuguese(msg, 1) and LooksEnglish(msg) then
    OutSkip("english", chatType, msg)
    return SendPassthrough(msg, chatType, language, channel)
  end
  outCounter = outCounter + 1
  local oid = "out_" .. outCounter
  outPending[oid] = { msg = msg, chatType = chatType,
                      language = language, channel = channel, t = GetTime() }
  WoWTranslate_Diag("WTC_OUTCAPTURE id=" .. oid .. " type=" .. tostring(chatType) ..
    " to=" .. tostring(channel) .. " msg=" .. string.sub(msg, 1, 50))
  local ok = pcall(function()
    WoWTranslate_Translate((chatType == "RAID_WARNING" and "\1PT2EN_RW\1" or "\1PT2EN\1") .. msg, "pt", "en", oid)
  end)
  if not ok then
    outPending[oid] = nil
    return SendPassthrough(msg, chatType, language, channel)
  end
  if OutgoingMode() == "both" then
    origSend(msg, chatType, language, channel)
    if chatType == "RAID_WARNING" and HasLink(msg) then
      pcall(function() origSend(msg, "RAID") end)
      outPending[oid].mirrored = true
    end
  end
end

-- 横幅：延迟到 PLAYER_ENTERING_WORLD + 1s 显示（加载屏阶段写入会被清掉）
local bannerPrints = 0
local bannerFrame = CreateFrame("Frame")
bannerFrame:RegisterEvent("PLAYER_ENTERING_WORLD")
local function BannerPrint()
  if bannerPrints >= 1 or WTC_BANNER_SHOWN then return end
  WTC_BANNER_SHOWN = true
  bannerPrints = bannerPrints + 1
  if DEFAULT_CHAT_FRAME then
    DEFAULT_CHAT_FRAME:AddMessage("|cFF00CCFF[WTC]|r WoWTranslateDirect 3.2.1 by ijnokmsc (driver v49, mode=" ..
      DisplayMode() .. ", outgoing=" .. OutgoingMode() .. ")")
  end
end
local pewFired = false
bannerFrame:SetScript("OnEvent", function()
  pewFired = true
end)
-- v48 横幅时序修复：旧实现 PEW 一触发就置 bannerShown，v43 的 12s 兜底
-- 被 bannerShown 拦死——PEW+1s 的打印若发生在加载屏/EUI 重建期间被清掉，
-- 横幅就永久丢失（翻译正常但看不到横幅的根因）。
-- 新时序：单一 OnUpdate 双阶段——进世界后 1s 打第一遍；12s 时若尚未打满
-- 2 次则补打一遍（第一遍被吞时必然补上；最多 2 条，防刷屏）。
do
  local acc = 0
  bannerFrame:SetScript("OnUpdate", function(self, el)
    acc = acc + el
    if bannerPrints >= 1 then
      self:SetScript("OnUpdate", nil)
      return
    end
    if pewFired and acc >= 1 and bannerPrints == 0 then
      BannerPrint()
    end
    if acc >= 12 and bannerPrints == 0 then
      BannerPrint()
      self:SetScript("OnUpdate", nil)
    end
  end)
end

WTC_GATE_INFO = "st3:main-done"

end  -- WTC_MAIN

local ok, err = pcall(WTC_MAIN)
-- v50-x64：结果写标记（纯 Lua），不由 chunk 调 Diag。引擎读标记判定：
-- st5:MAIN_OK → 驱动加载成功；st5:MAIN_FAIL → 附 pcall 错误串（含行号）。
WTC_GATE_INFO = ok and "st5:MAIN_OK" or ("st5:MAIN_FAIL " .. tostring(err))

end
)WTCDRIVER";
}

} // namespace wt
