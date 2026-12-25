// Atalhos opcionais da sobreposição. Ler o estado pelo XInput não bloqueia
// os botões no jogo, não move o cursor e não informa qual item está em foco.
using System;
using System.Runtime.InteropServices;

namespace Triagem
{
    internal enum ComandoControle { Nenhum, Painel, Cotar, Remover, Limpar }

    internal sealed class Controle
    {
        const int Portas = 4, LB = 0x0100, Direcional = 0x000F;
        enum Fase { AguardarSoltar, Pronto, DirecaoPressionada }
        readonly Fase[] fases = new Fase[Portas];
        readonly Func<int, int?> botoes;

        internal Controle() : this(new XInput().Ler) { }
        internal Controle(Func<int, int?> lerBotoes) { botoes = lerBotoes; }

        // Chamar ao desativar os atalhos ou perder o foco do jogo.
        internal void Reset()
        {
            Array.Clear(fases, 0, fases.Length);
        }

        internal ComandoControle Ler()
        {
            int combinacoes = 0;
            var comando = ComandoControle.Nenhum;
            for (int i = 0; i < Portas; ++i)
            {
                int? leitura = botoes(i);
                if (!leitura.HasValue)
                {
                    fases[i] = Fase.AguardarSoltar;
                    continue;
                }

                // Ignorar os dois bits reservados de XINPUT_GAMEPAD.wButtons.
                int atual = leitura.Value & 0xF3FF;
                if ((atual & LB) != 0 && (atual & Direcional) != 0) ++combinacoes;
                if (fases[i] == Fase.AguardarSoltar)
                {
                    if ((atual & (LB | Direcional)) == 0) fases[i] = Fase.Pronto;
                    continue;
                }
                if ((atual & Direcional) == 0)
                {
                    fases[i] = Fase.Pronto;
                    continue;
                }

                // A direção precisa ser nova. Uma diagonal ou outro botão
                // junto invalida o toque inteiro, inclusive ao soltar só um.
                if (fases[i] != Fase.Pronto) continue;
                fases[i] = Fase.DirecaoPressionada;
                switch (atual)
                {
                    case LB | 0x01: comando = ComandoControle.Painel; break;
                    case LB | 0x08: comando = ComandoControle.Cotar; break;
                    case LB | 0x04: comando = ComandoControle.Remover; break;
                    case LB | 0x02: comando = ComandoControle.Limpar; break;
                }
            }
            // Consumir as bordas de todos os controles mesmo em caso de empate.
            return combinacoes == 1 ? comando : ComandoControle.Nenhum;
        }

        sealed class XInput
        {
            // XINPUT_STATE tem um DWORD de sequência e 12 bytes de gamepad.
            // Reservar o tamanho completo, expondo apenas os botões digitais.
            [StructLayout(LayoutKind.Explicit, Size = 16)]
            struct Estado { [FieldOffset(4)] internal ushort Botoes; }

            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState", ExactSpelling = true)]
            static extern uint Atual(int indice, out Estado estado);

            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState", ExactSpelling = true)]
            static extern uint Legado(int indice, out Estado estado);

            int versao;
            readonly int?[] ausenteDesde = new int?[Portas];

            internal int? Ler(int indice)
            {
                // Evitar consultar portas vazias a cada ciclo do dispatcher.
                int agora = Environment.TickCount;
                int? ultima = ausenteDesde[indice];
                if (ultima.HasValue && unchecked((uint)(agora - ultima.Value)) < 2000u) return null;
                while (versao < 2)
                {
                    try
                    {
                        Estado estado;
                        uint erro = versao == 0 ? Atual(indice, out estado) : Legado(indice, out estado);
                        if (erro != 0)
                        {
                            ausenteDesde[indice] = agora;
                            return null;
                        }
                        ausenteDesde[indice] = null;
                        return estado.Botoes;
                    }
                    // Só tentar a DLL anterior quando a API não puder carregar.
                    catch (DllNotFoundException) { ++versao; }
                    catch (EntryPointNotFoundException) { ++versao; }
                    catch (BadImageFormatException) { ++versao; }
                }
                return null;
            }
        }
    }
}
