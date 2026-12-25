// Integração sem jogo, navegador ou dados reais. RenderTargetBitmap desenha
// a árvore visual do próprio app em memória, sem capturar a tela do Windows.
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Triagem
{
    static class Testes
    {
        static void Check(bool condition, string description)
        {
            if (!condition) throw new Exception(description);
        }

        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }

        // Empacotar a própria marca do XAML como ícone PNG de 128 px para o
        // Explorador do Windows. O arquivo ICO tem um diretório de uma entrada.
        static void Icon(Prisma ui)
        {
            var mark = ui.View<FrameworkElement>("Mark");
            var visual = new DrawingVisual();
            using (var draw = visual.RenderOpen())
                draw.DrawRectangle(new VisualBrush(mark), null, new Rect(8, 0, 112, 128));
            var image = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Prisma.ico"))))
            {
                png.Save(bytes);
                writer.Write(new byte[] { 0,0, 1,0, 1,0, 128,128, 0,0, 1,0, 32,0 });
                writer.Write((int)bytes.Length);
                writer.Write(22);
                writer.Write(bytes.ToArray());
            }
        }

        static void Draw(Window window, int width, int height, string file, bool save)
        {
            var element = (FrameworkElement)window.Content;
            element.Measure(new Size(width, height));
            element.Arrange(new Rect(0, 0, width, height));
            element.UpdateLayout();
            if (!save) return;
            var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            var background = new DrawingVisual();
            using (var pen = background.RenderOpen())
                pen.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
            target.Render(background);
            target.Render(element);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(target));
            using (var output = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, file + ".png")))
                png.Save(output);
        }

        static void Interface(bool save)
        {
            TaskCompletionSource<Cotacao> atraso = null;
            var ui = new Prisma((item, original, liga) => {
                if (atraso != null) return atraso.Task;
                int index = Array.IndexOf(Prisma.Samples, original);
                Cotacao valor = index < 0 || liga != "Conquerors of Wraeclast" ? null : MercadoTests.AoVivo[index];
                if (valor == null && (index == 2 || index == 3))
                    valor = new Mercado().Obter(item, original, liga);
                return Task.FromResult(valor ?? new Cotacao("≈ 7 ex", "Exemplo de teste sem rede.") { Fonte = "Simulação" });
            });
            new WindowInteropHelper(ui.MainWindow).EnsureHandle();
            new WindowInteropHelper(ui.Notice).EnsureHandle();
            Check(!ui.Notice.ShowActivated && !ui.Notice.IsHitTestVisible && ui.Notice.Topmost, "Janela de aviso");
            Check(!ui.View<CheckBox>("Live").IsChecked.Value, "Iniciar sem ler a área de transferência");
            var history = ui.View<ListBox>("History");
            var samples = ui.View<Panel>("SampleButtons");
            var decision = ui.View<TextBlock>("Decision");
            string[] routes = { "Trade", "Salvage", "NPC", "Revisar", "Trade", "Trade" };
            for (int i = 0; i < routes.Length; i++)
            {
                Click((Button)samples.Children[i]);
                Check(decision.Text == routes[i], "Exemplo " + i + " deu " + decision.Text);
                Draw(ui.MainWindow, 942, 715, i < 4 ? routes[i] : i == 4 ? "pilha" : "unico", save);
            }
            Check(history.Items.Count == 0, "Exemplos fora do histórico");
            if (save) Icon(ui);
            for (int i = 0; i < 4; i++) ui.Receive(Prisma.Samples[i], IntPtr.Zero);
            ui.Receive(Prisma.Samples[3], IntPtr.Zero);
            Check(history.Items.Count == 4 && history.SelectedIndex == 0, "Repetição consecutiva");
            history.SelectedIndex = 2;
            Check(decision.Text == "Salvage", "Recuperar item pelo histórico");
            // Exercita a janela nativa sem exibir uma peça na tela do jogador.
            ui.Notice.Opacity = 0;
            var handle = new WindowInteropHelper(ui.MainWindow).Handle;
            ui.ShowNotice((Entrada)history.SelectedItem, handle, true);
            ui.ShowNotice((Entrada)history.SelectedItem, handle, false);
            Check(ui.Notice.IsVisible, "Abrir e atualizar o aviso");
            ui.Notice.Hide();
            ui.Notice.Opacity = 1;
            Check(((TextBlock)ui.Notice.FindName("Route")).Text == "Salvage", "Exibir destino no aviso");
            Check(!String.IsNullOrWhiteSpace(((TextBlock)ui.Notice.FindName("Price")).Text), "Preço no aviso");
            Draw(ui.Notice, 364, 198, "aviso", save);
            Draw(ui.MainWindow, 942, 715, "historico", save);
            Click(ui.View<Button>("Original"));
            Check(ui.View<TextBox>("Raw").Text.Replace("\r", "") == Prisma.Samples[1], "Abrir original");
            Draw(ui.MainWindow, 906, 649, "texto", save);
            Click(ui.View<Button>("Dismiss"));
            Click(ui.View<Button>("Settings"));
            ui.View<CheckBox>("Gold").IsChecked = true;
            Draw(ui.MainWindow, 942, 715, "ajustes", save);
            ui.View<TextBox>("League").Text = "/teste";
            Click(ui.View<Button>("Save"));
            Check(ui.View<Grid>("Dialog").Visibility == Visibility.Visible, "Rejeitar nome de liga inválido");
            ui.View<TextBox>("League").Text = "Standard";
            ui.View<CheckBox>("Pricing").IsChecked = false;
            Click(ui.View<Button>("Save"));
            Check(ui.View<Border>("QuotePanel").Visibility == Visibility.Collapsed, "Desligar cotação");
            Check(decision.Text == "NPC" && ui.View<TextBlock>("LeagueName").Text == "Standard",
                "Recalcular uma peça visível ao mudar a prioridade");
            Check(history.SelectedIndex == 2 && ((Entrada)history.SelectedItem).Destino == "NPC",
                "Atualizar também a entrada do histórico");
            history.SelectedIndex = 3;
            Check(decision.Text == "Trade", "Preservar Trade");
            Draw(ui.MainWindow, 760, 476, "compacta", save);
            ui.Receive("texto qualquer", IntPtr.Zero);
            Check(decision.Text == "Revisar" && history.Items.Count == 4 && history.SelectedIndex == -1 &&
                  ui.View<Button>("OpenTrade").Visibility == Visibility.Collapsed, "Remover decisão anterior");
            for (int n = 0; n < 35; n++) ui.Receive(Prisma.Samples[n % 4], IntPtr.Zero);
            Check(history.Items.Count == 30, "Limite do histórico");
            Click(ui.View<Button>("Clear"));
            Check(history.Items.Count == 0 && ui.View<TextBox>("Raw").Text == "" &&
                ((TextBlock)ui.Notice.FindName("Price")).Text == "", "Limpar histórico e aviso");
            Click(ui.View<Button>("Settings"));
            ui.View<CheckBox>("Pricing").IsChecked = true;
            Click(ui.View<Button>("Save"));
            atraso = new TaskCompletionSource<Cotacao>();
            ui.Receive(Prisma.Samples[0], IntPtr.Zero);
            var antiga = (Entrada)history.SelectedItem;
            var tarefa = atraso;
            atraso = null;
            ui.Receive(Prisma.Samples[4], IntPtr.Zero);
            string atual = ui.View<TextBlock>("Quote").Text;
            tarefa.SetResult(new Cotacao("antiga", "resposta fora de ordem"));
            var limite = DateTime.UtcNow.AddSeconds(3);
            while (antiga.Preco.Titulo != "antiga" && DateTime.UtcNow < limite)
            {
                System.Threading.Thread.Sleep(5);
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(delegate {}));
            }
            Check(antiga.Preco.Titulo == "antiga" && ui.View<TextBlock>("Quote").Text == atual,
                "Não mudar o preço de outra peça quando uma resposta atrasada chega");
            ui.MainWindow.Close();
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                MotorTests.Run();
                Console.WriteLine("Motor OK");
                TradeTests.Run();
                Console.WriteLine("Links do Trade OK");
                AtributosTests.Run();
                CatalogoTests.Run();
                MercadoTests.Run(Array.IndexOf(args, "--mercado") >= 0);
                Console.WriteLine("Cotações OK");
                Check(Windows.IsClient("Path of Exile 2", "PathOfExileSteam"), "Steam");
                Check(Windows.IsClient("Path of Exile 2", "PathOfExile"), "Cliente independente");
                Check(!Windows.IsClient("Path of Exile", "PathOfExileSteam"), "Ignorar PoE 1");
                Check(!Windows.IsClient("Path of Exile 2", "notepad"), "Ignorar outros apps");
                var gate = new Windows.CopyGate(7);
                Check(!gate.Accept(7, true, true, true), "Ignorar texto anterior à ativação");
                Check(!gate.Accept(8, false, true, true) && !gate.Accept(9, true, false, true), "Exigir Ctrl+C");
                Check(!gate.Accept(10, true, true, false), "Ignorar cópia com origem em outro app");
                Check(gate.Accept(11, true, true, true), "Aceitar cópia manual");
                Check(!gate.Accept(12, true, true, true), "Ignorar repetição com C pressionado");
                gate.Released();
                Check(!gate.Accept(11, true, true, true) && gate.Accept(13, true, true, true), "Exigir nova cópia");
                Console.WriteLine("Controle de cópias OK");
                new Application();
                Interface(args.Length > 0 && args[0] == "--previas");
                Console.WriteLine("Janelas, exemplos, histórico e ajustes OK");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }
    }
}
