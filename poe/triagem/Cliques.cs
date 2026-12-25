// Captura temporária e explícita do modo de cotação do baú. Não lê a tela
// nem a área de transferência. O jogo continua recebendo o movimento do mouse.
using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Triagem
{
    internal sealed class Cliques : IDisposable
    {
        const int WH_MOUSE_LL = 14, GA_ROOT = 2;
        const int Esquerdo = 0x201, SoltarEsquerdo = 0x202, DuploEsquerdo = 0x203;
        const int Direito = 0x204, SoltarDireito = 0x205, DuploDireito = 0x206;
        const int Injetado = 1 | 2; // LLMHF_INJECTED e LLMHF_LOWER_IL_INJECTED
        static readonly IntPtr Consumido = new IntPtr(1);

        [StructLayout(LayoutKind.Sequential)]
        struct Ponto { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        struct Retangulo { public int X1, Y1, X2, Y2; }
        delegate IntPtr Procedimento(int codigo, IntPtr mensagem, IntPtr dados);

        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowsHookExW")]
        static extern IntPtr SetWindowsHookEx(int tipo, Procedimento proc, IntPtr modulo, uint thread);
        [DllImport("user32.dll", SetLastError = true)] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int codigo, IntPtr msg, IntPtr dados);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string nome);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr janela, int tipo);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr janela, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Ponto ponto);
        [DllImport("user32.dll")] static extern IntPtr GetCapture();
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr janela, ref Ponto ponto);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr janela, out Retangulo area);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr contexto);

        // Uma instância por ativação. Só guarda quais dos dois botões foram
        // pressionados, sem histórico de coordenadas ou eventos de outros apps.
        internal enum Acao { Passar, Bloquear, Cotar, Remover }
        internal sealed class Filtro
        {
            int pressionados;

            internal static bool Botao(int msg) { return msg >= Esquerdo && msg <= DuploDireito; }

            internal Acao Decidir(int msg, int flags, bool noJogo)
            {
                if (!Botao(msg) || (flags & Injetado) != 0) return Acao.Passar;
                int bit = msg >= Direito ? 2 : 1;
                bool soltar = msg == SoltarEsquerdo || msg == SoltarDireito;
                bool jaPressionado = (pressionados & bit) != 0;
                if (soltar || !noJogo) pressionados &= ~bit;
                if (!noJogo) return Acao.Passar;
                // Bloqueia também o UP isolado sobre o jogo. Um duplo clique
                // pode ser DOWN/UP/DOWN/UP ou trazer DBLCLK no segundo DOWN.
                if (soltar || jaPressionado) return Acao.Bloquear;
                pressionados |= bit;
                return bit == 1 ? Acao.Cotar : Acao.Remover;
            }
        }

        readonly Dispatcher fila = Dispatcher.CurrentDispatcher;
        readonly Procedimento procedimento;
        IntPtr hook, alvo;
        internal IntPtr Etiquetas;
        uint processo;
        Filtro filtro;
        Action<int, int, bool> resposta;
        bool encerrado;

        internal Cliques() { procedimento = Interceptar; }

        internal bool Ativar(IntPtr jogo, Action<int, int, bool> aoClicar)
        {
            fila.VerifyAccess();
            Desativar();
            if (encerrado || hook != IntPtr.Zero || fila.HasShutdownStarted || aoClicar == null ||
                jogo == IntPtr.Zero || jogo != Windows.GetForegroundWindow() || !Windows.GameWindow(jogo) ||
                GetAncestor(jogo, GA_ROOT) != jogo || GetWindowThreadProcessId(jogo, out processo) == 0)
                return false;
            // Recusa o modo se não houver como comparar pixels físicos em
            // monitores com escalas distintas. Nunca altera o DPI da janela WPF.
            try
            {
                IntPtr anterior = SetThreadDpiAwarenessContext(new IntPtr(-3)); // PER_MONITOR_AWARE
                if (anterior == IntPtr.Zero) return false;
                SetThreadDpiAwarenessContext(anterior);
            }
            catch (EntryPointNotFoundException) { return false; }
            IntPtr modulo = GetModuleHandle(null);
            if (modulo == IntPtr.Zero) return false;
            hook = SetWindowsHookEx(WH_MOUSE_LL, procedimento, modulo, 0);
            if (hook == IntPtr.Zero) return false;
            alvo = jogo;
            filtro = new Filtro();
            resposta = aoClicar;
            // Mantém o delegate vivo até a remoção do hook, inclusive no
            // encerramento do dispatcher antes de fechar a janela.
            fila.ShutdownStarted += Encerrar;
            return true;
        }

        bool EmFoco()
        {
            uint pid;
            return alvo != IntPtr.Zero && Windows.GetForegroundWindow() == alvo &&
                GetWindowThreadProcessId(alvo, out pid) != 0 && pid == processo;
        }

        bool NoCliente(Ponto ponto)
        {
            // A barra sem ativação continua clicável. Respeita também uma
            // captura WPF iniciada na barra e arrastada para cima da grade.
            if (GetCapture() != IntPtr.Zero) return false;
            IntPtr anterior = SetThreadDpiAwarenessContext(new IntPtr(-3));
            if (anterior == IntPtr.Zero) return false;
            try
            {
                IntPtr janela = WindowFromPoint(ponto);
                Retangulo area;
                // WindowFromPoint pode devolver a própria etiqueta passiva.
                // A barra interativa do Prisma continua fora dessa condição.
                return janela != IntPtr.Zero && (janela == Etiquetas || GetAncestor(janela, GA_ROOT) == alvo) &&
                    GetClientRect(alvo, out area) && ScreenToClient(alvo, ref ponto) &&
                    ponto.X >= area.X1 && ponto.X < area.X2 && ponto.Y >= area.Y1 && ponto.Y < area.Y2;
            }
            finally { SetThreadDpiAwarenessContext(anterior); }
        }

        IntPtr Interceptar(int codigo, IntPtr mensagem, IntPtr dados)
        {
            int msg = unchecked((int)mensagem.ToInt64());
            if (codigo == 0 && filtro != null && Filtro.Botao(msg) && EmFoco())
            {
                // MSLLHOOKSTRUCT começa com POINT, mouseData e flags, com
                // os mesmos deslocamentos em x86 e x64. Não lemos movimentos.
                int flags = Marshal.ReadInt32(dados, 12);
                if ((flags & Injetado) == 0)
                {
                    var ponto = new Ponto { X = Marshal.ReadInt32(dados), Y = Marshal.ReadInt32(dados, 4) };
                    Filtro sessao = filtro;
                    Acao acao = sessao.Decidir(msg, flags, NoCliente(ponto));
                    if (acao == Acao.Bloquear) return Consumido;
                    if (acao != Acao.Passar)
                    {
                        Agendar(sessao, ponto, acao == Acao.Remover);
                        return Consumido;
                    }
                }
            }
            return CallNextHookEx(IntPtr.Zero, codigo, mensagem, dados);
        }

        void Agendar(Filtro sessao, Ponto ponto, bool direito)
        {
            try
            {
                fila.BeginInvoke(DispatcherPriority.Input, new Action(delegate {
                    if (filtro == sessao && EmFoco() && NoCliente(ponto))
                        resposta(ponto.X, ponto.Y, direito);
                }));
            }
            catch (InvalidOperationException) { } // Fechamento durante a notificação.
        }

        internal void Desativar()
        {
            fila.VerifyAccess();
            filtro = null;
            resposta = null;
            alvo = IntPtr.Zero;
            // Se o Windows já descartou o hook por timeout, o identificador
            // ficou inválido. Em outra falha, mantenha o delegate vivo e
            // inerte e tente novamente ao encerrar, sem instalar um segundo.
            const int identificadorInvalido = 1404; // ERROR_INVALID_HOOK_HANDLE
            if (hook != IntPtr.Zero && (UnhookWindowsHookEx(hook) ||
                Marshal.GetLastWin32Error() == identificadorInvalido))
            {
                hook = IntPtr.Zero;
                fila.ShutdownStarted -= Encerrar;
            }
        }

        void Encerrar(object sender, EventArgs e) { Dispose(); }
        public void Dispose() { Desativar(); encerrado = true; }
    }
}
