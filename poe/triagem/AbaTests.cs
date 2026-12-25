// Exportações sintéticas com e sem localização. A suíte usa apenas strings
// em memória, sem conta real, arquivos do usuário ou acesso à API.
using System;
using System.Linq;
using System.Web.Script.Serialization;

namespace Triagem
{
    internal static class AbaTests
    {
        const string Liga = "Liga de teste";
        const string Moeda = "Item Class: Stackable Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 2/20";
        const string Privado = "NÃO EXIBIR";

        static void Exigir(bool ok, string caso)
        {
            if (!ok) throw new Exception("Aba: " + caso);
        }

        static string Json(object valor)
        {
            return new JavaScriptSerializer().Serialize(valor);
        }

        static void Recusar(string json, string caso)
        {
            try { Aba.Ler(json, Liga); }
            catch (FormatException erro)
            {
                Exigir(!String.IsNullOrWhiteSpace(erro.Message) && !erro.Message.Contains(Privado) &&
                    erro.InnerException == null, "Erro deve ocultar dados da exportação");
                return;
            }
            throw new Exception("Aba aceita indevidamente: " + caso);
        }

        static object Anuncio(string aba, string id, int x, string conta = null)
        {
            return new {
                listing = new {
                    stash = new { name = aba, x = x, y = 3 },
                    account = conta == null ? null : new { name = conta }
                },
                item = new { id = id, text = Moeda, note = Privado, league = Liga }
            };
        }

        internal static void Run()
        {
            var simples = new {
                name = "Moedas", league = " LIGA DE TESTE ", quad = false,
                items = new object[] {
                    new { x = 10, y = 9, w = 2, h = 3, text = Moeda + "\n--------\nNote: " + Privado },
                    new { x = 2, y = 0, note = Privado },
                    new { text = Moeda }, new { text = Moeda }
                }
            };
            var aba = Aba.Ler(Json(simples), Liga).Single();
            var primeira = aba.Pecas[0];
            Exigir(aba.Nome == "Moedas" && aba.Lado == 12 && aba.Pecas.Count == 4 &&
                aba.SemPosicao == 2 && primeira.Posicionada && primeira.X == 10 && primeira.Y == 9 &&
                primeira.Largura == 2 && primeira.Altura == 3 && primeira.Texto == Moeda, "Aba simples e cópia limpa");
            Exigir(aba.Pecas[1].Texto == null && aba.Pecas[1].Largura == 1 && aba.Pecas[1].Altura == 1,
                "Preservar para revisão o registro sem dados suficientes");
            Exigir(!aba.Pecas[2].Posicionada && !aba.Pecas[3].Posicionada,
                "Cópias sem localização e sem ID podem ser duas peças distintas");

            var quad = new { name = "Moedas", quad = true, items = new[] { new { text = Moeda } } };
            var abas = Aba.Ler(Json(new { tabs = new object[] { simples, quad } }), Liga);
            Exigir(abas.Count == 2 && abas[0].Nome != abas[1].Nome && abas[1].Lado == 24 &&
                abas[1].SemPosicao == 1, "Abas homônimas sem ID permanecem separadas");
            var stashes = new { stashes = new[] { new { stash = "Itens", stashType = "QuadStash", items = quad.items } } };
            Exigir(Aba.Ler(Json(stashes), Liga).Single().Lado == 24, "Metadados de aba quádrupla");
            Exigir(Aba.Ler(Json(new { stash = simples }), Liga).Single().Nome == "Moedas", "Envelope stash");
            Exigir(Aba.Ler(Json(new[] { simples }), Liga).Count == 1, "Array na raiz");
            var extensa = new { items = new[] { new { x = 11, y = 0, w = 2, text = Moeda } } };
            Exigir(Aba.Ler(Json(extensa), Liga).Single().Lado == 24, "Largura além da coluna 12");

            Trade();
            Conflitos();
            Limites();
        }

