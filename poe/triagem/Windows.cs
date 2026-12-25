// O único sinal do jogo é uma cópia manual. Não há captura de tela, envio
// de teclas, leitura de memória, acesso a arquivos do jogo ou polling de texto.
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
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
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

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int Left, Top, Right, Bottom; }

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

        static bool GameWindow(IntPtr hwnd)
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

        // Só examina Ctrl e C quando o Windows avisa de uma cópia com o jogo
        // em foco. Aguarda soltar C para não reler durante a repetição de tecla.
        internal sealed class Copies
        {
            readonly IntPtr handle;
            readonly DispatcherTimer release = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            readonly Action<string, IntPtr> receive;
            CopyGate gate;
            bool active;
            static bool Pressed(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }

            internal Copies(IntPtr hwnd, Action<string, IntPtr> onCopy)
            {
                handle = hwnd;
                receive = onCopy;
                release.Tick += delegate {
                    if (!Pressed(0x43)) { gate.Released(); release.Stop(); }
                };
                HwndSource.FromHwnd(handle).AddHook(Notify);
            }

            internal bool Enable(bool enable)
            {
                if (active == enable) return true;
                if (!enable)
                {
                    active = false;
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
                if (!GameWindow(game)) return IntPtr.Zero;
                uint sequence = GetClipboardSequenceNumber();
                IntPtr origin = GetClipboardOwner();
                // Alguns clientes não informam uma janela proprietária. Nessas
                // cópias continuam obrigatórios o jogo em foco e Ctrl+C físico.
                bool sameOwner = origin == IntPtr.Zero || ProcessId(origin) == ProcessId(game);
                if (!gate.Accept(sequence, Pressed(0x11), Pressed(0x43), sameOwner)) return IntPtr.Zero;
                release.Start();
                string text = ReadOnce(handle, sequence);
                if (game == GetForegroundWindow()) receive(text, game);
                return IntPtr.Zero;
            }
        }
    }
}
