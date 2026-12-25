// Importação em memória. A identidade da conta e os IDs só existem durante
// a validação. O painel recebe as peças, os nomes das abas e a grade.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using Objeto = System.Collections.Generic.Dictionary<string, object>;

namespace Triagem
{
    internal sealed class PecaAba
    {
        internal int X, Y, Largura, Altura;
        internal string Texto;
        internal bool Posicionada;
        internal Entrada Entrada;
    }

    internal sealed class Aba
    {
        internal string Nome;
        internal int Lado = 12;
        internal List<PecaAba> Pecas = new List<PecaAba>();
        internal int SemPosicao;

        const int MaxJson = 8 * 1024 * 1024, MaxAbas = 128, MaxPecas = 576, MaxRegistros = 4096;

        internal static List<Aba> Ler(string json, string liga)
        {
            if (json == null || json.Length > MaxJson || String.IsNullOrWhiteSpace(json))
                throw new FormatException("Forneça um JSON de abas de até 8.388.608 caracteres.");
            object raiz;
            try
            {
                var leitor = new JavaScriptSerializer { MaxJsonLength = MaxJson, RecursionLimit = 32 };
                raiz = leitor.DeserializeObject(json);
            }
            catch (Exception)
            {
                // A exceção do desserializador pode reproduzir trechos do arquivo.
                throw new FormatException("JSON inválido ou com estrutura muito profunda.");
            }
            var leitura = new Leitura { Liga = (liga ?? "").Trim() };
            leitura.LerGrupo(raiz, "");
            return leitura.Concluir();
        }

        static FormatException Formato()
        {
            return new FormatException("Formato de aba inválido. Use uma aba com items ou um resultado de Trade com listing.stash e item.");
        }

        static object Campo(Objeto obj, string chave)
        {
            object valor;
            return obj != null && obj.TryGetValue(chave, out valor) ? valor : null;
        }

        static string Rotulo(Objeto obj, string chave)
        {
            object valor = Campo(obj, chave);
            if (valor == null) return "";
            string texto = valor as string;
            if (texto == null || texto.Length > 256 || texto.Any(Char.IsControl)) throw Formato();
            return texto.Trim();
        }

        static string NomeAba(Objeto aba)
        {
            string nome = Rotulo(aba, "name");
            if (nome == "") nome = Rotulo(aba, "n");
            if (nome == "" && Campo(aba, "stash") is string) nome = Rotulo(aba, "stash");
            return nome;
        }

        static string Id(Objeto obj)
        {
            object valor = Campo(obj, "id");
            if (valor is int || valor is long) return valor.ToString();
            return Rotulo(obj, "id");
        }

