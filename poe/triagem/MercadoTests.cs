// Os testes padrão são determinísticos e usam somente entradas fictícias.
// --mercado também testa as fontes públicas sem ler itens pessoais.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;

namespace Triagem
{
    internal static class MercadoTests
    {
        internal static readonly Cotacao[] AoVivo = new Cotacao[Prisma.Samples.Length];
        const string Liga = "Conquerors of Wraeclast";
        static void Check(bool ok, string reason) { if (!ok) throw new Exception("Mercado: " + reason); }

        internal static void Run(bool live)
        {
            string texto = Prisma.Samples[4];
            var item = Motor.Avaliar(texto, false);
            int requests = 0;
            var now = new DateTime(2026, 12, 24, 14, 0, 0, DateTimeKind.Utc);
            var fonte = new Tabelas(url => {
                requests++;
                if (requests > 2) throw new IOException();
                if (url == Rede.Scout) return "[{\"Value\":\"Liga X\",\"IsCurrent\":true,\"BaseCurrencyApiId\":\"exalted\"}]";
                Check(url == Rede.Scout + "/Liga%20X/Items", "Só a liga deve ir na URL");
                return "[{\"Text\":\"Exalted Orb\",\"CategoryApiId\":\"currency\",\"ApiId\":\"exalted\",\"CurrentPrice\":1}," +
                    "{\"Text\":\"Divine Orb\",\"CategoryApiId\":\"currency\",\"ApiId\":\"divine\",\"CurrentPrice\":200}]";
            }, () => now);
            Check(fonte.Consultar(item, texto, "Liga X").ValorEx == 600, "Pilha");
            Check(fonte.Consultar(item, texto, "liga x").ValorEx == 600 && requests == 2, "Reuso de catálogo");
            Check(!fonte.Consultar(item, texto, "Outra").ValorEx.HasValue && requests == 2, "Isolar ligas");
            now = now.AddMinutes(16);
            Check(fonte.Consultar(item, texto, "Liga X").Titulo.Contains("Cache"), "Expor cache antigo");
            now = now.AddHours(6);
            Check(!fonte.Consultar(item, texto, "Liga X").ValorEx.HasValue, "Rejeitar cotações vencidas");
            var m = new Vizinhos.Matriz {
                features = new[] { "vida", "velocidade", "outra" },
                mean = new double[] { 12, 6, 1 }, scale = new double[] { 2, 4, 2 },
                sqrt_weights = new double[] { .5, .5, .5 }, rows = 12, min_price = 1, max_price = 100,
                pontos = new float[36], precos = new float[] { 90, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 110 }
            };
            var alvo = new Atributos();
            alvo.Valores["vida"] = 16;
            alvo.Valores["velocidade"] = 14;
            for (int i = 1; i < m.rows; i++)
            {
                m.pontos[3*i] = 1;
                m.pontos[3*i+1] = 1;
                m.pontos[3*i+2] = -.25f;
            }
            var cotacao = Vizinhos.Comparar(m, alvo, now);
            Check(cotacao != null && cotacao.EstimativaRaro && cotacao.ValorEx == 5.5, "Mediana dos dez vizinhos");
            var fraco = Motor.Avaliar(Prisma.Samples[2], false);
            Check(Mercado.Exibir(fraco, cotacao, false).Destino == "Revisar" && fraco.Destino == "NPC", "Suspender o descarte");
            Check(Mercado.Exibir(item, cotacao, false).Destino == "Trade", "Não desvalorizar uma peça");
            alvo.Valores["vida"] = 200;
            Check(Vizinhos.Comparar(m, alvo, now) == null, "Não extrapolar");
            if (!live) return;
            var manifesto = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Pacotes.Anuncio>(
                Rede.Json("https://github.com/rheinze08/StashSage/releases/latest/download/update-manifest.json"));
            Check(manifesto.mobile_pack.Valido(), "Formato do pacote para atualização");
            Console.WriteLine("Manifesto público do modelo v" + manifesto.mobile_pack.version);
            var mercado = new Mercado();
            foreach (int idx in new[] { 0, 4, 5, 1 })
            {
                var t = Prisma.Samples[idx];
                var result = Motor.Avaliar(t, false);
                var timer = Stopwatch.StartNew();
                var preco = mercado.Obter(result, t, Liga);
                AoVivo[idx] = preco;
                Console.WriteLine("{0} ms | {1} | {2} | {3} | {4}", timer.ElapsedMilliseconds, result.Nome,
                    preco.Titulo, preco.Detalhe, preco.Fonte);
                Check(idx == 1 ? preco.Titulo.Contains("Materiais") : preco.ValorEx > 0, result.Nome);
                if (idx == 0)
                {
                    Check(preco.EstimativaRaro, "Estimativa local");
                    Check(!mercado.Obter(result, t, "Standard").ValorEx.HasValue, "Recusar a liga errada");
                    Check(!mercado.Obter(result, t + "\nCorrupted", Liga).ValorEx.HasValue, "Proteger corrupção");
                }
            }
            string[] outros = {
                "Item Class: Rings\nRarity: Rare\nIcy Dawn\nRuby Ring\n--------\nItem Level: 79\n--------\n" +
                    "+23% to Fire Resistance (implicit)\n+105 to maximum Life\n+31% to Cold Resistance\n+36% to Lightning Resistance",
                "Item Class: Quarterstaves\nRarity: Rare\nStone Spiral\nBamboo Quarterstaff\n--------\n" +
                    "Quality: +20%\nPhysical Damage: 196-382 (augmented)\nCritical Hit Chance: 10.50%\nAttacks per Second: 1.61\n" +
                    "--------\nItem Level: 81\n--------\n122% increased Physical Damage\n16% increased Attack Speed\n" +
                    "+3 to Level of all Melee Skills\nGain 7 Mana per Enemy Killed"
            };
            foreach (string extra in outros)
            {
                var original = Motor.Avaliar(extra, false);
                var preco = mercado.Obter(original, extra, Liga);
                Console.WriteLine("{0} | {1} | {2}", original.Nome, preco.Titulo, preco.Detalhe);
                Check(preco.EstimativaRaro && preco.ValorEx > 0, "Segmento de " + original.Classe);
            }
        }
    }
}
