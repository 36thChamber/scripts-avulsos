// Leituras sintéticas de XInput. Nenhum teste carrega as DLLs ou usa hardware.
using System;

namespace Triagem
{
    internal static class ControleTests
    {
        internal static void Run()
        {
            const int lb = 0x100, cima = 1, baixo = 2, esquerda = 4, direita = 8;
            var portas = new int?[4];
            var controle = new Controle(i => portas[i]);
            Action<int?, ComandoControle, string> testar = (botoes, esperado, caso) =>
            {
                portas[0] = botoes;
                var comando = controle.Ler();
                if (comando != esperado)
                    throw new Exception("Controle: " + caso + ", recebido " + comando);
            };
            const ComandoControle nada = ComandoControle.Nenhum;
            testar(null, nada, "sem controle");
            testar(lb | baixo, nada, "conexão com atalho pressionado");
            testar(lb, nada, "soltou apenas o direcional");
            testar(lb | baixo, nada, "LB ainda preso desde a conexão");
            testar(0, nada, "soltou tudo");

            testar(lb | cima, ComandoControle.Painel, "abrir painel");
            testar(lb | cima, nada, "manter pressionado");
            testar(lb | direita, nada, "troca sem soltar");
            testar(lb, nada, "manter LB");
            testar(lb | direita, ComandoControle.Cotar, "cotar");
            testar(lb, nada, "soltar direita");
            testar(lb | direita, ComandoControle.Cotar, "mesma direção em outro toque");
            testar(0, nada, "fim do toque");
            testar(lb | esquerda, ComandoControle.Remover, "remover");
            testar(0, nada, "fim do toque");
            testar(lb | baixo, ComandoControle.Limpar, "limpar");

            controle.Reset();
            testar(lb | baixo, nada, "voltou ao jogo mantendo o atalho");
            testar(0, nada, "soltar após voltar");
            controle.Reset();
            testar(lb | cima, nada, "atalho iniciado com o jogo sem foco");
            testar(0, nada, "reativar após soltar");
            testar(lb | cima, ComandoControle.Painel, "primeiro novo toque após voltar");
            testar(0, nada, "fim do toque");
            testar(direita, nada, "sem LB");
            testar(lb | direita, nada, "direcional antes de LB");
            testar(lb, nada, "fim do toque");
            testar(lb | direita | baixo, nada, "diagonal");
            testar(lb | baixo, nada, "saída da diagonal");
            testar(0, nada, "fim do toque");
            testar(lb | baixo | 0x1000, nada, "A junto com a combinação");
            testar(lb | baixo, nada, "soltou somente A");
            testar(0, nada, "fim do toque");

            portas[3] = 0;
            testar(lb, nada, "outro controle conectado");
            portas[3] = cima;
            testar(lb, nada, "botões em controles diferentes");
            portas[3] = 0;
            testar(0, nada, "ambos soltos");
            portas[3] = lb | cima;
            testar(lb | baixo, nada, "comandos simultâneos");
            testar(0, nada, "segundo ainda pressionado");
            portas[3] = lb;
            testar(0, nada, "soltar cima");
            portas[3] = lb | esquerda;
            testar(null, ComandoControle.Remover, "última porta acessível");
            portas[3] = null;
            testar(lb | direita, nada, "reconexão com atalho pressionado");
            testar(0, nada, "soltar após reconectar");
            testar(lb | direita, ComandoControle.Cotar, "novo toque após reconectar");
        }
    }
}
