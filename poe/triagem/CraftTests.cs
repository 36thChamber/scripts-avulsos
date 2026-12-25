// Integra a contagem ao piso de Trade e testa as estimativas independentes
// com vizinhos fictícios. Nenhuma chamada ao jogo, à rede ou ao cache local.
using System;

namespace Triagem
{
    static class CraftTests
    {
        static void Check(bool ok, string caso)
        {
            if (!ok) throw new Exception("Craft: " + caso);
        }

        internal static void Run()
        {
            var baixo = new Cotacao("≈ 49 ex", "", 49) { EstimativaRaro = true };
            string texto = Prisma.Samples[6];
            string anterior = texto.Replace("Item: 83", "Item: 82") + "\nRequer: Nível 83";
            foreach (bool ouro in new[] { false, true })
            {
                var n82 = Motor.Avaliar(anterior, ouro);
                Check(n82.Nivel == 82 && n82.Afixos == null &&
                    Mercado.Exibir(n82, baixo, false, 50).Destino == (ouro ? "NPC" : "Salvage"),
                    "O nível do personagem não substitui o nível do item");
                var n83 = Motor.Avaliar(texto, ouro);
                Check(n83.Destino == "Craft" && n83.Afixos.Prefixos == 1 && n83.Afixos.Sufixos == 1 &&
                    !n83.Afixos.Estimado && n83.Encaixes == 1, "Vagas confirmadas do exemplo 83");
                Check(Mercado.Exibir(n83, baixo, false, 50).Destino == "Craft" &&
                    Mercado.Exibir(n83, baixo, false, 49).Destino == "Trade" && n83.Destino == "Craft",
                    "Cotação atual, limite inclusivo e preservação da base local");
                var fechada = Motor.Avaliar(texto +
                    "\n{ Modificador de Prefixo }\n+80 de mana máximo\n{ Modificador de Sufixo }\n+30 à Destreza", ouro);
                Check(!fechada.Afixos.Aberto && !fechada.Afixos.Incerto &&
                    Mercado.Exibir(fechada, baixo, false, 50).Destino == (ouro ? "NPC" : "Salvage"),
                    "Seis afixos completos");
                var duvida = Motor.Avaliar(texto + "\n{ Modificador desconhecido }\n+10 à Força", ouro);
                Check(Mercado.Exibir(duvida, baixo, false, 50).Destino == "Revisar", "Contagem inválida");
                var incerta = new Cotacao("≈ 49 ex", "", 49) { AltaDispersao = true };
                Check(Mercado.Exibir(n83, incerta, false, 50).Destino == "Revisar" &&
                    Mercado.Exibir(n83, null, true, 50).Destino == "Revisar", "Cotação incerta ou em andamento");
            }
            foreach (string especial in new[] { "Corrupted", "Fractured Item", "Unidentified", "Espelhado",
                "Não Modificável", "+25% to Cold Resistance (rune)" })
            {
                var travada = Motor.Avaliar(texto + "\n" + especial, false);
                Check(travada.Afixos == null && Mercado.Exibir(travada, baixo, false, 50).Destino == "Revisar",
                    "Bloqueio de " + especial);
            }
            var simples = Motor.Avaliar(Prisma.Samples[0].Replace("Item: 81", "Item: 84"), false);
            Check(simples.Afixos.Estimado && Mercado.Exibir(simples, baixo, false, 50).Destino == "Craft",
                "Cópia simples não vai ao NPC");
            var unico = Motor.Avaliar(Prisma.Samples[5].Replace("81", "84"), false);
            Check(unico.Afixos == null && Mercado.Exibir(unico, baixo, false, 50).Destino == "NPC", "Sem craft para único");
            string baseBranca = "Item Class: Boots\nRarity: Normal\nIron Greaves\n--------\nItem Level: 83";
            string magica = baseBranca.Replace("Normal", "Magic") + "\n--------\n+30% to Cold Resistance";
            foreach (var original in new[] { baseBranca, magica })
            {
                var item = Motor.Avaliar(original, false);
                var preco = new Mercado().Obter(item, original, "Liga de teste");
                Check(item.Afixos.Aberto && Mercado.Exibir(item, preco, false, 50).Destino == "Craft",
                    "Base normal ou mágica sem preço de raro");
                var antiga = Motor.Avaliar(original.Replace("83", "82"), false);
                Check(antiga.Afixos == null && antiga.Destino != "Craft" && !antiga.Resumo.Contains("craft"),
                    "Base nível 82 não sugere craft");
            }
            Cenarios();
        }

