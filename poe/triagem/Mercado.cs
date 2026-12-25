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
        // Cenários separados do preço de revenda. Nunca somar ao ValorEx
        // nem usar uma melhoria hipotética para atingir o piso de Trade.
        internal string Simulacoes, Faixa;
        internal double? ValorEx;
        internal bool EstimativaRaro, AltaDispersao, AtributoIgnorado;
        internal DateTime? ValidaAte;
        internal Func<DateTime> Agora = () => DateTime.UtcNow;

        // Uma estimativa pode ser útil para consulta e insuficiente para decidir
        // o destino. Conferir a validade também ao reaplicar perfis no histórico.
        internal bool Vencida { get { return ValidaAte.HasValue && Agora() >= ValidaAte.Value; } }
        internal bool Confiavel
        {
            get { return ValorEx > 0 && !Double.IsInfinity(ValorEx.Value) &&
                !AltaDispersao && !AtributoIgnorado && !Vencida; }
        }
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
            if (Vencida || !(ValorEx < piso && ValorEx >= piso - .05)) return Titulo;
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
            return item.Categoria == Categoria.Equipamento && item.Raridade == "Raro" &&
                item.Nivel >= 65 && !String.IsNullOrEmpty(item.Base);
        }

        internal Task<Cotacao> Consultar(Resultado item, string texto, string liga)
        {
            return Task.Run(() => Obter(item, texto, liga));
        }

        internal Cotacao Obter(Resultado item, string texto, string liga)
        {
            if (item.Categoria == Categoria.Outra)
                return new Cotacao("Sem cotação", "A cópia não permite uma comparação confiável com os anúncios disponíveis.");
            string motivo = "Não há referência confiável para esta peça. Confira itens semelhantes no Trade.";
            if (Raro(item))
            {
                try
                {
                    var a = Atributos.Extrair(item, texto);
                    if (a != null)
                    {
                        var preco = pacotes.Estimar(a, liga, item.Afixos);
                        if (preco != null) return preco;
                        motivo = "A liga, a data do modelo ou a semelhança entre os anúncios não permite estimar esta peça.";
                    }
                }
                catch (Exception) { motivo = "A amostra de raros não está disponível. Confira os filtros do Trade."; }
            }
            bool descarte = item.Destino == "Salvage" || item.Destino == "NPC";
            if (item.Destino == "Craft" && item.Raridade != "Raro")
                return new Cotacao("Sem cotação", "O modelo de raros não avalia esta base. Confira o Trade da liga.");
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

        // Só o preço da peça inteira ou da pilha decide o piso. Os materiais da
        // bancada não têm ValorEx. A triagem local continua com preços desligados.
        internal static Resultado Exibir(Resultado baseLocal, Cotacao preco, bool pendente, int piso)
        {
            if (preco == null && !pendente) return baseLocal;
            // A proteção da base normal ou mágica independe do modelo de raros.
            if (baseLocal.Destino == "Craft" && baseLocal.Raridade != "Raro" &&
                (preco == null || !preco.ValorEx.HasValue)) return baseLocal;
            if (baseLocal.Categoria == Categoria.Outra)
            {
                if (baseLocal.Destino == "Revisar") return baseLocal;
                return baseLocal.Copia().Revisar("Sem cotação comparável para esta base.", baseLocal.Resumo);
            }
            bool descarteLocal = baseLocal.Destino == "NPC" || baseLocal.Destino == "Salvage";
            // Equipamentos comuns sem modelo de revenda continuam com a decisão
            // local. Para raros elegíveis, esperar a análise antes de descartar.
            if (descarteLocal && !Raro(baseLocal) && (preco == null || !preco.ValorEx.HasValue))
                return baseLocal;
            var resultado = baseLocal.Copia();
            if (pendente)
                return resultado.Revisar("Consultando o preço da peça.", "Aguarde antes de vender ou reciclar.");
            if (!preco.Confiavel)
            {
                if (preco.Vencida)
                    return resultado.Revisar("Cotação desatualizada.", "Consulte o preço outra vez antes de decidir.");
                if (preco.AltaDispersao)
                    return resultado.Revisar("Os preços dos anúncios variam muito.",
                        "Confira peças parecidas antes de vender ou reciclar.");
                if (preco.AtributoIgnorado)
                    return resultado.Revisar("Um atributo ficou fora da cotação.", "Compare o modificador no Trade.");
                if (baseLocal.Destino == "Revisar") return baseLocal;
                return resultado.Revisar("Sem preço confiável para o piso de " + piso + " ex.",
                    "Confira a peça inteira no Trade antes de decidir.");
            }

            // A indicação local de valor é provisória. A cotação confiável
            // substitui inclusive uma dúvida sobre a combinação de atributos.
            if (preco.ValorEx >= piso)
            {
                if (baseLocal.Destino == "Trade") return baseLocal;
                return resultado.Concluir("Trade", "A cotação atingiu o piso de " + piso + " ex.",
                    "Compare as ofertas na sua liga antes de anunciar.",
                    "O valor anunciado pode ser diferente do preço final de venda.");
            }
            if (baseLocal.Categoria == Categoria.BemDeTroca)
            {
                bool moeda = baseLocal.Raridade == "Moeda";
                return resultado.Concluir("Guardar", (moeda ? "A pilha está" : "O item está") +
                    " abaixo do piso de " + piso + " ex.",
                    moeda ? "Junte mais unidades antes de anunciar." : "Guarde para uso ou negociação futura.",
                    "A regra de Salvage ou venda ao NPC vale para equipamentos.");
            }
            if (resultado.Afixos != null)
            {
                if (resultado.Afixos.Incerto) return baseLocal;
                if (resultado.Afixos.Aberto) return Motor.ParaCraft(resultado, piso);
            }
            return Motor.Descarte(resultado, piso);
        }
    }
}
