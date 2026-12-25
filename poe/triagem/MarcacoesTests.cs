// Cópias fictícias e respostas entregues manualmente na ordem desejada.
// O teste não inicia o jogo, uma janela, um relógio de espera ou a rede.
using System;
using System.Linq;

namespace Triagem
{
    internal static class MarcacoesTests
    {
        static void Exigir(bool ok, string caso)
        {
            if (!ok) throw new Exception("Marcações: " + caso);
        }

        static Entrada Exemplo(int indice, double? preco = null)
        {
            string texto = Prisma.Samples[indice];
            var entrada = new Entrada(texto, Motor.Avaliar(texto, false));
            if (preco.HasValue) entrada.Atualizar(new Cotacao("Preço de teste", "", preco), false, 50);
            return entrada;
        }

        internal static void Run()
        {
            var mapa = new Marcacoes();
            int eventos = 0;
            mapa.Mudou += delegate { eventos++; };
            var a = Exemplo(0);
            var b = Exemplo(0, 72.5);
            a.Atualizar(null, true, 50);
            mapa.Fixar(30, 40, a);
            mapa.Fixar(60, 40, b);
            Exigir(mapa.Quantidade == 2 && mapa.Cotados == 1 && mapa.TotalEx == 72.5 &&
                mapa.Itens.Single(m => m.X == 30).Rotulo == "…" &&
                mapa.Itens.Single(m => m.X == 60).Rotulo == "73 ex", "Duas cópias iguais e uma resposta imediata");

            eventos = 0;
            mapa.Recalcular(100);
            Exigir(eventos == 1 && a.Pendente && b.Destino == "NPC" && mapa.Cotados == 0 &&
                mapa.TotalEx == 0, "Um redesenho por perfil sem perder a consulta pendente");
            a.Atualizar(new Cotacao("Preço de teste", "", 125), false, 100);
            Exigir(eventos == 2 && mapa.TotalEx == 125 &&
                mapa.Itens.Single(m => m.Entrada == a).Rotulo == "125 ex", "Resposta da peça anterior");
            mapa.Recalcular(50);
            Exigir(eventos == 3 && mapa.TotalEx == 197.5 && mapa.Cotados == 2, "Perfil reversível");

            // A resposta atrasada da peça substituída não deve reaparecer.
            a.Atualizar(null, true, 50);
            var nova = Exemplo(4, 49.99);
            eventos = 0;
            mapa.Fixar(42, 40, nova);
            a.Atualizar(new Cotacao("Atrasada", "", 300), false, 50);
            Exigir(eventos == 1 && !mapa.Contem(a) && mapa.Quantidade == 2 &&
                mapa.Itens.Single(m => m.X == 42).Rotulo == "49,9 ex" && mapa.Cotados == 2 &&
                Math.Abs(mapa.TotalEx - 122.49) < .00001, "Substituição inclusiva a 12 e pilha abaixo do piso");
            Exigir(!mapa.Remover(42, 52.1) && mapa.Remover(43, 40) &&
                mapa.Itens.Single().Entrada == b, "Remover apenas a marca próxima");

            // A mesma instância em dois pontos continua conectada enquanto
            // restar alguma marca, mas só emite uma atualização por resposta.
            mapa.Fixar(80, 40, b);
            eventos = 0;
            b.Atualizar(new Cotacao("Nova", "", 120), false, 50);
            Exigir(eventos == 1 && mapa.TotalEx == 240, "Assinatura única por entrada");
            Exigir(mapa.Remover(69, 40) && mapa.Itens.Single().X == 80, "Escolher o ponto mais próximo");
            b.Atualizar(null, true, 50);
            Exigir(eventos == 3 && mapa.Cotados == 0, "Preservar assinatura ao remover um dos pontos");
            mapa.Limpar();
            b.Atualizar(new Cotacao("Antiga", "", 200), false, 50);
            Exigir(eventos == 4 && mapa.Quantidade == 0 && mapa.TotalEx == 0 && !mapa.Itens.Any(),
                "Limpar cancela a assinatura");
            Valores();
            Limite();
        }

        static void Valores()
        {
            var mapa = new Marcacoes();
            var craft = Exemplo(6, 35);
            craft.Preco.Simulacoes = "Craft hipotético de 500 ex";
            var bancada = Exemplo(1);
            bancada.Atualizar(new Cotacao("Materiais · 70 ex", ""), false, 50);
            var raro = Exemplo(0);
            raro.Atualizar(new Cotacao("Incerta", "", 90) { AltaDispersao = true }, false, 50);
            mapa.Fixar(10, 10, craft);
            mapa.Fixar(10, 30, bancada);
            mapa.Fixar(10, 50, raro);
            Exigir(mapa.Itens.Single(m => m.Y == 10).Rotulo == "Craft" &&
                mapa.Itens.Single(m => m.Y == 30).Rotulo == "Salvage" &&
                mapa.Itens.Single(m => m.Y == 50).Rotulo == "Revisar" &&
                mapa.TotalEx == 35 && mapa.Cotados == 1, "Somar apenas o preço atual da base de craft");

            DateTime agora = new DateTime(2026, 1, 1);
            craft.Preco.Agora = () => agora;
            craft.Preco.ValidaAte = agora.AddMinutes(1);
            agora = agora.AddMinutes(1);
            Exigir(mapa.TotalEx == 0 && mapa.Cotados == 0 &&
                mapa.Itens.Single(m => m.Entrada == craft).Rotulo == "Revisar", "Cotação vencida após fixar");
        }

        static void Limite()
        {
            var mapa = new Marcacoes();
            var antiga = Exemplo(0, 100);
            var outra = Exemplo(0, 75);
            mapa.Fixar(0, 0, antiga);
            for (int i = 1; i <= 576; i++) mapa.Fixar(i * 20, 0, outra);
            Exigir(mapa.Quantidade == 576 && mapa.TotalEx == 576 * 75 && !mapa.Contem(antiga),
                "Ao atingir o limite, liberar a marca mais antiga");
        }
    }
}
