// Converte um Item já desserializado para o mesmo formato lido pelo Motor.
// Esquema dos campos estruturados: pathofexile.com/developer/docs/reference#type-Item
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Objeto = System.Collections.Generic.Dictionary<string, object>;

namespace Triagem
{
    internal static class ConversorAba
    {
        static object Campo(Objeto item, string chave)
        {
            object valor;
            return item != null && item.TryGetValue(chave, out valor) ? valor : null;
        }

        static IList Lista(Objeto item, string chave)
        {
            var lista = (Campo(item, chave) ?? new object[0]) as IList;
            if (lista == null || lista.Count > 96) throw new FormatException();
            return lista;
        }

        static int Numero(Objeto item, string chave, int ausente = 0)
        {
            object valor = Campo(item, chave);
            if (valor == null) return ausente;
            if (!(valor is int) || (int)valor < 0 || (int)valor > 99999999) throw new FormatException();
            return (int)valor;
        }

        // O texto do Trade pode incluir uma nota de venda ao final. Não
        // incorporar dados do anúncio, da conta ou anotações do vendedor.
        static readonly Regex Privado = new Regex(
            @"^(?:~|(?:notes?|notas?|forum_note|seller|vendedor|account(?:name)?|conta|id|price|preço)\s*:)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Legivel(string texto)
        {
            if (texto == null) return "";
            if (texto.Length > 1024 || texto.Any(Char.IsControl)) throw new FormatException();
            string s = Regex.Replace(texto, @"\[(?:[^\[\]|]+\|)?([^\[\]]+)\]", "$1");
            s = Regex.Replace(s, @"<[^<>]+>\{([^{}]*)\}", "$1").Trim();
            if (Privado.IsMatch(s) || s.Length > 512) throw new FormatException();
            return s;
        }

        static string CampoTexto(Objeto item, string chave)
        {
            return Legivel(Campo(item, chave) as string);
        }

        static string Decodificar(Objeto item)
        {
            string base64 = Campo(Campo(item, "extended") as Objeto, "text") as string;
            if (String.IsNullOrEmpty(base64) || base64.Length > 65536) return null;
            try { return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(base64)); }
            catch (FormatException) { return null; }
            catch (DecoderFallbackException) { return null; }
        }

        // Uma base64 válida por si só não comprova que houve uma cópia de item.
        static string Copia(string texto)
        {
            if (String.IsNullOrWhiteSpace(texto) || texto.Length > 16384) return null;
            var linhas = texto.TrimStart('\uFEFF').Split('\n').Select(s => s.Trim())
                .TakeWhile(s => !Privado.IsMatch(s)).ToList();
            while (linhas.Count > 0 && Regex.IsMatch(linhas.Last(), @"^(?:-{5,})?$"))
                linhas.RemoveAt(linhas.Count - 1);
            string limpa = String.Join("\n", linhas);
            var r = Motor.Avaliar(limpa, false);
            return r != null && r.Raridade != "Outra" ? limpa : null;
        }

        static string Grau(Objeto item)
        {
            string valor = CampoTexto(item, "rarity");
            if (valor == "") valor = CampoTexto(item, "frameTypeId");
            if (valor == "" && !item.ContainsKey("frameType"))
            {
                string categoria = CampoTexto(item, "category");
                if (categoria == "") categoria = CampoTexto(Campo(item, "extended") as Objeto, "category");
                if (categoria == "currency" || categoria == "gem") valor = categoria;
            }
            if (valor == "") valor = Numero(item, "frameType", -1).ToString();
            switch (valor.ToLowerInvariant())
            {
                case "normal": case "0": return "Normal";
                case "mágico": case "mágica": case "magic": case "1": return "Magic";
                case "raro": case "rara": case "rare": case "2": return "Rare";
                case "único": case "única": case "unique": case "3": return "Unique";
                case "gema": case "gem": case "4": return "Gem";
                case "moeda": case "currency": case "5": return "Currency";
                default: return null;
            }
        }

