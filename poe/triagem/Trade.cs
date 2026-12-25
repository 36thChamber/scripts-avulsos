using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Triagem
{
    // Apenas prepara o link. A consulta só acontece se o jogador abrir o site.
    static class Trade
    {
        const string Site = "https://www.pathofexile.com/trade2/search/poe2/";

        // IDs de ../trade2 e ../mirror/buscas.md, conferidos na tabela de
        // modificadores citada no README. Os pisos comparam escalas diferentes.
        const string Movimento = "explicit.stat_2250533757";
        static readonly Dictionary<string, int> Pisos = new Dictionary<string, int> {
            { Movimento, 25 },
            { "explicit.stat_1671376347", 25 }, // Raio
            { "explicit.stat_3261801346", 30 }, // Destreza
            { "explicit.stat_328541901", 30 }, // Inteligência
            { "explicit.stat_3299347043", 70 }, // Vida
            { "explicit.stat_3981240776", 30 }, // Espírito
            { "explicit.stat_3372524247", 25 }, // Fogo
            { "explicit.stat_4220027924", 25 }, // Frio
            { "explicit.stat_2923486259", 20 }, // Caos
            { "explicit.stat_4080418644", 25 }  // Força
        };

        // IDs do Trade 2 conferidos em CATEGORY_TO_TRADE_ID do Exiled Exchange 2.
        // Os escudos atuais são categorias separadas. Não adivinhar o subtipo.
        static string Categoria(string classe)
        {
            switch ((classe ?? "").Trim().ToLowerInvariant()) {
                case "body armours": case "body armour": case "armaduras corporais": case "peitorais": return "armour.chest";
                case "boots": case "botas": return "armour.boots";
                case "gloves": case "luvas": return "armour.gloves";
                case "helmets": case "capacetes": case "elmos": return "armour.helmet";
                case "amulets": case "amuletos": return "accessory.amulet";
                case "rings": case "anéis": case "aneis": return "accessory.ring";
                case "belts": case "cintos": return "accessory.belt";
                case "quivers": case "aljavas": return "armour.quiver";
                case "tower shields": case "escudos torreões": return "armour.towershield";
                case "crest shields": case "escudos-brasão": return "armour.crestshield";
                case "targes": case "tarjas": return "armour.targe";
                case "bucklers": case "broquéis": return "armour.buckler";
                case "bows": case "arcos": return "weapon.bow";
                case "crossbows": case "bestas": return "weapon.crossbow";
                case "quarterstaves": case "quarterstaffs": case "bastões": return "weapon.warstaff";
                case "staves": case "staffs": case "cajados": return "weapon.staff";
                case "wands": case "varinhas": return "weapon.wand";
                case "sceptres": case "cetros": return "weapon.sceptre";
                case "spears": case "lanças": return "weapon.spear";
                case "daggers": case "adagas": return "weapon.dagger";
                case "one hand swords": case "espadas de uma mão": return "weapon.onesword";
                case "two hand swords": case "espadas de duas mãos": return "weapon.twosword";
                case "one hand maces": case "maças de uma mão": return "weapon.onemace";
                case "two hand maces": case "maças de duas mãos": return "weapon.twomace";
                default: return null;
            }
        }

        static string Atributo(string descricao)
        {
            switch (descricao.ToLowerInvariant()) {
                case " to maximum life": case " de vida máxima": case " à vida máxima":
                    return "explicit.stat_3299347043";
                case " to spirit": case " de espírito": case " ao espírito":
                    return "explicit.stat_3981240776";
                case "% to fire resistance": case "% à resistência a dano de fogo": case "% à resistência a fogo":
                    return "explicit.stat_3372524247";
                case "% to cold resistance": case "% à resistência a dano de frio": case "% à resistência a frio":
                    return "explicit.stat_4220027924";
                case "% to lightning resistance": case "% à resistência a dano elétrico": case "% à resistência a raio":
                    return "explicit.stat_1671376347";
                case " to dexterity": case " à destreza": case " de destreza":
                    return "explicit.stat_3261801346";
                case " to intelligence": case " à inteligência": case " de inteligência":
                    return "explicit.stat_328541901";
                case "% to chaos resistance": case "% à resistência a dano de caos": case "% à resistência a caos":
                    return "explicit.stat_2923486259";
                case " to strength": case " à força": case " de força":
                    return "explicit.stat_4080418644";
                default: return null;
            }
        }

        static object[] Comparaveis(string texto)
        {
            var valores = new Dictionary<string, int>();
            bool avancado = Regex.IsMatch(texto, @"(?m)^[ \t]*\{");
            bool explicito = !avancado;
            foreach (string original in texto.Split('\n')) {
                string linha = original.Trim();
                if (avancado && (linha.StartsWith("{") || linha.StartsWith("--------"))) {
                    explicito = Regex.IsMatch(linha, @"^\{\s*(Prefix Modifier|Suffix Modifier|Modificador de (Prefixo|Sufixo))\b");
                }
                if (!explicito) continue;
                // O movimento das botas costuma ter valores discretos (25, 30,
                // 35). Não procurar um tier inferior ao da peça que foi copiada.
                var semIntervalo = Regex.Replace(linha.ToLowerInvariant(), @"(?<=\d)\(\d+[-–—]\d+\)", "");
                var mov = Regex.Match(semIntervalo,
                    @"^(?:(\d{1,3})% increased movement speed|velocidade de movimento aumentada em (\d{1,3})%)$");
                if (mov.Success)
                {
                    int velocidade = int.Parse(mov.Groups[1].Value + mov.Groups[2].Value);
                    if (velocidade >= Pisos[Movimento]) valores[Movimento] = velocidade;
                    continue;
                }
                if (!linha.StartsWith("+")) continue;
                // Em +32(31-35)% o valor efetivo é 32. O restante da linha
                // precisa coincidir por inteiro para excluir runas e implícitos.
                Match m = Regex.Match(linha, @"^\+([0-9]{1,3})(?:\([0-9]+[-–—][0-9]+\))?(.+)$");
                if (!m.Success) continue;
                string id = Atributo(m.Groups[2].Value);
                if (id == null) continue;
                int valor = int.Parse(m.Groups[1].Value);
                int atual;
                if (valor >= Pisos[id] && (!valores.TryGetValue(id, out atual) || valor > atual))
                    valores[id] = valor;
            }

            // Uma margem de 10% inclui peças próximas sem exigir rolls idênticos.
            return valores.OrderByDescending(v => v.Key == Movimento)
                .ThenByDescending(v => (double)v.Value / Pisos[v.Key])
                .Take(3).Select(v => new {
                    id = v.Key, value = new { min = v.Key == Movimento ? v.Value : v.Value * 9 / 10 }, disabled = false
                }).ToArray();
        }

        public static string Url(Resultado item, string texto, string liga)
        {
            liga = (liga ?? "").Trim();
            if (!Regex.IsMatch(liga, @"\A[\p{L}0-9][\p{L}0-9 '_(),’-]{0,79}\z")) return Site;
            string pagina = Site + Uri.EscapeDataString(liga);
            if (item == null || string.IsNullOrWhiteSpace(texto)) return pagina;

            string raridade;
            switch (item.Raridade) {
                case "Único": raridade = "unique"; break;
                case "Normal": raridade = "normal"; break;
                case "Mágico": raridade = "magic"; break;
                case "Raro": raridade = "rare"; break;
                default: return pagina;
            }
            var tipo = new Dictionary<string, object> { { "rarity", new { option = raridade } } };
            // Para uma base aberta, comparar com outras que também alcancem
            // o patamar 83. O nível de uso do personagem não entra na busca.
            var afixos = item.Afixos;
            bool aberta = item.Nivel >= 83 && afixos != null && afixos.Aberto && !afixos.Incerto;
            if (aberta) tipo["ilvl"] = new { min = 83 };
            var busca = new Dictionary<string, object> {
                { "status", new { option = "available" } },
                { "filters", new { type_filters = new { filters = tipo } } },
                { "stats", new object[0] }
            };
            bool ingles = Regex.IsMatch(texto, @"\A[\s\uFEFF]*Item Class:");
            if (raridade == "unique" || (raridade == "normal" && ingles)) {
                // O site em inglês espera o nome do único ou a base do branco.
                // A base de um único não identificado não é seu nome.
                if (!ingles || Regex.IsMatch(texto, @"(?m)^[ \t]*Unidentified\b")) return pagina;
                string nome = item.Nome ?? "";
                if (raridade == "normal") {
                    if (!string.IsNullOrWhiteSpace(item.Base)) nome = item.Base;
                    nome = Regex.Replace(nome, @"^Superior ", "");
                }
                if (!Regex.IsMatch(nome, @"\A\p{L}[\p{L} ',’-]{1,79}\z")) return pagina;
                busca[raridade == "unique" ? "name" : "type"] = nome;
            } else {
                // Em português, usar só a categoria e o nível para bases brancas.
                if (raridade == "normal" && !aberta) return pagina;
                string categoria = Categoria(item.Classe);
                if (categoria == null) return pagina;
                var mods = raridade == "normal" ? new List<object>() : Comparaveis(texto).ToList();
                // As vagas são restrições adicionais. Uma estimativa pela
                // quantidade de linhas não confirma a família dos afixos.
                if (aberta && !afixos.Estimado && raridade != "normal") {
                    if (afixos.Prefixos > 0)
                        mods.Add(new { id = "pseudo.pseudo_number_of_empty_prefix_mods",
                            value = new { min = afixos.Prefixos.Value }, disabled = false });
                    if (afixos.Sufixos > 0)
                        mods.Add(new { id = "pseudo.pseudo_number_of_empty_suffix_mods",
                            value = new { min = afixos.Sufixos.Value }, disabled = false });
                }
                if (mods.Count == 0 && !aberta) return pagina;
                tipo["category"] = new { option = categoria };
                if (mods.Count != 0) busca["stats"] = new[] { new { type = "and", filters = mods } };
            }

            // Enviar só campos permitidos. O texto copiado e as notas ficam locais.
            string json = new JavaScriptSerializer().Serialize(new { query = busca, sort = new { price = "asc" } });
            return pagina + "?q=" + Uri.EscapeDataString(json);
        }
    }
}
