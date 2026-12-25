// Consulta manual dos anúncios públicos do PoE 2. Os caminhos do Trade são
// internos, não fazem parte da API oficial. Exige autorização prévia da GGG.
// Não acompanha a conta, não usa a sessão do navegador e não consulta abas privadas.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Mapa = System.Collections.Generic.Dictionary<string, object>;

namespace Triagem
{
    internal sealed class Publica
    {
        internal List<Aba> Abas = new List<Aba>();
        internal string Aviso;
        const int Maximo = 100, Lote = 10, MaxBytes = 2 * 1024 * 1024;
        const string Site = "https://www.pathofexile.com/api/trade2/";
        static readonly Canal TradePublico = new Canal(Enviar, 1000);

        internal static Task<Publica> Buscar(string conta, string liga, bool apenasSemPreco,
            bool autorizado, CancellationToken token, IProgress<string> progresso)
        {
            // Tanto a rede quanto a conversão ficam fora do dispatcher do painel.
            return Task.Run(() => TradePublico.Ler(conta, liga, apenasSemPreco, autorizado, token, progresso), token);
        }

        internal sealed class Resposta
        {
            internal int Codigo;
            internal WebHeaderCollection Cabecalhos = new WebHeaderCollection();
            internal string Json;
        }

        static Resposta Enviar(string caminho, string corpo, CancellationToken token)
        {
            // Só este método abre a rede. O chamador constrói caminhos relativos
            // com segmentos validados. A conta vai apenas no corpo do POST.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(Site + caminho);
            req.Method = corpo == null ? "GET" : "POST";
            req.AllowAutoRedirect = false;
            req.UseDefaultCredentials = false;
            req.Credentials = null;
            req.CookieContainer = null;
            req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
            req.Accept = "application/json";
            req.UserAgent = "PrismaPoE2/" + typeof(Publica).Assembly.GetName().Version.ToString(2)
                + " (contact: https://github.com/36thChamber/scripts-avulsos/issues)";
            req.Timeout = req.ReadWriteTimeout = 12000;
            using (token.Register(req.Abort))
            {
                if (corpo != null)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(corpo);
                    req.ContentType = "application/json; charset=utf-8";
                    req.ContentLength = bytes.Length;
                    using (Stream saida = req.GetRequestStream()) saida.Write(bytes, 0, bytes.Length);
                }
                HttpWebResponse http;
                try { http = (HttpWebResponse)req.GetResponse(); }
                catch (WebException erro)
                {
                    http = erro.Response as HttpWebResponse;
                    if (http == null) throw;
                }
                using (http)
                {
                    var resposta = new Resposta { Codigo = (int)http.StatusCode, Cabecalhos = http.Headers };
                    if (resposta.Codigo != 200) return resposta;
                    if (http.ContentLength > MaxBytes) throw new InvalidDataException();
                    using (Stream entrada = http.GetResponseStream())
                    using (var memoria = new MemoryStream())
                    {
                        var bloco = new byte[16384];
                        int lidos;
                        while ((lidos = entrada.Read(bloco, 0, bloco.Length)) != 0)
                        {
                            token.ThrowIfCancellationRequested();
                            if (memoria.Length + lidos > MaxBytes) throw new InvalidDataException();
                            memoria.Write(bloco, 0, lidos);
                        }
                        resposta.Json = Encoding.UTF8.GetString(memoria.GetBuffer(), 0, (int)memoria.Length);
                        return resposta;
                    }
                }
            }
        }

        static InvalidOperationException Grande()
        {
            return new InvalidOperationException("A resposta do Trade excedeu o limite de 2 MiB por pedido.");
        }

        static InvalidOperationException Formato()
        {
            return new InvalidOperationException("O Trade não retornou os dados esperados. Confira no site oficial.");
        }

        static object Campo(Mapa dados, string chave)
        {
            object valor;
            return dados != null && dados.TryGetValue(chave, out valor) ? valor : null;
        }

        static bool Id(string valor)
        {
            return valor != null && Regex.IsMatch(valor, @"\A[A-Za-z0-9_-]{1,128}\z");
        }

