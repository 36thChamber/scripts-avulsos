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

        // Fechar antes do temporizador de gravação e conferir a primeira
        // decisão da sessão seguinte, sem usar o diretório do jogador.
        static void Reabrir()
        {
            string caminho = Path.GetTempFileName();
            Func<Prisma> abrir = () => new Prisma((item, texto, liga) =>
                Task.FromResult(new Cotacao("≈ 75 ex", "Simulação", 75) { EstimativaRaro = true }), caminho);
            try
            {
                var primeira = abrir();
                Click((Button)primeira.View<Panel>("Presets").Children[2]);
                primeira.View<Slider>("Minimum").Value = 76;
                primeira.MainWindow.Close();
                var segunda = abrir();
                Check(segunda.View<Slider>("Minimum").Value == 76 && segunda.View<TextBlock>("Decision").Text == "NPC",
                    "Reabrir e aplicar o piso personalizado na primeira peça");
                Click(segunda.View<Button>("Minus"));
                Check(segunda.View<TextBlock>("Decision").Text == "Trade", "Incluir exatamente 75 ex ao reabrir");
                Click(segunda.View<Button>("ResetProfile"));
                Check(segunda.View<Slider>("Minimum").Value == 100 && segunda.View<TextBlock>("Decision").Text == "NPC",
                    "Restaurar o piso de Strict e reaplicar a decisão");
                segunda.MainWindow.Close();
            }
            finally { File.Delete(caminho); }
        }

        static void Interface(bool save)
        {
            TaskCompletionSource<Cotacao> atraso = null;
            int consultas = 0;
            var ui = new Prisma((item, original, liga) => {
                consultas++;
                if (atraso != null) return atraso.Task;
                int index = Array.IndexOf(Prisma.Samples, original);
                if (index < 0)
                {
                    if (item.Nome == "Sem preço") return Task.FromResult(new Cotacao("Sem cotação", "Teste sem preço."));
                    return Task.FromResult(new Cotacao("≈ 50 ex", "Teste do piso.", 50) {
                        EstimativaRaro = item.Raridade == "Raro", AltaDispersao = item.Nome == "Preço disperso"
                    });
                }
                Cotacao valor = liga != "Conquerors of Wraeclast" ? null : MercadoTests.AoVivo[index];
                if (valor == null && (index == 2 || index == 3))
                    valor = new Mercado().Obter(item, original, liga);
                return Task.FromResult(valor ?? new Cotacao(index == 1 ? "Materiais" : "≈ 110 ex",
                    "Exemplo de teste sem rede.", index == 1 ? (double?)null : 110) { Fonte = "Simulação", EstimativaRaro = index == 0 });
            });
            new WindowInteropHelper(ui.MainWindow).EnsureHandle();
            new WindowInteropHelper(ui.Notice).EnsureHandle();
            Reabrir();
            Check(!ui.Notice.ShowActivated && !ui.Notice.IsHitTestVisible && ui.Notice.Topmost, "Janela de aviso");
            Check(!ui.View<CheckBox>("Live").IsChecked.Value, "Iniciar sem ler a área de transferência");
            var history = ui.View<ListBox>("History");
            var samples = ui.View<Panel>("SampleButtons");
            var decision = ui.View<TextBlock>("Decision");
            var presets = ui.View<Panel>("Presets");
            var slider = ui.View<Slider>("Minimum");
            Check(slider.Value == 50 && ui.View<TextBlock>("Floor").Text == "50 ex", "Medium inicial");
            string[] routes = { "Trade", "Salvage", "NPC", "Revisar", "Trade", "Trade" };
            for (int i = 0; i < routes.Length; i++)
            {
                Click((Button)samples.Children[i]);
                string esperado = routes[i];
                var preco = MercadoTests.AoVivo[i];
                if (esperado == "Trade" && preco != null)
                {
                    if (!preco.Confiavel) esperado = "Revisar";
                    else if (preco.ValorEx < 50) esperado = i == 4 ? "Guardar" : "NPC";
                }
                Check(decision.Text == esperado, "Exemplo " + i + " deu " + decision.Text);
                Draw(ui.MainWindow, 942, 715, i < 4 ? routes[i] : i == 4 ? "pilha" : "unico", save);
                // Esta prévia precisa da cotação real do exemplo. Nunca usar
                // o valor fixo da simulação para ilustrar o mercado.
                if (save && i == 0 && preco != null && preco.Confiavel && preco.ValorEx < 250)
                {
                    int antes = consultas;
                    Click((Button)presets.Children[3]);
                    Check(decision.Text == "NPC", "Botas abaixo de Uber Strict");
                    Draw(ui.MainWindow, 942, 715, "abaixo", true);
                    Click((Button)presets.Children[1]);
                    Check(slider.Value == 50 && decision.Text == esperado && consultas == antes,
                        "Restaurar Medium após a prévia sem consultar novamente");
                }
            }
            // Conferir o exemplo de craft no perfil mais alto e manter a
            // estimativa da peça separada dos cenários no aviso do jogo.
            Click((Button)presets.Children[3]);
            Click((Button)samples.Children[6]);
            var estimativa = MercadoTests.AoVivo[6];
            string rota = estimativa == null ? "Craft" : !estimativa.Confiavel ? "Revisar" :
                estimativa.ValorEx >= 250 ? "Trade" : "Craft";
            Check(decision.Text == rota, "Contagem de afixos na tela principal");
            Draw(ui.MainWindow, 942, 715, "craft", save);
            ui.Notice.Opacity = 0;
            Click(ui.View<Button>("Preview"));
            Check(((TextBlock)ui.Notice.FindName("Route")).Text == rota &&
                ((TextBlock)ui.Notice.FindName("Detail")).Text.Contains("1 prefixo e 1 sufixo livres"),
                "Confirmar vagas no aviso");
            ui.Notice.Hide();
            ui.Notice.Opacity = 1;
            Draw(ui.Notice, 364, 220, "avisoCraft", save);
            int pedidos = consultas;
            Click((Button)presets.Children[1]);
            Check(consultas == pedidos, "Trocar o perfil reutiliza a cotação e os cenários");
            Draw(ui.MainWindow, 942, 715, "craftMedium", save);
            Click((Button)samples.Children[1]);
            Check(ui.View<StackPanel>("Scenarios").Visibility == Visibility.Collapsed &&
                ui.View<TextBlock>("AffixInfo").Visibility == Visibility.Collapsed &&
                ui.View<TextBlock>("ScenarioPrices").Text == "", "Limpar a simulação ao trocar o item");
            Check(history.Items.Count == 0, "Exemplos fora do histórico");
            if (save) Icon(ui);
            // Fixar o preço em 50 ex mesmo na suíte online. O mesmo resultado
            // deve acompanhar a seleção, o histórico e o aviso sem nova consulta.
            string botas = Prisma.Samples[0];
            ui.Receive(botas.Replace("Passos da Brasa", "Sem preço"), IntPtr.Zero);
            Check(decision.Text == "Revisar", "Não descartar uma peça sem preço");
            ui.Receive(botas.Replace("Passos da Brasa", "Preço disperso"), IntPtr.Zero);
            var dispersa = (Entrada)history.SelectedItem;
            Check(decision.Text == "Revisar", "Alta dispersão mesmo atingindo o piso");
            ui.Receive(Prisma.Samples[6].Replace("Passos do Vento", "Vento de Inverno"), IntPtr.Zero);
            var aberta = (Entrada)history.SelectedItem;
            Check(aberta.Destino == "Trade" && ui.View<TextBlock>("AffixInfo").Text.Contains("1 prefixo"),
                "Vagas visíveis mesmo no piso de Trade");
            ui.Receive(Prisma.Samples[4].Replace("3/10", "2/10"), IntPtr.Zero);
            var pilha = (Entrada)history.SelectedItem;
            Check(decision.Text == "Trade", "A pilha inteira atinge o piso");
            ui.Receive(botas.Replace("Passos da Brasa", "Sem material"), IntPtr.Zero);
            var anterior = (Entrada)history.SelectedItem;
            ui.Receive(botas.Replace("Evasão: 248", "Evasão: 248\n--------\nEncaixes: S"), IntPtr.Zero);
            var encaixe = (Entrada)history.SelectedItem;
            ui.Receive(botas.Replace("Evasão: 248", "Qualidade: +10%\nEvasão: 248"), IntPtr.Zero);
            var qualidade = (Entrada)history.SelectedItem;
            int iniciais = consultas;
            Check(decision.Text == "Trade" && anterior.Destino == "Trade" && encaixe.Destino == "Trade",
                "Trade no piso, mesmo com material recuperável");
            ui.Notice.Opacity = 0;
            ui.ShowNotice((Entrada)history.SelectedItem, new WindowInteropHelper(ui.MainWindow).Handle, true);
            Click(ui.View<Button>("Plus"));
            Check(slider.Value == 51 && decision.Text == "Salvage" && encaixe.Destino == "Salvage" &&
                anterior.Destino == "NPC", "Subir um ex e separar material de ouro no histórico");
            Check(pilha.Destino == "Guardar" && dispersa.Destino == "Revisar", "Guardar a moeda e proteger preços dispersos");
            Check(aberta.Destino == "Craft", "O histórico preserva a base aberta abaixo do piso");
            Check(((TextBlock)ui.Notice.FindName("Source")).Text.Contains("Medium · 51 ex") &&
                  ((TextBlock)ui.Notice.FindName("Route")).Text == "Salvage" &&
                  ((TextBlock)ui.Notice.FindName("Price")).Text.Contains("50 ex"), "Atualizar o aviso visível");
            ui.Notice.Hide();
            ui.Notice.Opacity = 1;
            Click((Button)presets.Children[0]);
            Check(slider.Value == 5 && decision.Text == "Trade" && !ui.View<Button>("Minus").IsEnabled, "Soft");
            Click((Button)presets.Children[2]);
            Check(slider.Value == 100 && decision.Text == "Salvage" && anterior.Destino == "NPC", "Strict");
            slider.Value = 49;
            Check(decision.Text == "Trade", "Personalizar Strict");
            Click((Button)presets.Children[3]);
            Check(slider.Value == 250 && decision.Text == "Salvage" && !ui.View<Button>("Plus").IsEnabled, "Uber Strict");
            Draw(ui.MainWindow, 942, 715, "uber", save);
            Click((Button)presets.Children[2]);
            Check(slider.Value == 49, "Lembrar Strict personalizado");
            Click(ui.View<Button>("ResetProfile"));
            Check(slider.Value == 100, "Restaurar apenas Strict");
            Click((Button)presets.Children[1]);
            Check(slider.Value == 51, "Preservar o ajuste de Medium");
            Click(ui.View<Button>("Minus"));
            Check(slider.Value == 50 && anterior.Destino == "Trade" && decision.Text == "Trade" &&
                encaixe.Destino == "Trade" && pilha.Destino == "Trade" && dispersa.Destino == "Revisar" &&
                consultas == iniciais, "Reusar as cotações ao trocar de perfil");
            Click((Button)presets.Children[2]);
            Click(ui.View<Button>("Settings"));
            ui.View<CheckBox>("Gold").IsChecked = true;
            Click(ui.View<Button>("Save"));
            Check(aberta.Destino == "Craft", "A preferência por ouro não desativa a proteção");
            Check(decision.Text == "NPC" && qualidade.Destino == "NPC" && encaixe.Destino == "NPC" &&
                pilha.Destino == "Guardar" && dispersa.Destino == "Revisar", "Priorizar ouro apenas para equipamentos elegíveis");
            Click(ui.View<Button>("Settings"));
            ui.View<CheckBox>("Gold").IsChecked = false;
            Click(ui.View<Button>("Save"));
            Check(decision.Text == "Salvage" && encaixe.Destino == "Salvage", "Voltar à prioridade por materiais");
            Click((Button)presets.Children[1]);
            Click(ui.View<Button>("Clear"));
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
            Check(ui.View<TextBlock>("FloorHint").Text == "Piso pausado", "Pausar piso sem preços");
            Check(decision.Text == "NPC" && ui.View<TextBlock>("LeagueName").Text == "Standard",
                "Recalcular uma peça visível ao mudar a prioridade");
            Check(history.SelectedIndex == 2 && ((Entrada)history.SelectedItem).Destino == "NPC",
                "Atualizar também a entrada do histórico");
            history.SelectedIndex = 3;
            Check(decision.Text == "Trade", "Preservar Trade");
            Draw(ui.MainWindow, 760, 476, "compacta", save);
            // Sem cotações, nem o maior piso deve alterar a triagem local.
            Click(ui.View<Button>("Settings"));
            ui.View<CheckBox>("Gold").IsChecked = false;
            Click(ui.View<Button>("Save"));
            int antesDoModoLocal = consultas;
            Click((Button)presets.Children[3]);
            for (int i = 0; i < 4; i++)
            {
                history.SelectedIndex = 3 - i;
                Check(decision.Text == routes[i], "Triagem local sem piso para o exemplo " + i);
            }
            Click((Button)presets.Children[1]);
            Check(consultas == antesDoModoLocal, "Sem consultas com os preços desligados");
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
            Check(antiga.Pendente && decision.Text == "Revisar", "Aguardar preço para indicar Trade");
            var tarefa = atraso;
            atraso = null;
            ui.Receive(Prisma.Samples[4], IntPtr.Zero);
            Click((Button)presets.Children[2]);
            string atual = ui.View<TextBlock>("Quote").Text;
            tarefa.SetResult(new Cotacao("antiga", "resposta fora de ordem", 60) { EstimativaRaro = true });
            var limite = DateTime.UtcNow.AddSeconds(3);
            while (antiga.Preco.Titulo != "antiga" && DateTime.UtcNow < limite)
            {
                System.Threading.Thread.Sleep(5);
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(delegate {}));
            }
            Check(antiga.Preco.Titulo == "antiga" && ui.View<TextBlock>("Quote").Text == atual,
                "Não mudar o preço de outra peça quando uma resposta atrasada chega");
            Check(!antiga.Pendente && antiga.Destino == "NPC", "Aplicar o novo piso à resposta atrasada");
            Click((Button)presets.Children[1]);
            Check(antiga.Destino == "Trade" && ui.View<TextBlock>("Quote").Text == atual,
                "Reaplicar Medium ao histórico sem mostrar a cotação de outra peça");
            ui.MainWindow.Close();
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                MotorTests.Run();
                Console.WriteLine("Motor OK");
                AfixosTests.Run();
                CraftTests.Run();
                Console.WriteLine("Afixos, nível, proteção e simulações de craft OK");
                TradeTests.Run();
                Console.WriteLine("Links do Trade OK");
                PerfisTests.Run();
                Console.WriteLine("Perfis, limites e persistência OK");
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
