// Contagem independente da avaliação de preço. Uma linha de bônus não é,
// em geral, um afixo. Um único modificador híbrido pode ocupar várias linhas.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Triagem
{
    internal sealed class Afixos
    {
        // As duas quantidades representam vagas, nunca afixos já ocupados.
        internal int? Prefixos, Sufixos;
        internal bool Incerto, Estimado, Aberto;
        internal string Resumo;

        static Afixos Duvida()
        {
            return new Afixos { Incerto = true, Resumo = "Confira os afixos com Alt" };
        }

        static Afixos Contagem(int p, int s, bool estimado)
        {
            var livres = new List<string>();
            if (p > 0) livres.Add(p + (p == 1 ? " prefixo" : " prefixos"));
            if (s > 0) livres.Add(s + (s == 1 ? " sufixo" : " sufixos"));
            string texto = p+s == 0 ? "Sem afixos livres" :
                String.Join(" e ", livres) + (p+s == 1 ? " livre" : " livres");
            return new Afixos {
                Prefixos = p, Sufixos = s, Aberto = p+s > 0, Estimado = estimado,
                Resumo = (estimado ? "Estimativa · " : "") + texto
            };
        }

        static string Normalizar(string linha)
        {
            string s = linha.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            s = Regex.Replace(s, @"\p{Mn}", "").Replace('−', '-');
            s = Regex.Replace(s, @"(?<=\d)\s*\([+-]?[\d.,]+(?:\s*[-–—]\s*[+-]?[\d.,]+)?\)", "");
            s = Regex.Replace(s, @"\s+— (?:unscalable value|valor nao escalavel)$", "");
            return Regex.Replace(s, @"\s+", " ");
        }

        internal static Afixos Ler(Resultado item, string texto)
        {
            // O motor já exclui itens com estados especiais e classes sem
            // regras de equipamento. Frascos e patuás têm regras próprias.
            if (item == null || item.Categoria != Categoria.Equipamento || item.Nivel <= 82 || item.Nivel > 100 ||
                String.IsNullOrWhiteSpace(item.Classe) || (item.Raridade != "Normal" &&
                item.Raridade != "Mágico" && item.Raridade != "Raro")) return null;
            try
            {
                string classe = Normalizar(item.Classe);
                if (Regex.IsMatch(classe, @"\b(?:flasks?|charms?|frascos?|patuas?)\b")) return null;
                if (item.Raridade == "Normal")
                    return new Afixos { Aberto = true, Resumo = "Base normal para craft" };

                // Só considerar o corpo após o nível do ITEM. Requisitos de
                // personagem, estatísticas finais e encaixes não gastam vagas.
                if (String.IsNullOrWhiteSpace(texto) || texto.Length > 16384) return Duvida();
                var linhas = texto.Split('\n').Select(Normalizar).Where(x => x != "").ToArray();
                int nivel = Array.FindIndex(linhas, x => Regex.IsMatch(x, @"^(?:item level|nivel do item):"));
                if (nivel < 0 || !linhas[nivel].EndsWith(": " + item.Nivel.ToString(CultureInfo.InvariantCulture)))
                    return Duvida();
                return new Leitura(item.Raridade == "Raro" ? 3 : 1, classe).Ler(linhas.Skip(nivel + 1));
            }
            catch (ArgumentException) { return Duvida(); }
            catch (RegexMatchTimeoutException) { return Duvida(); }
        }

        enum Secao { Simples, Implicito, Prefixo, Sufixo }

        sealed class Leitura
        {
            readonly string classe;
            int limiteP, limiteS, ocupadosP, ocupadosS, indefinidos;
            bool avancado, simples, esperaLinha, ajusteP, ajusteS;
            Secao secao;
            readonly HashSet<string> padroes = new HashSet<string>();

            internal Leitura(int limite, string classe)
            {
                limiteP = limiteS = limite;
                this.classe = classe;
            }

            // Os cabeçalhos se identificam pelo início. O nome do modificador,
            // a presença de tier e a quantidade de etiquetas variam por item.
            bool Cabecalho(string s)
            {
                if (!s.EndsWith("}") || esperaLinha) return false;
                string titulo = s.Substring(1, s.Length - 2).Trim();
                if (Regex.IsMatch(titulo, @"^(?:implicit modifier|modificador implicito|enhancement|enchantment|melhoria|encantamento)\b"))
                    secao = Secao.Implicito;
                else
                {
                    if (simples) return false;
                    avancado = true;
                    if (Regex.IsMatch(titulo, @"^(?:(?:crafted )?prefix modifier|(?:criou )?modificador de prefixo)\b"))
                    {
                        secao = Secao.Prefixo;
                        ocupadosP++;
                    }
                    else if (Regex.IsMatch(titulo, @"^(?:(?:crafted )?suffix modifier|(?:criou )?modificador de sufixo)\b"))
                    {
                        secao = Secao.Sufixo;
                        ocupadosS++;
                    }
                    else return false;
                }
                esperaLinha = true;
                return true;
            }

            // Algumas bases de anel e amuleto mudam o limite de cada lado.
            // Mesmo um implícito ignorado na contagem pode mudar a capacidade.
            // https://poe2db.tw/us/Changes_to_Allowed_Modifier_Count
            bool AjustarLimite(string s)
            {
                var m = Regex.Match(s, @"^([+-])([12]) (?:(prefix|suffix) modifiers? allowed|modificador(?:es)? de (prefixo|sufixo) permitidos?)$");
                if (!m.Success) return false;
                int delta = (m.Groups[2].Value[0] - '0') * (m.Groups[1].Value == "+" ? 1 : -1);
                if (m.Groups[3].Value == "prefix" || m.Groups[4].Value == "prefixo")
                {
                    if (ajusteP) return false;
                    ajusteP = true;
                    limiteP += delta;
                }
                else
                {
                    if (ajusteS) return false;
                    ajusteS = true;
                    limiteS += delta;
                }
                return true;
            }

            // Na cópia simples só inferir o lado para linhas inteiras e comuns.
            // Um bônus condicional não equivale a uma resistência permanente.
            Secao Inferir(string s)
            {
                if ((classe == "boots" || classe == "botas") &&
                    Regex.IsMatch(s, @"^(?:\d+% increased movement speed|velocidade de movimento aumentada em \d+%)$"))
                    return Secao.Prefixo;
                if (Regex.IsMatch(s, @"^\+\d+ (?:to maximum (?:life|mana)|(?:de|a) (?:vida maxima|mana maxim[oa]))$"))
                    return Secao.Prefixo;
                if (Regex.IsMatch(s, @"^\+\d+ (?:to (?:strength|dexterity|intelligence)|(?:de|a) (?:forca|destreza|inteligencia))$") ||
                    Regex.IsMatch(s, @"^\+\d+% (?:to (?:fire|cold|lightning|chaos) resistance|a resistencia a (?:dano (?:de )?)?(?:fogo|frio|raio|eletrico|caos))$"))
                    return Secao.Sufixo;
                return Secao.Simples;
            }

            internal Afixos Ler(IEnumerable<string> linhas)
            {
                foreach (string original in linhas)
                {
                    if (Regex.IsMatch(original, @"^-{5,}$"))
                    {
                        if (esperaLinha) return Duvida();
                        secao = Secao.Simples;
                        continue;
                    }
                    if (original.StartsWith("{"))
                    {
                        if (!Cabecalho(original)) return Duvida();
                        continue;
                    }
                    if (Regex.IsMatch(original, @"^(?:note|nota|sockets|encaixes|quality|qualidade|requires|requer|requirements|requisitos|level|nivel|str|dex|int|for|des|charm slots|espacos de patuas):"))
                    {
                        if (esperaLinha) return Duvida();
                        continue;
                    }
                    if (Regex.IsMatch(original, @"^(?:grants skill|concede habilidade):"))
                    {
                        // Uma habilidade da base não consome afixo. Se houver um
                        // cabeçalho explícito, ele já foi contado uma vez.
                        esperaLinha = false;
                        continue;
                    }
                    if (original.Contains("{") || original.Contains("}") || original.Contains("...") ||
                        original.Contains("…") || !Regex.IsMatch(original, @"[a-z]")) return Duvida();

                    esperaLinha = false;
                    string s = Regex.Replace(original, @" \((?:implicit[o]?|enchant|encantamento|melhoria)\)$", "");
                    if (Regex.IsMatch(s, @"\b(?:allowed|permitidos?)\b") && Regex.IsMatch(s, @"\b(?:prefix|suffix|prefixo|sufixo)\b"))
                    {
                        if (!AjustarLimite(s)) return Duvida();
                        continue;
                    }
                    if (secao != Secao.Simples || s != original) continue;
                    // Mistura de dois formatos ou uma linha de propriedade
                    // desconhecida impede distinguir os blocos com segurança.
                    if (avancado || s.Contains(":")) return Duvida();
                    simples = true;
                    Secao lado = Inferir(s);
                    if (lado != Secao.Simples && !padroes.Add(Regex.Replace(s, @"\d+", "#"))) return Duvida();
                    if (lado == Secao.Prefixo) ocupadosP++;
                    else if (lado == Secao.Sufixo) ocupadosS++;
                    else indefinidos++;
                }

                int p = limiteP - ocupadosP, sLivre = limiteS - ocupadosS;
                if (esperaLinha || (!avancado && !simples) || p < 0 || sLivre < 0) return Duvida();
                if (indefinidos == 0) return Contagem(p, sLivre, simples);
                // Com menos linhas do que o limite há uma provável vaga. Mais
                // linhas podem ser híbridos, então não comprovam lotação.
                if (indefinidos < p+sLivre)
                    return new Afixos { Aberto = true, Estimado = true, Resumo = "Possível vaga de afixo" };
                return Duvida();
            }
        }
    }
}
