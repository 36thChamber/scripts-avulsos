// Duas fontes com semânticas diferentes. A amostra de raros é uma referência
// de anúncios. A cotação dos materiais nunca representa o preço da peça inteira.
using System;
using System.Globalization;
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

        // O resumo usual dos raros usa uma casa decimal. Evitar que 49,99
        // apareça como 50 ao lado de uma recomendação abaixo desse piso.
        internal string TituloPara(int piso)
        {
            if (!(ValorEx < piso && ValorEx >= piso - .05)) return Titulo;
            double valor = Math.Round(ValorEx.Value, 2, MidpointRounding.AwayFromZero);
            return valor >= piso ? "< " + piso + " ex" :
                "≈ " + valor.ToString("0.00", CultureInfo.GetCultureInfo("pt-BR")) + " ex";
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

        // Comparar o preço da peça (ou a pilha inteira) sem arredondar. Um
        // piso de anúncio mais alto não autoriza destruir uma peça protegida.
        internal static Resultado Exibir(Resultado baseLocal, Cotacao preco, bool pendente, int piso)
        {
            if (baseLocal.Destino == "Revisar" || (preco == null && !pendente)) return baseLocal;
            bool candidato = baseLocal.Destino == "Trade";
            bool temPreco = preco != null && preco.ValorEx > 0 && !Double.IsInfinity(preco.ValorEx.Value);
            bool atinge = temPreco && preco.ValorEx >= piso;
            if (candidato && !pendente && atinge) return baseLocal;
            // A estimativa dos materiais não tem ValorEx. Ela nunca suspende
            // a sugestão da bancada ou do NPC por superar o piso de venda.
            bool incerto = preco != null && preco.EstimativaRaro && preco.AltaDispersao;
            if (!candidato && !(pendente && Raro(baseLocal)) && !incerto &&
                !(atinge && preco.EstimativaRaro)) return baseLocal;
            var aviso = new Resultado {
                Nome = baseLocal.Nome, Base = baseLocal.Base, Classe = baseLocal.Classe,
                Nivel = baseLocal.Nivel, Raridade = baseLocal.Raridade, Qualidade = baseLocal.Qualidade,
                Encaixes = baseLocal.Encaixes
            };
            if (pendente)
                return aviso.Revisar("Consultando o preço da peça.", "Aguarde antes de vender ou reciclar.");
            if (!candidato && incerto)
                return aviso.Revisar("Os preços dos anúncios variam muito.",
                    "Confira peças parecidas antes de vender ou reciclar.");
            if (!candidato)
                return aviso.Revisar("Confira o preço antes de descartar esta peça.",
                    "A mediana dos anúncios atingiu o piso de " + piso + " ex.");
            if (!temPreco)
                return aviso.Revisar("Sem preço confirmado para o piso de " + piso + " ex.",
                    baseLocal.Resumo);
            if (baseLocal.Raridade == "Moeda")
                return aviso.Concluir("Revisar", "A pilha está abaixo do piso de " + piso + " ex.",
                    "Junte mais unidades antes de anunciar.", "O piso considera o valor da pilha completa.");
            return aviso.Concluir("Revisar", "Abaixo do piso de " + piso + " ex para anunciar.",
                "Confira o uso na sua build e os modificadores antes de descartar.", baseLocal.Resumo);
        }
    }
}
