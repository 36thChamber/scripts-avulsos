// Cada leitura produz um conjunto fechado de itens de uma aba. Fazer as
// consultas em série reutiliza catálogo e modelo sem disparar centenas de
// tarefas concorrentes. A camada visual só recebe o resultado completo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Triagem
{
    internal static class Lote
    {
        internal static string Exemplo()
        {
            using (var fluxo = Assembly.GetExecutingAssembly().GetManifestResourceStream("aba-exemplo.json"))
            using (var leitor = new StreamReader(fluxo, Encoding.UTF8))
                return leitor.ReadToEnd();
        }

        // Permitir a seleção conjunta de exportações de várias categorias.
        // Os arquivos não são copiados para a pasta do Prisma.
        internal static List<Aba> Arquivos(string[] caminhos, string liga)
        {
            if (caminhos == null || caminhos.Length == 0 || caminhos.Length > 128)
                throw new FormatException("Escolha entre 1 e 128 arquivos JSON da mesma origem.");
            const int limite = 8 * 1024 * 1024;
            long bytes = 0;
            var partes = new List<string>();
            foreach (string caminho in caminhos)
            {
                using (var arquivo = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    bytes += arquivo.Length;
                    if (bytes > limite) throw new FormatException("Selecione até 8 MiB de arquivos por vez.");
                    using (var leitor = new StreamReader(arquivo, new UTF8Encoding(false,true),true))
                    {
                        string parte = leitor.ReadToEnd().Trim();
                        if (parte.Length == 0) throw new FormatException("Um dos arquivos está vazio.");
                        partes.Add(parte);
                    }
                }
            }
            return Aba.Ler(partes.Count == 1 ? partes[0] : "[" + String.Join(",",partes) + "]", liga);
        }

        internal static async Task<Entrada[]> Cotar(Aba aba, string liga, bool ouro, bool precos, int piso,
            Func<Resultado,string,string,Task<Cotacao>> consulta, CancellationToken token, IProgress<int> progresso)
        {
            var resultado = new List<Entrada>();
            var cache = new Dictionary<string,Cotacao>(StringComparer.Ordinal);
            foreach (var peca in aba.Pecas)
            {
                token.ThrowIfCancellationRequested();
                string texto = peca.Texto;
                var local = Motor.Avaliar(texto, ouro);
                Cotacao valor = null;
                if (local == null)
                {
                    local = new Resultado { Nome = "Item não identificado" }.Revisar(
                        "Dados incompletos na exportação.", "Confira a peça com Ctrl+C no jogo.");
                    texto = null;
                }
                else if (precos && !cache.TryGetValue(texto, out valor))
                {
                    try { valor = await consulta(local, texto, liga).ConfigureAwait(false); }
                    catch (OperationCanceledException) { token.ThrowIfCancellationRequested(); }
                    catch (Exception) { /* Uma peça sem preço não interrompe as demais. */ }
                    if (valor == null) valor = new Cotacao("Sem cotação", "Falha ao consultar a peça.");
                    cache[texto] = valor;
                }
                token.ThrowIfCancellationRequested();
                var entrada = new Entrada(texto, local);
                entrada.Atualizar(valor, false, piso);
                resultado.Add(entrada);
                if (progresso != null && (resultado.Count % 5 == 0 || resultado.Count == aba.Pecas.Count))
                    progresso.Report(resultado.Count);
            }
            return resultado.ToArray();
        }

        // Mudar o perfil ou a preferência de ouro reutiliza o mesmo preço.
        internal static void Atualizar(Aba aba, int piso, bool ouro)
        {
            foreach (var p in aba.Pecas)
            {
                var e = p.Entrada;
                if (e.Texto != null && e.Local.PriorizarOuro != ouro) e.Local = Motor.Avaliar(e.Texto, ouro);
                e.Atualizar(e.Preco, false, piso);
            }
        }

        internal static Rect Espaco(PecaAba peca, int lado, Rect area)
        {
            if (!peca.Posicionada || (lado != 12 && lado != 24) || area.IsEmpty) return Rect.Empty;
            double dx = area.Width / lado, dy = area.Height / lado;
            return new Rect(area.Left + peca.X * dx, area.Top + peca.Y * dy,
                peca.Largura * dx, peca.Altura * dy);
        }

        internal static string Posicao(PecaAba peca)
        {
            return peca.Posicionada ? ((char)('A' + peca.X)).ToString() + (peca.Y + 1) : "—";
        }

        // A soma do baú inclui a estimativa da peça mesmo quando o perfil
        // sugere NPC ou Salvage. Nenhum preço de bancada tem ValorEx.
        internal static double Valor(Entrada entrada)
        {
            return entrada != null && !entrada.Pendente && entrada.Destino != "Revisar" &&
                entrada.Preco != null && entrada.Preco.Confiavel ? entrada.Preco.ValorEx.Value : 0;
        }

        internal static double Valor(PecaAba p)
        {
            return Valor(p.Entrada);
        }
    }
}