        // Usar uma categoria explícita ou um termo distintivo da base, nunca
        // o nome aleatório do raro, as dimensões, a imagem ou o anúncio.
        static string Classe(string valor, bool baseItem)
        {
            string s = valor.ToLowerInvariant().Replace('_', ' ').Split('.').Last();
            if (baseItem)
            {
                if (s.EndsWith("tower shield", StringComparison.Ordinal)) return "Tower Shields";
                if (s.EndsWith("crest shield", StringComparison.Ordinal)) return "Crest Shields";
                if (s.EndsWith("body armour", StringComparison.Ordinal)) return "Body Armours";
                string[] palavras = s.Split(' ');
                s = Regex.IsMatch(s, @"^(?:botas|grevas|luvas|braçais|capacete|elmo|máscara|peitoral|traje|colete|malha|anel|amuleto|cinto|aljava|arco|besta|varinha|cetro|cajado|bastão|lança|escudo|foco|broquel)\b")
                    ? palavras.First() : palavras.Last();
            }
            switch (s)
            {
                case "boots": case "greaves": case "sabatons": case "botas": case "grevas": return "Boots";
                case "gloves": case "gauntlets": case "bracers": case "mitts": case "luvas": case "braçais": return "Gloves";
                case "helmets": case "helmet": case "helm": case "hood": case "crown": case "mask": case "circlet":
                case "capacetes": case "capacete": case "elmos": case "elmo": case "máscara": return "Helmets";
                case "body armours": case "body armour": case "bodyarmour": case "chest": case "robe": case "mail":
                case "vest": case "plate": case "garb": case "cuirass": case "raiment": case "vestments":
                case "peitoral": case "peitorais": case "traje": case "colete": case "malha": return "Body Armours";
                case "towershield": case "tower shields": return "Tower Shields";
                case "crestshield": case "crest shields": return "Crest Shields";
                case "shield": case "shields": case "escudo": case "escudos": return "Shields";
                case "bucklers": case "buckler": case "broquel": case "broquéis": return "Bucklers";
                case "targe": case "targes": case "tarjas": return "Targes";
                case "focus": case "focuses": case "foci": case "foco": case "focos": return "Focuses";
                case "amulets": case "amulet": case "amuleto": case "amuletos": return "Amulets";
                case "rings": case "ring": case "anel": case "anéis": return "Rings";
                case "belts": case "belt": case "cinto": case "cintos": return "Belts";
                case "quivers": case "quiver": case "aljava": case "aljavas": return "Quivers";
                case "bows": case "bow": case "arco": case "arcos": return "Bows";
                case "crossbows": case "crossbow": case "besta": case "bestas": return "Crossbows";
                case "wands": case "wand": case "varinha": case "varinhas": return "Wands";
                case "sceptres": case "sceptre": case "cetro": case "cetros": return "Sceptres";
                case "quarterstaves": case "quarterstaff": case "warstaff": case "bastão": case "bastões": return "Quarterstaves";
                case "staff": case "staves": case "cajado": case "cajados": return "Staves";
                case "spears": case "spear": case "lança": case "lanças": return "Spears";
                case "daggers": case "dagger": case "adagas": return "Daggers";
                case "onemace": case "one hand mace": case "one hand maces": case "maças de uma mão": return "One Hand Maces";
                case "twomace": case "two hand mace": case "two hand maces": case "maças de duas mãos": return "Two Hand Maces";
                case "onesword": case "one hand sword": case "one hand swords": return "One Hand Swords";
                case "twosword": case "two hand sword": case "two hand swords": return "Two Hand Swords";
                case "flask": case "flasks": case "frascos": return "Flasks";
                case "charm": case "charms": case "patuás": return "Charms";
                case "rune": case "runes": case "runas": return "Runes";
                default: return null;
            }
        }