        static void Trade()
        {
            var a = Anuncio("A", "1", 0);
            var b = Anuncio("B", "2", 0);
            var arquivos = new object[] {
                new { result = new[] { a, b }, by_base = new[] { Anuncio("Ignorar", "4", 0) } },
                new { result = new object[0] },
                new { result = new[] { a, Anuncio("A", "3", 23) } }
            };
            var abas = Aba.Ler(Json(arquivos), Liga);
            Exigir(abas.Count == 2 && abas[0].Pecas.Count == 2 && abas[1].Pecas.Count == 1 &&
                abas[0].Lado == 24 && abas[0].Pecas[1].Y == 3, "Agrupar categorias anônimas sem repetir anúncios");
            var identificada = new { result = new[] { Anuncio("A", "1", 0, Privado), Anuncio("A", "2", 1, Privado) } };
            var aba = Aba.Ler(Json(identificada), Liga).Single();
            Exigir(aba.Nome == "A" && aba.Pecas.All(p => p.Texto == Moeda), "Não expor conta nem nota de anúncio");
            foreach (string conta in new[] { null, "Outra conta" })
            {
                Recusar(Json(new { result = new[] { Anuncio("A", "1", 0, Privado), Anuncio("B", "2", 1, conta) } }),
                    "Não juntar contas diferentes ou incertas");
            }
            Recusar(Json(new { result = new[] { Anuncio("", "3", 0) } }), "Trade sem nome ou ID de aba");
            Recusar(Json(new { league = Privado, result = new[] { a } }), "Liga divergente na raiz");
            Recusar(Json(new { result = new[] { a } }).Replace(Liga, Privado), "Liga divergente na peça");
        }

        static void Conflitos()
        {
            var p = new { x = 3, y = 4, w = 2, text = Moeda };
            var r = new { x = 6, y = 4, id = "dupla", text = Moeda };
            var repetidas = new { items = new object[] { p, p, new { id = "dupla", text = Moeda }, r } };
            var aba = Aba.Ler(Json(repetidas), Liga).Single();
            Exigir(aba.Pecas.Count == 2 && aba.SemPosicao == 0 && aba.Pecas[1].X == 6,
                "Deduplicar por posição ou ID e completar posição ausente");
            Recusar(Json(new { items = new object[] { p, new { x = 4, y = 4 } } }), "Sobreposição parcial");
            Recusar(Json(new { items = new object[] { p, new { x = 3, y = 4, w = 2, text = Moeda.Replace("2/20", "4/20") } } }),
                "Preços de pilhas diferentes na mesma casa");
            Recusar(Json(new { items = new[] { r, new { x = 6, y = 4, id = "outra", text = Moeda } } }),
                "IDs distintos na mesma posição");
            Recusar(Json(new { items = new[] { r, new { x = 7, y = 4, id = "dupla", text = Moeda } } }),
                "Mesmo ID em duas posições");
            Recusar(Json(new { result = new[] { Anuncio("A", "1", 0), Anuncio("B", "1", 0) } }),
                "Mesmo ID em abas diferentes");
        }

        static void Limites()
        {
            Recusar(null, "JSON nulo");
            Recusar("{\"note\":\"" + Privado, "JSON truncado");
            Recusar(new string('x', 8 * 1024 * 1024 + 1), "JSON excessivo");
            Recusar("{\"result\":[]}", "Busca vazia");
            foreach (var p in new object[] {
                new { x = 0 }, new { x = -1, y = 0 }, new { x = 24, y = 1 }, new { x = 1.5, y = 0 },
                new { x = 23, y = 0, w = 2 }, new { x = 0, y = 23, h = 2 }, new { w = 0 }, new { h = 25 }
            }) Recusar(Json(new { items = new[] { p } }), "Geometria inválida");
            var cheia = new { items = Enumerable.Range(0, 576).Select(i => new { x = i % 24, y = i / 24 }).ToArray() };
            Exigir(Aba.Ler(Json(cheia), Liga).Single().Pecas.Count == 576, "Aceitar a grade quádrupla cheia");
            Recusar(Json(new { items = Enumerable.Repeat(new { w = 1 }, 577).ToArray() }), "Excesso de peças");
            Recusar(Json(Enumerable.Repeat(new { items = new[] { new { w = 1 } } }, 129).ToArray()), "Excesso de abas");
        }
    }
}
