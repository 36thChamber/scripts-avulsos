// Estimativa própria por k vizinhos próximos, usando apenas as matrizes numéricas
// do pacote público StashSage. Não se executa código, pickle ou binário do ZIP.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Triagem
{
    internal sealed class Vizinhos
    {
        const int K = 10;
        readonly string arquivo;
        readonly string pasta;
        internal readonly string Liga;
        internal readonly DateTime Treino;
        string segmento;
        Matriz atual;

        // Contrato mínimo da versão 1. Campos de outros algoritmos são ignorados.
        public sealed class Pacote {
            public int schema_version { get; set; }
            public int feature_pipeline_version { get; set; }
            public Edicao league { get; set; }
        }
        public sealed class Edicao {
            public string league { get; set; }
            public string id { get; set; }
            public string trained_at { get; set; }
        }
        public sealed class Modelo { public Matriz knn { get; set; } }
        public sealed class Treinamento { public Taxas conversions { get; set; } }
        public sealed class Taxas {
            public string league { get; set; }
            public double exalted { get; set; }
        }
        public sealed class Matriz {
            public int rows { get; set; }
            public double min_price { get; set; }
            public double max_price { get; set; }
            public string[] features { get; set; }
            public double[] mean { get; set; }
            public double[] scale { get; set; }
            public double[] sqrt_weights { get; set; }
            public Treinamento training_conversion_snapshot { get; set; }
            internal float[] pontos, precos;
        }

        static T Json<T>(ZipArchiveEntry file)
        {
            if (file == null || file.Length > 1024 * 1024) throw new InvalidDataException();
            using (var r = new StreamReader(file.Open(), Encoding.UTF8))
                return new JavaScriptSerializer().Deserialize<T>(r.ReadToEnd());
        }

        internal Vizinhos(string path)
        {
            arquivo = path;
            using (var zip = ZipFile.OpenRead(path))
            {
                var manifest = zip.Entries.Single(e => Regex.IsMatch(e.FullName, @"^assets/models/[a-z0-9-]+/manifest\.json$"));
                var info = Json<Pacote>(manifest);
                if (info == null || info.schema_version != 1 || info.feature_pipeline_version != 1 ||
                    info.league == null || String.IsNullOrWhiteSpace(info.league.league)) throw new InvalidDataException();
                pasta = "assets/models/" + info.league.id + "/";
                Liga = info.league.league;
                Treino = DateTimeOffset.Parse(info.league.trained_at, CultureInfo.InvariantCulture).UtcDateTime;
                if (manifest.FullName != pasta + "manifest.json" || Treino > DateTime.UtcNow.AddHours(1))
                    throw new InvalidDataException();
            }
        }

        static float[] Ler(ZipArchiveEntry file, int count)
        {
            if (file == null || !BitConverter.IsLittleEndian || file.Length != count * 4L || count > 17000000)
                throw new InvalidDataException();
            var result = new float[count];
            var buffer = new byte[65536];
            using (var data = file.Open())
            {
                int pos = 0, n;
                while ((n = data.Read(buffer, 0, buffer.Length)) != 0)
                {
                    Buffer.BlockCopy(buffer, 0, result, pos, n);
                    pos += n;
                }
                if (pos != count * 4) throw new InvalidDataException();
            }
            return result;
        }

        // Um segmento em memória de cada vez. Não extrair os caminhos do ZIP.
        Matriz Abrir(string seg)
        {
            if (seg == null || !Regex.IsMatch(seg, @"^[a-z0-9_-]{1,65}$")) return null;
            if (segmento == seg) return atual;
            string prefix = pasta + seg + "/";
            using (var zip = ZipFile.OpenRead(arquivo))
            {
                var file = zip.GetEntry(prefix + "model.json");
                if (file == null) return null;
                var m = Json<Modelo>(file).knn;
                if (m == null || m.features == null || m.rows < K || m.rows > 200000 ||
                    m.training_conversion_snapshot == null || m.training_conversion_snapshot.conversions == null ||
                    m.training_conversion_snapshot.conversions.exalted != 1 ||
                    m.training_conversion_snapshot.conversions.league != Liga) throw new InvalidDataException();
                int d = m.features.Length;
                if (d < 3 || d > 512 || m.mean == null || m.scale == null || m.sqrt_weights == null ||
                    d != m.mean.Length || d != m.scale.Length || d != m.sqrt_weights.Length ||
                    m.scale.Any(x => !(x > 0)) || m.sqrt_weights.Any(x => !(x >= 0))) throw new InvalidDataException();
                m.pontos = Ler(zip.GetEntry(prefix + "knn.f32"), d * m.rows);
                m.precos = Ler(zip.GetEntry(prefix + "prices.f32"), m.rows);
                segmento = seg;
                atual = m;
                return m;
            }
        }

        internal Cotacao Estimar(Atributos a, string liga, Afixos vagas)
        {
            if (a == null || !String.Equals(liga, Liga, StringComparison.OrdinalIgnoreCase) ||
                DateTime.UtcNow - Treino > TimeSpan.FromDays(14)) return null;
            var m = Abrir(a.Modelo);
            return m == null ? null : ComCenarios(m, a, Treino, vagas);
        }

        // O pacote não informa os afixos livres dos anúncios. Manter intacta
        // a mediana atual e comparar hipóteses independentes de uma só vaga.
        // Os alvos são exemplos de atributos, não previsão de resultado do craft.
        internal static Cotacao ComCenarios(Matriz m, Atributos a, DateTime treino, Afixos vagas)
        {
            var atual = Comparar(m, a, treino);
            if (atual == null || !atual.Confiavel || vagas == null || vagas.Incerto || !vagas.Aberto ||
                !Regex.IsMatch(a.Modelo ?? "", @"^(boots_|gloves_|helmet_|body_armour_|ring$|amulet$|belt$)"))
                return atual;
            var linhas = new List<string>();
            if (vagas.Prefixos > 0)
            {
                if (!a.Valores.ContainsKey("# to maximum life"))
                    Cenario(linhas, m, a, treino, "# to maximum life", 100, "Prefixo de +100 de vida");
                else if (a.Modelo.StartsWith("boots_") || a.Modelo.StartsWith("gloves_"))
                    Cenario(linhas, m, a, treino, "# to maximum mana", 80, "Prefixo de +80 de mana");
            }
            if (vagas.Sufixos > 0)
            {
                // Ordem fixa, sem escolher retrospectivamente a mediana mais alta.
                if (!a.Valores.ContainsKey("#% to fire resistance"))
                    Cenario(linhas, m, a, treino, "#% to fire resistance", 30, "Sufixo de +30% de resistência a fogo");
                else if (!a.Valores.ContainsKey("#% to cold resistance"))
                    Cenario(linhas, m, a, treino, "#% to cold resistance", 30, "Sufixo de +30% de resistência a frio");
                else if (!a.Valores.ContainsKey("#% to lightning resistance"))
                    Cenario(linhas, m, a, treino, "#% to lightning resistance", 30, "Sufixo de +30% de resistência a raio");
            }
            if (linhas.Count > 0) atual.Simulacoes = String.Join("\n", linhas);
            return atual;
        }

        static void Cenario(List<string> linhas, Matriz m, Atributos a, DateTime treino,
            string chave, double valor, string descricao)
        {
            if (a.Valores.ContainsKey(chave)) return;
            var hipotese = new Atributos { Modelo = a.Modelo,
                Valores = new Dictionary<string, double>(a.Valores, StringComparer.Ordinal) };
            hipotese.Valores.Add(chave, valor);
            var estimativa = Comparar(m, hipotese, treino, chave);
            if (estimativa != null && estimativa.Confiavel)
                linhas.Add(descricao + "  →  " + estimativa.Titulo + "   (" + estimativa.Faixa + ")");
        }

        internal static Cotacao Comparar(Matriz m, Atributos a, DateTime treino, string exigir = null)
        {
            int d = m.features.Length;
            var alvo = new double[d];
            int presentes = 0, perdidas = a.Ignorados;
            foreach (string key in a.Valores.Keys)
                if (a.Valores[key] != 0 && !m.features.Contains(key)) perdidas++;
            if (perdidas > 1) return null;
            for (int i = 0; i < d; i++)
            {
                string key = m.features[i];
                double v;
                a.Valores.TryGetValue(key, out v);
                if (v != 0 && key != "extra_sockets" && key != "skill_value" && !key.StartsWith("dps_") &&
                    !key.EndsWith("_norm")) presentes++;
                // As linhas no pacote já têm a média removida, escala e peso.
                // Um atributo ausente é zero ANTES dessa transformação.
                alvo[i] = (v - m.mean[i]) / m.scale[i] * m.sqrt_weights[i];
                if (Double.IsNaN(alvo[i]) || Double.IsInfinity(alvo[i])) return null;
            }
            if (presentes < 2 || presentes <= perdidas * 2) return null;
            // Exigir que os dez vizinhos do cenário tenham de fato o atributo
            // simulado, dentro de 20% do alvo, na escala ponderada do modelo.
            int coluna = exigir == null ? -1 : Array.IndexOf(m.features, exigir);
            if (exigir != null && (coluna < 0 || m.sqrt_weights[coluna] <= 0)) return null;
            double margem = coluna < 0 ? 0 : .2 * a.Valores[exigir] * m.sqrt_weights[coluna] / m.scale[coluna];

            // Manter as dez menores distâncias em ordem, com desempate pela
            // posição original. Não ordenar nem copiar a matriz a cada item.
            var dist = Enumerable.Repeat(Double.PositiveInfinity, K).ToArray();
            var prices = new double[K];
            for (int row = 0; row < m.rows; row++)
            {
                double price = m.precos[row];
                if (!(price > 0) || Double.IsInfinity(price) || price < m.min_price || price > m.max_price) continue;
                double sum = 0;
                int start = row * d;
                if (coluna >= 0 && Math.Abs(m.pontos[start+coluna] - alvo[coluna]) > margem + 1e-6) continue;
                for (int i = 0; i < d; i++)
                {
                    double delta = m.pontos[start + i] - alvo[i];
                    sum += delta * delta;
                    if (sum >= dist[K-1]) break;
                }
                if (!(sum < dist[K-1])) continue;
                int j = K - 1;
                while (j > 0 && sum < dist[j-1])
                {
                    dist[j] = dist[j-1];
                    prices[j] = prices[j-1];
                    j--;
                }
                dist[j] = sum;
                prices[j] = price;
            }
            // Recusar um grupo distante no espaço ponderado. A faixa representa
            // os quartis das ofertas, e não uma garantia de lucro ou de venda.
            if (dist[K-1] > 0.64) return null;
            Array.Sort(prices);
            double mediana = (prices[4] + prices[5]) / 2;
            string aviso = prices[7] > prices[2] * 5 ? " · alta dispersão" : "";
            if (perdidas > 0) aviso += " · 1 atributo ignorado";
            return new Cotacao("≈ " + Numero(mediana) + " ex", "Mediana de 10 anúncios semelhantes. Faixa central de " + Numero(prices[2]) +
                " a " + Numero(prices[7]) + " ex" + aviso + ".", mediana) {
                Fonte = "StashSage · modelo de " + treino.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                Faixa = Numero(prices[2]) + "–" + Numero(prices[7]) + " ex",
                EstimativaRaro = true, AltaDispersao = prices[7] > prices[2] * 5,
                AtributoIgnorado = perdidas > 0, ValidaAte = treino.AddDays(14)
            };
        }

        static string Numero(double n)
        {
            return n.ToString(n < 1 ? "0.###" : "#,0.#", CultureInfo.GetCultureInfo("pt-BR"));
        }
    }
}
