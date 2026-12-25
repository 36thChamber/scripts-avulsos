// Só a ação manual do jogador autoriza uma leitura. O painel F6 pode pedir
// uma única cópia (Ctrl+C) por clique explícito. Não lê tela ou memória.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Triagem
{
    static class Windows
    {
        [DllImport("user32.dll")] internal static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder data, int max);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr memory);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int key);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int key, int style);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int value, int size);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Bounds rect);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out Bounds rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref Ponto ponto);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Ponto ponto);
        [DllImport("user32.dll")] static extern bool GetPhysicalCursorPos(out Ponto ponto);
        [DllImport("user32.dll")] static extern uint SendInput(uint count, Tecla[] inputs, int tamanho);

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct Ponto { public int X, Y; }

        // INPUT usa o tamanho da união que inclui MOUSEINPUT. O Prisma é x64.
        [StructLayout(LayoutKind.Explicit, Size=40)]
        struct Tecla
        {
            [FieldOffset(0)] public uint Tipo;
            [FieldOffset(8)] public ushort Codigo;
            [FieldOffset(12)] public uint Flags;
            public Tecla(ushort codigo, bool soltar)
            {
                Tipo = 1;
                Codigo = codigo;
                Flags = soltar ? 2u : 0u;
            }
        }

        internal static bool Area(IntPtr jogo, out Rect area)
        {
            area = Rect.Empty;
            Bounds b;
            Ponto p = new Ponto();
            if (!GetClientRect(jogo, out b) || !ClientToScreen(jogo, ref p) || b.Right < 320 || b.Bottom < 200)
                return false;
            area = new Rect(p.X, p.Y, b.Right, b.Bottom);
            return true;
        }

        internal static bool Cursor(out Point ponto)
        {
            Ponto p;
            bool ok = GetCursorPos(out p);
            ponto = new Point(p.X, p.Y);
            return ok;
        }

        // WH_MOUSE_LL informa pixels físicos. Verificar o ponto original e
        // usar o espaço de coordenadas do WPF mesmo com escalas distintas.
        internal static bool PontoClicado(int x, int y, out Point ponto)
        {
            Ponto atual;
            return Cursor(out ponto) && GetPhysicalCursorPos(out atual) &&
                (new Point(atual.X, atual.Y) - new Point(x, y)).Length <= 10;
        }

        // Barra clicável sem ativar a janela nem tirar o foco do cliente.
        internal static void Barra(IntPtr hwnd)
        {
            SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x08000000 | 0x80);
            HwndSource.FromHwnd(hwnd).AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) {
                if (msg != 0x21) return IntPtr.Zero; // WM_MOUSEACTIVATE
                handled = true;
                return new IntPtr(3); // MA_NOACTIVATE
            });
        }

        internal static void DarkTitle(IntPtr hwnd)
        {
            // Em versões antigas do Windows, a moldura mantém a cor do sistema.
            int active = 1;
            DwmSetWindowAttribute(hwnd, 20, ref active, 4);
        }

        internal static void Passive(IntPtr hwnd)
        {
            const int extendedStyle = -20;
            const int noActivate = 0x08000000, transparent = 0x20, toolWindow = 0x80;
            SetWindowLong(hwnd, extendedStyle, GetWindowLong(hwnd, extendedStyle) | noActivate | transparent | toolWindow);
        }

        internal static void Position(Window notice, IntPtr reference, bool right)
        {
            var screen = System.Windows.Forms.Screen.FromHandle(reference).WorkingArea;
            var source = HwndSource.FromHwnd(new WindowInteropHelper(notice).Handle);
            var transform = source.CompositionTarget.TransformFromDevice;
            Bounds rect;
            // Um jogo em janela pode ocupar só parte da tela. A prévia usa o monitor.
            if (reference != GetForegroundWindow() || !GameWindow(reference) || !GetWindowRect(reference, out rect)
                || rect.Right - rect.Left < 450)
                rect = new Bounds { Left = screen.Left, Top = screen.Top, Right = screen.Right };
            double x = right ? Math.Min(rect.Right, screen.Right) : Math.Max(rect.Left, screen.Left);
            var corner = transform.Transform(new Point(x, Math.Max(screen.Top, rect.Top)));
            notice.Left = corner.X + (right ? -notice.Width - 26 : 26);
            notice.Top = corner.Y + 52;
        }

        static int ProcessId(IntPtr hwnd)
        {
            int pid;
            GetWindowThreadProcessId(hwnd, out pid);
            return pid;
        }

        internal static bool IsClient(string title, string name)
        {
            return title == "Path of Exile 2" &&
                   Regex.IsMatch(name, @"^PathOfExile2?(?:_x64)?(?:Steam|EGS|Epic)?(?:_x64)?$",
                       RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        internal static bool GameWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            var title = new StringBuilder(100);
            GetWindowText(hwnd, title, title.Capacity);
            if (title.ToString() != "Path of Exile 2") return false;
            try
            {
                using (var process = Process.GetProcessById(ProcessId(hwnd)))
                    return IsClient(title.ToString(), process.ProcessName);
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        // Captura única, somente texto Unicode e limitada ao tamanho de um item.
        // Validar a sequência com a área aberta evita analisar uma troca posterior.
        internal static string ReadOnce(IntPtr owner, uint? sequence)
        {
            if (!OpenClipboard(owner)) return null;
            try
            {
                if (sequence.HasValue && sequence.Value != GetClipboardSequenceNumber()) return null;
                IntPtr data = GetClipboardData(13); // CF_UNICODETEXT
                if (data == IntPtr.Zero) return null;
                ulong bytes = GlobalSize(data).ToUInt64();
                if (bytes < 2 || bytes > 65536) return null;
                IntPtr pointer = GlobalLock(data);
                if (pointer == IntPtr.Zero) return null;
                try
                {
                    var raw = Marshal.PtrToStringUni(pointer, (int)bytes / 2);
                    int end = raw.IndexOf('\0');
                    return end >= 0 ? raw.Substring(0, end) : raw;
                }
                finally { GlobalUnlock(data); }
            }
            finally { CloseClipboard(); }
        }

        // Separar o controle de repetição permite testar cópias rápidas sem
        // enviar teclas ou colocar dados na área de transferência de ninguém.
        internal sealed class CopyGate
        {
            uint last;
            bool waiting;
            internal CopyGate(uint current) { last = current; }
            internal void Released() { waiting = false; }
            internal bool Accept(uint sequence, bool ctrl, bool c, bool sameOwner)
            {
                if (waiting || last == sequence || !ctrl || !c || !sameOwner) return false;
                last = sequence;
                waiting = true;
                return true;
            }
        }

        // Conservar o ponto do clique até chegar UMA notificação de atualização.
        // Não ler o texto anterior se o jogo ignorar Ctrl+C. O prazo apenas
        // cancela o pedido, sem enviar teclas nem tentar ler de novo.
        internal sealed class Pedido
        {
            internal const int PrazoMs = 650;
            internal int Inicio;
            internal IntPtr Jogo;
            internal uint Antes;
            internal Point Ponto;
            internal bool Ativo { get { return Jogo != IntPtr.Zero; } }
            internal void Cancelar() { Jogo = IntPtr.Zero; }
            internal bool Consumir(IntPtr atual, uint sequencia, bool origem, int agora, Point cursor)
            {
                // O dispatcher pode estar ocupado e atrasar o temporizador.
                bool ok = Ativo && Jogo == atual && Antes != sequencia && origem &&
                    unchecked((uint)(agora - Inicio)) < PrazoMs && (cursor - Ponto).Length <= 10;
                Cancelar();
                return ok;
            }
        }

        internal sealed class Copies
        {
            readonly IntPtr handle;
            readonly DispatcherTimer release = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            readonly Action<string, IntPtr> receive;
            readonly DispatcherTimer prazo = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Pedido.PrazoMs) };
            readonly Pedido pedido = new Pedido();
            internal Action<string, IntPtr, Point> Clicado;
            internal Action<Point> SemResposta;
            CopyGate gate;
            bool active;
            static bool Pressed(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }

            internal Copies(IntPtr hwnd, Action<string, IntPtr> onCopy)
            {
                handle = hwnd;
                receive = onCopy;
                prazo.Tick += delegate {
                    Cancelar();
                    if (SemResposta != null) SemResposta(pedido.Ponto);
                };
                release.Tick += delegate {
                    if (!Pressed(0x43)) { gate.Released(); release.Stop(); }
                };
                HwndSource.FromHwnd(handle).AddHook(Notify);
            }

            internal void Cancelar()
            {
                prazo.Stop();
                pedido.Cancelar();
            }

            internal bool Copiar(IntPtr jogo, Point tela)
            {
                if (!active || pedido.Ativo || release.IsEnabled || Clicado == null ||
                    !GameWindow(jogo) || GetForegroundWindow() != jogo || Pressed(0x43) ||
                    Pressed(0x10) || Pressed(0x11) || Pressed(0x12) || Pressed(0x5B) || Pressed(0x5C)) return false;
                Point atual;
                if (!Cursor(out atual) || (atual - tela).Length > 10) return false;
                pedido.Jogo = jogo;
                pedido.Inicio = Environment.TickCount;
                pedido.Ponto = tela;
                pedido.Antes = GetClipboardSequenceNumber();
                var teclas = new[] { new Tecla(0x11, false), new Tecla(0x43, false),
                    new Tecla(0x43, true), new Tecla(0x11, true) };
                prazo.Start();
                int tamanho = Marshal.SizeOf(typeof(Tecla));
                uint enviadas = GetForegroundWindow() == jogo ? SendInput(4, teclas, tamanho) : 0;
                if (enviadas == 4) return true;
                Cancelar();
                // Em envio parcial, soltar só as teclas que ficaram abaixadas.
                // Nunca repetir o comando de cópia.
                if (enviadas > 0)
                {
                    var soltar = enviadas == 2 ? new[] { teclas[2], teclas[3] } : new[] { teclas[3] };
                    SendInput((uint)soltar.Length, soltar, tamanho);
                }
                return false;
            }

            internal bool Enable(bool enable)
            {
                if (active == enable) return true;
                if (!enable)
                {
                    active = false;
                    Cancelar();
                    release.Stop();
                    RemoveClipboardFormatListener(handle);
                    return true;
                }
                gate = new CopyGate(GetClipboardSequenceNumber());
                active = AddClipboardFormatListener(handle);
                return active;
            }

            IntPtr Notify(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
            {
                const int clipboardUpdate = 0x031D;
                if (!active || message != clipboardUpdate || release.IsEnabled) return IntPtr.Zero;
                IntPtr game = GetForegroundWindow();
                if (!GameWindow(game)) { Cancelar(); return IntPtr.Zero; }
                uint sequence = GetClipboardSequenceNumber();
                IntPtr origin = GetClipboardOwner();
                // Alguns clientes não informam a janela proprietária. Exigir
                // sempre cliente em foco e gesto de cópia ou pedido pendente.
                bool sameOwner = origin == IntPtr.Zero || ProcessId(origin) == ProcessId(game);
                if (pedido.Ativo)
                {
                    prazo.Stop();
                    Point cursor;
                    bool origemValida = Cursor(out cursor) && sameOwner;
                    if (!pedido.Consumir(game, sequence, origemValida, Environment.TickCount, cursor))
                    {
                        if (SemResposta != null) SemResposta(pedido.Ponto);
                        return IntPtr.Zero;
                    }
                    gate = new CopyGate(sequence);
                    release.Start();
                    string copia = ReadOnce(handle, sequence);
                    if (game == GetForegroundWindow() && Clicado != null) Clicado(copia, game, pedido.Ponto);
                    return IntPtr.Zero;
                }
                if (!gate.Accept(sequence, Pressed(0x11), Pressed(0x43), sameOwner)) return IntPtr.Zero;
                release.Start();
                string text = ReadOnce(handle, sequence);
                if (game == GetForegroundWindow()) receive(text, game);
                return IntPtr.Zero;
            }
        }
    }
}
