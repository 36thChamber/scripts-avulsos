// Exerce abas completas e o ciclo WPF sem ler contas, selecionar arquivos
// pessoais, fazer consultas ao Trade ou enviar teclas ao jogo.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Triagem
{
    internal static class LoteTests
    {
        static void Exigir(bool ok, string caso) { if (!ok) throw new Exception("Lote: " + caso); }
        static void Clicar(Button b) { b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }

        internal static void Run()
        {
            int chamadas = 0;
            var quad = Enumerable.Range(0,576).Select(i => new { x = i%24, y = i/24, text = Prisma.Samples[0] });
            string json = new JavaScriptSerializer().Serialize(new { name = "Quad", items = quad });
            var aba = Aba.Ler(json,"Standard").Single();
            var entradas = Lote.Cotar(aba,"Standard",false,true,50,(r,t,l) => {
                chamadas++;
                return Task.FromResult(new Cotacao("Preço de teste","",80));
            },CancellationToken.None,null).GetAwaiter().GetResult();
            Exigir(entradas.Length == 576 && entradas.Distinct().Count() == 576 && chamadas == 1,
                "Reaproveitar preços sem perder itens iguais");
            for (int i = 0; i < entradas.Length; i++) aba.Pecas[i].Entrada = entradas[i];
            Exigir(aba.Pecas.Sum(p => Lote.Valor(p)) == 46080, "Somar a grade quad inteira");
            Lote.Atualizar(aba,100,false);
            Exigir(aba.Pecas.Sum(p => Lote.Valor(p)) == 46080 && chamadas == 1 && entradas.All(e => e.Destino == "NPC"),
                "Troca de perfil na aba sem nova consulta");
            Exigir(Lote.Espaco(aba.Pecas.Last(),24,new Rect(10,20,480,480)) == new Rect(470,480,20,20) &&
                Lote.Posicao(aba.Pecas.Last()) == "X24", "Última célula da quad");
            var exemplo = Aba.Ler(Lote.Exemplo(),"Standard").Single();
            Exigir(exemplo.Pecas.Count == 21 && exemplo.Lado == 12,"Exemplo embutido");
            // O executável de testes fica em bin, ao lado da pasta de fontes.
            var arquivo = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "aba-exemplo.json");
            Exigir(Lote.Arquivos(new[] { arquivo },"Standard").Single().Pecas.Count == 21,"Ler o arquivo de exemplo local");
            var semRede = Lote.Cotar(exemplo,"Standard",false,true,50,(r,t,l) => {
                if (t.Contains("Brasa")) throw new Exception("Falha de teste");
                return Task.FromResult(new Cotacao("Amostra","",25));
            },CancellationToken.None,null).GetAwaiter().GetResult();
            Exigir(semRede[0].Destino == "Revisar" && semRede[3].Destino == "Revisar" &&
                semRede[5].Destino == "Craft", "Falha individual preserva a proteção e o restante do lote");
            bool cancelou = false;
            try { Lote.Cotar(exemplo,"Standard",false,false,50,null,new CancellationToken(true),null).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { cancelou = true; }
            Exigir(cancelou,"Respeitar cancelamento");
        }

        static void Aguardar(Task tarefa)
        {
            var limite = DateTime.UtcNow.AddSeconds(12);
            while (!tarefa.IsCompleted && DateTime.UtcNow < limite)
            {
                Thread.Sleep(3);
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(delegate {}));
            }
            Exigir(tarefa.IsCompleted,"Prazo da cotação simulada");
            tarefa.GetAwaiter().GetResult();
        }

        internal static void Interface(bool salvar)
        {
            var anterior = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            try
            {
                var ui = new Prisma((r,t,l) => {
                    if (r.Raridade == "Moeda") return Task.FromResult(new Cotacao("≈ 42 ex","Pilha de teste",42));
                    if (r.Raridade != "Raro" || r.Nivel < 65) return Task.FromResult(new Cotacao("Sem cotação",""));
                    double valor = r.Nivel == 83 ? 35 : 125;
                    return Task.FromResult(new Cotacao("≈ " + valor + " ex","Dados fictícios",valor) { EstimativaRaro = true });
                });
                new WindowInteropHelper(ui.MainWindow).EnsureHandle();
                var bau = ui.Abas = new Bau(ui);
                new WindowInteropHelper(bau.Janela).EnsureHandle();
                bau.Janela.Owner = ui.MainWindow;
                Exigir(!bau.Ver<Button>("Search").IsEnabled,"Autorização não marcada por padrão");
                Testes.Draw(bau.Janela,986,726,"inicioAba",salvar);
                Clicar(bau.Ver<Button>("Public"));
                Testes.Draw(bau.Janela,986,726,"publica",salvar);
                Clicar(bau.Ver<Button>("Example"));
                Aguardar(bau.Trabalho);
                Exigir(bau.Atual != null && bau.Atual.Pecas.Count == 21,"Carregar a aba inteira");
                var lista = bau.Ver<ListBox>("Items");
                Exigir(lista.Items.Count == 21 && ui.View<ListBox>("History").Items.Count == 0,
                    "A lista da aba fica fora do histórico");
                Testes.Draw(bau.Janela,986,726,"aba",salvar);
                Testes.Draw(bau.Janela,830,500,"abaMenor",salvar);
                var mapa = ui.Mapa;
                Clicar((Button)mapa.Barra.FindName("ShowBatch"));
                mapa.Canto(new Point(35,60));
                mapa.Canto(new Point(300,90));
                Exigir(mapa.Projetadas == null,"Rejeitar duas bordas inválidas");
                mapa.Canto(new Point(35,60));
                mapa.Canto(new Point(515,540));
                Exigir(mapa.Projetadas.Count == 21 && mapa.Projetadas[0].X == 75 && mapa.Projetadas[0].Y == 100,
                    "Projeção por célula e tamanho");
                Testes.Draw(mapa.Barra,462,226,"barraAba",salvar);
                bau.Ver<ComboBox>("Filter").SelectedIndex = 2;
                Exigir(lista.Items.Count == 4,"Filtrar as quatro bases de Craft");
                Clicar((Button)ui.View<Panel>("Presets").Children[3]);
                Exigir(mapa.Projetadas[0].Entrada.Destino == "NPC" && bau.Atual.Pecas[5].Entrada.Destino == "Craft",
                    "Reaplicar o perfil à projeção");
                Exigir(bau.Ver<TextBlock>("Sum").Text.Contains("766 ex") &&
                    bau.Ver<TextBlock>("Subtotal").Text.Contains("0 ex") &&
                    ((TextBlock)mapa.Barra.FindName("Sum")).Text.Contains("766 ex"),
                    "O perfil altera apenas o subtotal de Trade");
                Clicar((Button)mapa.Barra.FindName("ShowBatch"));
                Exigir(mapa.Projetadas == null,"Ocultar o lote");
                Clicar((Button)mapa.Barra.FindName("ShowBatch"));
                Exigir(mapa.Projetadas.Count == 21,"Reaproveitar alinhamento");
                bau.Importar(Lote.Exemplo(),"Teste de interrupção");
                var interrompida = bau.Trabalho;
                Clicar(bau.Ver<Button>("Cancel"));
                Aguardar(interrompida);
                Exigir(bau.Atual == null && mapa.Projetadas == null,"Cancelar não deixa peças na tela");
                bau.Importar("[]","Teste");
                Aguardar(bau.Trabalho);
                Exigir(mapa.Projetadas == null && bau.Atual == null,"Falha não conserva projeção antiga");
                bau.Importar("[" + Lote.Exemplo() + "," + Lote.Exemplo() + "]","Teste");
                Aguardar(bau.Trabalho);
                bau.Ver<ComboBox>("Tabs").SelectedIndex = 1;
                Aguardar(bau.Trabalho);
                Exigir(bau.Atual.Nome.EndsWith("(2)"),"Cotar somente a aba escolhida");
                Clicar(ui.View<Button>("Settings"));
                ui.View<TextBox>("League").Text = "Standard";
                Clicar(ui.View<Button>("Save"));
                Exigir(bau.Atual == null && lista.Items.Count == 0,"Descartar os preços de outra liga");
                ui.MainWindow.Close();
            }
            finally { SynchronizationContext.SetSynchronizationContext(anterior); }
        }
    }
}
