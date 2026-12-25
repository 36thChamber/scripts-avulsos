using System;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Triagem
{
    // Confere o conteúdo do link decodificado sem navegador, conta ou rede.
    static class TradeTests
    {
        const string Site = "https://www.pathofexile.com/trade2/search/poe2/";

        static void Exigir(bool condicao, string mensagem)
        {
            if (!condicao) throw new Exception("Trade: " + mensagem);
        }

        static string Consulta(Resultado item, string texto)
        {
            string link = Trade.Url(item, texto, "Liga Teste");
            string prefixo = Site + "Liga%20Teste?q=";
            Exigir(link.StartsWith(prefixo, StringComparison.Ordinal), "destino ou liga incorretos");
            string json = Uri.UnescapeDataString(link.Substring(prefixo.Length));
            new JavaScriptSerializer().DeserializeObject(json);
            return json;
        }

        static string ConsultaDoJogo(string texto)
        {
            return Consulta(Motor.Avaliar(texto, false), texto);
        }

        static void TestarBases()
        {
            const string baseRara = "Item Class: Boots\nRarity: Rare\nPrivate Name\nIron Greaves\n--------\n" +
                "Requires: Level 65\n--------\nItem Level: 83\n--------\n";
            const string aberta = baseRara +
                "{ Prefix Modifier \"Fleet\" (Tier: 2) }\n30% increased Movement Speed\n" +
                "{ Prefix Modifier \"Healthy\" (Tier: 3) }\n+90(80-99) to maximum Life\n" +
                "{ Suffix Modifier \"of Fire\" (Tier: 3) }\n+35(31-35)% to Fire Resistance";
            const string sufixosCheios = aberta +
                "\n{ Suffix Modifier \"of Frost\" (Tier: 3) }\n+33% to Cold Resistance" +
                "\n{ Suffix Modifier \"of Storms\" (Tier: 3) }\n+33% to Lightning Resistance";
            const string prefixo = "pseudo.pseudo_number_of_empty_prefix_mods";
            const string sufixo = "pseudo.pseudo_number_of_empty_suffix_mods";
            const string nivel = "\"ilvl\":{\"min\":83}";

            string js = ConsultaDoJogo(aberta + "\n--------\nNote: PRIVATE");
            Exigir(js.Contains(nivel) && js.Contains(prefixo + "\",\"value\":{\"min\":1}") &&
                js.Contains(sufixo + "\",\"value\":{\"min\":2}") &&
                Regex.Matches(js, @"explicit\.stat_").Count == 3 && !js.Contains("Private") && !js.Contains("PRIVATE"),
                "vagas confirmadas sem perder atributos ou incluir nome e nota");
            js = ConsultaDoJogo(sufixosCheios.Replace("Item Level: 83", "Item Level: 85"));
            Exigir(js.Contains(nivel) && js.Contains(prefixo) && !js.Contains(sufixo),
                "patamar de nível 83 e apenas a vaga disponível");
            js = ConsultaDoJogo(baseRara + "30% increased Movement Speed\n+90 to maximum Life\n+35% to Fire Resistance");
            Exigir(js.Contains(nivel) && !js.Contains("pseudo."), "cópia simples não confirma vagas");
            js = ConsultaDoJogo("Item Class: Boots\nRarity: Normal\nIron Greaves\n--------\nItem Level: 83");
            Exigir(js.Contains(nivel) && js.Contains("Iron Greaves") && !js.Contains("pseudo."), "base normal");
            js = ConsultaDoJogo("Classe do Item: Aljavas\nRaridade: Normal\nAljava de Exemplo\n--------\nNível do Item: 83");
            Exigir(js.Contains(nivel) && js.Contains("armour.quiver") && !js.Contains("Aljava") &&
                !js.Contains("pseudo."), "base em português usa categoria e nível");
            js = ConsultaDoJogo("Item Class: Boots\nRarity: Magic\nIron Greaves of Frost\n--------\n" +
                "Item Level: 83\n--------\n{ Suffix Modifier \"of Frost\" (Tier: 6) }\n+10% to Cold Resistance");
            Exigir(js.Contains(nivel) && js.Contains(prefixo) && !js.Contains(sufixo) &&
                !js.Contains("explicit."), "vaga confirmada sem atributo acima do mínimo");

            foreach (string texto in new[] {
                aberta.Replace("Item Level: 83", "Item Level: 82"),
                aberta + "\n--------\n{ Unknown Modifier }\n+21 to Dexterity",
                sufixosCheios + "\n{ Prefix Modifier \"Wise\" (Tier: 4) }\n+55 to maximum Mana"
            }) {
                js = ConsultaDoJogo(texto);
                Exigir(!js.Contains("ilvl") && !js.Contains("pseudo.") && js.Contains("armour.boots"),
                    "nível baixo, leitura incerta ou peça completa conservam a busca comum");
            }
            const string simples = "Item Class: Tower Shields\nRarity: Magic\nIron Wall\n--------\nItem Level: 79\n--------\n+30 to Strength";
            Exigir(ConsultaDoJogo(simples).Contains("armour.towershield") &&
                ConsultaDoJogo(simples.Replace("Tower Shields", "Quivers")).Contains("armour.quiver") &&
                ConsultaDoJogo(simples.Replace("Tower Shields", "Quarterstaves")).Contains("weapon.warstaff"),
                "categorias de escudo, aljava e bastão");
        }

        public static void Run()
        {
            TestarBases();
            var unico = new Resultado { Raridade = "Único", Classe = "Belts", Nome = "Headhunter", Base = "Heavy Belt" };
            const string en = "Item Class: Belts\nRarity: Unique\nHeadhunter\nHeavy Belt\n--------\nItem Level: 80";
            string js = Consulta(unico, en + "\n--------\nNote: PRIVATE");
            Exigir(js.Contains("\"name\":\"Headhunter\"") && !js.Contains("PRIVATE") && !js.Contains("Heavy Belt"),
                "somente o nome do único deve sair no link");
            Exigir(Trade.Url(unico, en + "\nUnidentified (Tier 2)", "Standard") == Site + "Standard",
                "único sem identificação");
            Exigir(Trade.Url(unico, en, "../?q=outro#") == Site, "liga inválida");
            Exigir(Trade.Url(unico, en, "") == Site, "liga em branco");
            unico.Nome = "Nome\nNote: PRIVATE";
            Exigir(Trade.Url(unico, en, "Standard") == Site + "Standard", "nome fora do formato");

            var normal = new Resultado { Raridade = "Normal", Classe = "Boots", Nome = "Superior Iron Greaves" };
            js = Consulta(normal, "Item Class: Boots\nRarity: Normal\nSuperior Iron Greaves\n--------\nItem Level: 4");
            Exigir(js.Contains("\"type\":\"Iron Greaves\""), "base sem o prefixo de qualidade");

            var magico = new Resultado { Raridade = "Mágico", Classe = "Botas", Nome = "Botas do Vento" };
            const string pt = "Classe do Item: Botas\r\nRaridade: Mágico\r\nBotas do Vento\r\n--------\r\n" +
                "Nível do Item: 79\r\n--------\r\n{ Modificador Implícito }\r\n+28% à resistência a dano de frio\r\n" +
                "--------\r\n{ Modificador de Sufixo \"do Sol\"(Nível: 2) }\r\n+35(31-35)% à resistência a dano de fogo";
            js = Consulta(magico, pt);
            Exigir(js.Contains("armour.boots") && js.Contains("magic") && js.Contains("explicit.stat_3372524247") &&
                js.Contains("\"min\":31") && !js.Contains("4220027924"), "valor real do sufixo sem o implícito");
            var bota = Motor.Avaliar(Prisma.Samples[0], false);
            js = Consulta(bota, Prisma.Samples[0]);
            Exigir(js.Contains("explicit.stat_2250533757") && js.Contains("\"min\":30") &&
                js.Contains("explicit.stat_3372524247") && js.Contains("\"min\":31"), "movimento e fogo da bota de exemplo");
            js = Consulta(bota, Prisma.Samples[0].Replace("30%", "30(25-35)%"));
            Exigir(js.Contains("2250533757") && js.Contains("\"min\":30"), "movimento em cópia avançada");
            js = Consulta(magico, pt + "\n30% increased Movement Speed\n+26% to Lightning Resistance\n+30 to Intelligence");
            Exigir(js.Contains("2250533757") && js.Contains("1671376347") &&
                Regex.Matches(js, @"explicit\.stat_").Count == 3, "movimento prioritário em inglês");

            var raro = new Resultado { Raridade = "Raro", Classe = "Body Armours", Nome = "PRIVATE" };
            const string raroEn = "Item Class: Body Armours\nRarity: Rare\nPRIVATE\nCoat\n--------\nItem Level: 80\n--------\n";
            js = Consulta(raro, raroEn + "+100 to maximum Life\n+60 to Spirit\n+35% to Cold Resistance\n" +
                "+30% to Cold Resistance\n+25% to Fire Resistance\n+40% to Chaos Resistance (rune)");
            Exigir(js.Contains("armour.chest") && js.Contains("rare") && !js.Contains("PRIVATE") &&
                Regex.Matches(js, @"explicit\.stat_").Count == 3 && js.Contains("3299347043") &&
                js.Contains("3981240776") && js.Contains("4220027924") && js.Contains("\"min\":31"),
                "limite de três filtros diferentes e sem runas");
            Exigir(Trade.Url(raro, raroEn + "+12 to maximum Life", "Standard") == Site + "Standard",
                "sem filtros suficientes");
            raro.Classe = "Waystones";
            Exigir(Trade.Url(raro, raroEn + "+130 to maximum Life", "Standard") == Site + "Standard",
                "classe sem categoria conhecida");
        }
    }
}