        static string Familia(Objeto item, string baseItem)
        {
            foreach (var origem in new[] { item, Campo(item, "extended") as Objeto })
            {
                foreach (string chave in new[] { "itemClass", "class", "category", "subcategory" })
                {
                    string classe = Classe(CampoTexto(origem, chave), false);
                    if (classe != null) return classe;
                }
                var categoria = Campo(origem, "category") as Objeto;
                foreach (var lista in new[] { Lista(origem, "subcategories"), Lista(categoria, "armour"),
                    Lista(categoria, "weapons"), Lista(categoria, "accessories") })
                    foreach (var termo in lista.OfType<string>())
                    {
                        string classe = Classe(Legivel(termo), false);
                        if (classe != null) return classe;
                    }
            }
            foreach (var prop in Lista(item, "properties").OfType<Objeto>())
            {
                string classe = Classe(CampoTexto(prop, "name"), false);
                if (classe != null) return classe;
            }
            return Classe(baseItem, true);
        }

        // ItemMod passou a ter description e flags. Preservar a diferença
        // entre implícito e explícito, sem inventar prefixos, sufixos ou tiers.
        static List<string> Mods(Objeto item, string chave)
        {
            var linhas = new List<string>();
            foreach (object mod in Lista(item, chave))
            {
                var objeto = mod as Objeto;
                object flags = Campo(objeto, "flags");
                if (flags != null && (!(flags is Objeto) || ((Objeto)flags).Count != 0))
                    throw new FormatException();
                string texto = (mod as string) ?? (Campo(objeto, "description") as string);
                if (String.IsNullOrWhiteSpace(texto) || texto.Length > 2048) throw new FormatException();
                foreach (string parte in texto.Split('\n'))
                {
                    string linha = Legivel(parte.Trim());
                    if (linha == "" || linha.StartsWith("---") || linha.StartsWith("{") || linhas.Count >= 96 ||
                        (linha.Contains(":") && !Regex.IsMatch(linha, @"(?i)^(?:grants skill|concede habilidade): ")))
                        throw new FormatException();
                    linhas.Add(linha + (chave == "implicitMods" ? " (implicit)" : ""));
                }
            }
            return linhas;
        }

        static List<string> Propriedades(Objeto item)
        {
            var linhas = new List<string>();
            foreach (object prop in Lista(item, "properties"))
            {
                var campo = prop as Objeto;
                string nome = CampoTexto(campo, "name");
                if (nome == "" || nome.Contains(":")) throw new FormatException();
                var valores = new List<string>();
                foreach (object valor in Lista(campo, "values"))
                {
                    var par = valor as IList;
                    if (par == null || par.Count == 0) throw new FormatException();
                    string n = Legivel(par[0] as string);
                    if (n == "" || n.Contains(":")) throw new FormatException();
                    // Cores de dano elemental do ItemProperty. Sem uma cor
                    // conhecida, o modelo de armas recusa a comparação.
                    if (Regex.IsMatch(nome, @"^(Elemental Damage|Dano Elemental)$", RegexOptions.IgnoreCase)
                        && par.Count > 1 && par[1] is int)
                    {
                        switch ((int)par[1])
                        {
                            case 4: n += " (fire)"; break;
                            case 5: n += " (cold)"; break;
                            case 6: n += " (lightning)"; break;
                        }
                    }
                    valores.Add(n);
                }
                if (valores.Count > 0) linhas.Add(nome + ": " + String.Join(", ", valores));
            }
            return linhas;
        }