        // Limites simultâneos por IP, conta ou cliente. Uma janela esgotada
        // não indica a data da primeira requisição, então espere a janela toda.
        internal static int Espera(WebHeaderCollection h, int codigo)
        {
            int segundos = 0;
            string retry = h["Retry-After"];
            DateTimeOffset data;
            if (retry != null && !Int32.TryParse(retry, NumberStyles.None, CultureInfo.InvariantCulture, out segundos))
                segundos = DateTimeOffset.TryParseExact(retry, "r", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out data)
                    ? (int)Math.Min(Int32.MaxValue, Math.Max(0, Math.Ceiling((data - DateTimeOffset.UtcNow).TotalSeconds)))
                    : 60;
            foreach (string nome in (h["X-Rate-Limit-Rules"] ?? "").Split(','))
            {
                if (String.IsNullOrWhiteSpace(nome)) continue;
                string chave = "X-Rate-Limit-" + nome.Trim();
                string[] limites = (h[chave] ?? "").Split(',');
                string[] estados = (h[chave + "-State"] ?? "").Split(',');
                if (limites.Length != estados.Length) return Math.Max(segundos, 60);
                for (int i = 0; i < limites.Length; i++)
                {
                    string[] l = limites[i].Split(':'), e = estados[i].Split(':');
                    int max, periodo, usados, bloqueio;
                    if (l.Length != 3 || e.Length != 3 || l[1].Trim() != e[1].Trim() ||
                        !Int32.TryParse(l[0], out max) || !Int32.TryParse(l[1], out periodo) ||
                        !Int32.TryParse(e[0], out usados) || !Int32.TryParse(e[2], out bloqueio) ||
                        max <= 0 || periodo <= 0 || usados < 0 || bloqueio < 0)
                        return Math.Max(segundos, 60);
                    segundos = Math.Max(segundos, bloqueio);
                    if (usados >= max) segundos = Math.Max(segundos, periodo);
                }
            }
            return codigo == 429 && segundos == 0 ? 60 : segundos;
        }

        // O canal compartilhado mantém só o prazo de espera. Os testes recebem
        // um canal independente com respostas sintéticas e sem acesso à rede.
        internal sealed class Canal
        {
            readonly Func<string, string, CancellationToken, Resposta> enviar;
            readonly int intervalo;
            DateTime liberado;
            int ocupado;

            internal Canal(Func<string, string, CancellationToken, Resposta> transporte, int intervaloMs)
            {
                enviar = transporte;
                intervalo = intervaloMs;
            }

            internal Publica Ler(string conta, string liga, bool semPreco, bool autorizado,
                CancellationToken token, IProgress<string> progresso = null)
            {
                token.ThrowIfCancellationRequested();
                if (!autorizado)
                    throw new InvalidOperationException("A consulta ao Trade exige autorização prévia da GGG.");
                conta = (conta ?? "").Trim(' ');
                liga = (liga ?? "").Trim(' ');
                if (!Regex.IsMatch(conta, @"\A[\p{L}\p{Nd}_][\p{L}\p{M}\p{Nd} _'’.-]{0,47}#[0-9]{4}\z"))
                    throw new InvalidOperationException("Informe a conta com os quatro dígitos após #, como Exemplo#1234.");
                if (!Regex.IsMatch(liga, @"\A[\p{L}0-9][\p{L}0-9 '_(),’-]{0,79}\z"))
                    throw new InvalidOperationException("Informe um nome de liga válido.");
                if (Interlocked.Exchange(ref ocupado, 1) != 0)
                    throw new InvalidOperationException("Já há uma consulta pública em andamento.");
                try
                {
                    using (var prazo = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        prazo.CancelAfter(75000);
                        try { return Executar(conta, liga, semPreco, prazo.Token, progresso); }
                        catch (OperationCanceledException)
                        {
                            token.ThrowIfCancellationRequested();
                            throw new InvalidOperationException("A consulta excedeu o tempo máximo. Tente mais tarde.");
                        }
                    }
                }
                finally { Interlocked.Exchange(ref ocupado, 0); }
            }

            Mapa Pedido(string caminho, string corpo, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                var pausa = liberado - DateTime.UtcNow;
                if (pausa.TotalSeconds > 0)
                {
                    // Jamais repetir uma consulta recusada. Apenas os próximos
                    // lotes de um pedido já aceito podem aguardar pausas curtas.
                    if (corpo != null || pausa.TotalSeconds > 15)
                        throw new InvalidOperationException("Limite do Trade. Aguarde " + Math.Ceiling(pausa.TotalSeconds) + " s.");
                    if (token.WaitHandle.WaitOne((int)Math.Ceiling(pausa.TotalMilliseconds))) token.ThrowIfCancellationRequested();
                }
                Resposta r;
                try { r = enviar(caminho, corpo, token); }
                catch (InvalidDataException)
                {
                    token.ThrowIfCancellationRequested();
                    throw Grande();
                }
                catch (Exception)
                {
                    // Abort pode gerar erros de rede, de fluxo ou de descarte.
                    // Nunca encaminhar suas mensagens para o aviso do painel.
                    token.ThrowIfCancellationRequested();
                    throw new InvalidOperationException("Falha de conexão com o Trade. Confira a rede e tente mais tarde.");
                }
                int espera = Espera(r.Cabecalhos, r.Codigo);
                liberado = DateTime.UtcNow.AddSeconds(espera).AddMilliseconds(espera == 0 ? intervalo : 0);
                token.ThrowIfCancellationRequested();
                if (r.Codigo == 429)
                    throw new InvalidOperationException("HTTP 429. Limite do Trade. Aguarde " + espera + " s.");
                if (r.Codigo == 401 || r.Codigo == 403)
                    throw new InvalidOperationException("HTTP " + r.Codigo + ". Acesso recusado. Use o site oficial.");
                if (r.Codigo != 200)
                    throw new InvalidOperationException("HTTP " + r.Codigo + ". Confira a liga e a disponibilidade do Trade.");
                if (r.Json == null) throw Formato();
                if (Encoding.UTF8.GetByteCount(r.Json) > MaxBytes) throw Grande();
                Mapa raiz;
                try { raiz = new JavaScriptSerializer { RecursionLimit = 48 }.DeserializeObject(r.Json) as Mapa; }
                catch (Exception) { throw Formato(); } // O erro do leitor pode conter partes do anúncio.
                if (!(Campo(raiz, "result") is object[])) throw Formato();
                return raiz;
            }