        static bool Quad(Objeto aba)
        {
            return Object.Equals(Campo(aba, "quad"), true) ||
                String.Equals(Rotulo(aba, "type"), "QuadStash", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(Rotulo(aba, "stashType"), "QuadStash", StringComparison.OrdinalIgnoreCase);
        }

        static int Numero(Objeto obj, string chave, int padrao, int minimo, int maximo)
        {
            var valor = Campo(obj, chave);
            if (valor == null) return padrao;
            if (!(valor is int) || (int)valor < minimo || (int)valor > maximo) throw Grade();
            return (int)valor;
        }

        static FormatException Grade()
        {
            return new FormatException("Posição ou tamanho incompatível com uma grade de até 24 × 24.");
        }

        static FormatException Conflito()
        {
            return new FormatException("Há peças conflitantes ou sobrepostas. Importe uma única versão de cada aba.");
        }

        static FormatException Contas()
        {
            return new FormatException("Importe apenas dados de uma conta por vez, sem misturar resultados anônimos e identificados.");
        }

        // A leitura inteira é uma unidade de validação. Os arquivos de uma
        // mesma busca podem dividir uma aba em várias categorias de itens.
        sealed class Leitura
        {
            internal string Liga;
            string conta;
            int registros;
            readonly List<Aba> abas = new List<Aba>();
            readonly Dictionary<string, Aba> grupos = new Dictionary<string, Aba>();
            readonly Dictionary<string, Aba> origem = new Dictionary<string, Aba>();
            readonly Dictionary<PecaAba, string> ids = new Dictionary<PecaAba, string>();

            void VerificarLiga(Objeto obj)
            {
                string liga = Rotulo(obj, "league");
                if (liga == "") return;
                if (Liga == "") Liga = liga;
                if (!String.Equals(liga, Liga, StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("A liga dos itens não corresponde à liga selecionada. Confira os ajustes do Prisma.");
            }

            static string Conta(Objeto obj, string pai)
            {
                string nome = Rotulo(obj, "accountName");
                var account = Campo(obj, "account");
                string outro = account is Objeto ? Rotulo((Objeto)account, "name") : Rotulo(obj, "account");
                if (nome == "") nome = outro;
                if ((outro != "" && outro != nome) || (pai != "" && nome != "" && pai != nome)) throw Contas();
                return nome == "" ? pai : nome;
            }

            void VerificarConta(string nome)
            {
                // Uma exportação local inteira pode omitir a conta. Nunca
                // completar registros anônimos com a conta de outro arquivo.
                if (conta == null) conta = nome;
                if (conta != nome) throw Contas();
            }

            internal void LerGrupo(object valor, string pai)
            {
                var lista = valor as object[];
                if (lista != null)
                {
                    foreach (var grupo in lista) LerGrupo(grupo, pai);
                    return;
                }
                var obj = valor as Objeto;
                if (obj == null) throw Formato();
                VerificarLiga(obj);
                string dono = Conta(obj, pai);
                var itens = Campo(obj, "items") as object[];
                if (itens != null)
                {
                    // Na API de baú, tabs pode ser apenas o índice das outras
                    // abas. Usar a coleção de itens da aba realmente exportada.
                    var meta = Campo(obj, "stash") as Objeto ?? obj;
                    VerificarLiga(meta);
                    dono = Conta(meta, dono);
                    var aba = Obter(meta, false);
                    foreach (var item in itens) Adicionar(aba, item as Objeto, null, "", dono);
                    return;
                }
                var resultados = Campo(obj, "result") as object[];
                if (resultados != null)
                {
                    // by_base, quando existe, duplica a coleção result.
                    foreach (var registro in resultados) LerTrade(registro as Objeto, dono);
                    return;
                }
                var filhos = Campo(obj, "tabs") ?? Campo(obj, "stashes") ?? Campo(obj, "stash");
                if (filhos == null) throw Formato();
                LerGrupo(filhos, dono);
            }

            void LerTrade(Objeto registro, string pai)
            {
                var anuncio = Campo(registro, "listing") as Objeto;
                var aba = Campo(anuncio, "stash") as Objeto;
                var item = Campo(registro, "item") as Objeto;
                if (aba == null || item == null) throw Formato();
                VerificarLiga(registro);
                VerificarLiga(anuncio);
                VerificarLiga(aba);
                var dono = Conta(aba, Conta(anuncio, Conta(registro, pai)));
                Adicionar(Obter(aba, true), item, aba, Id(registro), dono);
            }

            Aba Obter(Objeto meta, bool trade)
            {
                string nome = NomeAba(meta), id = Id(meta);
                if (trade && id == "" && nome == "") throw Formato();
                // Abas explícitas sem ID continuam distintas mesmo com nomes
                // iguais. No Trade, o nome pode ser a única chave disponível.
                string chave = id != "" ? "id/" + id : trade ? "trade/" + nome : null;
                Aba aba;
                if (chave != null && grupos.TryGetValue(chave, out aba))
                {
                    if (nome != "" && aba.Nome != "" && nome != aba.Nome) throw Conflito();
                    if (aba.Nome == "") aba.Nome = nome;
                }
                else
                {
                    if (abas.Count >= MaxAbas) throw new FormatException("Importe até 128 abas por vez.");
                    aba = new Aba { Nome = nome };
                    abas.Add(aba);
                    if (chave != null) grupos.Add(chave, aba);
                }
                if (Quad(meta)) aba.Lado = 24;
                return aba;
            }

            void Adicionar(Aba aba, Objeto item, Objeto posicao, string anuncio, string dono)
            {
                if (++registros > MaxRegistros) throw new FormatException("Importe até 4.096 registros por vez.");
                if (item == null) throw Formato();
                VerificarLiga(item);
                VerificarConta(Conta(item, dono));
                string id = Id(item);
                if (id == "") id = anuncio;
                Aba anterior;
                if (id != "" && origem.TryGetValue(id, out anterior) && anterior != aba) throw Conflito();

                int x = Numero(item, "x", -1, 0, 23), y = Numero(item, "y", -1, 0, 23);
                int px = Numero(posicao, "x", x, 0, 23), py = Numero(posicao, "y", y, 0, 23);
                int w = Numero(item, "w", 1, 1, 24), h = Numero(item, "h", 1, 1, 24);
                if ((px < 0) != (py < 0) || (x >= 0 && x != px) || (y >= 0 && y != py) ||
                    px + w > 24 || py + h > 24) throw Grade();
                if (Math.Max(0, px) + w > 12 || Math.Max(0, py) + h > 12) aba.Lado = 24;
                var peca = new PecaAba { X = px, Y = py, Posicionada = px >= 0, Largura = w, Altura = h };
                try { peca.Texto = ConversorAba.Texto(item); }
                catch (Exception) { peca.Texto = null; } // Preservar a peça para revisão manual.

                PecaAba repetida = null;
                foreach (var p in aba.Pecas)
                {
                    bool mesmoId = id != "" && ids[p] == id;
                    bool ambas = p.Posicionada && peca.Posicionada;
                    bool mesmaCasa = ambas && p.X == px && p.Y == py;
                    if (mesmoId || mesmaCasa)
                    {
                        // Um ID sem coordenadas pode ganhar posição numa cópia
                        // mais completa. Não escolher entre retratos conflitantes.
                        if (repetida != null || (ambas && !mesmaCasa) || p.Largura != w || p.Altura != h ||
                            p.Texto != peca.Texto || (!mesmoId && (p.Texto == null || (id != "" && ids[p] != ""))))
                            throw Conflito();
                        repetida = p;
                    }
                    else if (ambas && px < p.X + p.Largura && px + w > p.X &&
                        py < p.Y + p.Altura && py + h > p.Y) throw Conflito();
                }
                if (repetida != null)
                {
                    if (peca.Posicionada)
                    {
                        repetida.X = px;
                        repetida.Y = py;
                        repetida.Posicionada = true;
                    }
                    if (id != "") ids[repetida] = id;
                }
                else
                {
                    if (aba.Pecas.Count >= MaxPecas) throw new FormatException("Uma aba comporta até 576 peças.");
                    aba.Pecas.Add(peca);
                    ids.Add(peca, id);
                }
                if (id != "") origem[id] = aba;
            }

            internal List<Aba> Concluir()
            {
                if (registros == 0) throw new FormatException("Nenhum item encontrado nas abas selecionadas.");
                var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var aba in abas)
                {
                    aba.SemPosicao = aba.Pecas.Count(p => !p.Posicionada);
                    string nome = aba.Nome == "" ? "Aba" : aba.Nome;
                    aba.Nome = nome;
                    for (int n = 2; !nomes.Add(aba.Nome); n++) aba.Nome = nome + " (" + n + ")";
                }
                return abas;
            }
        }
    }
}
