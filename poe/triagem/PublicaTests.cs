// Todos os anúncios são fictícios. Nenhum teste habilita o transporte HTTP.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;

namespace Triagem
{
    internal static class PublicaTests
    {
        const string Conta = "Viajante#1234", Liga = "Liga Teste", Segredo = "dado-privado";

        static void Exigir(bool condicao, string teste)
        {
            if (!condicao) throw new Exception("Consulta pública / " + teste);
        }

        static void Falha(Action tentar, string trecho)
        {
            try { tentar(); }
            catch (InvalidOperationException erro)
            {
                Exigir(erro.Message.Contains(trecho) && !erro.Message.Contains(Conta)
                    && !erro.Message.Contains(Segredo), "erro seguro para " + trecho);
                return;
            }
            throw new Exception("Faltou recusar " + trecho);
        }

        static Publica.Resposta Ok(object dados)
        {
            return new Publica.Resposta { Codigo = 200, Json = new JavaScriptSerializer().Serialize(dados) };
        }

        static Publica.Resposta Busca(int n)
        {
            return Ok(new { id = "chave_1", total = n, result = Enumerable.Range(0, n).Select(i => "x" + i).ToArray() });
        }

        static object Anuncio(int indice, string dono = Conta, string liga = Liga, bool preco = false)
        {
            string id = "x" + indice;
            return new {
                id,
                listing = new {
                    account = new { name = dono }, whisper = Segredo,
                    price = preco ? new { amount = 15, currency = "exalted" } : null,
                    stash = new { name = indice % 2 == 0 ? "Mapa" : "Cidade", x = indice % 12, y = indice / 12 }
                },
                item = new { id, league = liga, note = Segredo, w = 1, h = 1,
                    text = "Item Class: Stackable Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 2/20" }
            };
        }

