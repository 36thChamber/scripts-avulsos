// Transporte de tabelas públicas. Nenhum método desta classe recebe nomes,
// atributos ou texto dos itens. Os servidores recebem apenas pedidos de dados.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Triagem
{
    internal static class Rede
    {
        internal const string Scout = "https://api.poe2scout.com/poe2/Leagues";
        const string Releases = "https://github.com/rheinze08/StashSage/releases/";
        static readonly Dictionary<string,DateTime> bloqueio = new Dictionary<string,DateTime>();
        static bool Permitido(Uri uri)
        {
            return uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo == "" &&
                (uri.AbsoluteUri.StartsWith(Scout + "/", StringComparison.Ordinal) || uri.AbsoluteUri == Scout ||
                 uri.AbsoluteUri.StartsWith(Releases, StringComparison.Ordinal) ||
                 uri.Host == "release-assets.githubusercontent.com" || uri.Host == "objects.githubusercontent.com");
        }

        internal static byte[] Ler(string url, int limite)
        {
            var uri = new Uri(url);
            bool grande = limite > 5000000;
            // O compilador do Framework pode selecionar o perfil TLS antigo.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            for (int i = 0; i < 5; i++)
            {
                if (!Permitido(uri)) throw new InvalidDataException("Destino inesperado.");
                lock (bloqueio)
                {
                    DateTime ate;
                    if (bloqueio.TryGetValue(uri.Host, out ate) && ate > DateTime.UtcNow)
                        throw new IOException("Aguarde o prazo de consulta.");
                }
                var req = (HttpWebRequest)WebRequest.Create(uri);
                req.UserAgent = "PrismaPoE2/" + typeof(Rede).Assembly.GetName().Version.ToString(2) +
                    " (contact: https://github.com/36thChamber/scripts-avulsos/issues)";
                req.AllowAutoRedirect = false;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.Timeout = req.ReadWriteTimeout = grande ? 45000 : 7500;
                try
                {
                    using (var response = (HttpWebResponse)req.GetResponse())
                    {
                        if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                        {
                            uri = new Uri(uri, response.Headers["Location"]);
                            continue;
                        }
                        if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > limite)
                            throw new InvalidDataException();
                        using (var stream = response.GetResponseStream())
                        using (var output = new MemoryStream())
                        {
                            var buffer = new byte[65536];
                            int n;
                            while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if (output.Length + n > limite) throw new InvalidDataException();
                                output.Write(buffer, 0, n);
                            }
                            return output.ToArray();
                        }
                    }
                }
                catch (WebException e)
                {
                    using (var response = e.Response as HttpWebResponse)
                    {
                        if (response != null && ((int)response.StatusCode == 429 || response.Headers["Retry-After"] != null))
                        {
                            int seconds;
                            DateTime until;
                            string retry = response.Headers["Retry-After"];
                            if (Int32.TryParse(retry, out seconds) && seconds > 0) until = DateTime.UtcNow.AddSeconds(seconds);
                            else if (!DateTime.TryParse(retry, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out until))
                                until = DateTime.UtcNow.AddMinutes(15);
                            lock (bloqueio) bloqueio[uri.Host] = until;
                        }
                    }
                    throw;
                }
            }
            throw new IOException("Redirecionamentos em excesso.");
        }

        internal static string Json(string url)
        {
            return Encoding.UTF8.GetString(Ler(url, 4 * 1024 * 1024));
        }
    }

    // Uma tabela para toda a liga, reusada por todas as cópias. Mesmo quando a
    // rede cai, os números antigos só podem aparecer com indicação de atraso.
    internal sealed class Tabelas
    {
        public class Liga {
            public string Value { get; set; }
            public bool IsCurrent { get; set; }
            public string BaseCurrencyApiId { get; set; }
        }
        sealed class Registro {
            internal DateTime Data, Proxima;
            internal Catalogo Dados;
        }
        readonly Dictionary<string,Registro> cache = new Dictionary<string,Registro>(StringComparer.OrdinalIgnoreCase);
        readonly Func<string,string> get;
        readonly Func<DateTime> agora;
        string[] ligas;
        DateTime atualizarLigas;

        internal Tabelas(Func<string,string> obter, Func<DateTime> relogio) { get = obter; agora = relogio; }

        string NomePublico(string liga, DateTime utc)
        {
            if (utc >= atualizarLigas)
            {
                atualizarLigas = utc.AddMinutes(5);
                var lista = new JavaScriptSerializer().Deserialize<Liga[]>(get(Rede.Scout));
                ligas = lista.Where(l => l != null && (l.IsCurrent || l.Value == "Standard" || l.Value == "Hardcore") &&
                    !String.IsNullOrWhiteSpace(l.Value) && l.BaseCurrencyApiId == "exalted").Select(l => l.Value).ToArray();
                atualizarLigas = utc.AddHours(2);
            }
            if (ligas == null) throw new IOException();
            return ligas.FirstOrDefault(x => String.Equals(x, liga, StringComparison.OrdinalIgnoreCase));
        }

        internal Cotacao Consultar(Resultado item, string texto, string liga)
        {
            lock (cache)
            {
                var utc = agora();
                Registro registro;
                if (!cache.TryGetValue(liga, out registro)) cache[liga] = registro = new Registro();
                if (utc >= registro.Proxima)
                {
                    registro.Proxima = utc.AddMinutes(3);
                    try
                    {
                        // Só trafegam nomes publicados pelo Scout. Texto livre
                        // ou nomes de ligas privadas não saem da máquina.
                        string oficial = NomePublico(liga, utc);
                        if (oficial == null)
                        {
                            registro.Dados = null;
                            return SemLiga();
                        }
                        registro.Dados = new Catalogo(get(Rede.Scout + "/" + Uri.EscapeDataString(oficial) + "/Items"));
                        registro.Data = utc;
                        registro.Proxima = utc.AddMinutes(15);
                    }
                    catch (Exception) { /* A triagem continua disponível offline. */ }
                }
                if (ligas != null && !ligas.Contains(liga, StringComparer.OrdinalIgnoreCase)) return SemLiga();
                var idade = utc - registro.Data;
                if (registro.Dados == null || idade.TotalHours > 6)
                    return new Cotacao("Sem cotação", "O PoE2Scout está indisponível. Confira o Trade da liga.");
                var resposta = registro.Dados.Consultar(item, texto);
                if (resposta == null) return null;
                bool antiga = idade.TotalMinutes >= 15;
                resposta.ValidaAte = registro.Data.AddMinutes(15);
                resposta.Agora = agora;
                if (antiga) resposta.Titulo = "Cache · " + resposta.Titulo;
                resposta.Fonte = "PoE2Scout · " + (antiga ? "última leitura " : "consulta ") +
                    registro.Data.ToLocalTime().ToString("dd/MM HH:mm");
                return resposta;
            }
        }

        static Cotacao SemLiga()
        {
            return new Cotacao("Liga sem cotação", "Confira em Ajustes o nome em inglês da liga disponível no PoE2Scout.");
        }
    }

    // Guarda somente o pacote numérico publicado pelo autor. Uma versão nova
    // precisa passar pelo hash, tamanho e esquema antes de substituir a anterior.
    internal sealed class Pacotes
    {
        const string Raiz = "https://github.com/rheinze08/StashSage/releases/";
        internal static readonly string Pasta = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "PrismaPoE2");
        static readonly string metadados = Path.Combine(Pasta, "modelo.json");
        static readonly Arquivo inicial = new Arquivo {
            version = "1.0.4", size = 55093044,
            sha256 = "ae7c022e6b329f19c2bca2d5cbaa46d8ebd0dc5102afc3918df9c32091a32fbe"
        };
        public sealed class Anuncio { public Arquivo mobile_pack { get; set; } }
        public sealed class Arquivo {
            public string version { get; set; }
            public int size { get; set; }
            public string sha256 { get; set; }
            internal string Nome { get { return "stashsage-mobile-pack-" + version + ".zip"; } }
            internal bool Valido()
            {
                return Regex.IsMatch(version ?? "", @"^\d{1,4}\.\d{1,4}\.\d{1,4}$") &&
                    Regex.IsMatch(sha256 ?? "", @"^[A-Fa-f0-9]{64}$") && size > 0 && size <= 128 * 1024 * 1024;
            }
        }

        static bool Confere(string path, Arquivo spec)
        {
            if (!File.Exists(path) || new FileInfo(path).Length != spec.size) return false;
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return String.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""),
                    spec.sha256, StringComparison.OrdinalIgnoreCase);
        }

        static void Guardar(string path, byte[] dados)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, dados);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        static Vizinhos Local(Arquivo spec, bool baixar)
        {
            if (spec == null || !spec.Valido()) return null;
            string path = Path.Combine(Pasta, spec.Nome);
            if (!Confere(path, spec))
            {
                if (!baixar) return null;
                byte[] dados = Rede.Ler(Raiz + "download/v" + spec.version + "/" + spec.Nome, spec.size);
                using (var sha = SHA256.Create())
                    if (dados.Length != spec.size || !String.Equals(BitConverter.ToString(sha.ComputeHash(dados)).Replace("-", ""),
                        spec.sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
                Guardar(path, dados);
            }
            return new Vizinhos(path);
        }

        readonly object sync = new object();
        Vizinhos modelo;
        DateTime proxima;
        internal Cotacao Estimar(Atributos a, string liga, Afixos vagas)
        {
            lock (sync)
            {
                if (DateTime.UtcNow >= proxima) Preparar();
                if (modelo == null) return null;
                return modelo.Estimar(a, liga, vagas);
            }
        }

        void Preparar()
        {
            proxima = DateTime.UtcNow.AddMinutes(30);
            var json = new JavaScriptSerializer();
            Directory.CreateDirectory(Pasta);
            if (modelo == null && File.Exists(metadados))
            {
                try { modelo = Local(json.Deserialize<Arquivo>(File.ReadAllText(metadados)), false); }
                catch (Exception) { /* Descartar referência inválida e tentar a edição conhecida. */ }
            }
            if (modelo == null) modelo = Local(inicial, false);
            if (modelo != null)
            {
                var verificado = File.GetLastWriteTimeUtc(File.Exists(metadados) ? metadados : Path.Combine(Pasta, inicial.Nome));
                if (DateTime.UtcNow < verificado.AddDays(1)) { proxima = verificado.AddDays(1); return; }
            }
            try
            {
                var anuncio = json.Deserialize<Anuncio>(Rede.Json(Raiz + "latest/download/update-manifest.json"));
                var novo = Local(anuncio.mobile_pack, true);
                if (novo == null || (modelo != null && novo.Treino < modelo.Treino)) return;
                Guardar(metadados, Encoding.UTF8.GetBytes(json.Serialize(anuncio.mobile_pack)));
                modelo = novo;
                proxima = DateTime.UtcNow.AddDays(1);
            }
            catch (Exception)
            {
                // Conservar a última edição válida. O limite de idade continua
                // obrigatório mesmo se a fonte das atualizações ficar offline.
                if (modelo == null) throw;
            }
        }
    }
}