        static string Montar(Objeto item, int encaixes, List<string> implicitos, List<string> explicitos)
        {
            string grau = Grau(item);
            if (grau == null) return null;
            bool bem = grau == "Currency" || grau == "Gem";
            string nome = CampoTexto(item, "name");
            string tipo = CampoTexto(item, "typeLine");
            string baseItem = CampoTexto(item, "baseType");
            if (baseItem == "") baseItem = tipo;
            if (bem && baseItem == "") baseItem = nome;
            string classe = bem ? grau : Familia(item, baseItem);
            if (classe == null || baseItem == "") return null;
            if (grau == "Magic" && tipo != "") baseItem = tipo;
            int nivel = Numero(item, "ilvl", Numero(item, "itemLevel"));
            if (!bem && (!Object.Equals(Campo(item, "identified"), true) || nivel < 1 || nivel > 100))
                return null;
            if ((grau == "Rare" || grau == "Magic") && explicitos.Count == 0) return null;
            if (grau == "Normal" && explicitos.Count > 0) return null;

            var propriedades = Propriedades(item);
            bool pt = Regex.IsMatch(CampoTexto(item, "rarity"), @"(?i)^(raro|rara|mágic[oa]|únic[oa]|moeda|gema)$")
                || propriedades.Concat(explicitos).Any(s => Regex.IsMatch(s,
                    @"(?i)\b(?:qualidade|armadura|evasão|escudo de energia|resistência|vida máxima|mana máxim[oa]|velocidade|força|destreza|inteligência|aumentad[oa])\b"));
            var linhas = new List<string> { "Item Class: " + classe, "Rarity: " + grau };
            // O idioma do cabeçalho orienta a normalização no modelo de raros.
            if (pt && grau == "Rare") linhas[1] = "Raridade: Raro";
            if (grau == "Rare" || grau == "Unique")
            {
                if (nome == "" || nome == baseItem) return null;
                linhas.Add(nome);
            }
            linhas.Add(baseItem);
            linhas.Add("--------");
            linhas.AddRange(propriedades);
            if (encaixes > 0) linhas.Add("Sockets: " + String.Join(" ", Enumerable.Repeat("S", encaixes)));
            if (!bem) linhas.Add("Item Level: " + nivel);
            linhas.AddRange(implicitos);
            linhas.AddRange(explicitos);
            return String.Join("\n", linhas);
        }

        static string Pilha(Objeto item, string texto)
        {
            int atual = Numero(item, "stackSize", -1);
            int limite = Numero(item, "maxStackSize", -1);
            var pilhas = Regex.Matches(texto, @"(?im)^(?:Stack Size|Tamanho da Pilha): *(.*)$");
            if (pilhas.Count > 1 || atual == 0 || limite == 0) return null;
            if (pilhas.Count == 1)
            {
                const string inteiro = @"([0-9]{1,8}|[0-9]{1,3}[., \u00a0\u202f][0-9]{3})";
                var partes = Regex.Match(pilhas[0].Groups[1].Value, "^" + inteiro + @" */ *" + inteiro + "$");
                if (!partes.Success) return null;
                int n = Int32.Parse(Regex.Replace(partes.Groups[1].Value, "[^0-9]", ""));
                int max = Int32.Parse(Regex.Replace(partes.Groups[2].Value, "[^0-9]", ""));
                if (n < 1 || n > max || (atual > 0 && n != atual) || (limite > 0 && max != limite)) return null;
            }
            else if (atual > 0 || Regex.IsMatch(texto, @"(?im)^(Rarity: Currency|Raridade: Moeda)$"))
            {
                if (atual < 0 && limite > 1) return null;
                if (atual < 0) atual = 1;
                // A cotação usa apenas o numerador. Sem a capacidade, a própria
                // quantidade é o menor limite que valida a pilha no Catálogo.
                if (limite < 0) limite = atual;
                if (atual > limite) return null;
                texto += "\nStack Size: " + atual + "/" + limite;
            }
            return texto;
        }

