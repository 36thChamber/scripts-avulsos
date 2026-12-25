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

        public static void Run()
        {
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
