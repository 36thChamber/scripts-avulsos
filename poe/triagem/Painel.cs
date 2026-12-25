// A sobreposição usa uma camada passiva de etiquetas e uma barra clicável
// independente, ambas sem tomar o foco. O mapa é efêmero, relativo à área
// cliente do jogo e só recebe itens que o jogador mandou copiar.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Triagem
{
    internal sealed class Painel : IDisposable
    {
        readonly Windows.Copies copias;
        internal Action AoAbrir;
        readonly Func<string> perfil;
        readonly Cliques cliques = new Cliques();
        readonly Controle controle = new Controle();
        readonly DispatcherTimer pulso = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(36) };
        readonly DispatcherTimer validade = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        readonly Canvas tela = new Canvas { ClipToBounds = true };
        readonly Dictionary<Marcacoes.Marca, Border> etiquetas = new Dictionary<Marcacoes.Marca, Border>();
        internal readonly Marcacoes Marcas = new Marcacoes();
        internal readonly Window Barra = Prisma.Load("Painel");
        internal readonly Window Camada;
        IntPtr jogo, foco, observada;
        bool modo, usarControle, anteriorF6, anteriorEsc, arrastou;
        Rect area;
        Matrix escala;
        Point deslocamento;
        Entrada ultima;
        string mensagem;

        T Ver<T>(string nome) where T: FrameworkElement { return (T)Barra.FindName(nome); }
        TextBlock Texto(string nome) { return Ver<TextBlock>(nome); }
        static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
        internal bool Aberto(IntPtr alvo) { return alvo != IntPtr.Zero && alvo == jogo && Barra.IsVisible; }

        internal Painel(Windows.Copies listener, Action<string, IntPtr, Point> aoReceber, Func<string> perfilAtivo)
        {
            copias = listener;
            perfil = perfilAtivo;
            Camada = new Window {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true,
                Background = Brushes.Transparent, Content = tela, IsHitTestVisible = false, Focusable = false,
                ShowInTaskbar = false, ShowActivated = false, Topmost = true
            };
            Camada.SourceInitialized += delegate { Windows.Passive(new WindowInteropHelper(Camada).Handle); };
            Barra.SourceInitialized += delegate { Windows.Barra(new WindowInteropHelper(Barra).Handle); };
            copias.Clicado = aoReceber;
            copias.SemResposta = delegate(Point posicao) { Fixar(null, posicao); };
            Ver<Button>("ClickMode").Click += delegate { Modo(!modo); };
            Ver<Button>("Exit").Click += delegate { Encerrar(); };
            Ver<Button>("Reset").Click += delegate { Limpar(); };
            var grip = Ver<DockPanel>("Grip");
            grip.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
                deslocamento = e.GetPosition(Barra);
                grip.CaptureMouse();
            };
            grip.MouseMove += delegate(object sender, MouseEventArgs e) {
                Point cursor;
                if (!grip.IsMouseCaptured || !Windows.Cursor(out cursor)) return;
                var p = escala.Transform(cursor);
                arrastou = true;
                Posicionar(p.X - deslocamento.X, p.Y - deslocamento.Y);
            };
            grip.MouseLeftButtonUp += delegate { grip.ReleaseMouseCapture(); };
            Marcas.Mudou += Desenhar;
            pulso.Tick += delegate { Observar(); };
            // Checa a idade em memória sem reler o jogo, o clipboard ou a rede.
            validade.Tick += delegate { if (Marcas.Quantidade > 0) Desenhar(); };
            Camada.SizeChanged += delegate { Desenhar(); };
            AtualizarAjuda();
            Desenhar();
        }

        internal void Habilitar(bool ativo, bool gamepad)
        {
            controle.Reset();
            usarControle = gamepad;
            foco = observada = IntPtr.Zero;
            if (ativo) pulso.Start();
            else { pulso.Stop(); Encerrar(); }
        }

        void Observar()
        {
            // Este relógio acompanha apenas foco, posição da janela e os
            // atalhos explícitos. Nenhum item é lido por tempo ou movimento.
            var frente = Windows.GetForegroundWindow();
            if (frente != observada)
            {
                observada = frente;
                if (Barra.IsVisible && frente != jogo) Ocultar();
                controle.Reset();
                foco = Windows.GameWindow(frente) ? frente : IntPtr.Zero;
                if (foco == IntPtr.Zero) return;
                anteriorF6 = Windows.GetAsyncKeyState(0x75) < 0;
                anteriorEsc = Windows.GetAsyncKeyState(0x1B) < 0;
                if (jogo == foco) Mostrar(foco);
                else if (jogo != IntPtr.Zero) Encerrar();
            }
            if (foco == IntPtr.Zero) return;
            bool f6 = Windows.GetAsyncKeyState(0x75) < 0, esc = Windows.GetAsyncKeyState(0x1B) < 0;
            bool alternar = f6 && !anteriorF6, sair = esc && !anteriorEsc;
            anteriorF6 = f6;
            anteriorEsc = esc;
            var comando = usarControle ? controle.Ler() : ComandoControle.Nenhum;
            if (sair && jogo != IntPtr.Zero) { Encerrar(); return; }
            if (alternar || comando == ComandoControle.Painel)
            {
                if (jogo != IntPtr.Zero) Encerrar(); else Mostrar(foco);
                return;
            }
            if (!Aberto(foco)) return;
            Rect atual;
            if (!Windows.Area(foco, out atual)) { Encerrar(); return; }
            if (area != atual) Ajustar(atual);
            if (comando == ComandoControle.Limpar) { Limpar(); return; }
            Point p;
            if (comando != ComandoControle.Nenhum && Windows.Cursor(out p))
                Acionar(p, comando == ComandoControle.Remover);
        }

        void Mostrar(IntPtr janela)
        {
            Rect ret;
            if (janela != Windows.GetForegroundWindow() || !Windows.GameWindow(janela) || !Windows.Area(janela, out ret)) return;
            Exibir(janela, ret);
        }

        // Isolar a composição WPF permite testar a posição e a troca de foco
        // com uma janela invisível, sem exigir o cliente nem ativar atalhos.
        internal void Exibir(IntPtr janela, Rect ret)
        {
            jogo = janela;
            if (AoAbrir != null) AoAbrir();
            var hwnd = new WindowInteropHelper(Camada).EnsureHandle();
            cliques.Etiquetas = hwnd;
            new WindowInteropHelper(Barra).EnsureHandle();
            escala = HwndSource.FromHwnd(hwnd).CompositionTarget.TransformFromDevice;
            Ajustar(ret);
            Camada.Show();
            Barra.Show();
            Barra.UpdateLayout();
            Posicionar(Barra.Left, Barra.Top);
            validade.Start();
            AtualizarAjuda();
            Desenhar();
        }

        void Ajustar(Rect ret)
        {
            if (!area.IsEmpty && area.Width > 0 && ret.Size != area.Size)
            {
                Modo(false);
                Limpar();
                arrastou = false;
                mensagem = "Tamanho da janela alterado. Faça novas marcações.";
            }
            var canto = escala.Transform(ret.TopLeft);
            var fim = escala.Transform(ret.BottomRight);
            double x = arrastou ? Barra.Left + canto.X - Camada.Left : fim.X - Barra.Width - 22;
            double y = arrastou ? Barra.Top + canto.Y - Camada.Top : canto.Y + 36;
            area = ret;
            Camada.Left = canto.X;
            Camada.Top = canto.Y;
            Camada.Width = fim.X - canto.X;
            Camada.Height = fim.Y - canto.Y;
            Posicionar(x, y);
            Desenhar();
        }

        void Posicionar(double x, double y)
        {
            Barra.Left = Math.Max(Camada.Left, Math.Min(x, Camada.Left + Camada.Width - Barra.Width));
            Barra.Top = Math.Max(Camada.Top, Math.Min(y, Camada.Top + Camada.Height - Math.Max(160, Barra.ActualHeight)));
        }

        void Modo(bool ativo)
        {
            copias.Cancelar();
            cliques.Desativar();
            modo = false;
            mensagem = null;
            if (ativo && Aberto(jogo))
            {
                modo = cliques.Ativar(jogo, delegate(int x, int y, bool apagar) {
                    Point ponto;
                    if (!modo) return;
                    if (Windows.PontoClicado(x, y, out ponto)) Acionar(ponto, apagar);
                    else Avisar("Mantenha o cursor sobre o item ao clicar.");
                });
                if (!modo) mensagem = "Clique indisponível. Use Ctrl+C sobre cada item.";
            }
            AtualizarAjuda();
            Desenhar();
        }

        void AtualizarAjuda()
        {
            var botao = Ver<Button>("ClickMode");
            botao.Content = modo ? "Pausar cliques" : "Cotar por clique";
            var cor = Prisma.ColorFor(modo ? "Craft" : "Trade");
            botao.Background = cor;
            Ver<Border>("Frame").BorderBrush = cor;
            Texto("Help").Text = (modo ? "CLIQUE ATIVO   ·   Esquerdo copia com Ctrl+C. Direito remove a marca." :
                "Ctrl+C fixa uma etiqueta. Cotar por clique envia um Ctrl+C por item.") +
                (usarControle ? "\nLB + ↑ painel   ·   → copiar   ·   ← remover   ·   ↓ limpar" :
                "\nLimpe ao trocar de aba, rolar ou mover itens. Arraste a barra pelo título.");
        }

        void Acionar(Point posicao, bool apagar)
        {
            if (!Aberto(jogo) || Windows.GetForegroundWindow() != jogo || !area.Contains(posicao)) return;
            if (apagar)
            {
                copias.Cancelar();
                var local = Camada.PointFromScreen(posicao);
                // Permitir o clique também nas bordas de um rótulo largo.
                foreach (var par in etiquetas.Reverse())
                {
                    var caixa = par.Value;
                    if (new Rect(Canvas.GetLeft(caixa), Canvas.GetTop(caixa), caixa.ActualWidth, caixa.ActualHeight).Contains(local))
                    {
                        local = new Point(par.Key.X, par.Key.Y);
                        break;
                    }
                }
                bool removida = Marcas.Remover(local.X, local.Y);
                if (ultima != null && !Marcas.Contem(ultima)) ultima = null;
                Avisar(removida ? "Etiqueta removida." : "Aponte para o centro de uma etiqueta.");
                return;
            }
            Avisar("Aguardando a cópia do item…");
            if (!copias.Copiar(jogo, posicao)) Avisar("Aguarde a cópia anterior, solte as teclas e tente de novo.");
        }

        internal void Fixar(Entrada entrada, Point posicao)
        {
            if (!Aberto(jogo) || !area.Contains(posicao)) return;
            Marcar(entrada, Camada.PointFromScreen(posicao));
        }

        internal void Marcar(Entrada entrada, Point p)
        {
            // Sem cópia confirmada, retirar do total a etiqueta que poderia
            // corresponder a outro item naquela posição.
            ultima = entrada;
            if (entrada == null)
            {
                Marcas.Remover(p.X, p.Y);
                Avisar("Sem cópia válida. Pare o cursor sobre o item e tente Ctrl+C.");
                return;
            }
            mensagem = null;
            Marcas.Fixar(p.X, p.Y, entrada);
        }

        internal void Avisar(string texto) { mensagem = texto; Desenhar(); }

        internal void Limpar()
        {
            copias.Cancelar();
            ultima = null;
            mensagem = null;
            Marcas.Limpar();
            Desenhar();
        }

        internal void Ocultar()
        {
            Modo(false);
            validade.Stop();
            if (Barra.IsVisible) Barra.Hide();
            if (Camada.IsVisible) Camada.Hide();
        }

        internal void Encerrar()
        {
            Ocultar();
            jogo = IntPtr.Zero;
            area = Rect.Empty;
            arrastou = false;
            Limpar();
        }

        // A janela de etiquetas é passiva. Atualizar só as etiquetas novas ou
        // alteradas e limitar as posições à área visível do cliente.
        internal void Desenhar()
        {
            var marcas = Marcas.Itens;
            foreach (var antiga in etiquetas.Keys.Except(marcas).ToArray())
            {
                tela.Children.Remove(etiquetas[antiga]);
                etiquetas.Remove(antiga);
            }
            foreach (var marca in marcas)
            {
                Border caixa;
                if (!etiquetas.TryGetValue(marca, out caixa))
                {
                    caixa = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(4,1,4,2),
                        Background = new SolidColorBrush(Color.FromArgb(240,11,17,25)),
                        BorderThickness = new Thickness(1), Child = new TextBlock {
                            FontSize = 11, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold
                        } };
                    etiquetas.Add(marca, caixa);
                    tela.Children.Add(caixa);
                }
                var rotulo = (TextBlock)caixa.Child;
                string texto = marca.Rotulo;
                string destino = texto == "Revisar" ? texto : marca.Entrada.Destino;
                if (rotulo.Text != texto || (string)rotulo.Tag != destino)
                {
                    rotulo.Text = texto;
                    rotulo.Tag = destino;
                    caixa.BorderBrush = rotulo.Foreground = marca.Entrada.Pendente ? Brushes.Silver : Prisma.ColorFor(destino);
                    caixa.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
                }
                Canvas.SetLeft(caixa, Math.Max(0, Math.Min(tela.ActualWidth - caixa.DesiredSize.Width, marca.X - caixa.DesiredSize.Width / 2)));
                Canvas.SetTop(caixa, Math.Max(0, Math.Min(tela.ActualHeight - caixa.DesiredSize.Height, marca.Y - caixa.DesiredSize.Height / 2)));
            }
            Texto("Profile").Text = perfil();
            Texto("Count").Text = Marcas.Quantidade + (Marcas.Quantidade == 1 ? " marcado" : " marcados") +
                "   ·   Parcial de " + Marcas.Cotados + (Marcas.Cotados == 1 ? " item" : " itens");
            Texto("Sum").Text = "≈ " + Marcas.TotalEx.ToString("#,0.##", Pt) + " ex";
            Texto("Detail").Text = mensagem ?? (ultima == null ? "Marque itens no baú ou no Ritual. Os preços ficam no lugar." :
                ultima.Titulo + (ultima.Preco != null && ultima.Preco.Vencida ? "   ·   Revisar   ·   Cotação vencida" :
                "   ·   " + ultima.Destino + (ultima.Preco == null ? "" : "   ·   " + ultima.Preco.TituloPara(ultima.Piso))));
        }

        public void Dispose()
        {
            pulso.Stop();
            Encerrar();
            cliques.Dispose();
            copias.Clicado = null;
            copias.SemResposta = null;
            Marcas.Mudou -= Desenhar;
            Camada.Close();
            Barra.Close();
        }
    }
}
