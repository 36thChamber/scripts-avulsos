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
            var primeira = fonte.Consultar(item, texto, "Liga X");
            Check(primeira.Confiavel && primeira.ValorEx == 600, "Pilha");
            Check(fonte.Consultar(item, texto, "liga x").ValorEx == 600 && requests == 2, "Reuso de catálogo");
            Check(!fonte.Consultar(item, texto, "Outra").ValorEx.HasValue && requests == 2, "Isolar ligas");
            now = now.AddMinutes(16);
            var cache = fonte.Consultar(item, texto, "Liga X");
            Check(cache.Titulo.Contains("Cache") && !cache.Confiavel, "Expor cache antigo");
            Check(!primeira.Confiavel && Mercado.Exibir(item, primeira, false, 5).Destino == "Revisar",
                "O preço que envelheceu no histórico não decide o destino");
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
            cotacao.Agora = () => now;
            Check(cotacao.Confiavel, "Mediana válida sem perdas");
            alvo.Valores["outra"] = .5;
            alvo.Ignorados = 1;
            var parcial = Vizinhos.Comparar(m, alvo, now);
            Check(parcial != null && parcial.AtributoIgnorado && !parcial.Confiavel, "Uma linha ficou fora do modelo");
            alvo.Ignorados = 0;
            alvo.Valores.Remove("outra");
            var fraco = Motor.Avaliar(Prisma.Samples[2], false);
            Check(Mercado.Exibir(fraco, cotacao, false, 5).Destino == "Trade" && fraco.Destino == "NPC", "Preço supera triagem local");
            Check(Mercado.Exibir(fraco, cotacao, false, 50).Destino == "NPC", "Aplicar o novo piso de Trade");
            var incerta = new Cotacao("≈ 50 ex", "", 49.99) { EstimativaRaro = true, AltaDispersao = true };
            Check(Mercado.Exibir(fraco, incerta, false, 250).Destino == "Revisar", "Proteger amostras dispersas");
            Check(incerta.TituloPara(50) == "≈ 49,99 ex" && incerta.TituloPara(250) == incerta.Titulo,
                "Evitar arredondar a estimativa até o piso");
            Check(new Cotacao("≈ 50 ex", "", 49.999).TituloPara(50) == "< 50 ex", "Precisão além dos centésimos");
            var botas = Motor.Avaliar(Prisma.Samples[0], false);
            var bancada = Motor.Avaliar(Prisma.Samples[1], false);
            var protegido = Motor.Avaliar(Prisma.Samples[3], false);
            var unico = Motor.Avaliar(Prisma.Samples[5], false);
            var comMaterial = Motor.Avaliar(Prisma.Samples[0] + "\nQualidade: +10%\nEncaixes: S", false);
            var ouro = Motor.Avaliar(Prisma.Samples[0] + "\nQualidade: +10%\nEncaixes: S", true);
            var acessorio = Motor.Avaliar("Item Class: Rings\nRarity: Rare\nCloud Knot\nGold Ring\n--------\n" +
                "Item Level: 80\n--------\n+14 to maximum Life\n+18% to Cold Resistance\n+6 to Strength", false);
            Check(acessorio.Destino == "Revisar", "Acessório sem decisão local");
            var raroFraco = Motor.Avaliar(Prisma.Samples[2].Replace("24", "79"), false);
            Check(raroFraco.Destino == "NPC" && Mercado.Exibir(raroFraco, null, true, 50).Destino == "Revisar",
                "Não antecipar descarte enquanto o raro é cotado");
            Check(Mercado.Exibir(raroFraco, new Cotacao("Indisponível", ""), false, 50).Destino == "Revisar",
                "Raro sem amostra não vale zero");
            Check(Mercado.Exibir(comMaterial, parcial, false, 250).Destino == "Revisar", "Não reciclar com atributo ignorado");
            Check(Mercado.Exibir(comMaterial, incerta, false, 5).Destino == "Revisar", "Não anunciar com alta dispersão");
            Check(Mercado.Exibir(comMaterial, incerta, false, 250).Destino == "Revisar", "Não reciclar com alta dispersão");
            var arma = Motor.Avaliar("Item Class: Bows\nRarity: Rare\nDusk Wing\nRecurve Bow\n--------\n" +
                "Physical Damage: 250-450\nAttacks per Second: 1.60\nQuality: +15%\nItem Level: 80", false);
            var retorno = Mercado.Exibir(arma, cotacao, false, 50);
            Check(retorno.Destino == "Salvage" && retorno.Resumo.Contains("3 × Blacksmith"), "Material próprio da arma");
            foreach (string alerta in new[] { "Unidentified", "Corrupted", "Encaixes: S ?", "+20% to Fire Resistance (rune)",
                "Qualidade: +30%", "MirrorED", "Quality (Fire Modifiers): +10%", "Account Bound" })
            {
                var especial = Motor.Avaliar(Prisma.Samples[0] + "\n" + alerta, false);
                Check(Mercado.Exibir(especial, cotacao, false, 250).Destino == "Revisar", "Cotação incompatível com " + alerta);
            }
            var materiais = new Cotacao("Materiais ≈ 600 ex", "Apenas produtos");
            Check(Mercado.Exibir(bancada, materiais, false, 5).Destino == "Salvage", "Separar o valor dos materiais");
            Check(Mercado.Exibir(botas, null, false, 250) == botas, "Sem filtro no modo local");
            Check(Mercado.Exibir(botas, null, true, 50).Destino == "Revisar", "Aguardar preço");
            foreach (double? valor in new double?[] { null, 0, Double.NaN, Double.PositiveInfinity })
                Check(Mercado.Exibir(botas, new Cotacao("Sem preço", "", valor), false, 50).Destino == "Revisar",
                    "Proteger candidato a Trade sem preço válido");
            foreach (int piso in new[] { 5, 50, 73, 100, 250 })
            {
                var abaixo = new Cotacao("Arredondado", "", piso - .01) { EstimativaRaro = true };
                var exato = new Cotacao("Exato", "", piso) { EstimativaRaro = true };
                var acima = new Cotacao("Acima", "", piso + .01);
                foreach (var candidato in new[] { botas, item, unico, comMaterial, ouro, acessorio, raroFraco })
                {
                    string esperado = candidato == item ? "Guardar" : candidato == comMaterial ? "Salvage" : "NPC";
                    var destino = Mercado.Exibir(candidato, abaixo, false, piso);
                    Check(destino.Destino == esperado && destino.Resumo.Contains(piso + " ex"), "Abaixo de " + piso + " ex para " + candidato.Nome);
                    Check(Mercado.Exibir(candidato, exato, false, piso).Destino == "Trade", "Incluir o piso");
                    Check(Mercado.Exibir(candidato, acima, false, piso).Destino == "Trade", "Incluir acima do piso");
                }
                Check(Mercado.Exibir(protegido, exato, false, piso).Destino == "Revisar", "Manter proteção");
                Check(Mercado.Exibir(fraco, exato, false, piso).Destino == "Trade", "Trocar NPC por Trade no piso");
                Check(Mercado.Exibir(bancada, exato, false, piso).Destino == "Trade", "Trocar Salvage por Trade no piso");
                Check(Mercado.Exibir(item, abaixo, false, piso).Resumo.Contains("pilha"), "Considerar a pilha");
            }
            var reciclavel = Mercado.Exibir(comMaterial, cotacao, false, 250);
            Check(reciclavel.Resumo.Contains("2 × Armourer") && reciclavel.Resumo.Contains("1 × Artificer") &&
                comMaterial.Destino == "Trade" && !comMaterial.Resumo.Contains("Abaixo"), "Não modificar a decisão local");
            Check(Mercado.Exibir(ouro, cotacao, false, 250).Motivos.Any(motivo => motivo.Contains("Artificer")),
                "Mostrar o retorno da bancada quando a prioridade é ouro");
            now = now.AddDays(15);
            Check(Mercado.Exibir(comMaterial, cotacao, false, 250).Destino == "Revisar", "Modelo de raros vencido");
            alvo.Valores["vida"] = 200;
            Check(Vizinhos.Comparar(m, alvo, now) == null, "Não extrapolar");
            if (!live) return;
            var manifesto = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Pacotes.Anuncio>(
                Rede.Json("https://github.com/rheinze08/StashSage/releases/latest/download/update-manifest.json"));
            Check(manifesto.mobile_pack.Valido(), "Formato do pacote para atualização");
            Console.WriteLine("Manifesto público do modelo v" + manifesto.mobile_pack.version);
            var mercado = new Mercado();
            foreach (int idx in new[] { 0, 4, 5, 1, 6 })
            {
                var t = Prisma.Samples[idx];
                var result = Motor.Avaliar(t, false);
                var timer = Stopwatch.StartNew();
                var preco = mercado.Obter(result, t, Liga);
                AoVivo[idx] = preco;
                Console.WriteLine("{0} ms | {1} | {2} | {3} | {4}", timer.ElapsedMilliseconds, result.Nome,
                    preco.Titulo, preco.Detalhe, preco.Fonte);
                Check(idx == 1 ? preco.Titulo.Contains("Materiais") : preco.ValorEx > 0, result.Nome);
                if (idx == 6)
                {
                    var avaliacao = Mercado.Exibir(result, preco, false, 250);
                    Check(avaliacao.Destino == (!preco.Confiavel ? "Revisar" : preco.ValorEx >= 250 ? "Trade" : "Craft"),
                        "Proteger a peça aberta");
                    Console.WriteLine("Piso 250 ex | {0} | {1} | {2}", avaliacao.Destino, result.Afixos.Resumo,
                        preco.Simulacoes ?? "Sem amostra confiável para simulação");
                }
                if (idx == 0)
                {
                    Check(preco.EstimativaRaro, "Estimativa local");
                    // Usar dois equipamentos comparáveis, com e sem encaixe,
                    // para exercitar a decisão com o pacote real da liga.
                    var comSlot = t.Replace("Evasão: 248", "Evasão: 248\n--------\nEncaixes: S");
                    var encaixe = Motor.Avaliar(comSlot, false);
                    var referencia = mercado.Obter(encaixe, comSlot, Liga);
                    Check(referencia.EstimativaRaro && referencia.ValorEx > 0, "Amostra para botas com encaixe");
                    foreach (var perfil in new[] { 50, 250 })
                    {
                        var sem = Mercado.Exibir(result, preco, false, perfil);
                        var com = Mercado.Exibir(encaixe, referencia, false, perfil);
                        Console.WriteLine("Piso {0} ex | sem encaixe {1} → {2} | com encaixe {3} → {4}", perfil,
                            preco.Titulo, sem.Destino, referencia.Titulo, com.Destino);
                        Check(sem.Destino == (!preco.Confiavel ? "Revisar" : preco.ValorEx >= perfil ? "Trade" : "NPC"),
                            "Decisão sem material de bancada");
                        Check(com.Destino == (!referencia.Confiavel ? "Revisar" : referencia.ValorEx >= perfil ? "Trade" : "Salvage"),
                            "Decisão com encaixe vazio");
                    }
                    Check(!mercado.Obter(result, t, "Standard").ValorEx.HasValue, "Recusar a liga errada");
                    Check(!mercado.Obter(result, t + "\nCorrupted", Liga).ValorEx.HasValue, "Proteger corrupção");
                }
            }
            // A amostra da aba usa o mesmo serviço de cotação da janela
            // principal, inclusive as pilhas e o cache de anúncios da liga.
            var aba = Aba.Ler(Lote.Exemplo(),Liga).Single();
            var entradas = Lote.Cotar(aba,Liga,false,true,50,mercado.Consultar,
                System.Threading.CancellationToken.None,null).GetAwaiter().GetResult();
            Check(entradas.Length == 21 && entradas[0].Preco.ValorEx == AoVivo[0].ValorEx &&
                entradas[3].Destino == "Revisar" && entradas[1].Destino == "Salvage" &&
                entradas[2].Preco.ValorEx > entradas[8].Preco.ValorEx, "Mercado em lote e pilhas com quantidades distintas");
            Console.WriteLine("Aba fictícia | {0} itens | {1} cotações confiáveis | {2} em revisão",
                entradas.Length,entradas.Count(e => Lote.Valor(e) > 0),entradas.Count(e => e.Destino == "Revisar"));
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
