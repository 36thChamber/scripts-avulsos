// Só simula mensagens. Não instala ganchos, não consulta janelas e não
// interage com o cursor, o jogo ou a área de transferência.
using System;

namespace Triagem
{
    internal static class CliquesTests
    {
        static void Exigir(bool ok, string caso)
        {
            if (!ok) throw new Exception("Cliques: " + caso);
        }

        internal static void Run()
        {
            const int down = 0x201, up = 0x202, duplo = 0x203;
            const int direito = 0x204, soltarDireito = 0x205, duploDireito = 0x206;
            var filtro = new Cliques.Filtro();
            foreach (int msg in new[] { 0x200, 0x207, 0x208, 0x20A, 0x20B, 0x20C, 0x20E })
                Exigir(filtro.Decidir(msg, 0, true) == Cliques.Acao.Passar, "movimento, roda e demais botões");
            for (int msg = down; msg <= duploDireito; msg++)
            {
                Exigir(filtro.Decidir(msg, 0, false) == Cliques.Acao.Passar, "fora da área cliente do jogo");
                foreach (int flags in new[] { 1, 2, 3 })
                    Exigir(filtro.Decidir(msg, flags, true) == Cliques.Acao.Passar, "entrada injetada");
            }
            Exigir(filtro.Decidir(down, 0, true) == Cliques.Acao.Cotar, "esquerdo cota");
            Exigir(filtro.Decidir(up, 1, true) == Cliques.Acao.Passar, "UP injetado não termina clique físico");
            Exigir(filtro.Decidir(down, 0, true) == Cliques.Acao.Bloquear, "DOWN repetido");
            Exigir(filtro.Decidir(direito, 0, true) == Cliques.Acao.Remover, "direito independente");
            Exigir(filtro.Decidir(up, 0, true) == Cliques.Acao.Bloquear, "consome UP esquerdo");
            Exigir(filtro.Decidir(direito, 0, true) == Cliques.Acao.Bloquear, "direito ainda pressionado");
            Exigir(filtro.Decidir(soltarDireito, 0, true) == Cliques.Acao.Bloquear, "consome UP direito");
            Exigir(filtro.Decidir(duplo, 0, true) == Cliques.Acao.Cotar, "segundo clique esquerdo");
            Exigir(filtro.Decidir(up, 0, true) == Cliques.Acao.Bloquear, "UP do duplo clique");
            Exigir(filtro.Decidir(duploDireito, 0, true) == Cliques.Acao.Remover, "segundo clique direito");
            Exigir(filtro.Decidir(soltarDireito, 0, false) == Cliques.Acao.Passar, "soltou sobre outra janela");
            Exigir(filtro.Decidir(direito, 0, true) == Cliques.Acao.Remover, "novo clique após voltar ao jogo");
            Exigir(filtro.Decidir(up, 0, true) == Cliques.Acao.Bloquear, "UP isolado nunca chega ao jogo");
        }
    }
}
