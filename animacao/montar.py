"""Monta os quadros do Blender, a música instrumental e as legendas em português."""

import argparse
from pathlib import Path
from shutil import which
from subprocess import run
from tempfile import TemporaryDirectory

# As duas citações curtas são trechos da Tradução do Novo Mundo (revisão de 2015).
# O diálogo é fictício. A indicação de possibilidade preserva o sentido do
# parágrafo 8 do estudo "Imite o exemplo dos anjos", de maio de 2025.
LEGENDAS = [
    (0.45, 3.69, "Numa visão, Daniel viu Jeová no seu trono.", "Daniel 7:9, 10"),
    (3.76, 6.42, "Jeová deu a Jesus um Reino.", "Daniel 7:13, 14"),
    (6.59, 9.94, "Jesus, nosso Rei, acompanha a nossa pregação.", ""),
    (10.06, 13.84, "“Eu estou com vocês todos os dias.”", "Mateus 28:20"),
    (14.12, 17.21, "Jeová também usa os anjos para nos ajudar.", "Apocalipse 14:6"),
    (17.3, 21.42, "Eles podem nos guiar até alguém que quer conhecer a Jeová.", ""),
    (21.58, 24.42, "Às vezes, tudo começa com uma pergunta.", ""),
    (24.56, 26.91, "— Como você está?", ""),
    (27.25, 31.64, "“Jeová está perto dos que têm coração quebrantado.”", "Salmo 34:18"),
]
ESTILO = """[Script Info]
ScriptType: v4.00+
PlayResX: 1280
PlayResY: 720
WrapStyle: 2
ScaledBorderAndShadow: yes

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Texto,Segoe UI Semibold,47,&H00FCFCFF,&H00FFFFFF,&H90180E05,&H990C0803,0,0,0,0,100,100,0,0,1,1.3,1.4,5,0,0,0,1
Style: Fonte,Segoe UI,28,&H0098DCFF,&H00FFFFFF,&HA0100A08,&H990C0803,-1,0,0,0,100,100,1.4,0,1,0.75,1,5,0,0,0,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""


def legendas():
    ass = ESTILO
    srt = ""
    for i, (inicio, fim, texto, ref) in enumerate(LEGENDAS, 1):
        if not (0 <= inicio < fim <= 32 and (i == 1 or LEGENDAS[i - 2][1] <= inicio)):
            raise ValueError(f"Tempo inválido na legenda {i}")
        duracao = f"0:00:{inicio:05.2f},0:00:{fim:05.2f}"
        tamanho = 41 if len(texto) > 53 else 44 if len(texto) > 46 else 47
        # No último plano, descemos o texto para deixar a Bíblia aberta à vista.
        y = 630 if i == len(LEGENDAS) else (611 if ref else 635)
        y_ref = 670 if i == len(LEGENDAS) else 658
        ass += (
            f"Dialogue: 0,{duracao},Texto,,0,0,0,,"
            rf"{{\pos(640,{y})\fs{tamanho}\fad(140,140)}}" + texto + "\n"
        )
        if ref:
            ass += (
                f"Dialogue: 1,{duracao},Fonte,,0,0,0,,"
                rf"{{\pos(640,{y_ref})\fad(140,140)}}" + ref.upper() + "\n"
            )
        tempo = f"00:00:{inicio:06.3f} --> 00:00:{fim:06.3f}".replace(".", ",")
        srt += f"{i}\n{tempo}\n{texto}\n" + (ref + "\n" if ref else "") + "\n"
    return ass, srt


def executar():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("quadros", type=Path)
    p.add_argument("musica", type=Path, help="WAV instrumental de 32 s")
    p.add_argument("saida", type=Path)
    p.add_argument("--fps", type=int, default=24)
    p.add_argument("--ganho", type=float, default=8.0, help="Ajuste de volume em dB")
    p.add_argument(
        "--previa", type=float, nargs="+", help="Confere apenas estes instantes, sem exportar MP4"
    )
    p.add_argument("--ffmpeg", default=which("ffmpeg"))
    args = p.parse_args()
    if not args.ffmpeg:
        import imageio_ffmpeg

        args.ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    saida = args.saida.resolve()
    saida.mkdir(parents=True, exist_ok=True)
    quadros = args.quadros.resolve()
    ff = [args.ffmpeg, "-hide_banner", "-loglevel", "error", "-y"]
    ass, srt = legendas()
    if args.fps < 2 or args.fps % 2:
        p.error("Use a mesma taxa par e positiva usada na renderização.")
    # A única fusão marca a mudança do espaço para a praça. Os seis quadros
    # de margem de cada lado (a 24 fps) preservam a duração e o sincronismo.
    margem = max(1, round(args.fps / 4))
    corte = 14 * args.fps
    transicao = (
        "[0:v]format=yuv444p,split=2[a][b];"
        f"[a]trim=end_frame={corte},setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop={margem}[ceu];"
        f"[b]trim=start_frame={corte},setpts=PTS-STARTPTS,tpad=start_mode=clone:start={margem}[rua];"
        f"[ceu][rua]xfade=transition=fade:duration={2 * margem / args.fps:.6f}:"
        f"offset={14 - margem / args.fps:.6f}[cenas];"
    )
    # Tudo é composto a 720p. O degradê azul-escuro permite ler as legendas
    # sobre a cena mais luminosa sem uma tarja opaca sobre a Bíblia aberta.
    base = (
        "[0:v]scale=1280:720:flags=lanczos,setsar=1,format=yuv444p,"
        "eq=contrast=1.035:saturation=1.105[filme];"
        f"gradients=s=1280x720:r={args.fps}:x0=0:y0=493:x1=0:y1=712:"
        "c0=0x071126@0:c1=0x071126@0.92:speed=0:duration=32,format=rgba[fundo];"
        "[filme][fundo]overlay=shortest=1:format=yuv444"
    )
    with TemporaryDirectory() as temp:
        (Path(temp) / "legendas.ass").write_text(ass, encoding="utf-8")
        if args.previa:
            for t in args.previa:
                nome = quadros / f"quadro-{1 + round(t * args.fps):04d}.png"
                grafico = base + f",setpts=PTS+{t}/TB,ass=legendas.ass,setpts=PTS-STARTPTS[v]"
                run(
                    ff
                    + [
                        "-i",
                        str(nome),
                        "-filter_complex",
                        grafico,
                        "-map",
                        "[v]",
                        "-frames:v",
                        "1",
                        str(saida / f"prova-{t:g}.png"),
                    ],
                    cwd=temp,
                    check=True,
                )
            return
        # Não aceitar buracos, truncamento silencioso ou sobras de outra taxa.
        for i in range(1, args.fps * 32 + 1):
            nome = quadros / f"quadro-{i:04d}.png"
            if not nome.is_file() or nome.stat().st_size < 1024:
                raise FileNotFoundError(f"Quadro ausente ou incompleto: {nome}")
        grafico = (
            transicao
            + base.replace("[0:v]", "[cenas]")
            + ",ass=legendas.ass,fade=t=in:st=0:d=0.48,fade=t=out:st=31.38:d=0.58,format=yuv420p[v]"
        )
        video = saida / "Não estamos sozinhos na pregação.mp4"
        run(
            ff
            + [
                "-xerror",
                "-framerate",
                str(args.fps),
                "-start_number",
                "1",
                "-i",
                str(quadros / "quadro-%04d.png"),
                "-i",
                str(args.musica.resolve()),
                "-filter_complex",
                grafico,
                "-map",
                "[v]",
                "-map",
                "1:a",
                "-af",
                f"volume={args.ganho}dB,afade=t=out:st=30:d=1.95,apad=whole_dur=32",
                "-t",
                "32",
                "-c:v",
                "libx264",
                "-preset",
                "medium",
                "-crf",
                "16",
                "-profile:v",
                "high",
                "-movflags",
                "+faststart",
                "-c:a",
                "aac",
                "-b:a",
                "224k",
                "-ar",
                "48000",
                "-metadata",
                "title=Não estamos sozinhos na pregação",
                "-metadata",
                "comment=Animação independente. Representação artística de relatos bíblicos.",
                str(video),
            ],
            cwd=temp,
            check=True,
        )
        (saida / "Legendas.srt").write_text(srt, encoding="utf-8-sig")
        # A decodificação integral confirma as duas faixas e a contagem final.
        resultado = run(
            ff
            + [
                "-xerror",
                "-i",
                str(video),
                "-map",
                "0:v:0",
                "-map",
                "0:a:0",
                "-progress",
                "pipe:1",
                "-nostats",
                "-f",
                "null",
                "-",
            ],
            check=True,
            text=True,
            capture_output=True,
        )
        contagens = [
            int(linha.split("=")[1])
            for linha in resultado.stdout.splitlines()
            if linha.startswith("frame=")
        ]
        if not contagens or contagens[-1] != 32 * args.fps:
            raise ValueError(f"Contagem de quadros inesperada: {contagens[-1:]}")
        print(f"Arquivo conferido: {video} ({contagens[-1]} quadros)")


if __name__ == "__main__":
    executar()
