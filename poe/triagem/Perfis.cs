// Cada perfil mantém o seu próprio piso em Exalted Orbs. A configuração
// persiste somente a seleção e os quatro números, sem itens ou histórico.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Triagem
{
    internal sealed class Perfis
    {
        internal static readonly string[] Nomes = { "Soft", "Medium", "Strict", "Uber Strict" };
        static readonly int[] Padroes = { 5, 50, 100, 250 };
        readonly int[] pisos = (int[])Padroes.Clone();

        internal Perfis() { Selecionado = 1; }
        internal int Selecionado { get; private set; }
        internal int Piso { get { return pisos[Selecionado]; } }
        internal int Valor(int indice) { return pisos[indice]; }

        internal void Selecionar(int indice)
        {
            // Ao repovoar uma lista, o controle pode ficar sem seleção (-1).
            if (indice >= 0 && indice < pisos.Length) Selecionado = indice;
        }

        internal void Ajustar(int ex) { pisos[Selecionado] = Math.Max(5, Math.Min(250, ex)); }
        internal void Restaurar() { pisos[Selecionado] = Padroes[Selecionado]; }

        internal static Perfis Carregar(string caminho)
        {
            if (String.IsNullOrWhiteSpace(caminho)) return new Perfis();
            try
            {
                // Uma gravação danificada não pode misturar os pisos do arquivo
                // com os de fábrica. Validar tudo antes de aplicar a seleção.
                var json = new JavaScriptSerializer { MaxJsonLength = 1024, RecursionLimit = 4 };
                if (new FileInfo(caminho).Length > 1024) return new Perfis();
                var dados = json.DeserializeObject(File.ReadAllText(caminho)) as Dictionary<string, object>;
                object indice, lista;
                if (dados == null || dados.Count != 2 ||
                    !dados.TryGetValue("selecionado", out indice) || !(indice is int) ||
                    (int)indice < 0 || (int)indice >= Padroes.Length ||
                    !dados.TryGetValue("pisos", out lista)) return new Perfis();
                var valores = lista as object[];
                if (valores == null || valores.Length != Padroes.Length) return new Perfis();
                var perfil = new Perfis();
                for (int i = 0; i < valores.Length; i++)
                {
                    if (!(valores[i] is int) || (int)valores[i] < 5 || (int)valores[i] > 250)
                        return new Perfis();
                    perfil.pisos[i] = (int)valores[i];
                }
                perfil.Selecionar((int)indice);
                return perfil;
            }
            // Arquivo inexistente, sem acesso ou ilegível não impede a abertura.
            catch (Exception) { return new Perfis(); }
        }

        internal bool Salvar(string caminho)
        {
            if (caminho == null) return true;
            if (String.IsNullOrWhiteSpace(caminho)) return false;
            try
            {
                string destino = Path.GetFullPath(caminho);
                string pasta = Path.GetDirectoryName(destino);
                Directory.CreateDirectory(pasta);
                var dados = new { selecionado = Selecionado, pisos = pisos };
                var bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(dados));

                // A troca atômica requer a mesma unidade. O arquivo anterior só
                // é substituído depois de escrever e fechar a cópia completa.
                string temporario = Path.Combine(pasta, Path.GetRandomFileName());
                var arquivo = new FileStream(temporario, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                try
                {
                    using (arquivo)
                    {
                        arquivo.Write(bytes, 0, bytes.Length);
                        arquivo.Flush(true);
                    }
                    if (File.Exists(destino)) File.Replace(temporario, destino, null);
                    else File.Move(temporario, destino);
                    return true;
                }
                catch
                {
                    File.Delete(temporario);
                    throw;
                }
            }
            catch (Exception) { return false; }
        }
    }
}