        internal static string Texto(Objeto item)
        {
            if (item == null) return null;
            try
            {
                if (item.ContainsKey("identified") && !Object.Equals(item["identified"], true)) return null;
                // Descartar a conversão se uma característica especial puder
                // desaparecer na reconstrução, inclusive com texto pré-pronto.
                foreach (string chave in new[] { "mutated", "duplicated", "mirrored", "fractured", "synthesised",
                    "desecrated", "sanctified", "forgemarked", "bloodmarked", "unmodifiable", "unmodifiableExceptChaos",
                    "lockedToAccount", "lockedToCharacter", "veiled", "split", "replica", "isRelic", "foilVariation",
                    "unidentifiedTier", "influences", "incubatedItem", "enshrouded", "variant" })
                    if (Campo(item, chave) != null && !Object.Equals(item[chave], false)) return null;
                foreach (string chave in item.Keys)
                    if (chave.EndsWith("Mods", StringComparison.Ordinal) && chave != "implicitMods" &&
                        chave != "explicitMods" && Lista(item, chave).Count > 0) return null;
                if (Lista(item, "socketedItems").Count != 0) return null;
                IList encaixes = Lista(item, "sockets");
                if (encaixes.Count > 8) return null;
                foreach (object encaixe in encaixes)
                {
                    var slot = encaixe as Objeto;
                    if (slot == null || Campo(slot, "item") != null ||
                        (Campo(slot, "type") != null && CampoTexto(slot, "type") != "rune")) return null;
                }
                var implicitos = Mods(item, "implicitMods");
                var explicitos = Mods(item, "explicitMods");
                string texto = Copia(Decodificar(item)) ?? Copia(Campo(item, "text") as string)
                    ?? Copia(Campo(item, "itemText") as string)
                    ?? Montar(item, encaixes.Count, implicitos, explicitos);
                if (texto == null || Regex.IsMatch(texto,
                    @"(?im)^(Unidentified|Não identificad[ao]|Sem identificação)\b")) return null;
                texto = Pilha(item, texto);
                if (texto == null) return null;
                object corrompido = Campo(item, "corrupted") ?? false;
                object duplo = Campo(item, "doubleCorrupted") ?? false;
                if (!(corrompido is bool) || !(duplo is bool)) return null;
                if (((bool)corrompido || (bool)duplo)
                    && !Regex.IsMatch(texto, @"(?im)^(?:Corrupted|Corrompid[ao])$"))
                    texto += "\nCorrupted";
                var r = Motor.Avaliar(texto, false);
                if (r == null || r.Raridade == "Outra") return null;
                // Algumas cópias do Trade omitem a classe. Só completar se a
                // categoria ou a base permitir identificar a família.
                if (r.Classe == "")
                {
                    string classe = r.Raridade == "Moeda" ? "Currency" : r.Raridade == "Gema" ? "Gem" :
                        Familia(item, r.Base == "" ? r.Nome : r.Base);
                    if (classe == null) return null;
                    texto = "Item Class: " + classe + "\n" + texto;
                    r = Motor.Avaliar(texto, false);
                    if (r == null) return null;
                }
                if (item.ContainsKey("sockets") && r.Encaixes != encaixes.Count) return null;
                // Um texto incompatível com o nível estruturado poderia
                // esconder uma vaga de craft ou sugerir descarte no piso errado.
                if (r.Categoria == Categoria.Equipamento)
                {
                    int nivel = Numero(item, "ilvl", Numero(item, "itemLevel", r.Nivel));
                    if (nivel != r.Nivel || nivel < 1 || nivel > 100) return null;
                }
                if (r.Destino == "NPC" || r.Destino == "Salvage")
                {
                    // Um cabeçalho e um nível bastam para o Motor ler uma
                    // base normal, mas não provam que os totais vieram no JSON.
                    if (!Regex.IsMatch(texto, @"(?im)^(armour|armadura|energy shield|escudo de energia|evasion(?: rating)?|(?:taxa de )?evasão|attacks per second|ataques por segundo|spirit|espírito): *[1-9]"))
                        return null;
                }
                return texto;
            }
            catch (FormatException) { return null; }
            catch (ArgumentException) { return null; }
            catch (RegexMatchTimeoutException) { return null; }
        }
    }
}