            Publica Executar(string conta, string liga, bool semPreco, CancellationToken token, IProgress<string> progresso)
            {
                var json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024, RecursionLimit = 56 };
                var filtros = new { account = new { input = conta }, sale_type = new { option = semPreco ? "unpriced" : "any" } };
                var consulta = new { status = new { option = "any" }, stats = new object[0],
                    filters = new { trade_filters = new { filters = filtros } } };
                if (progresso != null) progresso.Report("Buscando anúncios públicos…");
                Mapa busca = Pedido("search/poe2/" + Uri.EscapeDataString(liga),
                    json.Serialize(new { query = consulta, sort = new { indexed = "desc" } }), token);
                string chave = Campo(busca, "id") as string;
                if (!Id(chave) || !(Campo(busca, "total") is int) || (int)busca["total"] < 0) throw Formato();
                int total = (int)busca["total"];
                var encontrados = (object[])busca["result"];
                string[] ids = encontrados.Take(Maximo).Select(id => id as string).Distinct().ToArray();
                if (ids.Any(id => !Id(id)) || total < ids.Length) throw Formato();

                var validos = new List<object>();
                string falha = null;
                for (int i = 0; i < ids.Length; i += Lote)
                {
                    var lote = new HashSet<string>(ids.Skip(i).Take(Lote));
                    if (progresso != null) progresso.Report("Lendo anúncios " + (i + 1) + "–" + (i + lote.Count) + " de " + ids.Length + "…");
                    Mapa dados;
                    try { dados = Pedido("fetch/" + String.Join(",", lote) + "?query=" + chave + "&realm=poe2", null, token); }
                    catch (InvalidOperationException erro)
                    {
                        if (validos.Count == 0) throw;
                        falha = erro.Message;
                        break;
                    }
                    foreach (object obj in (object[])dados["result"])
                    {
                        var registro = obj as Mapa;
                        string id = Campo(registro, "id") as string;
                        if (id == null || !lote.Contains(id)) continue;
                        var item = Campo(registro, "item") as Mapa;
                        var anuncio = Campo(registro, "listing") as Mapa;
                        var aba = Campo(anuncio, "stash") as Mapa;
                        string vendedor = Campo(Campo(anuncio, "account") as Mapa, "name") as string;
                        if (item == null || aba == null || !String.Equals(vendedor, conta, StringComparison.OrdinalIgnoreCase) ||
                            (item.ContainsKey("league") && !String.Equals(item["league"] as string, liga, StringComparison.OrdinalIgnoreCase)) ||
                            (semPreco && Campo(anuncio, "price") != null)) continue;
                        // O conversor precisa dos estados e modificadores da peça.
                        // Descartamos a nota, o vendedor, mensagens e dados de viagem.
                        item.Remove("note");
                        validos.Add(new { id, item, listing = new { stash = aba } });
                        lote.Remove(id);
                    }
                }
                token.ThrowIfCancellationRequested();
                var resultado = new Publica();
                if (validos.Count > 0)
                {
                    try { resultado.Abas = Aba.Ler(json.Serialize(new { result = validos }), liga); }
                    catch (FormatException) { throw Formato(); }
                    catch (InvalidOperationException) { throw Formato(); }
                }
                token.ThrowIfCancellationRequested();
                int lidos = resultado.Abas.Sum(a => a.Pecas.Count);
                bool parcial = lidos != total || encontrados.Length > Maximo || falha != null;
                resultado.Aviso = (parcial ? "Leitura parcial. " : "") + lidos + " de " + total +
                    " anúncios públicos" + (semPreco ? " sem preço" : "") + " em todas as abas. " +
                    (total > Maximo ? "Limite de 100 anúncios mais recentes por consulta. " : "") +
                    (falha ?? "Itens privados ou ainda não indexados ficam de fora.");
                return resultado;
            }
        }
    }
}
