using System;
using System.IO;
using System.Linq;

namespace Triagem
{
    // Exercita a persistência em uma pasta exclusiva. Não usa a configuração
    // do jogador nem depende de consultas do mercado.
    static class PerfisTests
    {
        static void Conferir(Perfis p, int selecao, params int[] valores)
        {
            if (p.Selecionado != selecao || p.Piso != valores[selecao] ||
                !Enumerable.Range(0, 4).Select(p.Valor).SequenceEqual(valores))
                throw new Exception("Seleção ou pisos incorretos nos perfis.");
        }

        internal static void Run()
        {
            var p = Perfis.Carregar(null);
            Conferir(p, 1, 5, 50, 100, 250);
            if (!p.Salvar(null)) throw new Exception("Falha no modo sem arquivo.");
            p.Ajustar(88);
            p.Selecionar(0);
            p.Ajustar(172);
            p.Selecionar(-1);
            p.Selecionar(4);
            Conferir(p, 0, 172, 88, 100, 250);
            p.Restaurar();
            Conferir(p, 0, 5, 88, 100, 250);
            p.Ajustar(400);
            p.Selecionar(3);
            p.Ajustar(0);
            Conferir(p, 3, 250, 88, 100, 5);
            Conferir(new Perfis(), 1, 5, 50, 100, 250);

            string raiz = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
            string nome = "Prisma-Perfis-" + Guid.NewGuid().ToString("N");
            string pasta = Path.GetFullPath(Path.Combine(Path.GetTempPath(), nome));
            string destino = Path.Combine(pasta, "perfis.json");
            if (Directory.Exists(pasta)) throw new IOException("A pasta de testes já existe.");
            try
            {
                Conferir(Perfis.Carregar(destino), 1, 5, 50, 100, 250);
                if (!p.Salvar(destino)) throw new Exception("Falha ao criar o arquivo de perfis.");
                Conferir(Perfis.Carregar(destino), 3, 250, 88, 100, 5);
                p.Selecionar(2);
                p.Ajustar(81);
                if (!p.Salvar(destino)) throw new Exception("Falha ao substituir o arquivo.");
                Conferir(Perfis.Carregar(destino), 2, 250, 88, 81, 5);

                // Uma substituição bloqueada no Windows deve preservar os dados
                // anteriores e não deixar um segundo arquivo na pasta.
                p.Restaurar();
                using (File.Open(destino, FileMode.Open, FileAccess.Read, FileShare.None))
                    if (p.Salvar(destino)) throw new Exception("Substituição inesperada de arquivo bloqueado.");
                Conferir(Perfis.Carregar(destino), 2, 250, 88, 81, 5);
                if (Directory.GetFiles(pasta).Length != 1) throw new Exception("Restou um arquivo temporário.");

                foreach (string invalido in new[] {
                    "", "{", "null", "[]", "{}", new string('x', 1100),
                    "{\"selecionado\":3,\"pisos\":[60,70,80]}",
                    "{\"selecionado\":4,\"pisos\":[60,70,80,90]}",
                    "{\"selecionado\":0,\"pisos\":[60,70,80,251]}",
                    "{\"selecionado\":0,\"pisos\":[4,70,80,90]}",
                    "{\"selecionado\":2,\"pisos\":[60,70,80.5,90]}",
                    "{\"selecionado\":1,\"pisos\":[60,70,\"80\",90]}" })
                {
                    File.WriteAllText(destino, invalido);
                    Conferir(Perfis.Carregar(destino), 1, 5, 50, 100, 250);
                }
            }
            finally
            {
                // Conferir os caminhos e apagar apenas o arquivo conhecido e a
                // pasta vazia criada por esta chamada, sem exclusão recursiva.
                if (Path.GetDirectoryName(pasta) == raiz && Path.GetFileName(pasta) == nome &&
                    Path.GetDirectoryName(Path.GetFullPath(destino)) == pasta && Directory.Exists(pasta))
                {
                    File.Delete(destino);
                    Directory.Delete(pasta, false);
                }
            }
        }
    }
}
