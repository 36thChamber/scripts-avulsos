// Janela de avaliação em lote do Prisma. O histórico de cópias manuais
// permanece independente. Não publicar na grade uma busca cancelada ou de
// uma liga anterior, mesmo que a tarefa de rede termine mais tarde.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Triagem
{
    internal sealed class Bau
    {
        internal readonly Window Janela = Prisma.Load("Bau");
        readonly Prisma ui;
        readonly DispatcherTimer relogio = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        readonly ListBox lista;
        readonly ComboBox fontes, filtros;
        readonly CheckBox quad;
        readonly Dictionary<PecaAba,Border> blocos = new Dictionary<PecaAba,Border>();
        PecaAba destaque;
        static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
        static readonly string[] rotas = { "Todos", "Trade", "Craft", "Guardar", "Salvage", "NPC", "Revisar" };
        CancellationTokenSource operacao;
        List<Aba> abas;
        string origem;
        bool ajustando, encerrado;
        internal Aba Atual;
        internal Task Trabalho;
        internal T Ver<T>(string nome) where T : FrameworkElement { return (T)Janela.FindName(nome); }
        Button Botao(string nome) { return Ver<Button>(nome); }
        TextBlock Texto(string nome) { return Ver<TextBlock>(nome); }
        void Mostrar(string nome, bool visivel)
        {
            Ver<FrameworkElement>(nome).Visibility = visivel ? Visibility.Visible : Visibility.Collapsed;
        }

        sealed class Linha
        {
            internal PecaAba Peca;
            public string Nome { get { return Peca.Entrada.Titulo; } }
            public string Posicao { get { return Lote.Posicao(Peca); } }
            public string Destino { get { return Peca.Entrada.Destino; } }
            public Brush Cor { get { return Peca.Entrada.Cor; } }
            public string Preco
            {
                get
                {
                    var e = Peca.Entrada;
                    if (e.Preco == null || !e.Preco.Confiavel) return "—";
                    if (e.Preco.ValorEx < .01) return "<0,01 ex";
                    return e.Preco.ValorEx < e.Piso && e.Preco.ValorEx >= e.Piso - .005 ? "< " + e.Piso + " ex" :
                        e.Preco.ValorEx.Value.ToString("#,0.##",Pt) + " ex";
                }
            }
        }

        internal Bau(Prisma prisma)
        {
            ui = prisma;
            lista = Ver<ListBox>("Items");
            fontes = Ver<ComboBox>("Tabs");
            filtros = Ver<ComboBox>("Filter");
            quad = Ver<CheckBox>("Quad");
            filtros.ItemsSource = rotas;
            filtros.SelectedIndex = 0;
            Janela.SourceInitialized += delegate { Windows.DarkTitle(new WindowInteropHelper(Janela).Handle); };
            Janela.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (!encerrado) { e.Cancel = true; Voltar(); }
            };
            Janela.IsVisibleChanged += delegate {
                if (Janela.IsVisible) relogio.Start(); else relogio.Stop();
            };
            relogio.Tick += delegate {
                if (Atual != null && Atual.Pecas.Any(p => p.Entrada.Preco != null && p.Entrada.Preco.Vencida &&
                    p.Entrada.Destino != "Revisar" && p.Entrada.Preco.ValorEx.HasValue)) Atualizar();
            };
            Janela.PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e) {
                if (e.Key == System.Windows.Input.Key.Escape)
                {
                    if (operacao != null) Cancelar(); else Voltar();
                    e.Handled = true;
                }
            };
            Botao("Back").Click += delegate { Voltar(); };
            Botao("Cancel").Click += delegate { Cancelar(); };
            Botao("Clear").Click += delegate { Limpar(); };
            Botao("Reprice").Click += delegate { Recotar(); };
            Botao("Example").Click += delegate { Importar(Lote.Exemplo(), "Exemplo com itens fictícios."); };
            Botao("Import").Click += delegate {
                var arquivo = new OpenFileDialog { Title = "Escolha os arquivos da mesma exportação",
                    Filter = "Abas em JSON (*.json)|*.json", Multiselect = true, CheckFileExists = true };
                if (arquivo.ShowDialog(Janela) == true)
                {
                    var caminhos = arquivo.FileNames;
                    string liga = ui.league;
                    Iniciar(async (token, progresso) => {
                        var dados = await Task.Run(() => Lote.Arquivos(caminhos,liga),token);
                        return new Publica { Abas = dados, Aviso = "Exportação local. Revise a data e a cobertura dos arquivos." };
                    }, null);
                }
            };
            Botao("Public").Click += delegate {
                bool abrir = Ver<Border>("Online").Visibility != Visibility.Visible;
                Mostrar("Online", abrir);
                if (abrir) Ver<TextBox>("Account").Focus();
            };
            Ver<CheckBox>("Authorized").Click += delegate {
                Botao("Search").IsEnabled = Ver<CheckBox>("Authorized").IsChecked == true;
            };
            Botao("Search").Click += delegate {
                string conta = Ver<TextBox>("Account").Text.Trim(), nome = Ver<TextBox>("TabName").Text.Trim();
                if (nome.Length == 0) { Avisar("Preencha o nome da aba pública a cotar.",true); return; }
                bool autorizado = Ver<CheckBox>("Authorized").IsChecked == true;
                bool semPreco = Ver<CheckBox>("Unpriced").IsChecked == true;
                string liga = ui.league;
                Iniciar((token,p) => Publica.Buscar(conta,liga,semPreco,autorizado,token,p), nome);
            };
            Botao("OpenItem").Click += delegate {
                var linha = lista.SelectedItem as Linha;
                if (linha == null || linha.Peca.Entrada.Texto == null) return;
                Voltar();
                ui.Receive(linha.Peca.Entrada.Texto, IntPtr.Zero);
            };
            fontes.SelectionChanged += delegate {
                if (!ajustando && fontes.SelectedIndex >= 0) Recotar();
            };
            filtros.SelectionChanged += delegate { if (!ajustando && Atual != null) Listar(); };
            quad.Click += delegate { if (Atual != null) { Grade(); Preparar(); Selecionar(); } };
            lista.SelectionChanged += delegate { if (!ajustando) Selecionar(); };
            Limpar();
        }

        internal void Abrir()
        {
            Atualizar();
            if (!Janela.IsVisible)
            {
                Janela.Owner = ui.MainWindow;
                Janela.Height = Math.Min(Janela.Height,SystemParameters.WorkArea.Height);
                Janela.Width = Math.Min(Janela.Width,SystemParameters.WorkArea.Width);
                Janela.Show();
            }
            Janela.Activate();
        }

        void Voltar()
        {
            if (operacao != null) Cancelar();
            Ver<TextBox>("Account").Clear();
            Ver<CheckBox>("Authorized").IsChecked = false;
            Botao("Search").IsEnabled = false;
            Mostrar("Online",false);
            Janela.Hide();
        }

        internal void Fechar()
        {
            encerrado = true;
            relogio.Stop();
            Cancelar();
            Janela.Close();
        }

        void Avisar(string mensagem, bool alerta)
        {
            Texto("Status").Text = mensagem;
            Texto("Status").ToolTip = mensagem;
            Texto("Status").Foreground = alerta ? Prisma.ColorFor("NPC") : Brushes.LightSteelBlue;
        }

        void Ocupado(bool ativo)
        {
            Ver<StackPanel>("Sources").IsEnabled = !ativo;
            Ver<Border>("Online").IsEnabled = !ativo;
            Ver<DockPanel>("Controls").IsEnabled = !ativo;
            Mostrar("Cancel",ativo);
            Mostrar("Loading",ativo);
            Mostrar("Empty",!ativo && Atual == null);
            Mostrar("Results",!ativo && Atual != null);
        }

        void Cancelar()
        {
            if (operacao == null) return;
            var anterior = operacao;
            operacao = null;
            anterior.Cancel();
            Ocupado(false);
            Avisar("Cotação cancelada. Nenhum item foi adicionado ao histórico.",false);
        }

        void Descartar()
        {
            Atual = null;
            destaque = null;
            ui.Mapa.Preparar(null,12);
            blocos.Clear();
            Ver<Canvas>("GridItems").Children.Clear();
            lista.ItemsSource = null;
        }

        internal void Limpar()
        {
            Cancelar();
            Descartar();
            abas = null;
            fontes.ItemsSource = null;
            Mostrar("Controls",false);
            Ocupado(false);
            Ver<TextBox>("Account").Clear();
            Ver<TextBox>("TabName").Clear();
            Ver<CheckBox>("Authorized").IsChecked = false;
            Botao("Search").IsEnabled = false;
            Avisar("A cotação usa a liga e o perfil escolhidos na janela principal.",false);
            Atualizar();
        }

        internal void Importar(string json, string aviso)
        {
            string liga = ui.league;
            Iniciar(async (token, p) => {
                var dados = await Task.Run(() => Aba.Ler(json, liga), token);
                return new Publica { Abas = dados, Aviso = aviso };
            }, null);
        }

        void Recotar()
        {
            if (abas == null || fontes.SelectedIndex < 0) return;
            Iniciar(null,null);
        }

        void Iniciar(Func<CancellationToken,IProgress<string>,Task<Publica>> carregar, string nome)
        {
            Cancelar();
            Descartar();
            if (carregar != null)
            {
                abas = null;
                fontes.ItemsSource = null;
                Mostrar("Controls",false);
            }
            operacao = new CancellationTokenSource();
            Ocupado(true);
            Avisar("Lendo os itens da aba…",false);
            Trabalho = Executar(carregar,nome,operacao);
        }

        async Task Executar(Func<CancellationToken,IProgress<string>,Task<Publica>> carregar,
            string nome, CancellationTokenSource pedido)
        {
            try
            {
                var token = pedido.Token;
                if (carregar != null)
                {
                    var fonte = await carregar(token,new Progress<string>(s => {
                        if (pedido == operacao) Avisar(s,false);
                    }));
                    token.ThrowIfCancellationRequested();
                    if (fonte.Abas.Count == 0) { Avisar(fonte.Aviso,true); return; }
                    int indice = nome == null ? 0 : fonte.Abas.FindIndex(a => a.Nome == nome);
                    if (indice < 0)
                    {
                        Avisar("Aba não encontrada. Confira o nome, a liga e o filtro de preço. " + fonte.Aviso,true);
                        return;
                    }
                    abas = fonte.Abas;
                    origem = fonte.Aviso;
                    ajustando = true;
                    fontes.ItemsSource = abas.Select(a => a.Nome + "   ·   " + a.Pecas.Count).ToArray();
                    fontes.SelectedIndex = indice;
                    filtros.SelectedIndex = 0;
                    ajustando = false;
                    Mostrar("Controls",true);
                    Mostrar("Online",false);
                }
                var aba = abas[fontes.SelectedIndex];
                var liga = ui.league;
                bool ouro = ui.gold, precos = ui.pricing;
                int piso = ui.perfis.Piso;
                int total = aba.Pecas.Count;
                string andamento = "Cotando " + aba.Nome + "   ·   ";
                Avisar(andamento + total + " itens…",false);
                var progresso = new Progress<int>(n => {
                    if (pedido == operacao) Avisar(andamento + n + " de " + total,false);
                });
                var entradas = await Task.Run(() => Lote.Cotar(aba,liga,ouro,precos,piso,ui.consultar,token,progresso),token);
                token.ThrowIfCancellationRequested();
                if (pedido != operacao || liga != ui.league || precos != ui.pricing) return;
                for (int i = 0; i < entradas.Length; i++) aba.Pecas[i].Entrada = entradas[i];
                Atual = aba;
                quad.IsEnabled = aba.Lado != 24;
                quad.IsChecked = aba.Lado == 24;
                Atualizar();
            }
            catch (OperationCanceledException) { }
            catch (FormatException e) { if (pedido == operacao) Avisar(e.Message,true); }
            catch (InvalidOperationException e) { if (pedido == operacao) Avisar(e.Message,true); }
            catch (Exception) { if (pedido == operacao) Avisar("Não foi possível ler a aba. Confira o arquivo e tente novamente.",true); }
            finally
            {
                ajustando = false;
                if (pedido == operacao) { operacao = null; Ocupado(false); }
                pedido.Dispose();
            }
        }

        internal void Atualizar()
        {
            Texto("Profile").Text = ui.league + "   ·   " + (ui.pricing ?
                Perfis.Nomes[ui.perfis.Selecionado] + "   ·   " + ui.perfis.Piso + " ex" : "Cotação desativada");
            Texto("Tip").Text = "A grade aceita abas normais e quad. As posições começam em A1, no canto superior esquerdo.";
            if (Atual == null) return;
            Lote.Atualizar(Atual,ui.perfis.Piso,ui.gold);
            int cotados = Atual.Pecas.Count(p => Lote.Valor(p) > 0);
            int revisar = Atual.Pecas.Count(p => p.Entrada.Destino == "Revisar");
            double soma = Atual.Pecas.Sum(p => Lote.Valor(p));
            Texto("Count").Text = cotados + " de " + Atual.Pecas.Count + " cotados   ·   " + revisar + " para revisar";
            Texto("Sum").Text = cotados == 0 ? "Sem estimativa" : "≈ " + soma.ToString("#,0.##",Pt) + " ex";
            var vendas = Atual.Pecas.Where(p => p.Entrada.Destino == "Trade" && Lote.Valor(p) > 0).ToArray();
            Texto("Subtotal").Text = ui.pricing ? "Trade   ·   " + vendas.Length + " itens   ·   ≈ " +
                vendas.Sum(p => Lote.Valor(p)).ToString("#,0.##",Pt) + " ex" +
                (Atual.SemPosicao > 0 ? "   ·   " + Atual.SemPosicao + " sem posição" : "") : "Cotação desativada";
            Texto("Sum").ToolTip = "Soma dos preços confiáveis das peças, inclusive abaixo do piso. Exclui materiais e melhorias hipotéticas.";
            Texto("Tip").Text = "Com Triagem no jogo ativa, abra a mesma aba e use F6 → Ver aba. Confira a posição antes de descartar.";
            Avisar(origem + (ui.pricing ? "" : " Somente análise local. Ative a cotação nos Ajustes."),!ui.pricing ||
                origem.IndexOf("parcial",StringComparison.OrdinalIgnoreCase) >= 0);
            Grade();
            Listar();
            Preparar();
        }

        int Lado { get { return quad.IsChecked == true ? 24 : 12; } }
        void Preparar() { ui.Mapa.Preparar(Atual,Lado); }

        void Grade()
        {
            var tela = Ver<Canvas>("GridItems");
            tela.Children.Clear();
            blocos.Clear();
            double passo = tela.Width / Lado;
            var borda = new SolidColorBrush(Color.FromRgb(34,45,59));
            for (int i = 0; i <= Lado; i++)
            {
                double q = i * passo;
                tela.Children.Add(new System.Windows.Shapes.Line { X1=q, X2=q, Y2=tela.Height, Stroke=borda });
                tela.Children.Add(new System.Windows.Shapes.Line { Y1=q, Y2=q, X2=tela.Width, Stroke=borda });
            }
            foreach (var p in Atual.Pecas.Where(x => x.Posicionada))
            {
                var e = p.Entrada;
                var ret = Lote.Espaco(p,Lado,new Rect(0,0,tela.Width,tela.Height));
                var cor = ((SolidColorBrush)e.Cor).Color;
                var marca = new Marcacoes.Marca(0,0,e);
                var texto = new TextBlock { Text=marca.Rotulo, FontWeight=FontWeights.SemiBold, Foreground=e.Cor, FontSize=12 };
                var caixa = new Border { Width=ret.Width-3, Height=ret.Height-3, BorderThickness=new Thickness(1),
                    CornerRadius=new CornerRadius(4), BorderBrush=e.Cor,
                    Background=new SolidColorBrush(Color.FromArgb(33,cor.R,cor.G,cor.B)),
                    Child=new Viewbox { StretchDirection=StretchDirection.DownOnly, Child=texto, Margin=new Thickness(2) },
                    Cursor=System.Windows.Input.Cursors.Hand, ToolTip=Lote.Posicao(p) + " · " + e.Titulo + " · " + e.Destino };
                Canvas.SetLeft(caixa,ret.X+1.5);
                Canvas.SetTop(caixa,ret.Y+1.5);
                caixa.MouseLeftButtonDown += delegate {
                    if (filtros.SelectedIndex != 0) filtros.SelectedIndex = 0;
                    lista.SelectedItem = lista.Items.Cast<Linha>().FirstOrDefault(x => x.Peca == p);
                    if (lista.SelectedItem != null) lista.ScrollIntoView(lista.SelectedItem);
                };
                blocos.Add(p,caixa);
                tela.Children.Add(caixa);
            }
        }

        void Listar()
        {
            string filtro = filtros.SelectedItem as string;
            var dados = Atual.Pecas.Where(p => filtro == "Todos" || p.Entrada.Destino == filtro)
                .OrderByDescending(p => Lote.Valor(p)).ThenBy(p => p.Y).ThenBy(p => p.X)
                .Select(p => new Linha { Peca = p }).ToList();
            Texto("Title").Text = "Itens da aba   ·   " + dados.Count;
            lista.ItemsSource = dados;
            if (dados.Count > 0) lista.SelectedIndex = 0;
            Selecionar();
        }

        void Selecionar()
        {
            var linha = lista.SelectedItem as Linha;
            var e = linha == null ? null : linha.Peca.Entrada;
            Border caixa;
            if (destaque != null && blocos.TryGetValue(destaque,out caixa)) caixa.BorderBrush = destaque.Entrada.Cor;
            destaque = linha == null ? null : linha.Peca;
            if (destaque != null && blocos.TryGetValue(destaque,out caixa)) caixa.BorderBrush = Brushes.White;
            Texto("Selection").Text = e == null ? "Nenhum item no filtro" : linha.Posicao + "   ·   " + e.Titulo;
            Texto("Reason").Text = e == null ? "" : e.Item.Resumo +
                (e.Preco == null ? "" : "   ·   " + e.Preco.TituloPara(e.Piso));
            Texto("Reason").ToolTip = e == null ? null : e.Item.Acao;
            Botao("OpenItem").IsEnabled = e != null && e.Texto != null;
        }
    }
}
