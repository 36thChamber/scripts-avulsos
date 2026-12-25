// Triagem local de uma cópia de item do PoE 2. As faixas em mirror/loot.md
// orientam quais peças pesquisar. Os limiares adicionais são heurísticas,
// não preços nem uma indicação de que exista comprador na liga.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Triagem
{
    // Somente a leitura de uma cópia compatível libera a decisão por preço.
    // Um item sem identificação ou com uma runa não é comparável à peça comum.
    internal enum Categoria { Outra, Equipamento, BemDeTroca }

    public sealed class Resultado
    {
        public string Destino, Nome, Base, Classe, Raridade, Resumo, Acao;
        public List<string> Motivos = new List<string>();
        public int Nivel, Qualidade, Encaixes;
        internal string MaterialQualidade;
        internal Categoria Categoria;
        internal bool PriorizarOuro;
        internal Afixos Afixos;

        // Trocar o perfil deve ser reversível, inclusive no histórico.
        internal Resultado Copia()
        {
            var copia = (Resultado)MemberwiseClone();
            copia.Motivos = new List<string>(Motivos);
            return copia;
        }

        internal Resultado Concluir(string destino, string resumo, string acao, params string[] motivos)
        {
            Destino = destino;
            Resumo = resumo;
            Acao = acao;
            Motivos = motivos.Where(m => !String.IsNullOrEmpty(m)).Distinct().Take(4).ToList();
            return this;
        }

        internal Resultado Revisar(string resumo, string motivo)
        {
            return Concluir("Revisar", resumo, "Guarde a peça até conferir os detalhes no jogo.", motivo);
        }
    }

    public static class Motor
    {
        // Aceitar exclusivamente as famílias conhecidas para recomendações de
        // descarte. Uma classe nova não deve cair no NPC por exclusão.
        enum Tipo { Outro, Botas, Peito, Elmo, Luvas, Escudo, Foco, Arma1, Arma2, Magia, Cajado, Acessorio, Frasco }

        static Tipo Classificar(string classe)
        {
            switch (classe)
            {
                case "boots": case "botas": return Tipo.Botas;
                case "body armours": case "body armour": case "peitorais":
                case "armaduras corporais": return Tipo.Peito;
                case "helmets": case "elmos": case "capacetes": return Tipo.Elmo;
                case "gloves": case "luvas": return Tipo.Luvas;
                case "shields": case "tower shields": case "crest shields": case "targes":
                case "bucklers": case "escudos": case "escudos torreoes": case "tarjas":
                case "escudos-brasao": case "broqueis": return Tipo.Escudo;
                case "focuses": case "foci": case "focos": return Tipo.Foco;
                case "one hand swords": case "one hand maces": case "one hand axes": case "daggers":
                case "spears": case "claws": case "flails": case "espadas de uma mao":
                case "macas de uma mao": case "machados de uma mao": case "adagas":
                case "lancas": case "garras": case "manguais": return Tipo.Arma1;
                case "two hand swords": case "two hand maces": case "two hand axes":
                case "bows": case "crossbows": case "quarterstaves": case "quarterstaffs":
                case "espadas de duas maos": case "macas de duas maos": case "machados de duas maos":
                case "arcos": case "bestas": case "bastoes": return Tipo.Arma2;
                case "wands": case "sceptres": case "varinhas": case "cetros": return Tipo.Magia;
                case "staves": case "staffs": case "cajados": return Tipo.Cajado;
                case "rings": case "amulets": case "belts": case "quivers": case "aneis":
                case "amuletos": case "cintos": case "aljavas": return Tipo.Acessorio;
                case "flasks": case "life flasks": case "mana flasks": case "charms":
                case "frascos": case "frascos de vida": case "frascos de mana":
                case "patuas": return Tipo.Frasco;
                default: return Tipo.Outro;
            }
        }

        static string Raridade(string valor)
        {
            switch (valor)
            {
                case "normal": return "Normal";
                case "magic": case "magico": case "magica": return "Mágico";
                case "rare": case "raro": case "rara": return "Raro";
                case "unique": case "foil unique": case "unique (foil)": case "unico":
                case "unica": case "unico metalizado": return "Único";
                case "currency": case "moeda": return "Moeda";
                case "gem": case "gema": return "Gema";
                case "quest": case "missao": return "Missão";
                default: return "Outra";
            }
        }

        // Preservar o original para a interface. Normalizar só a versão de leitura.
        static string Limpar(string linha)
        {
            string s = linha.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            s = Regex.Replace(s, @"\p{Mn}", "");
            // No modo avançado, +35(31-35)% vale 35%. Manter (rune) e outros alertas.
            s = Regex.Replace(s, @"(?<=\d)\([-+\d.,]+[–—-][-+\d.,]+\)", "");
            return Regex.Replace(s, @"\s+", " ");
        }

        static int Inteiro(string s)
        {
            int n;
            return Int32.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        public static Resultado Avaliar(string texto, bool priorizarOuro)
        {
            if (String.IsNullOrWhiteSpace(texto) || texto.Length > 16384) return null;
            try
            {
                var linhas = texto.TrimStart('\uFEFF').Split('\n').Select(x => x.Trim())
                    .Where(x => x != "").ToArray();
                if (linhas.Length < 4 || linhas.Length > 160 ||
                    linhas.Any(x => x.Length > 512 || x.Any(Char.IsControl))) return null;
                var l = linhas.Select(Limpar).ToArray();
                bool temClasse = Regex.IsMatch(l[0], @"^(item class|classe do item): .+");
                int i = temClasse ? 1 : 0;
                var raridade = Regex.Match(l[i], @"^(?:rarity|raridade): (.+)$");
                int fim = Array.FindIndex(l, x => Regex.IsMatch(x, @"^-{5,}$"));
                // Algumas cópias do Trade trazem Rarity no início e a classe
                // isolada após a base. Nunca deduzir a classe pelo nome da base.
                string grau = Raridade(raridade.Groups[1].Value);
                bool classeFinal = !temClasse && fim == (grau == "Raro" || grau == "Único" ? 4 : 3)
                    && Classificar(l[fim-1]) != Tipo.Outro;
                int nomes = fim - i - 1 - (classeFinal ? 1 : 0);
                if (!raridade.Success || nomes < 1 || nomes > 2 || fim == l.Length-1 ||
                    l.Skip(i+1).Take(fim-i-1).Any(x => x.Contains(":")) ||
                    l.Skip(fim).Any(x => Regex.IsMatch(x, @"^(item class|classe do item|rarity|raridade):"))) return null;

                var r = new Resultado {
                    Nome = linhas[i+1], Base = nomes == 2 ? linhas[i+2] : "",
                    Classe = temClasse ? linhas[0].Substring(linhas[0].IndexOf(':')+1).Trim() :
                        classeFinal ? linhas[fim-1] : "",
                    Raridade = grau, PriorizarOuro = priorizarOuro
                };
                var tipo = Classificar(Limpar(r.Classe));
                var leitura = new Leitura(r, tipo);
                foreach (string linha in l.Skip(fim+1)) leitura.Ler(linha);
                leitura.Decidir(String.Join("\n", l));
                // O nível exigido para equipar não é o nível do item. Primeiro
                // aplicar as restrições da cópia e depois avaliar as vagas.
                if (r.Nivel > 82 && r.Categoria == Categoria.Equipamento &&
                    tipo != Tipo.Frasco && grau != "Único")
                {
                    r.Afixos = Afixos.Ler(r, texto);
                    if (r.Afixos != null && r.Afixos.Incerto)
                        return r.Revisar("Não foi possível confirmar as vagas de afixos.",
                            "Confira os prefixos e sufixos com Alt ou copie com Ctrl+Alt+C.");
                    if (r.Afixos != null && r.Afixos.Aberto)
                        return ParaCraft(r);
                }
                return r;
            }
            // Uma cópia com Unicode inválido, por exemplo, pode falhar ao normalizar.
            catch (ArgumentException) { return null; }
            catch (RegexMatchTimeoutException) { return null; }
        }

        internal static Resultado ParaCraft(Resultado item, int? piso = null)
        {
            var vagas = item.Afixos;
            string motivo = piso.HasValue ? "A peça está abaixo do piso de " + piso + " ex, mas pode receber melhorias." :
                "Nível do item " + item.Nivel + ". Guarde a base para avaliar melhorias.";
            return item.Concluir("Craft", vagas.Resumo,
                "Guarde a peça. Compare o custo de melhorar com o valor de uma peça pronta.",
                motivo, vagas.Estimado ? "Confira com Alt quais afixos estão livres antes de gastar moedas." : "");
        }

        // Estado restrito a esta cópia. As pistas fortes justificam uma pesquisa
        // por si sós. Uma pista moderada isolada já impede o descarte.
        sealed class Leitura
        {
            readonly Resultado r;
            readonly Tipo tipo;
            readonly List<string> sinais = new List<string>();
            readonly List<string> riscos = new List<string>();
            bool forte, incompleto, desconhecido, temQualidade, temEncaixes, aguardaMod;
            int modificadores, es, evasao, armadura;
            double mediaGolpe, ataques;

            internal Leitura(Resultado item, Tipo familia) { r = item; tipo = familia; }

            void Sinal(string detalhe, bool sozinho = false)
            {
                if (!sinais.Contains(detalhe)) sinais.Add(detalhe);
                forte |= sozinho;
            }

            // Separar os totais exibidos dos modificadores. O dano da arma já
            // inclui qualidade, dano adicional local e aumento percentual local.
            internal void Ler(string linha)
            {
                if (aguardaMod && (linha.StartsWith("---") || linha.StartsWith("{"))) incompleto = true;
                if (Regex.IsMatch(linha, @"^-{5,}$")) return;
                if (linha.StartsWith("{"))
                {
                    aguardaMod = true;
                    if (!linha.EndsWith("}")) incompleto = true;
                    if (!Regex.IsMatch(linha, @"\b(?:prefix|suffix|implicit|prefixo|sufixo|implicito)\b")) desconhecido = true;
                    if (Regex.IsMatch(linha, @"\((?:tier|nivel): ?1\)"))
                        riscos.Add("Há um modificador de primeiro tier.");
                    return;
                }
                aguardaMod = false;

                int corte = linha.IndexOf(':');
                string campo = corte < 0 ? "" : linha.Substring(0, corte);
                string valor = linha.Substring(corte+1).Trim();
                int n = Inteiro(Regex.Match(valor, @"\d+").Value);
                switch (campo)
                {
                    case "item level": case "nivel do item":
                        if (r.Nivel != 0) incompleto = true;
                        r.Nivel = Inteiro(valor);
                        if (r.Nivel < 1 || r.Nivel > 100) incompleto = true;
                        return;
                    case "quality": case "qualidade":
                        if (temQualidade || !Regex.IsMatch(valor, @"^\+?\d{1,3}%( \([^)]+\))?$"))
                            incompleto = true;
                        temQualidade = true;
                        r.Qualidade = n;
                        return;
                    case "sockets": case "encaixes":
                        if (temEncaixes || !Regex.IsMatch(valor, @"^s( s)*$")) incompleto = true;
                        temEncaixes = true;
                        r.Encaixes = valor.Count(x => x == 's');
                        return;
                    case "energy shield": case "escudo de energia": es = Defesa(valor, es); return;
                    case "armour": case "armadura": armadura = Defesa(valor, armadura); return;
                    case "evasion rating": case "evasion": case "evasao": case "taxa de evasao":
                        evasao = Defesa(valor, evasao); return;
                    case "physical damage": case "dano fisico": case "elemental damage": case "dano elemental":
                    case "fire damage": case "dano de fogo": case "cold damage": case "dano de frio":
                    case "lightning damage": case "dano eletrico": case "chaos damage": case "dano de caos":
                        var faixas = Regex.Matches(valor, @"(\d+)\s*[-–—]\s*(\d+)");
                        if (faixas.Count == 0) incompleto = true;
                        foreach (Match f in faixas)
                            mediaGolpe += (Inteiro(f.Groups[1].Value) + (double)Inteiro(f.Groups[2].Value)) / 2;
                        return;
                    case "attacks per second": case "ataques por segundo":
                        var aps = Regex.Match(valor, @"^\d+(?:[,.]\d+)?").Value.Replace(',', '.');
                        if (!Double.TryParse(aps, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out ataques)
                            || ataques <= 0 || ataques > 20) incompleto = true;
                        return;
                    case "spirit": case "espirito":
                        if (n >= 120) Sinal(n + " de Espírito na base");
                        return;
                    case "critical hit chance": case "chance de golpe critico":
                        if (n >= 15) riscos.Add("Chance de crítico da arma a partir de 15%.");
                        return;
                    case "block chance": case "chance de bloqueio":
                        if (n >= 40) Sinal(n + "% de bloqueio");
                        return;
                    case "weapon range": case "alcance da arma": case "reload time": case "tempo de recarga":
                    case "requires": case "requer": case "requirements": case "requisitos": case "level":
                    case "nivel": case "str": case "dex": case "int": case "for": case "des":
                    case "forca": case "destreza": case "inteligencia":
                    case "charm slots": case "espacos de patuas": return;
                    default:
                        if (!LerMod(linha, n)) desconhecido = true;
                        else modificadores++;
                        return;
                }
            }

            int Defesa(string valor, int anterior)
            {
                var m = Regex.Match(valor, @"^(\d{1,5})( \([^)]+\))?$");
                if (!m.Success || anterior != 0) incompleto = true;
                return Inteiro(m.Groups[1].Value);
            }

            // Ler apenas formatos que conseguimos avaliar. Uma linha de um
            // modificador novo ou condicional pede revisão em vez de dar zero.
            bool LerMod(string s, int n)
            {
                if (n == 0 || n > 9999 || s.Contains(":")) return false;
                s = Regex.Replace(s, @" (?:\(implicit[o]?\)|— unscalable value|— valor nao escalavel)$", "");
                if (Regex.IsMatch(s, @"^(?:\d+% increased movement speed|velocidade de movimento aumentada em \d+%)$"))
                {
                    if (tipo != Tipo.Botas) return false;
                    if (n >= 25) Sinal(n + "% de movimento", n >= 35);
                }
                else if (Regex.IsMatch(s, @"^\+\d+% (?:to (?:fire|cold|lightning|chaos|all elemental) resistances?|a (?:todas as )?resistencias? (?:elementais|a (?:dano (?:de )?)?(?:fogo|frio|eletrico|raio|caos)))$"))
                {
                    bool todas = s.Contains("all elemental") || s.Contains("elementais");
                    string elemento = todas ? "elemental" : Regex.IsMatch(s, "chaos|caos") ? "a caos" :
                        Regex.IsMatch(s, "fire|fogo") ? "a fogo" : Regex.IsMatch(s, "cold|frio") ? "a frio" :
                        Regex.IsMatch(s, "lightning|eletric|raio") ? "a raio" : "";
                    if (elemento == "") return false;
                    if (n >= (todas ? 12 : elemento == "a caos" ? 15 : 25))
                        Sinal("+" + n + "% de resistência " + elemento, todas && n >= 18);
                }
                else if (Regex.IsMatch(s, @"^\+\d+ (?:to maximum life|(?:a|de) vida maxima)$"))
                {
                    if (n >= 70) Sinal("+" + n + " de vida máxima", n >= 150);
                }
                else if (Regex.IsMatch(s, @"^\+\d+ (?:to maximum mana|de mana maximo|de mana maxima)$"))
                {
                    if (n >= 90) Sinal("+" + n + " de mana");
                }
                else if (Regex.IsMatch(s, @"^\+\d+ (?:to (?:the )?level of .*skills?|(?:aos niveis|ao nivel) .*habilidades?.*)$"))
                    Sinal("+" + n + " em níveis de habilidade", n >= 2 || tipo == Tipo.Foco);
                else if (Regex.IsMatch(s, @"^\+\d+ (?:to spirit|de espirito|ao espirito)$"))
                    Sinal("+" + n + " de Espírito", n >= 35 && (tipo == Tipo.Peito || tipo == Tipo.Acessorio));
                else if (Regex.IsMatch(s, @"^(?:\d+% increased (?:attack|cast) speed|velocidade de (?:ataque|conjuracao) aumentada em \d+%)$"))
                {
                    if (n >= 12) Sinal(n + "% de velocidade de " + (Regex.IsMatch(s, "attack|ataque") ? "ataque" : "conjuração"));
                }
                else if (Regex.IsMatch(s, @"^\+\d+ (?:to |de |a )(?:strength|dexterity|intelligence|forca|destreza|inteligencia)$"))
                {
                    if (n >= 30) Sinal("+" + n + " de " + (Regex.IsMatch(s, "stren|forca") ? "força" :
                        Regex.IsMatch(s, "dexter|destreza") ? "destreza" : "inteligência"));
                }
                else if (Regex.IsMatch(s, @"^(?:\d+% increased physical damage|dano fisico aumentado em \d+%)$"))
                {
                    if (n >= 100) Sinal(n + "% de dano físico", n >= 150);
                }
                else if (Regex.IsMatch(s, @"^(?:\d+% increased spell damage|dano magico aumentado em \d+%)$"))
                {
                    if (n >= 65) Sinal(n + "% de dano mágico");
                }
                else if (Regex.IsMatch(s, @"^(?:\d+% increased critical damage bonus|bonus de dano critico aumentado em \d+%)$"))
                {
                    if (n >= 20) Sinal(n + "% de bônus de dano crítico");
                }
                else if (Regex.IsMatch(s, @"^\+\d+ (?:to accuracy rating|de precisao)$"))
                {
                    if (n >= 300) riscos.Add("Precisão alta para uma build de ataques.");
                }
                else if (Regex.IsMatch(s, @"^(?:\d+% increased stun threshold|limite de atordoamento aumentado em \d+%)$"))
                {
                    if (n >= 50) riscos.Add("Bônus alto ao limite de atordoamento.");
                }
                else if (Regex.IsMatch(s, @"^(?:\d+% increased rarity of items found|raridade d[eo]s? itens encontrados aumentada em \d+%)$"))
                {
                    if (n >= 15) Sinal(n + "% de raridade de itens");
                }
                else if (Regex.IsMatch(s, @"^(?:adds \d+ to \d+ (?:physical|fire|cold|lightning|chaos) damage|adiciona (?:de )?\d+ a \d+ de dano (?:fisico|de fogo|de frio|eletrico|de caos))(?: to attacks| aos ataques)?$"))
                {
                    int max = Inteiro(Regex.Matches(s, @"\d+")[1].Value);
                    if (max < n) return false;
                    if (max >= 25 && tipo != Tipo.Arma1 && tipo != Tipo.Arma2) Sinal("Dano adicional de " + n + " a " + max);
                    else if (max >= 70) riscos.Add("A arma tem dano adicional alto.");
                }
                else if (Regex.IsMatch(s, @"^\+\d+ (?:to |de )(?:armour|evasion rating|maximum energy shield|armadura|evasao|escudo de energia maximo)$"))
                {
                    if (n >= (Regex.IsMatch(s, "energy|energia") ? 55 : 150)) riscos.Add("Bônus de defesa alto.");
                }
                else if (Regex.IsMatch(s, @"^(?:\d+% increased (?:armour|evasion rating|energy shield)|(?:armadura|evasao|escudo de energia) aumentad[ao] em \d+%)$"))
                {
                    if (n >= 90) riscos.Add("Aumento de defesa de " + n + "%.");
                }
                else return false;
                return true;
            }

            void Totalizar()
            {
                if (tipo == Tipo.Arma1 || tipo == Tipo.Arma2)
                {
                    double dps = ataques * mediaGolpe;
                    int limite = tipo == Tipo.Arma1 ? 300 : 500;
                    if (dps <= 0) incompleto = true;
                    if (dps >= limite * 0.7)
                        Sinal(Math.Round(dps) + " DPS locais", dps >= limite);
                }
                bool peito = tipo == Tipo.Peito;
                if (es >= (peito ? 300 : tipo == Tipo.Elmo ? 240 : 160))
                    Sinal(es + " de escudo de energia", es >= (peito ? 500 : tipo == Tipo.Elmo ? 300 : 220));
                if (evasao >= (peito ? 900 : 450)) Sinal(evasao + " de evasão", evasao >= (peito ? 1800 : 800));
                if (armadura >= (peito ? 1000 : 500)) Sinal(armadura + " de armadura", armadura >= (peito ? 2000 : 900));
            }

            internal Resultado Decidir(string texto)
            {
                const string pesquisa = "Use Shift + Alt + clique e compare peças semelhantes na sua liga.";
                if (r.Classe == "" || r.Raridade == "Outra")
                    return r.Revisar("Classe ausente ou raridade desconhecida.", "Copie o item inteiro no inventário com Ctrl+C.");
                if (r.Raridade == "Missão" || Regex.IsMatch(texto, @"\b(quest items?|itens de missao|account bound|bound to account|vinculad[oa] a conta|untradeable|nao negociavel)\b"))
                    return r.Revisar("Item de missão ou vinculado.", "Verifique a finalidade e as restrições de uso.");
                if (Regex.IsMatch(texto, @"\b(unidentified|sem identificacao|nao identificad[oa])\b"))
                    return r.Revisar("Item sem identificação.", "Confira se vale mais intacto antes de identificar.");
                if (Regex.IsMatch(texto, @"\((?:rune|runa|soul core|nucleo de alma|idol|idolo|augment|aprimoramento)\)|socket[- ]bound"))
                    return r.Revisar("Há um encaixável na peça. Salvage pode destruí-lo.", "Compare a peça intacta e o custo de recuperar o encaixável.");
                if (r.Raridade == "Moeda")
                {
                    r.Categoria = Categoria.BemDeTroca;
                    return r.Concluir("Trade", "Moeda ou material para cotar em lote.", "Confira as ordens no Currency Exchange ou no Trade.",
                        "Reserve o necessário para jogar e compare o valor do excedente.");
                }
                if (Regex.IsMatch(texto, @"\b(corrupt(ed|ion)|corrompid[oa]|corrupcao|mirrored|espelhad[oa]|fractured|fraturad[oa]|rompid[oa]|desecrated|profanad[oa]|sanctified|santificad[oa]|unmodifiable|nao modificavel|forgemark|bloodmark(ed)?|synthesi[sz]ed|sintetizad[oa]|marca de (forja|sangue)|catalyst|catalisador|enchanted)\b") ||
                    Regex.IsMatch(texto, @"(?:^|\n)(?:quality|qualidade) \("))
                    return r.Revisar("Estado especial ou qualidade alternativa.", "Compare itens com a mesma condição e os mesmos modificadores.");
                if (tipo == Tipo.Outro)
                {
                    // Gemas e runas podem ter preço próprio no catálogo sem
                    // serem equipamentos que se vendem ao mercador.
                    if (r.Raridade == "Gema" || r.Raridade == "Normal") r.Categoria = Categoria.BemDeTroca;
                    return r.Revisar("Classe sem regra de descarte.", "Confira o uso na build, a base e o valor no mercado.");
                }
                Totalizar();
                if (r.Nivel == 0 || incompleto || aguardaMod ||
                    ((r.Raridade == "Raro" || r.Raridade == "Único") && r.Base == ""))
                    return r.Revisar("Dados ausentes ou fora do formato esperado.", "Confira nível do item, nome, atributos e encaixes na cópia.");
                if ((tipo == Tipo.Acessorio && (r.Qualidade > 0 || r.Encaixes > 0)) ||
                    (tipo == Tipo.Frasco && r.Encaixes > 0))
                    return r.Revisar("Qualidade ou encaixes fora da comparação padrão.", "Confira o retorno na bancada.");
                int max = tipo == Tipo.Peito || tipo == Tipo.Arma2 || tipo == Tipo.Cajado ? 2 : 1;
                if (r.Qualidade > 20 || r.Encaixes > max || Regex.IsMatch(texto, @"\b(exceptional|excepcional|excepcionais)\b"))
                    return r.Concluir("Trade", "Base com característica excepcional.", pesquisa,
                        "Compare a mesma base, nível do item, qualidade e quantidade de encaixes.");

                // O cálculo da bancada também serve se um item promissor
                // receber uma cotação abaixo do piso depois da leitura local.
                r.Categoria = Categoria.Equipamento;
                r.MaterialQualidade = tipo == Tipo.Arma1 || tipo == Tipo.Arma2 ? "Blacksmith’s Whetstone" :
                    tipo == Tipo.Magia || tipo == Tipo.Cajado ? "Arcanist’s Etcher" :
                    tipo == Tipo.Frasco ? "Glassblower’s Bauble" : "Armourer’s Scrap";
                if (r.Raridade == "Único")
                    return r.Concluir("Trade", "Confira o preço do único e suas rolagens.", pesquisa,
                        "Busque pelo nome e confira a versão.", "Compare os valores das linhas decisivas e os encaixes.");
                if (r.Raridade != "Raro" && r.Nivel >= 75 && Regex.IsMatch(texto, @"\b(warmonger bow|vile robe)\b"))
                    Sinal("Base de nível " + r.Nivel, true);
                if (forte || sinais.Count >= 2)
                {
                    var motivos = new List<string>();
                    if (r.Raridade == "Mágico" || r.Raridade == "Normal")
                        motivos.Add("Compare bases da mesma raridade e nível.");
                    if (tipo == Tipo.Botas)
                        motivos.Add("Compare primeiro a velocidade de movimento e depois as defesas.");
                    else if (tipo == Tipo.Arma1 || tipo == Tipo.Arma2)
                        motivos.Add("Compare o DPS com armas da mesma classe e velocidade parecida.");
                    else if (tipo == Tipo.Peito)
                        motivos.Add("Use filtros separados para cada defesa e para Espírito, se houver.");
                    else if (tipo == Tipo.Acessorio)
                        motivos.Add("Separe os bônus da base dos modificadores explícitos.");
                    else
                        motivos.Add("Procure peças do mesmo tipo com os atributos destacados.");
                    motivos.AddRange(sinais.Skip(2));
                    motivos.AddRange(riscos);
                    return r.Concluir("Trade", String.Join(" · ", sinais.Take(2)), pesquisa, motivos.ToArray());
                }

                if (r.Raridade != "Normal" && modificadores == 0)
                    riscos.Add("Faltam modificadores reconhecidos na cópia.");
                else if (r.Raridade == "Raro" && modificadores < 3)
                    riscos.Add("Poucas linhas reconhecidas para um raro. Confira se a cópia está completa.");
                if (r.Nivel >= (r.Raridade == "Raro" ? 82 : 75))
                    riscos.Add("Base de nível alto. Confira o preço de bases semelhantes.");
                if (tipo == Tipo.Acessorio)
                    riscos.Add("Acessórios e aljavas exigem conferir a base e os implícitos.");
                if (desconhecido) riscos.Add("Há linhas que a triagem não consegue avaliar.");
                if (sinais.Count > 0 || riscos.Count > 0)
                {
                    var motivos = sinais.Count > 0 ? riscos : riscos.Skip(1);
                    string dica = sinais.Count > 0 ? "Um atributo promissor pode valer mais na combinação certa." :
                        "Confira o texto completo antes de vender ou reciclar.";
                    return r.Concluir("Revisar", sinais.Count > 0 ? sinais[0] + ". Confira a combinação." : riscos[0],
                        "Guarde a peça até comparar com a sua build e o mercado.", motivos.Concat(new[] { dica }).ToArray());
                }
                return Descarte(r);
            }
        }

        // A mesma regra de materiais vale na triagem local e abaixo do piso.
        // Uma fração de 5% pode render uma unidade extra, sem garantia.
        internal static Resultado Descarte(Resultado r, int? piso = null)
        {
            var materiais = new List<string>();
            if (r.Qualidade > 0)
            {
                int q = r.Qualidade / 5;
                string faixa = r.Qualidade % 5 == 0 ? q.ToString() : q + "–" + (q + 1);
                materiais.Add(faixa + " × " + r.MaterialQualidade);
            }
            if (r.Encaixes > 0) materiais.Add(r.Encaixes + " × Artificer’s Shard");
            string retorno = String.Join(" + ", materiais);
            string limite = piso.HasValue ? "Abaixo de " + piso + " ex. " : "";
            string outra = r.Raridade == "Mágico" ? "Compare o desencanto se precisar de Transmutation Shard." :
                r.Raridade == "Raro" ? "Compare o desencanto se precisar de Regal Shard." :
                r.Raridade == "Único" ? "Confira as rolagens do único antes de confirmar." : "";
            if (materiais.Count > 0 && !r.PriorizarOuro)
                return r.Concluir("Salvage", limite + "Estimativa de " + retorno,
                    "Confira a prévia da bancada. Reciclar destrói a peça.",
                    r.Qualidade > 0 ? "Cada 5% de qualidade rende uma unidade. A sobra pode render mais uma." : "",
                    r.Encaixes > 0 ? "Cada encaixe rende um fragmento de Artífice." : "",
                    piso.HasValue ? "" : "Sem sinais fortes de revenda nas linhas avaliadas.", outra);
            return r.Concluir("NPC", limite + (materiais.Count > 0 ? "Ouro priorizado." : "Sem qualidade ou encaixes."),
                "Venda por ouro se a peça não melhorar seu equipamento.",
                materiais.Count > 0 ? "Alternativa na bancada · " + retorno : "A venda ao mercador rende ouro.",
                r.Raridade == "Normal" ? "Itens normais não rendem fragmentos ao desencantar." : outra);
        }
    }
}
