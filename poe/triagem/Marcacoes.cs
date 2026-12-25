// Estado em memória da sobreposição F6. As cópias e as respostas de preço
// chegam pelo mesmo dispatcher que atualiza o histórico de Entrada.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace Triagem
{
    internal sealed class Marcacoes
    {
        internal sealed class Marca
        {
            internal readonly double X, Y;
            internal readonly Entrada Entrada;
            // Limite opcional da célula, usado apenas na projeção de uma aba.
            internal double Largura;

            internal Marca(double x, double y, Entrada entrada)
            {
                X = x;
                Y = y;
                Entrada = entrada;
            }

            // ValorEx é a peça ou a pilha atual. O retorno da bancada e os
            // cenários de craft existem apenas na descrição da cotação.
            internal double Valor
            {
                get
                {
                    var preco = Entrada.Preco;
                    string destino = Entrada.Destino;
                    if (Entrada.Pendente || preco == null || !preco.Confiavel ||
                        (destino != "Trade" && destino != "Guardar" && destino != "Craft")) return 0;
                    return preco.ValorEx.Value;
                }
            }

            internal string Rotulo
            {
                get
                {
                    if (Entrada.Pendente) return "…";
                    if (Entrada.Preco != null && Entrada.Preco.ValorEx.HasValue && Entrada.Preco.Vencida)
                        return "Revisar";
                    string destino = Entrada.Destino;
                    if (destino != "Trade" && destino != "Guardar") return destino;
                    double valor = Valor;
                    if (valor == 0) return destino;
                    if (destino == "Trade")
                        return Math.Round(valor, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " ex";
                    // Guardar está abaixo do piso inteiro. Não arredondar
                    // uma pilha de 49,99 ex para o limiar de 50 ex.
                    if (valor < .1) return "<0,1 ex";
                    return (Math.Truncate(valor * 10) / 10).ToString("0.#", CultureInfo.GetCultureInfo("pt-BR")) + " ex";
                }
            }
        }

        const int Limite = 576;
        const double Raio = 12;
        readonly Dictionary<long, Marca> pontos = new Dictionary<long, Marca>();
        long sequencia;
        bool recalculando;
        internal event Action Mudou;

        internal IEnumerable<Marca> Itens { get { return pontos.Values.ToArray(); } }
        internal int Quantidade { get { return pontos.Count; } }
        internal int Cotados { get { return pontos.Values.Count(m => m.Valor > 0); } }
        internal double TotalEx { get { return pontos.Values.Sum(m => m.Valor); } }

        internal bool Contem(Entrada entrada)
        {
            return pontos.Values.Any(m => m.Entrada == entrada);
        }

        // A posição é relativa à janela do jogo em unidades WPF. Usar o ponto
        // mais próximo e, em caso de empate, a cópia mais recente.
        long Proxima(double x, double y)
        {
            long id = 0;
            double melhor = Raio * Raio;
            foreach (var par in pontos)
            {
                double dx = par.Value.X - x, dy = par.Value.Y - y;
                double distancia = dx * dx + dy * dy;
                if (distancia < melhor || (distancia == melhor && par.Key > id))
                {
                    id = par.Key;
                    melhor = distancia;
                }
            }
            return id;
        }

        internal void Fixar(double x, double y, Entrada entrada)
        {
            if (entrada == null || Double.IsNaN(x) || Double.IsNaN(y) ||
                Double.IsInfinity(x) || Double.IsInfinity(y)) return;
            long id = Proxima(x, y);
            if (id != 0) Soltar(id);
            else if (pontos.Count >= Limite) Soltar(pontos.Keys.Min());
            // Cópias iguais em posições diferentes são peças distintas. Uma
            // Entrada compartilhada só precisa emitir um aviso por mudança.
            if (!Contem(entrada)) entrada.PropertyChanged += Atualizada;
            pontos.Add(++sequencia, new Marca(x, y, entrada));
            Notificar();
        }

        void Soltar(long id)
        {
            var entrada = pontos[id].Entrada;
            pontos.Remove(id);
            if (!Contem(entrada)) entrada.PropertyChanged -= Atualizada;
        }

        internal bool Remover(double x, double y)
        {
            long id = Proxima(x, y);
            if (id == 0) return false;
            Soltar(id);
            Notificar();
            return true;
        }

        internal void Limpar()
        {
            if (pontos.Count == 0) return;
            foreach (var entrada in Entradas()) entrada.PropertyChanged -= Atualizada;
            pontos.Clear();
            Notificar();
        }

        Entrada[] Entradas()
        {
            return pontos.Values.Select(m => m.Entrada).Distinct().ToArray();
        }

        internal void Recalcular(int piso)
        {
            if (pontos.Count == 0) return;
            // A marca pode continuar na tela depois de sair do histórico.
            // Reaplicar o perfil a todas sem iniciar nenhuma consulta.
            recalculando = true;
            try
            {
                foreach (var entrada in Entradas())
                    entrada.Atualizar(entrada.Preco, entrada.Pendente, piso);
            }
            finally { recalculando = false; }
            Notificar();
        }

        void Atualizada(object sender, PropertyChangedEventArgs args)
        {
            Notificar();
        }

        void Notificar()
        {
            if (!recalculando && Mudou != null) Mudou();
        }
    }
}