        internal static void Run()
        {
            var token = CancellationToken.None;
            var proibido = new Publica.Canal(delegate { throw new Exception("Transporte chamado indevidamente."); }, 0);
            Falha(() => proibido.Ler(Conta, Liga, true, false, token), "GGG");
            foreach (var invalida in new[] { null, "Viajante", "Viajante#123", "#1234", "Um#0000#9999", "a\nb#1234" })
                Falha(() => proibido.Ler(invalida, Liga, true, true, token), "quatro dígitos");
            foreach (var invalida in new[] { null, "", "..", "Liga/teste", "Liga?fora", "Teste\r\n" })
                Falha(() => proibido.Ler(Conta, invalida, true, true, token), "liga");
            try
            {
                proibido.Ler(Conta, Liga, false, true, new CancellationToken(true));
                throw new Exception("Cancelamento ignorado");
            }
            catch (OperationCanceledException) { }

            // O primeiro pedido contém a conta apenas no POST. Uma segunda aba
            // divide o limite da busca e os lotes de dez não se sobrepõem.
            foreach (int total in new[] { 0, 23, 100, 113 })
            {
                int buscas = 0, lotes = 0;
                var vistos = new HashSet<int>();
                var canal = new Publica.Canal((caminho, corpo, ct) => {
                    Exigir(!caminho.Contains(Conta), "conta fora do URL");
                    if (corpo != null)
                    {
                        buscas++;
                        Exigir(caminho == "search/poe2/Liga%20Teste" && corpo.Contains(Conta) &&
                            corpo.Contains("\"unpriced\"") && corpo.Contains("\"indexed\":\"desc\""), "filtros da busca");
                        return Busca(total);
                    }
                    lotes++;
                    Exigir(caminho.StartsWith("fetch/") && caminho.EndsWith("?query=chave_1&realm=poe2"), "caminho de detalhes");
                    string[] ids = caminho.Split('?')[0].Substring(6).Split(',');
                    Exigir(ids.Length >= 1 && ids.Length <= 10, "tamanho do lote");
                    var linhas = new List<object>();
                    foreach (string id in ids)
                    {
                        int i = Int32.Parse(id.Substring(1));
                        Exigir(i < Math.Min(100, total) && vistos.Add(i), "apenas IDs pedidos, uma vez");
                        linhas.Add(Anuncio(i));
                    }
                    return Ok(new { result = linhas });
                }, 0);
                Publica resposta = canal.Ler(Conta, Liga, true, true, token);
                int n = Math.Min(100, total);
                Exigir(buscas == 1 && lotes == (n + 9) / 10 && resposta.Abas.Sum(a => a.Pecas.Count) == n,
                    "cobertura do lote");
                Exigir(resposta.Abas.Count == (n == 0 ? 0 : 2) && resposta.Aviso.Contains("parcial") == (total > 100),
                    "agrupamento por aba e aviso de truncamento");
            }

            foreach (bool semPreco in new[] { true, false })
            {
                var canal = new Publica.Canal((caminho, corpo, ct) => {
                    if (corpo != null)
                    {
                        Exigir(corpo.Contains("\"unpriced\"") == semPreco, "opção de preço");
                        return Busca(5);
                    }
                    return Ok(new { result = new[] {
                        Anuncio(0), Anuncio(0), Anuncio(1, preco: true), Anuncio(2, "Outro#9999"),
                        Anuncio(3, liga: "Outra"), Anuncio(4, null), Anuncio(8) } });
                }, 0);
                var resposta = canal.Ler(Conta, Liga, semPreco, true, token);
                var pecas = resposta.Abas.SelectMany(a => a.Pecas).ToList();
                Exigir(pecas.Count == (semPreco ? 1 : 2) && resposta.Aviso.Contains("parcial"), "conta, liga, preço, ID");
                Exigir(pecas.All(p => p.Texto != null && !p.Texto.Contains(Segredo) && !p.Texto.Contains(Conta)),
                    "notas e identificação não entram nas peças");
            }

            foreach (string chave in new[] { "../chave", "a&b", "" })
            {
                var canal = new Publica.Canal(delegate { return Ok(new { id = chave, total = 0, result = new object[0] }); }, 0);
                Falha(() => canal.Ler(Conta, Liga, true, true, token), "dados esperados");
            }
            var invalido = new Publica.Canal(delegate { return Ok(new { id = "q", total = 1, result = new[] { "a,b" } }); }, 0);
            Falha(() => invalido.Ler(Conta, Liga, true, true, token), "dados esperados");
            var grande = new Publica.Canal(delegate { return new Publica.Resposta { Codigo = 200, Json = new string('x', 2097153) }; }, 0);
            Falha(() => grande.Ler(Conta, Liga, true, true, token), "2 MiB");
            var malformado = new Publica.Canal(delegate { return new Publica.Resposta { Codigo = 200, Json = "{" + Segredo }; }, 0);
            Falha(() => malformado.Ler(Conta, Liga, true, true, token), "dados esperados");
            var desconectado = new Publica.Canal(delegate { throw new WebException(Segredo); }, 0);
            Falha(() => desconectado.Ler(Conta, Liga, true, true, token), "conexão");
            using (var cancelar = new CancellationTokenSource())
            {
                var interrompido = new Publica.Canal(delegate {
                    cancelar.Cancel();
                    throw new ObjectDisposedException(Segredo);
                }, 0);
                try
                {
                    interrompido.Ler(Conta, Liga, true, true, cancelar.Token);
                    throw new Exception("O cancelamento durante o pedido foi ignorado.");
                }
                catch (OperationCanceledException) { }
            }
            foreach (int codigo in new[] { 302, 401, 403, 503 })
            {
                var recusado = new Publica.Canal(delegate { return new Publica.Resposta { Codigo = codigo, Json = Segredo }; }, 0);
                Falha(() => recusado.Ler(Conta, Liga, true, true, token), "HTTP " + codigo);
            }
            var h = new WebHeaderCollection();
            h["X-Rate-Limit-Rules"] = "ip, account";
            h["X-Rate-Limit-Ip"] = "5:10:30,100:600:180";
            h["X-Rate-Limit-Ip-State"] = "4:10:0,99:600:0";
            h["X-Rate-Limit-Account"] = "20:30:50";
            h["X-Rate-Limit-Account-State"] = "3:30:0";
            Exigir(Publica.Espera(h, 200) == 0, "margem em todas as janelas");
            h["X-Rate-Limit-Ip-State"] = "5:10:0,99:600:0";
            Exigir(Publica.Espera(h, 200) == 10, "janela cheia");
            h["X-Rate-Limit-Account-State"] = "3:30:50";
            Exigir(Publica.Espera(h, 200) == 50, "maior prazo entre regras");
            h["Retry-After"] = "90";
            int chamadas = 0;
            var limitado = new Publica.Canal(delegate {
                chamadas++;
                return new Publica.Resposta { Codigo = 429, Cabecalhos = h, Json = Segredo };
            }, 0);
            Falha(() => limitado.Ler(Conta, Liga, true, true, token), "90 s");
            Falha(() => limitado.Ler(Conta, Liga, true, true, token), "Aguarde");
            Exigir(chamadas == 1, "não repetir ou contornar o bloqueio");
            var parcial = new Publica.Canal((caminho, corpo, ct) => {
                if (corpo != null) return Busca(11);
                if (caminho.StartsWith("fetch/x10?")) return new Publica.Resposta { Codigo = 429, Json = Segredo };
                return Ok(new { result = Enumerable.Range(0, 10).Select(i => Anuncio(i)).ToArray() });
            }, 0);
            var salvo = parcial.Ler(Conta, Liga, false, true, token);
            Exigir(salvo.Aviso.Contains("parcial") && salvo.Aviso.Contains("10 de 11") &&
                salvo.Aviso.Contains("429") && !salvo.Aviso.Contains(Segredo), "falha após um lote completo");
        }
    }
}