        static void Cenarios()
        {
            // Três grupos distintos de dez ofertas, com e sem o atributo alvo.
            // A cotação original deve sobreviver às duas simulações.
            var m = new Vizinhos.Matriz {
                features = new[] { "# to maximum life", "velocidade", "# to maximum mana", "#% to fire resistance" },
                mean = new double[4], scale = new double[] { 1, 1, 80, 30 },
                sqrt_weights = new double[] { 1, 1, 1, 1 }, rows = 30, min_price = 1, max_price = 500,
                pontos = new float[120], precos = new float[30]
            };
            for (int i = 0; i < m.rows; i++)
            {
                m.pontos[i*4] = m.pontos[i*4+1] = 1;
                if (i >= 10) m.pontos[i*4 + (i < 20 ? 2 : 3)] = 1;
                m.precos[i] = i < 10 ? 40 : i < 20 ? 60 : 110;
            }
            var a = new Atributos { Modelo = "boots_ev_only" };
            a.Valores["# to maximum life"] = a.Valores["velocidade"] = 1;
            var item = Motor.Avaliar(Prisma.Samples[6], false);
            var hoje = DateTime.UtcNow;
            var preco = Vizinhos.ComCenarios(m, a, hoje, item.Afixos);
            Check(preco.ValorEx == 40 && preco.Simulacoes.Contains("60 ex") && preco.Simulacoes.Contains("110 ex") &&
                a.Valores.Count == 2 && Mercado.Exibir(item, preco, false, 50).Destino == "Craft",
                "Não somar cenários ao preço e não alterar o alvo");
            Check(Vizinhos.ComCenarios(m, a, hoje, null).Simulacoes == null, "Sem simulação fora do nível");
            var semPrefixo = Motor.Avaliar(Prisma.Samples[6] + "\n{ Modificador de Prefixo }\n+20 de evasão", false);
            var semSufixo = Motor.Avaliar(Prisma.Samples[6] + "\n{ Modificador de Sufixo }\n+20 à Destreza", false);
            Check(!Vizinhos.ComCenarios(m, a, hoje, semPrefixo.Afixos).Simulacoes.Contains("Prefixo") &&
                !Vizinhos.ComCenarios(m, a, hoje, semSufixo.Afixos).Simulacoes.Contains("Sufixo"),
                "Não simular um lado cheio");
            var semModelo = new Atributos { Modelo = "quarterstaff", Valores = a.Valores };
            Check(Vizinhos.ComCenarios(m, semModelo, hoje, item.Afixos).Simulacoes == null,
                "Não aplicar uma hipótese de armadura a uma arma");
            // A distância permitiria um vizinho com valor incorreto. A faixa
            // de 20% deve descartá-lo, deixando só nove anúncios compatíveis.
            m.pontos[10*4+2] = .6f;
            var uma = Vizinhos.ComCenarios(m, a, hoje, item.Afixos);
            Check(!uma.Simulacoes.Contains("mana") && uma.Simulacoes.Contains("110 ex"), "Exigir dez ofertas por hipótese");
            m.precos[27] = m.precos[28] = m.precos[29] = 5;
            Check(Vizinhos.ComCenarios(m, a, hoje, item.Afixos).Simulacoes == null, "Não projetar alta dispersão");
        }
    }
}
