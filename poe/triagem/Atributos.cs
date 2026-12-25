// Converte uma cópia de equipamento raro nas colunas brutas do pacote
// StashSage. A normalização estatística varia por modelo e fica com a busca.
// Convenções de dados: github.com/rheinze08/StashSage, docs/WEAPON_FEATURES.md
// e poe2trade/utils/gui_utils.py. Não há execução de código do pacote.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Triagem
{
    internal sealed class Atributos
    {
        internal string Modelo;
        internal Dictionary<string, double> Valores = new Dictionary<string, double>(StringComparer.Ordinal);
        internal int Ignorados;

        bool armadura, arma, escudo, portugues;
        int mods, patuas = 1;
        double velocidade, critico = -1, bloqueio = -1;
        readonly Dictionary<string, double> danos = new Dictionary<string, double>();
        readonly Dictionary<string, double> defesas = new Dictionary<string, double>();

        static string Categoria(string classe)
        {
            switch (classe)
            {
                case "rings": case "aneis": return "ring";
                case "amulets": case "amuletos": return "amulet";
                case "belts": case "cintos": return "belt";
                case "quivers": case "aljavas": return "quiver";
                case "boots": case "botas": return "boots";
                case "gloves": case "luvas": return "gloves";
                case "helmets": case "elmos": case "capacetes": return "helmet";
                case "body armours": case "body armour": case "peitorais": case "armaduras corporais": return "body_armour";
                case "shields": case "tower shields": case "crest shields": case "targes":
                case "escudos": case "escudos torreoes": case "tarjas": case "escudos-brasao": return "shield";
                case "bucklers": case "broqueis": return "buckler";
                case "focuses": case "foci": case "focos": return "focus";
                case "quarterstaves": case "quarterstaffs": case "bastoes": return "quarterstaff";
                case "bows": case "arcos": return "bow";
                case "crossbows": case "bestas": return "crossbow";
                case "one hand swords": case "espadas de uma mao": return "sword_one_hand_sword";
                case "two hand swords": case "espadas de duas maos": return "sword_two_hand_sword";
                case "one hand maces": case "macas de uma mao": return "mace_one_hand_mace";
                case "two hand maces": case "macas de duas maos": return "mace_two_hand_mace";
                case "spears": case "lancas": return "spear";
                case "daggers": case "adagas": return "dagger";
                case "traps": case "armadilhas": return "trap";
                case "talismans": case "talismas": return "talisman";
                case "wands": case "varinhas": return "wand";
                case "staves": case "staffs": case "cajados": return "staff";
                case "sceptres": case "scepters": case "cetros": return "sceptre";
                default: return null;
            }
        }

        static string Limpar(string linha)
        {
            string s = linha.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            s = Regex.Replace(s, @"\p{Mn}", "").Replace('’', '\'');
            s = Regex.Replace(s, @"(?<=\d),(?=\d)", ".");
            // Só o valor à esquerda dos parênteses vale, inclusive em 3,1(3,0-3,5)%.
            s = Regex.Replace(s, @"(?<=\d)\s*\([+-]?[\d.]+(?:\s*[-–—]\s*[+-]?[\d.]+)?\)", "");
            s = Regex.Replace(s, @"\s+(?:— unscalable value|— valor nao escalavel|\(implicit[o]?\)|\(augmented\)|\(aumentad[oa]\)|\(enchant\))$", "");
            return Regex.Replace(s, @"\s+", " ");
        }

        // Uma característica especial pode invalidar a comparação. Aplique este
        // filtro à base e às seções abaixo do nome aleatório do raro.
        const string Especial = @"\b(?:unidentified|sem identificacao|nao identificad[oa]|corrupted|corrompid[oa]|corruption|corrupcao|mirrored|espelhad[oa]|fractured|fraturad[oa]|rompid[oa]|desecrated|profanad[oa]|sanctified|santificad[oa]|unmodifiable|nao modificavel|forgemark|bloodmark(?:ed)?|synthesi[sz]ed|sintetizad[oa]|marca de (?:forja|sangue)|catalyst|catalisador|exceptional|excepcional|excepcionais|enchanted|account bound|bound to account|vinculad[oa] a conta|untradeable|nao negociavel|socket[- ]bound)\b|\((?:rune|runa|soul core|nucleo de alma|idol|idolo|augment|aprimoramento)\)|^(?:quality|qualidade) \(";

        internal static Atributos Extrair(Resultado item, string texto)
        {
            if (item == null || item.Raridade != "Raro" || String.IsNullOrWhiteSpace(item.Base) ||
                String.IsNullOrWhiteSpace(item.Classe) || item.Nivel < 1 || item.Nivel > 100 ||
                item.Qualidade < 0 || item.Qualidade > 20 || String.IsNullOrWhiteSpace(texto) || texto.Length > 16384)
                return null;
            try
            {
                var a = new Atributos { Modelo = Categoria(Limpar(item.Classe)) };
                if (a.Modelo == null || Regex.IsMatch(Limpar(item.Base), Especial)) return null;
                a.escudo = a.Modelo == "shield" || a.Modelo == "buckler";
                a.armadura = a.escudo || Regex.IsMatch(a.Modelo, "^(boots|gloves|helmet|body_armour|focus)$");
                a.arma = Regex.IsMatch(a.Modelo, "^(quarterstaff|bow|crossbow|spear|dagger|trap|talisman|mace_.*|sword_.*)$");
                bool acessorio = Regex.IsMatch(a.Modelo, "^(ring|amulet|belt|quiver)$");
                int max = Regex.IsMatch(a.Modelo, "^(body_armour|staff|bow|crossbow|trap|quarterstaff|spear|talisman|.*_two_hand_.*)$") ? 2 : 1;
                if ((acessorio && (item.Qualidade > 0 || item.Encaixes > 0)) || item.Encaixes > max) return null;

                string[] linhas = texto.TrimStart('\uFEFF').Split('\n').Select(Limpar).Where(s => s != "").ToArray();
                int fim = Array.FindIndex(linhas, s => Regex.IsMatch(s, "^-{5,}$"));
                if (fim < 3 || fim > 4 || !linhas.Take(fim).Contains(Limpar(item.Base)) ||
                    !linhas.Take(fim).Any(s => Regex.IsMatch(s, "^(raridade: rar[oa]|rarity: rare)$"))) return null;
                a.portugues = linhas.Take(fim).Any(s => s.StartsWith("raridade:"));
                bool temNivel = false, temQualidade = false, temEncaixes = false, esperaMod = false;
                foreach (string s in linhas.Skip(fim+1))
                {
                    if (s.Length > 512 || Regex.IsMatch(s, Especial)) return null;
                    if (s.StartsWith("{") || s.StartsWith("---"))
                    {
                        if (esperaMod || (s.StartsWith("{") && !s.EndsWith("}"))) return null;
                        esperaMod = s.StartsWith("{");
                        continue;
                    }
                    esperaMod = false;
                    if (Regex.IsMatch(s, @"^(item level|nivel do item):"))
                    {
                        if (temNivel || !s.EndsWith(": " + item.Nivel)) return null;
                        temNivel = true;
                    }
                    else if (Regex.IsMatch(s, @"^(quality|qualidade):"))
                    {
                        if (temQualidade || !Regex.IsMatch(s, @"^[a-z]+: \+?" + item.Qualidade + "%$")) return null;
                        temQualidade = true;
                    }
                    else if (Regex.IsMatch(s, @"^(sockets|encaixes):"))
                    {
                        if (temEncaixes || !Regex.IsMatch(s, @"^[a-z]+: s( s)*$") || s.Split(' ').Length-1 != item.Encaixes)
                            return null;
                        temEncaixes = true;
                    }
                    else if (!a.Ler(s)) return null;
                }
                if (!temNivel || esperaMod || (item.Qualidade > 0 && !temQualidade) ||
                    (item.Encaixes > 0 && !temEncaixes) || a.mods == 0 || !a.Completar(1 + item.Qualidade/100.0)) return null;
                return a;
            }
            catch (ArgumentException) { return null; }
            catch (RegexMatchTimeoutException) { return null; }
        }

        static double Numero(string texto)
        {
            double valor;
            return Double.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor)
                && valor <= 100000 ? valor : -1;
        }

        bool Dano(string elemento, string faixa)
        {
            var m = Regex.Match(faixa, @"^(\d+)(?:\s*[-–—]\s*(\d+))?(?: \([a-z]+\))*$");
            if (!m.Success || danos.ContainsKey(elemento)) return false;
            double min = Numero(m.Groups[1].Value), max = m.Groups[2].Success ? Numero(m.Groups[2].Value) : min;
            if (min < 0 || max < min) return false;
            danos.Add(elemento, (min + max) / 2);
            return true;
        }

        bool Ler(string s)
        {
            int corte = s.IndexOf(':');
            string nome = corte < 0 ? "" : s.Substring(0, corte);
            string valor = s.Substring(corte+1).Trim();
            switch (nome)
            {
                case "armour": case "armadura": defesas.Add("ar", Numero(valor)); return true;
                case "evasion rating": case "evasion": case "evasao": case "taxa de evasao":
                    defesas.Add("ev", Numero(valor)); return true;
                case "energy shield": case "escudo de energia": defesas.Add("es", Numero(valor)); return true;
                case "block chance": case "chance de bloqueio": bloqueio = Numero(valor.TrimEnd('%')); return true;
                case "charm slots": case "espacos de patuas":
                    int slots;
                    if (!Int32.TryParse(valor, out slots) || slots < 1 || slots > 3) return false;
                    patuas = slots;
                    return true;
                case "physical damage": case "dano fisico": return Dano("physical", valor);
                case "fire damage": case "dano de fogo": return Dano("fire", valor);
                case "cold damage": case "dano de frio": return Dano("cold", valor);
                case "lightning damage": case "dano eletrico": return Dano("lightning", valor);
                case "chaos damage": case "dano de caos": return Dano("chaos", valor);
                case "elemental damage": case "dano elemental":
                    foreach (string parte in valor.Split(','))
                    {
                        var tag = Regex.Match(parte, @"\((fire|fogo|cold|frio|lightning|eletrico|raio)\)");
                        if (!tag.Success || !Dano(Elemento(tag.Groups[1].Value), parte.Trim())) return false;
                    }
                    return true;
                case "attacks per second": case "ataques por segundo": velocidade = Numero(valor); return true;
                case "critical hit chance": case "chance de golpe critico": critico = Numero(valor.TrimEnd('%')); return true;
                case "requirements": case "requires": case "requisitos": case "requer":
                case "level": case "nivel": case "int": case "dex": case "str": case "for": case "des":
                case "forca": case "destreza": case "inteligencia":
                case "weapon range": case "alcance da arma": case "reload time": case "tempo de recarga":
                case "spirit": case "espirito": case "note": case "nota": return true;
                case "grants skill": case "concede habilidade":
                    if (escudo) return true;
                    s = valor;
                    break;
                case "item class": case "classe do item": case "rarity": case "raridade": return false;
            }
            if (!Mod(s)) Ignorados++;
            else mods++;
            return true;
        }

        bool Completar(double qualidade)
        {
            if (Modelo == "belt") Valores["has # charm slots"] = patuas;
            // Com runas excluídas, basta remover a qualidade. O aumento local
            // de defesa e o valor fixo já compõem o total copiado do cliente.
            if (armadura)
            {
                if (defesas.Count == 0 || defesas.Values.Any(v => v <= 0)) return false;
                string[] presentes = new[] { "ar", "ev", "es" }.Where(defesas.ContainsKey).ToArray();
                string segmento = presentes.Length == 3 ? "all_three" : String.Join("_", presentes) + "_only";
                if (presentes.Length == 3 && Modelo != "body_armour" || Modelo == "focus" && segmento != "es_only" ||
                    Modelo == "buckler" && segmento != "ev_only" || Modelo == "shield" && (segmento == "ev_es_only" || segmento == "es_only"))
                    return false;
                Modelo += "_" + segmento;
                foreach (var d in defesas) Valores[d.Key + "_norm"] = Math.Round(d.Value / qualidade, 4);
                if (escudo)
                {
                    if (bloqueio < 0 || bloqueio > 100) return false;
                    Valores["block_norm"] = bloqueio;
                }
            }
            // Essa deflação reproduz a convenção do treino. Para o jogador o
            // DPS continua sendo o valor exibido, calculado em Motor.cs.
            if (arma)
            {
                if (velocidade <= 0 || velocidade > 20 || critico < 0 || critico > 100 || danos.Count == 0) return false;
                double total = 0;
                foreach (var d in danos)
                {
                    double v = d.Value * velocidade / (d.Key == "physical" ? qualidade : 1);
                    Valores["dps_" + d.Key] = Math.Round(v, 4);
                    total += v;
                }
                if (total <= 0) return false;
                Valores["dps_total"] = Math.Round(total, 4);
                Valores["crit_chance"] = critico;
            }
            return Valores.Count > 0;
        }

        static string Elemento(string nome)
        {
            switch (nome)
            {
                case "fogo": return "fire";
                case "frio": return "cold";
                case "eletrico": case "raio": return "lightning";
                case "caos": return "chaos";
                case "fisico": return "physical";
                case "forca": return "strength";
                case "destreza": return "dexterity";
                case "inteligencia": return "intelligence";
                default: return nome;
            }
        }

        void Somar(string chave, double valor)
        {
            double atual;
            Valores.TryGetValue(chave, out atual);
            Valores[chave] = Math.Round(atual + valor, 4);
        }

        bool Mod(string s)
        {
            if (s.Contains("#") || s.Contains("_") || s.Length > 200 || s.Contains(":")) return false;
            // No conjunto de treino, a primeira e a última rolagens definem a
            // média de intervalos, por exemplo Adds 2 to 8 vale 5.
            string padrao = Regex.Replace(s.TrimStart('+').Trim(), @"\d+(?:\.\d+)?", "#");
            var numeros = Regex.Matches(s, @"\d+(?:\.\d+)?");
            double v = 1; // Efeito cuja contribuição depende apenas da presença.
            if (numeros.Count > 0)
            {
                double x = Numero(numeros[0].Value), y = Numero(numeros[numeros.Count-1].Value);
                if (x < 0 || y < 0) return false;
                v = (x + y) / 2;
            }

            // Implícitos de duas resistências ou dois atributos aumentam as
            // duas colunas. "All elemental" tem coluna própria.
            var res = Regex.Match(padrao, portugues ?
                @"^#% a resistencias? a (?:dano (?:de )?)?(fogo|frio|eletrico|raio|caos)(?: e (?:de )?(fogo|frio|eletrico|raio|caos))?$" :
                @"^#% to (fire|cold|lightning|chaos)(?: and (fire|cold|lightning|chaos))? resistances?$");
            var atr = Regex.Match(padrao, portugues ?
                @"^# (?:a|de) (forca|destreza|inteligencia)(?: e (?:a )?(forca|destreza|inteligencia))?$" :
                @"^# to (strength|dexterity|intelligence)(?: and (strength|dexterity|intelligence))?$");
            if (res.Success || atr.Success)
            {
                foreach (Group g in (res.Success ? res : atr).Groups.Cast<Group>().Skip(1).Where(g => g.Success))
                    Somar(res.Success ? "#% to " + Elemento(g.Value) + " resistance" : "# to " + Elemento(g.Value), v);
                return true;
            }
            if (Modelo == "belt" && Regex.IsMatch(padrao, @"^(has # charm slots?|possui # espacos? de patuas?)$"))
            {
                if (v > 3) return false;
                patuas = Math.Max(patuas, (int)v);
                return true;
            }

            // O inglês já usa a nomenclatura dos modelos. A interseção com
            // knn.features descarta termos sem coluna naquele segmento.
            // Valores ausentes representam zero antes de aplicar a escala.
            string chave = portugues ? Traduzir(padrao) : padrao;
            if (String.IsNullOrEmpty(chave) || !chave.Contains(" ")) return false;
            if (chave.StartsWith("level # ") && (Modelo == "boots" || Modelo == "body_armour" ||
                Modelo == "belt" || Modelo == "amulet") && !Valores.ContainsKey("skill_value"))
                Valores["skill_value"] = v;
            // Não duplicar os efeitos locais já incorporados aos totais.
            if (armadura && Regex.IsMatch(chave, @"^# (?:to armour|to evasion rating|to maximum energy shield)$|^#% increased (?:armour|evasion rating|energy shield|armour and energy shield|armour and evasion|evasion and energy shield|armour, evasion and energy shield)$")) return true;
            if (escudo && chave == "#% increased block chance") return true;
            if (arma && Regex.IsMatch(chave, @"^#% (?:increased physical damage|increased attack speed|to critical hit chance)$|^adds # to # (?:physical|fire|cold|lightning|chaos) damage$")) return true;
            Somar(chave, v);
            return true;
        }

        // O cliente PT-BR muda a ordem do valor e do atributo em diversos
        // modificadores. Só emitir chaves para traduções inequívocas.
        static string Traduzir(string p)
        {
            var dano = Regex.Match(p, @"^adiciona (?:de )?# a # de dano (?:de )?(fisico|eletrico|fogo|frio|caos)( aos ataques)?$");
            if (dano.Success)
                return "adds # to # " + Elemento(dano.Groups[1].Value) + " damage" + (dano.Groups[2].Success ? " to attacks" : "");
            var aumento = Regex.Match(p, @"^dano (?:de )?(fisico|eletrico|fogo|frio|caos) aumentado em #%$");
            if (aumento.Success) return "#% increased " + Elemento(aumento.Groups[1].Value) + " damage";
            switch (p)
            {
                case "# de vida maxima": case "# a vida maxima": return "# to maximum life";
                case "# de mana maximo": case "# de mana maxima": return "# to maximum mana";
                case "# de espirito": case "# ao espirito": return "# to spirit";
                case "# de escudo de energia maximo": case "# ao escudo de energia maximo": return "# to maximum energy shield";
                case "# de evasao": case "# a evasao": return "# to evasion rating";
                case "# de armadura": case "# a armadura": return "# to armour";
                case "# de precisao": case "# a precisao": return "# to accuracy rating";
                case "# ao limite de atordoamento": case "# de limite de atordoamento": return "# to stun threshold";
                case "# a todos os atributos": return "# to all attributes";
                case "#% a todas as resistencias elementais": return "#% to all elemental resistances";
                case "qualidade de todas as habilidades aumentada em #%": return "#% to quality of all skills";
                case "velocidade de movimento aumentada em #%": return "#% increased movement speed";
                case "velocidade de ataque aumentada em #%": return "#% increased attack speed";
                case "velocidade de conjuracao aumentada em #%": return "#% increased cast speed";
                case "velocidade de habilidades aumentada em #%": return "#% increased skill speed";
                case "velocidade de projeteis aumentada em #%": return "#% increased projectile speed";
                case "raridade de itens encontrados aumentada em #%":
                case "raridade dos itens encontrados aumentada em #%": return "#% increased rarity of items found";
                case "taxa de regeneracao de mana aumentada em #%": return "#% increased mana regeneration rate";
                case "# de regeneracao de vida por segundo": return "# life regeneration per second";
                case "ganha # de vida por inimigo morto": return "gain # life per enemy killed";
                case "ganha # de mana por inimigo morto": return "gain # mana per enemy killed";
                case "vida maxima aumentada em #%": return "#% increased maximum life";
                case "mana maximo aumentado em #%": return "#% increased maximum mana";
                case "espirito aumentado em #%": return "#% increased spirit";
                case "escudo de energia maximo aumentado em #%": return "#% increased maximum energy shield";
                case "escudo de energia aumentado em #%": return "#% increased energy shield";
                case "evasao aumentada em #%": return "#% increased evasion rating";
                case "armadura aumentada em #%": return "#% increased armour";
                case "armadura e evasao aumentadas em #%": return "#% increased armour and evasion";
                case "armadura e escudo de energia aumentados em #%": return "#% increased armour and energy shield";
                case "evasao e escudo de energia aumentados em #%": return "#% increased evasion and energy shield";
                case "chance de bloqueio aumentada em #%": return "#% increased block chance";
                case "requisitos de atributo reduzidos em #%": return "#% reduced attribute requirements";
                case "limite de atordoamento aumentado em #%": return "#% increased stun threshold";
                case "dano magico aumentado em #%": return "#% increased spell damage";
                case "dano elemental aumentado em #%": return "#% increased elemental damage";
                case "dano elemental com ataques aumentado em #%": return "#% increased elemental damage with attacks";
                case "chance de golpe critico aumentada em #%": return "#% increased critical hit chance";
                case "chance de golpe critico de magias aumentada em #%": return "#% increased critical hit chance for spells";
                case "bonus de dano critico aumentado em #%": return "#% increased critical damage bonus";
                case "#% a chance de golpe critico": return "#% to critical hit chance";
                case "#% ao bonus de dano critico": return "#% to critical damage bonus";
                case "# ao nivel de todas as habilidades": return "# to level of all skills";
                case "# ao nivel de todas as habilidades de magia": return "# to level of all spell skills";
                case "# ao nivel de todas as habilidades de ataque": return "# to level of all attack skills";
                case "# ao nivel de todas as habilidades corpo a corpo": return "# to level of all melee skills";
                case "# ao nivel de todas as habilidades de lacaio": return "# to level of all minion skills";
                case "# ao nivel de todas as habilidades de projetil": return "# to level of all projectile skills";
                case "# ao nivel de todas as habilidades de magia de fogo": return "# to level of all fire spell skills";
                case "# ao nivel de todas as habilidades de magia de frio": return "# to level of all cold spell skills";
                case "# ao nivel de todas as habilidades de magia eletrica": return "# to level of all lightning spell skills";
                case "# ao nivel de todas as habilidades de magia de caos": return "# to level of all chaos spell skills";
                case "# ao nivel de todas as habilidades de magias fisicas": return "# to level of all physical spell skills";
                default: return null;
            }
        }
    }
}
