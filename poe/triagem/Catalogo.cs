// Interpreta o catálogo público /poe2/Leagues/{liga}/Items do PoE2Scout.
// Trabalha só com o JSON recebido. A área de transferência nunca vai à API.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Triagem
{
    internal sealed class Catalogo
    {
        // O Scout usa Name + Type para únicos e Text + ApiId para bens de troca.
        sealed class Linha
        {
            public string Name { get; set; }
            public string Type { get; set; }
            public string Text { get; set; }
            public string ApiId { get; set; }
            public string CategoryApiId { get; set; }
            public double? CurrentPrice { get; set; }
            public string Variant { get; set; }
            public bool? Corrupted { get; set; }
        }

        static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
        readonly Dictionary<string, Linha> bens = new Dictionary<string, Linha>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Linha> unicos = new Dictionary<string, Linha>(StringComparer.OrdinalIgnoreCase);
        internal double DivineEx { get; private set; }

        static string Nome(string s)
        {
            return (s ?? "").Trim().Replace('’', '\'').Replace('\u00a0', ' ');
        }

        // Se a mesma chave designar duas versões, o texto da cópia pode não
        // bastar para escolher. Também não usar zero como se fosse cotação.
        static void Indexar(Dictionary<string, Linha> indice, string chave, Linha linha)
        {
            double preco = linha.CurrentPrice.GetValueOrDefault();
            indice[chave] = !indice.ContainsKey(chave) && preco > 0 && !Double.IsInfinity(preco)
                && String.IsNullOrEmpty(linha.Variant) && linha.Corrupted != true ? linha : null;
        }

        internal Catalogo(string json)
        {
            var leitor = new JavaScriptSerializer { MaxJsonLength = 4194304, RecursionLimit = 12 };
            var linhas = leitor.Deserialize<Linha[]>(json);
            if (linhas == null) throw new InvalidDataException("Catálogo ausente.");
            int referencias = 0;
            foreach (var l in linhas)
            {
                if (l == null || String.IsNullOrWhiteSpace(l.Text) || String.IsNullOrWhiteSpace(l.CategoryApiId))
                    throw new InvalidDataException("Formato do catálogo inesperado.");
                if (l.ApiId == "exalted") referencias++;
                if (!String.IsNullOrWhiteSpace(l.ApiId) && String.IsNullOrEmpty(l.Name))
                    Indexar(bens, Nome(l.Text), l);
                else if (!String.IsNullOrWhiteSpace(l.Name) && !String.IsNullOrWhiteSpace(l.Type) &&
                         l.Name != "INCOMPLETE" && l.Text == l.Name + " " + l.Type)
                    Indexar(unicos, Nome(l.Name) + "|" + Nome(l.Type), l);
            }
            // A unidade real de CurrentPrice pode mudar em outra liga.
            Linha ex, div;
            if (referencias != 1 || !bens.TryGetValue("Exalted Orb", out ex) || ex == null || ex.ApiId != "exalted" ||
                ex.CategoryApiId != "currency" || ex.CurrentPrice != 1)
                throw new InvalidDataException("A referência em Exalted Orb não foi confirmada.");
            if (bens.TryGetValue("Divine Orb", out div) && div != null && div.ApiId == "divine" && div.CategoryApiId == "currency")
                DivineEx = div.CurrentPrice.Value;
        }

        // Correspondências pontuais entre nomes do cliente PT-BR e as chaves
        // inglesas. Não traduzir palavras isoladas de uma base ou de um único.
        static readonly Dictionary<string, string> Portugues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "Orbe Exaltado", "Exalted Orb" }, { "Orbe Divino", "Divine Orb" },
            { "Orbe do Caos", "Chaos Orb" }, { "Orbe Real", "Regal Orb" },
            { "Orbe da Anulação", "Orb of Annulment" }, { "Orbe da Alquimia", "Orb of Alchemy" },
            { "Orbe da Chance", "Orb of Chance" }, { "Orbe Vaal", "Vaal Orb" },
            { "Orbe da Ampliação", "Orb of Augmentation" }, { "Orbe da Transmutação", "Orb of Transmutation" },
            { "Orbe do Artífice", "Artificer's Orb" }, { "Orbe Talhador", "Fracturing Orb" },
            { "Orbe da Extração", "Orb of Extraction" }, { "Orbe do Arquiteto", "Architect's Orb" },
            { "Espelho de Kalandra", "Mirror of Kalandra" }, { "Pergaminho de Sabedoria", "Scroll of Wisdom" },
            { "Prisma do Lapidário", "Gemcutter's Prism" }, { "Trança de Hinekora", "Hinekora's Lock" },
            { "Chave Críptica", "Cryptic Key" }, { "Orbe do Joalheiro Menor", "Lesser Jeweller's Orb" },
            { "Orbe do Joalheiro Maior", "Greater Jeweller's Orb" }, { "Orbe do Joalheiro Perfeito", "Perfect Jeweller's Orb" },
            { "Lima do Ferreiro", "Blacksmith's Whetstone" }, { "Sucata do Armeiro", "Armourer's Scrap" },
            { "Gravador do Arcanista", "Arcanist's Etcher" }, { "Bugiganga do Vidreiro", "Glassblower's Bauble" },
            { "Lasca Real", "Regal Shard" }, { "Lasca de Transmutação", "Transmutation Shard" },
            { "Lasca de Chance", "Chance Shard" }, { "Lasca do Artífice", "Artificer's Shard" },
            { "Fragmento da Fenda", "Breach Splinter" }, { "Pedra de Fenda", "Breachstone" },
            { "Fragmento de Simulacrum", "Simulacrum Splinter" }, { "Verísio", "Verisium" },
            { "Runa de Ferro", "Iron Rune" }, { "Runa Glacial", "Glacial Rune" },
            { "Runa da Tempestade", "Storm Rune" }, { "Catalisador de Carne", "Flesh Catalyst" },
            { "Essência de Corpo", "Essence of the Body" }, { "Essência de Corpo Superior", "Greater Essence of the Body" },
            { "Essência de Corpo Perfeita", "Perfect Essence of the Body" }, { "Presságio do Desgaste", "Omen of Whittling" },
            { "Inveja Líquida", "Liquid Envy" }, { "Gema de Habilidade Bruta", "Uncut Skill Gem" },
            { "Gema Espiritual Bruta", "Uncut Spirit Gem" }, { "Gema de Reforço Bruta", "Uncut Support Gem" },
            { "Caça-cabeças|Cinto Pesado", "Headhunter|Heavy Belt" },
            { "Sangue Mágico|Cinto de Utilidade", "Mageblood|Utility Belt" },
            { "Engenhosidade|Cinto de Utilidade", "Ingenuity|Utility Belt" },
            { "A Faixa do Sofrimento|Cinto Largo", "The Gnashing Sash|Wide Belt" },
            { "Toque de Kalandra|Anel", "Kalandra's Touch|Ring" },
            { "Astramentis|Amuleto Estelar", "Astramentis|Stellar Amulet" },
            { "Visão de Hinekora|Amuleto Estelar", "Hinekora's Sight|Stellar Amulet" },
            { "Virtuosidade de Maligaro|Braçais Finos", "Maligaro's Virtuosity|Fine Bracers" },
            { "Temporalis|Traje de Seda", "Temporalis|Silk Robe" },
            { "O Andarilho|Colete de Couro", "The Wanderer|Leather Vest" },
            { "A Formação Caída|Malha Lamelar", "The Fallen Formation|Lamellar Mail" },
            { "Zênite|Máscara Tribal", "The Vertex|Tribal Mask" }
        };

        static string Ingles(string nome)
        {
            string traducao;
            if (Portugues.TryGetValue(nome, out traducao)) return traducao;
            var orb = Regex.Match(nome, @"^(Orbe (?:Exaltado|Real|do Caos|da Ampliação|da Transmutação)) (Maior|Perfeito)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (orb.Success && Portugues.TryGetValue(orb.Groups[1].Value, out traducao))
                return (orb.Groups[2].Value.Equals("Maior", StringComparison.OrdinalIgnoreCase) ? "Greater " : "Perfect ") + traducao;
            return nome;
        }

        static string Numero(double valor)
        {
            if (valor > 0 && valor < 0.001) return "<0,001";
            return valor.ToString(valor >= 10000 ? "N0" : valor >= 1 ? "#,0.##" : "0.###", Pt);
        }

        Cotacao Total(double valor, string detalhe)
        {
            if (!(valor > 0) || Double.IsInfinity(valor)) return null;
            string div = DivineEx > 0 && valor >= DivineEx ? Numero(valor / DivineEx) + " div · " : "";
            return new Cotacao("≈ " + div + Numero(valor) + " ex", detalhe, valor);
        }

        static int Pilha(string texto)
        {
            // Quantidade atual, nunca a capacidade. Rejeitar pilhas ambíguas.
            var campos = Regex.Matches(texto, @"(?im)^[ \t]*(?:Stack Size|Tamanho da Pilha):[ \t]*(.*)$");
            if (campos.Count == 0) return 1;
            if (campos.Count != 1) return 0;
            const string inteiro = @"([0-9]{1,8}|[0-9]{1,3}[., \u00a0\u202f][0-9]{3})";
            var m = Regex.Match(campos[0].Groups[1].Value.Trim(), "^" + inteiro + @"\s*/\s*" + inteiro + "$");
            if (!m.Success) return 0;
            int atual = Int32.Parse(Regex.Replace(m.Groups[1].Value, "[^0-9]", ""));
            int limite = Int32.Parse(Regex.Replace(m.Groups[2].Value, "[^0-9]", ""));
            return atual <= limite ? atual : 0;
        }

        Cotacao Materiais(Resultado item)
        {
            // Seguir o material escolhido pelo motor mesmo quando o jogador
            // priorizou ouro. Não misturar esta estimativa com preço de revenda.
            double minimo = 0, extra = 0;
            Linha l;
            if (item.Encaixes > 0) {
                if (!bens.TryGetValue("Artificer's Shard", out l) || l == null) return null;
                minimo += item.Encaixes * l.CurrentPrice.Value;
            }
            if (item.Qualidade > 0) {
                if (!bens.TryGetValue(Nome(item.MaterialQualidade), out l) || l == null) return null;
                minimo += (item.Qualidade / 5) * l.CurrentPrice.Value;
                if (item.Qualidade % 5 != 0) extra = l.CurrentPrice.Value;
            }
            if (minimo + extra <= 0 || Double.IsInfinity(minimo + extra)) return null;
            string faixa = Numero(minimo) + (extra > 0 ? "–" + Numero(minimo + extra) : "");
            return new Cotacao("Materiais · " + faixa + " ex", "Retorno estimado do Salvage. Confira a prévia da bancada.");
        }

        internal Cotacao Consultar(Resultado item, string texto)
        {
            if (item == null || String.IsNullOrWhiteSpace(item.Classe) || String.IsNullOrWhiteSpace(texto)) return null;
            if (item.Destino == "Salvage" || item.Destino == "NPC") return Materiais(item);
            if (Regex.IsMatch(texto, @"(?im)^[ \t\uFEFF]*(?:Unidentified|Sem identificação|Não identificad[ao]|(?:Twice )?Corrupted|Corrompid[ao]|Variante?:|(?:Rarity|Raridade):.*(?:foil|metalizad))"))
                return null;
            string nome = Nome(item.Nome);
            Linha l;
            if (item.Raridade == "Único") {
                // Revisão do motor inclui estados especiais. Uma joia cujo valor
                // varia conforme a habilidade ou a semente não tem preço único.
                string chave = Ingles(nome + "|" + Nome(item.Base));
                if (item.Destino != "Trade" || !unicos.TryGetValue(chave, out l) || l == null ||
                    l.CategoryApiId == "jewel" || l.Name == "Rite of Passage") return null;
                return Total(l.CurrentPrice.Value, "Referência do único. Confira os valores dos modificadores.");
            }
            if (!String.IsNullOrEmpty(item.Base) || (item.Raridade != "Normal" && item.Raridade != "Gema" &&
                !(item.Raridade == "Moeda" && item.Destino == "Trade"))) return null;

            // Gemas brutas de níveis distintos não são intercambiáveis.
            var sufixo = Regex.Match(nome, @"^(.+) \((?:Level|Nível) ([0-9]{1,2})\)$");
            nome = Ingles(sufixo.Success ? sufixo.Groups[1].Value : nome);
            if (nome == "Uncut Skill Gem" || nome == "Uncut Spirit Gem" || nome == "Uncut Support Gem") {
                var niveis = Regex.Matches(texto, @"(?im)^[ \t]*(?:Level|Nível):[ \t]*([0-9]{1,2})\b");
                if (niveis.Count > 1 || (!sufixo.Success && niveis.Count == 0)) return null;
                string nivel = sufixo.Success ? sufixo.Groups[2].Value : niveis[0].Groups[1].Value;
                if (niveis.Count == 1 && nivel != niveis[0].Groups[1].Value) return null;
                nome += " (Level " + nivel + ")";
            } else if (sufixo.Success) return null;
            if (!bens.TryGetValue(nome, out l) || l == null || l.CategoryApiId == "waystones") return null;
            if (item.Raridade == "Gema" && l.CategoryApiId != "uncutgems" && l.CategoryApiId != "lineagesupportgems") return null;
            if (item.Raridade == "Normal" && l.CategoryApiId == "currency") return null;
            int n = Pilha(texto);
            double unidade = l.CurrentPrice.Value;
            return Total(n * unidade, n > 1 ? "Pilha de " + n + " × " + Numero(unidade) + " ex" : "Preço por unidade");
        }
    }
}
