// Prisma mantém só o histórico recente na memória. A janela de aviso é
// independente da janela principal para funcionar mesmo com ela minimizada.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

[assembly: AssemblyTitle("Prisma")]
[assembly: AssemblyProduct("Prisma")]
[assembly: AssemblyDescription("Triagem local de itens do Path of Exile 2")]
[assembly: AssemblyVersion("0.7.0.0")]

namespace Triagem
{
    sealed class Entrada : INotifyPropertyChanged
    {
        internal string Texto;
        internal Resultado Item, Local;
        internal Cotacao Preco;
        internal bool Pendente;
        internal int Pedido;
        internal int Piso;
        public event PropertyChangedEventHandler PropertyChanged;
        internal void Atualizar(Cotacao preco, bool esperando, int piso)
        {
            Preco = preco;
            Piso = piso;
            Pendente = esperando;
            Item = Mercado.Exibir(Local, preco, esperando, piso);
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(""));
        }
        public string Titulo { get { return Item.Nome; } }
        public string Destino { get { return Item.Destino; } }
        public Brush Cor { get { return Prisma.ColorFor(Destino); } }
        public string Hora { get; private set; }
        internal Entrada(string text, Resultado result)
        {
            Texto = text;
            Item = Local = result;
            Hora = DateTime.Now.ToString("HH:mm:ss");
        }
    }

    sealed class Prisma
    {
        // Exemplos sintéticos. O mesmo motor avalia as cópias reais.
        internal static readonly string[] Samples = {
            "Classe do Item: Botas\nRaridade: Raro\nPassos da Brasa\nBotas de Couro\n--------\nEvasão: 248\n--------\n" +
                "Nível do Item: 81\n--------\nVelocidade de movimento aumentada em 30%\n+35% à resistência a dano de fogo\n" +
                "+102 de vida máxima\n+27% à resistência a dano de frio",
            "Item Class: Body Armours\nRarity: Normal\nSuperior Iron Cuirass\n--------\nQuality: +10% (augmented)\n" +
                "Armour: 126 (augmented)\n--------\nSockets: S S\n--------\nItem Level: 32",
            "Classe do Item: Luvas\nRaridade: Raro\nGarras de Cinza\nLuvas de Couro\n--------\nEvasão: 32\n--------\n" +
                "Nível do Item: 24\n--------\n+12 de vida máxima\n+8 de destreza\n+6% à resistência a dano de frio",
            "Item Class: Rings\nRarity: Rare\nAmethyst Ring\n--------\nItem Level: 78\n--------\nUnidentified (Tier 2)",
            "Classe do Item: Moedas Acumuláveis\nRaridade: Moeda\nOrbe Divino\n--------\nTamanho da Pilha: 3/10",
            "Item Class: Belts\nRarity: Unique\nHeadhunter\nHeavy Belt\n--------\nItem Level: 81",
            "Classe do Item: Botas\nRaridade: Raro\nPassos do Vento\nBotas de Couro\n--------\nEvasão: 248\n" +
                "--------\nEncaixes: S\n--------\nNível do Item: 83\n--------\n" +
                "{ Modificador de Prefixo \"Ligeiro\" }\nVelocidade de movimento aumentada em 30%\n" +
                "{ Modificador de Prefixo \"Vital\" }\n+102 de vida máxima\n" +
                "{ Modificador de Sufixo \"da Chama\" }\n+35% à resistência a dano de fogo\n" +
                "{ Modificador de Sufixo \"da Geada\" }\n+27% à resistência a dano de frio"
        };

        internal readonly Window MainWindow = Load("Prisma");
        internal readonly Window Notice = Load("Aviso");
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        internal readonly Perfis perfis;
        readonly string profilePath;
        bool saveFailed;
        readonly ListBox history;
        readonly CheckBox live;
        internal readonly Func<Resultado,string,string,Task<Cotacao>> consultar;
        internal bool pricing = true, gold;
        bool closed, noticeTest;
        Entrada noticeEntry;
        Windows.Copies copies;
        internal Painel Mapa;
        internal Bau Abas;
        Entrada current;
        int example;
        bool right, gamepad;
        int seconds = 5;
        internal string league = "Conquerors of Wraeclast";
        string tradeUrl;
        bool DialogOpen { get { return View<Grid>("Dialog").Visibility == Visibility.Visible; } }
        IntPtr Handle { get { return new WindowInteropHelper(MainWindow).Handle; } }

        internal static Window Load(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".xaml"))
                return (Window)XamlReader.Load(stream);
        }

        internal T View<T>(string name) where T : FrameworkElement { return (T)MainWindow.FindName(name); }
        TextBlock Label(string name) { return View<TextBlock>(name); }
        static Brush Paint(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }
        internal static Brush ColorFor(string route)
        {
            switch (route)
            {
                case "Trade": return Paint("#70E5BE");
                case "Salvage": return Paint("#89C5FF");
                case "NPC": return Paint("#FFC979");
                case "Guardar": return Paint("#90DDE3");
                case "Craft": return Paint("#FFA884");
                default: return Paint("#DCB0FF");
            }
        }

        // Cada destino tem texto e desenho próprio para não depender só da cor.
        static string Symbol(string route)
        {
            switch (route)
            {
                case "Trade": return "M56,60 H96 L85,49 M96,76 H56 L67,87";
                case "Guardar": return "M54,53 H98 V62 H54 Z M57,62 V86 H95 V62 M70,70 H82";
                case "Craft": return "M50,62 H102 V68 H93 Q83,69 83,78 L93,85 H61 L70,78 Q70,71 62,71 Q54,71 50,62 Z M79,39 L82,47 90,50 82,53 79,61 76,53 68,50 76,47 Z M57,51 L60,54 M97,46 L94,50";
                case "Salvage": return "M56,77 L80,53 M71,51 L80,45 99,64 91,72 74,55 Z M60,74 L65,79 54,90 49,85 Z M75,90 H99 M87,81 V76 M94,84 L99,79";
                case "NPC": return "M58,57 A18,7 0 1 0 94,57 A18,7 0 1 0 58,57 M58,57 V77 A18,7 0 0 0 94,77 V57 M58,67 A18,7 0 0 0 94,67";
                default: return "M49,68 Q76,35 103,68 Q76,101 49,68 Z M68,68 A8,8 0 1 1 84,68 A8,8 0 1 1 68,68";
            }
        }

        internal Prisma() : this(new Mercado().Consultar, System.IO.Path.Combine(Pacotes.Pasta, "perfis.json")) { }
        // Os testes usam um perfil isolado e nunca gravam nos ajustes do jogador.
        internal Prisma(Func<Resultado,string,string,Task<Cotacao>> quotes, string caminho = null)
        {
            consultar = quotes;
            profilePath = caminho;
            perfis = Perfis.Carregar(caminho);
            history = View<ListBox>("History");
            live = View<CheckBox>("Live");
            SetupProfiles();
            MainWindow.SourceInitialized += delegate {
                Windows.DarkTitle(Handle);
                copies = new Windows.Copies(Handle, Receive);
                Mapa = new Painel(copies, ReceberNoPonto, delegate {
                    return pricing ? Perfis.Nomes[perfis.Selecionado] + " · " + perfis.Piso + " ex" : "Sem cotação";
                });
                Mapa.AoAbrir = delegate { Notice.Hide(); };
            };
            MainWindow.Closing += delegate {
                closed = true;
                if (saveTimer.IsEnabled) SaveProfiles();
                if (Abas != null) Abas.Fechar();
                if (Mapa != null) Mapa.Dispose();
                if (copies != null) copies.Enable(false);
                timer.Stop();
                Notice.Close();
            };
            Notice.SourceInitialized += delegate { Windows.Passive(new WindowInteropHelper(Notice).Handle); };
            timer.Tick += delegate { timer.Stop(); Notice.Hide(); };
            live.Click += delegate {
                if (!copies.Enable(live.IsChecked == true))
                {
                    live.IsChecked = false;
                    MessageBox.Show(MainWindow, "Não foi possível ativar a triagem. Use Ctrl+V no Prisma.", "Prisma");
                }
                if (live.IsChecked != true) Notice.Hide();
                Mapa.Habilitar(live.IsChecked == true, gamepad);
                Status();
            };
            MainWindow.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (DialogOpen)
                {
                    if (e.Key == Key.Escape) { CloseDialog(); e.Handled = true; }
                    return;
                }
                if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    e.Handled = true;
                    if (!e.IsRepeat) Paste();
                }
            };
            View<Button>("Paste").Click += delegate { Paste(); };
            View<Button>("Stash").Click += delegate {
                if (Abas == null) Abas = new Bau(this);
                Abas.Abrir();
            };
            View<Button>("Preview").Click += delegate { ShowNotice(current, Handle, true); };
            View<Button>("Clear").Click += delegate {
                if (Mapa != null) Mapa.Limpar();
                history.Items.Clear();
                View<TextBox>("Raw").Clear();
                Notice.Hide();
                noticeEntry = null;
                PrepareNotice(null, false);
                ShowSample(0);
                UpdateCount();
            };
            View<Button>("OpenTrade").Click += delegate { Browse(); };
            View<Button>("Settings").Click += delegate { OpenDialog(true); };
            View<Button>("Original").Click += delegate { OpenDialog(false); };
            View<Button>("Dismiss").Click += delegate { CloseDialog(); };
            View<Button>("Save").Click += delegate { Apply(); };
            View<Button>("Examples").Click += delegate { ShowSample(0); };
            View<Slider>("Duration").ValueChanged += delegate { Label("Seconds").Text = View<Slider>("Duration").Value + " s"; };
            int number = 0;
            foreach (Button button in View<Panel>("SampleButtons").Children)
            {
                int n = number++;
                button.Click += delegate { ShowSample(n); };
            }
            history.SelectionChanged += delegate {
                var selection = history.SelectedItem as Entrada;
                if (selection != null) Display(selection, -1);
            };
            ShowSample(0);
            // A marca é desenhada com vetores da própria janela.
            var mark = View<FrameworkElement>("Mark");
            mark.Measure(new Size(35, 40));
            mark.Arrange(new Rect(0, 0, 35, 40));
            var icon = new RenderTargetBitmap(35, 40, 96, 96, PixelFormats.Pbgra32);
            icon.Render(mark);
            MainWindow.Icon = icon;
        }

        void SetupProfiles()
        {
            saveTimer.Tick += delegate { SaveProfiles(); };
            var panel = View<Panel>("Presets");
            for (int i = 0; i < panel.Children.Count; i++)
            {
                int idx = i;
                var button = (Button)panel.Children[i];
                var content = new StackPanel();
                content.Children.Add(new TextBlock { Text = Perfis.Nomes[i], TextAlignment = TextAlignment.Center });
                content.Children.Add(new TextBlock { FontSize = 12, TextAlignment = TextAlignment.Center });
                button.Content = content;
                button.Click += delegate {
                    perfis.Selecionar(idx);
                    ProfileChanged();
                };
            }
            var slider = View<Slider>("Minimum");
            slider.ValueChanged += delegate {
                int novo = (int)Math.Round(slider.Value);
                if (novo == perfis.Piso) return;
                perfis.Ajustar(novo);
                ProfileChanged();
            };
            View<Button>("Minus").Click += delegate { slider.Value--; };
            View<Button>("Plus").Click += delegate { slider.Value++; };
            View<Button>("ResetProfile").Click += delegate { perfis.Restaurar(); ProfileChanged(); };
            ProfileControls();
        }

        void ProfileControls()
        {
            int i = 0;
            foreach (Button button in View<Panel>("Presets").Children)
            {
                bool ativo = i == perfis.Selecionado;
                button.Background = ativo ? Paint("#70E5BE") : Paint("#222D3A");
                button.Foreground = ativo ? Paint("#0C2D26") : Paint("#D9E4F2");
                var valor = (TextBlock)((StackPanel)button.Content).Children[1];
                valor.Text = perfis.Valor(i) + " ex";
                valor.Foreground = ativo ? Paint("#184F42") : Paint("#AAB9C9");
                System.Windows.Automation.AutomationProperties.SetName(button,
                    Perfis.Nomes[i] + " · " + valor.Text + (ativo ? " · selecionado" : ""));
                i++;
            }
            View<Slider>("Minimum").Value = perfis.Piso;
            Label("Floor").Text = perfis.Piso + " ex";
            View<Button>("Minus").IsEnabled = perfis.Piso > 5;
            View<Button>("Plus").IsEnabled = perfis.Piso < 250;
        }

        void ProfileChanged()
        {
            ProfileControls();
            if (Abas != null) Abas.Atualizar();
            // Reaplicar só a regra de preço. Mantém a amostra original, inclusive
            // no histórico, sem refazer requisições enquanto o jogador arrasta.
            foreach (Entrada entry in history.Items)
                if (Mapa == null || !Mapa.Marcas.Contem(entry))
                    entry.Atualizar(entry.Preco, entry.Pendente, perfis.Piso);
            if (Mapa != null)
            {
                if (Mapa.Marcas.Quantidade == 0) Mapa.Desenhar();
                else Mapa.Marcas.Recalcular(perfis.Piso);
            }
            if (current != null && example >= 0) current.Atualizar(current.Preco, current.Pendente, perfis.Piso);
            Render(current, example);
            if (Notice.IsVisible && noticeEntry == current) PrepareNotice(current, noticeTest);
            else if (Notice.IsVisible) Notice.Hide();
            saveTimer.Stop();
            saveTimer.Start();
        }

        void SaveProfiles()
        {
            saveTimer.Stop();
            saveFailed = !perfis.Salvar(profilePath);
            Status();
        }

        void Status()
        {
            bool on = live.IsChecked == true;
            Label("FloorHint").ToolTip = pricing ? "O piso inclui o valor selecionado." :
                "Ative a cotação em Ajustes para aplicar o piso.";
            Label("FloorHint").Text = saveFailed ? "Perfil não salvo" : pricing ? "5 a 250 ex" : "Piso pausado";
            View<System.Windows.Shapes.Ellipse>("Dot").Fill = Paint(on ? "#70E5BE" : "#8593A8");
            Label("Status").Text = (on ? "Ctrl+C e F6 ativos no PoE 2" : "Modo manual") +
                (gold ? "   ·   Prioridade para ouro" : "") + (pricing ? "   ·   Cotação automática" : "   ·   Cotação desativada");
        }

        void ShowSample(int n)
        {
            history.SelectedIndex = -1;
            Display(new Entrada(Samples[n], Motor.Avaliar(Samples[n], gold)), n);
        }

        void Paste() { Receive(Windows.ReadOnce(Handle, null), IntPtr.Zero); }

        internal void Receive(string text, IntPtr game)
        {
            // Ctrl+C físico também marca itens, sem precisar ativar cliques.
            Point cursor;
            if (Mapa != null && Mapa.Aberto(game) && Windows.Cursor(out cursor))
                ReceberNoPonto(text, game, cursor);
            else Analisar(text, game, null);
        }

        internal void ReceberNoPonto(string text, IntPtr game, Point posicao)
        {
            if (Mapa != null && Mapa.Aberto(game)) Analisar(text, game, posicao);
        }

        void Analisar(string text, IntPtr game, Point? ponto)
        {
            if (DialogOpen) return;
            var result = Motor.Avaliar(text, gold);
            if (result == null)
            {
                // Não mostrar a indicação do item anterior para uma nova cópia inválida.
                history.SelectedIndex = -1;
                Display(null, -1);
            }
            else
            {
                var entry = new Entrada(text, result);
                if (history.Items.Count > 0 && ((Entrada)history.Items[0]).Texto == text)
                    history.Items.RemoveAt(0);
                history.Items.Insert(0, entry);
                if (history.Items.Count > 30) history.Items.RemoveAt(30);
                history.SelectedItem = entry;
                history.ScrollIntoView(entry);
                UpdateCount();
            }
            if (ponto.HasValue) Mapa.Fixar(current, ponto.Value);
            else if (game != IntPtr.Zero) ShowNotice(current, game, false);
            else Notice.Hide();
        }

        void UpdateCount()
        {
            int count = history.Items.Count;
            Label("Count").Text = "Histórico" + (count > 0 ? "  ·  " + count : "");
            Label("Empty").Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            View<Button>("Clear").IsEnabled = count > 0;
        }

        void Display(Entrada entry, int sample)
        {
            current = entry;
            example = sample;
            View<ScrollViewer>("DetailScroll").ScrollToTop();
            if (entry == null || !pricing)
            {
                if (entry != null) entry.Atualizar(null, false, perfis.Piso);
                Render(entry, sample);
                return;
            }
            // O usuário pode copiar outra peça, trocar a liga ou desativar
            // preços durante o pedido. A resposta só vale para esta versão.
            int pedido = ++entry.Pedido;
            var task = consultar(entry.Local, entry.Texto, league);
            Action concluir = delegate {
                Cotacao value;
                // A tarefa já terminou. Não expor detalhes internos de rede ao jogador.
                try { value = task.GetAwaiter().GetResult(); }
                catch (Exception) { value = new Cotacao("Sem cotação", "A consulta falhou. A triagem local continua disponível."); }
                if (closed || pedido != entry.Pedido || !pricing) return;
                entry.Atualizar(value, false, perfis.Piso);
                if (entry != current) return;
                Render(entry, sample);
                if (entry == noticeEntry && Notice.IsVisible) PrepareNotice(entry, noticeTest);
            };
            if (task.IsCompleted) { concluir(); return; }
            entry.Atualizar(new Cotacao("Consultando…", "O item é analisado neste computador."), true, perfis.Piso);
            Render(entry, sample);
            task.ContinueWith(delegate {
                if (!MainWindow.Dispatcher.HasShutdownStarted) MainWindow.Dispatcher.BeginInvoke(concluir);
            });
        }

        void Render(Entrada entry, int sample)
        {
            Status();
            var item = entry == null ? new Resultado {
                Destino = "Revisar", Nome = "Nenhum item reconhecido",
                Resumo = "Não foi possível ler uma peça completa.",
                Acao = "Passe o cursor sobre um item no PoE 2 e aperte Ctrl+C. Volte ao Prisma e use Ctrl+V.",
                Motivos = new List<string> { "Copie um único item em português ou inglês." }
            } : entry.Item;
            var accent = ColorFor(item.Destino);
            bool demo = sample >= 0;
            View<Border>("SampleBar").Visibility = demo ? Visibility.Visible : Visibility.Collapsed;
            View<Button>("Examples").Visibility = demo ? Visibility.Collapsed : Visibility.Visible;
            Label("Origin").Text = demo ? "EXEMPLO" : entry == null ? "CÓPIA INVÁLIDA" : "ITEM COPIADO    /    " + entry.Hora;
            int index = 0;
            foreach (Button button in View<Panel>("SampleButtons").Children)
            {
                bool active = index++ == sample;
                button.Background = active ? Paint("#354354") : Brushes.Transparent;
                button.Foreground = active ? Brushes.White : Paint("#B9C7D6");
            }
            var color = ((SolidColorBrush)accent).Color;
            var hero = View<Border>("Hero");
            hero.BorderBrush = new SolidColorBrush(Color.FromArgb(95, color.R, color.G, color.B));
            hero.Background = new LinearGradientBrush(Color.FromArgb(39, color.R, color.G, color.B),
                                                     Color.FromArgb(14, color.R, color.G, color.B), 0);
            View<Canvas>("Art").DataContext = accent;
            View<Path>("Symbol").Data = Geometry.Parse(Symbol(item.Destino));
            Label("Decision").Text = item.Destino;
            Label("Decision").Foreground = accent;
            Label("Summary").Text = item.Resumo;
            var vagas = item.Afixos;
            bool destacar = vagas != null && item.Destino != "Craft";
            Label("AffixInfo").Visibility = destacar ? Visibility.Visible : Visibility.Collapsed;
            Label("AffixInfo").Text = destacar ? vagas.Resumo : "";
            var quote = entry == null ? null : entry.Preco;
            View<Border>("QuotePanel").Visibility = quote == null ? Visibility.Collapsed : Visibility.Visible;
            bool simular = quote != null && quote.Confiavel && !String.IsNullOrEmpty(quote.Simulacoes);
            Label("Quote").Text = quote == null ? "" : (simular ? "Atual  " : "") + quote.TituloPara(perfis.Piso);
            View<StackPanel>("Scenarios").Visibility = simular ? Visibility.Visible : Visibility.Collapsed;
            Label("ScenarioPrices").Text = simular ? quote.Simulacoes : "";
            Label("Quote").Foreground = quote == null || quote.Fonte == null ? Paint("#B6C3D2") : accent;
            Label("QuoteSource").Text = quote == null ? "" : quote.Fonte;
            Label("QuoteInfo").Text = quote == null ? "" : quote.Detalhe;
            Label("ItemName").Text = item.Nome;
            Label("ItemName").ToolTip = item.Nome;
            var fields = new List<string> { item.Raridade, item.Base, item.Classe };
            if (item.Nivel > 0) fields.Add("Nível do item " + item.Nivel);
            if (item.Qualidade > 0) fields.Add(item.Qualidade + "% de qualidade");
            if (item.Encaixes > 0) fields.Add(item.Encaixes == 1 ? "1 encaixe" : item.Encaixes + " encaixes");
            Label("Attributes").Text = String.Join("   ·   ", fields.Where(s => !String.IsNullOrEmpty(s)));
            var reasons = View<Panel>("Reasons");
            reasons.Children.Clear();
            // O aviso compacto já resume os primeiros atributos. Não os repetir.
            foreach (var reason in item.Motivos.Where(m => !item.Resumo.Contains(m)))
                Reason(reason, accent);
            if (reasons.Children.Count == 0 && item.Destino == "Trade")
                Reason("Confira a base e os atributos principais em peças da mesma categoria.", accent);
            Label("Action").Text = item.Acao;
            View<Button>("Original").Visibility = entry == null ? Visibility.Collapsed : Visibility.Visible;
            tradeUrl = entry == null ? null : Trade.Url(item, entry.Texto, league);
            bool filters = tradeUrl != null && tradeUrl.Contains("?q=");
            Label("TradeLabel").Text = filters ? "Comparar no Trade" : "Abrir Trade da liga";
            View<Button>("OpenTrade").Visibility = entry == null ? Visibility.Collapsed : Visibility.Visible;
            Label("LeagueName").Text = entry == null ? "" : league;
            View<Button>("OpenTrade").ToolTip = filters ? "Abre uma busca parcial. Confira e ajuste os filtros no site." :
                                                         "Abre o site da liga sem filtros para esta peça.";
        }

        void Reason(string text, Brush brush)
        {
            var line = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            line.Children.Add(new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = brush,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 8, 11, 0) });
            line.Children.Add(new TextBlock { Text = text, Foreground = Paint("#DCE5EE"), LineHeight = 20, TextWrapping = TextWrapping.Wrap });
            View<Panel>("Reasons").Children.Add(line);
        }

        void Browse()
        {
            if (tradeUrl == null) return;
            try { Process.Start(new ProcessStartInfo(tradeUrl) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception)
            {
                MessageBox.Show(MainWindow, "Confira o navegador padrão do Windows ou use Shift + Alt + clique no jogo.", "Prisma");
            }
        }

        void PrepareNotice(Entrada entry, bool test)
        {
            var item = entry == null ? null : entry.Item;
            string title = item == null ? "Revisar" : item.Destino;
            var brush = ColorFor(title);
            ((Border)Notice.FindName("Card")).BorderBrush = brush;
            ((TextBlock)Notice.FindName("Route")).Foreground = brush;
            ((TextBlock)Notice.FindName("Route")).Text = title;
            string perfil = pricing ? Perfis.Nomes[perfis.Selecionado] + " · " + perfis.Piso + " ex" : "Sem cotação";
            ((TextBlock)Notice.FindName("Source")).Text = (test ? "TESTE   /   " : "") + perfil;
            ((TextBlock)Notice.FindName("Name")).Text = item == null ? "Cópia incompleta" : item.Nome;
            string complemento = item != null && item.Afixos != null && item.Afixos.Aberto &&
                item.Destino != "Craft" ? "\n" + item.Afixos.Resumo : "";
            ((TextBlock)Notice.FindName("Detail")).Text = item == null ? "Copie um item inteiro com Ctrl+C." :
                item.Resumo + complemento;
            var price = entry == null ? null : entry.Preco;
            ((StackPanel)Notice.FindName("Values")).Visibility = price == null ? Visibility.Collapsed : Visibility.Visible;
            ((TextBlock)Notice.FindName("Price")).Foreground = brush;
            ((TextBlock)Notice.FindName("Price")).Text = price == null ? "" :
                price.TituloPara(perfis.Piso) + (price.AltaDispersao ? " · alta dispersão" : "");
            ((TextBlock)Notice.FindName("Origin")).Text = price == null ? "" :
                (price.EstimativaRaro ? "Mediana de 10 anúncios · " : "") + price.Fonte;
        }

        internal void ShowNotice(Entrada entry, IntPtr reference, bool test)
        {
            timer.Stop();
            noticeEntry = entry;
            noticeTest = test;
            PrepareNotice(entry, test);
            new WindowInteropHelper(Notice).EnsureHandle();
            Windows.Position(Notice, reference, right);
            Notice.Show();
            timer.Interval = TimeSpan.FromSeconds(seconds);
            timer.Start();
        }

        void OpenDialog(bool settings)
        {
            if (Mapa != null) Mapa.Habilitar(false, false);
            if (copies != null) copies.Enable(false);
            Notice.Hide();
            View<Grid>("Page").IsEnabled = false;
            View<Grid>("Dialog").Visibility = Visibility.Visible;
            Label("Heading").Text = settings ? "Ajustes da sessão" : "Texto do item";
            View<ScrollViewer>("Preferences").Visibility = View<Button>("Save").Visibility =
                settings ? Visibility.Visible : Visibility.Collapsed;
            var raw = View<TextBox>("Raw");
            raw.Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
            if (!settings)
            {
                raw.Text = current.Texto;
                raw.ScrollToHome();
                View<Button>("Dismiss").Focus();
                return;
            }
            View<TextBox>("League").Text = league;
            Label("Validation").Text = "Use o nome em inglês, como Standard.";
            View<Slider>("Duration").Value = seconds;
            View<CheckBox>("Gold").IsChecked = gold;
            View<CheckBox>("Pricing").IsChecked = pricing;
            View<CheckBox>("Gamepad").IsChecked = gamepad;
            View<CheckBox>("Right").IsChecked = right;
            View<CheckBox>("Gold").Focus();
        }

        void CloseDialog()
        {
            View<Grid>("Dialog").Visibility = Visibility.Collapsed;
            View<Grid>("Page").IsEnabled = true;
            View<TextBox>("Raw").Clear();
            if (copies != null && !copies.Enable(live.IsChecked == true)) live.IsChecked = false;
            if (Mapa != null) Mapa.Habilitar(live.IsChecked == true, gamepad);
            Status();
            View<Button>("Paste").Focus();
        }

        void Apply()
        {
            var name = View<TextBox>("League").Text.Trim();
            if (Trade.Url(null, null, name).EndsWith("/"))
            {
                Label("Validation").Text = "Digite um nome de liga válido em inglês.";
                View<TextBox>("League").Focus();
                return;
            }
            bool mudouFonte = league != name || pricing != (View<CheckBox>("Pricing").IsChecked == true);
            bool mesmoMercado = !mudouFonte && pricing;
            league = name;
            seconds = (int)View<Slider>("Duration").Value;
            gold = View<CheckBox>("Gold").IsChecked == true;
            pricing = View<CheckBox>("Pricing").IsChecked == true;
            gamepad = View<CheckBox>("Gamepad").IsChecked == true;
            right = View<CheckBox>("Right").IsChecked == true;
            if (Abas != null)
            {
                if (mudouFonte) Abas.Limpar();
                else Abas.Atualizar();
            }
            // Recalcular a sessão inteira evita recomendar dois destinos para a
            // mesma peça depois que a prioridade do jogador muda.
            foreach (Entrada entry in history.Items)
            {
                if (!mesmoMercado) entry.Pedido++;
                entry.Local = Motor.Avaliar(entry.Texto, gold);
                // Ao trocar de liga, o histórico aguarda a seleção para consultar
                // os novos preços. Não aplicar o piso a valores da liga anterior.
                var preco = mesmoMercado ? entry.Preco : pricing ?
                    new Cotacao("Sem cotação", "Selecione a peça para consultar a liga atual.") : null;
                entry.Atualizar(preco, mesmoMercado && entry.Pendente, perfis.Piso);
            }
            if (example >= 0) ShowSample(example); else Display(current, -1);
            CloseDialog();
        }

        [STAThread]
        public static void Main()
        {
            // Duas instâncias ativas leriam a mesma cópia duas vezes.
            bool first;
            using (var instance = new System.Threading.Mutex(false, @"Local\Prisma.Triagem.PoE2", out first))
            {
                if (!first)
                {
                    MessageBox.Show("O Prisma já está aberto. Procure a janela na barra de tarefas.", "Prisma");
                    return;
                }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var ui = new Prisma();
                ui.MainWindow.Height = Math.Min(ui.MainWindow.Height, SystemParameters.WorkArea.Height);
                ui.MainWindow.Width = Math.Min(ui.MainWindow.Width, SystemParameters.WorkArea.Width);
                app.Run(ui.MainWindow);
            }
        }
    }
}
