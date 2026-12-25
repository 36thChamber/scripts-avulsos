// Duas fontes com semânticas diferentes. A amostra de raros é uma referência
// de anúncios. A cotação dos materiais nunca representa o preço da peça inteira.
using System;
using System.Threading.Tasks;

namespace Triagem
{
    internal sealed class Cotacao
    {
        internal string Titulo, Detalhe, Fonte;
        internal double? ValorEx;
        internal bool EstimativaRaro, AltaDispersao;
        internal Cotacao(string titulo, string detalhe, double? valorEx = null)
        {
            Titulo = titulo;
            Detalhe = detalhe;
            ValorEx = valorEx;
        }
    }

    internal sealed class Mercado
    {
        readonly Tabelas tabelas = new Tabelas(Rede.Json, () => DateTime.UtcNow);
        readonly Pacotes pacotes = new Pacotes();

        internal static bool Raro(Resultado item)
        {
            // O conjunto de anúncios é de equipamentos de fim de jogo. Evitar
            // avaliar uma peça da campanha por comparação com peças de mapas.
            return item.Raridade == "Raro" && item.Nivel >= 65 && !String.IsNullOrEmpty(item.Base);
        }

        internal Task<Cotacao> Consultar(Resultado item, string texto, string liga)
        {
            return Task.Run(() => Obter(item, texto, liga));
        }

        internal Cotacao Obter(Resultado item, string texto, string liga)
        {
            string motivo = "Não há referência confiável para esta peça. Confira itens semelhantes no Trade.";
            if (Raro(item))
            {
                try
                {
                    var a = Atributos.Extrair(item, texto);
                    if (a != null)
                    {
                        var preco = pacotes.Estimar(a, liga);
                        if (preco != null) return preco;
                        motivo = "A liga, a data do modelo ou a semelhança entre os anúncios não permite estimar esta peça.";
                    }
                }
                catch (Exception) { motivo = "A amostra de raros não está disponível. Confira os filtros do Trade."; }
            }
            bool descarte = item.Destino == "Salvage" || item.Destino == "NPC";
            bool materiais = descarte && (item.Qualidade > 0 || item.Encaixes > 0);
            if (materiais || (!descarte && item.Raridade != "Raro" && item.Raridade != "Mágico" &&
                                item.Raridade != "Missão" && (item.Raridade != "Único" || item.Destino == "Trade")))
            {
                var cotacao = tabelas.Consultar(item, texto, liga);
                if (cotacao != null) return cotacao;
            }
            if (item.Raridade == "Mágico")
                motivo = "Não há modelo para peças mágicas. Compare a base e os modificadores no Trade.";
            if (item.Raridade == "Raro" && item.Nivel > 0 && item.Nivel < 65 && !materiais)
                motivo = "O modelo de raros compara equipamentos a partir do nível de item 65.";
            return new Cotacao("Sem cotação", motivo);
        }

        // Uma estimativa pode suspender um descarte. Um preço baixo ou ausente
        // nunca derruba uma recomendação de Trade nem libera uma peça protegida.
        internal static Resultado Exibir(Resultado baseLocal, Cotacao preco, bool pendente)
        {
            if (baseLocal.Destino != "NPC" && baseLocal.Destino != "Salvage") return baseLocal;
            if (!pendente && (preco == null || !preco.EstimativaRaro || !(preco.ValorEx >= 5))) return baseLocal;
            var aviso = new Resultado {
                Nome = baseLocal.Nome, Base = baseLocal.Base, Classe = baseLocal.Classe,
                Nivel = baseLocal.Nivel, Raridade = baseLocal.Raridade, Qualidade = baseLocal.Qualidade,
                Encaixes = baseLocal.Encaixes
            };
            return aviso.Revisar(pendente ? "Aguarde a comparação com anúncios de raros." :
                "Confira o preço antes de descartar esta peça.",
                pendente ? "A análise de preço está em andamento." : "A mediana dos anúncios atingiu o piso de revisão de 5 ex.");
        }
    }
}
