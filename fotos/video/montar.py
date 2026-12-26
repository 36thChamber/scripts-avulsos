"""Monta o vídeo, a legenda SRT e um manifesto de conferência quadro a quadro."""
import argparse
import json
import re
import subprocess
from collections import Counter
from pathlib import Path

import cv2 as cv
import imageio_ffmpeg
import numpy as np
from PIL import Image

from quadros import W, H, aviso, faixa, montar

FPS = 30
FF = imageio_ffmpeg.get_ffmpeg_exe()
MEIA = 7  # meia duração de cada dissolvência em quadros


def q(segundos):
    return round(segundos * FPS)


def ler_config(arquivo):
    config = json.loads(arquivo.read_text(encoding="utf-8-sig"))
    fontes = [n for c in config["cenas"] for n in c.get("fotos", [])]
    pasta = Path(config["pasta"])
    reais = [p.name for p in pasta.iterdir() if p.suffix.lower() in (".jpg", ".jpeg", ".png", ".webp")]
    if not fontes or Counter(fontes) != Counter(reais):
        raise ValueError("Cada foto da pasta deve aparecer uma única vez no plano.")
    if config["cenas"][0]["tipo"] != "texto" or config["cenas"][0]["inicio"] != 0:
        raise ValueError("A sequência musical precisa abrir com um cartão de texto no tempo zero.")
    if any(c["tipo"] == "texto" and len(c.get("fotos", [])) > 1 for c in config["cenas"]):
        raise ValueError("O cartão de texto comporta apenas uma foto.")
    return config


def sem_indicacoes(linha):
    """Os colchetes do roteiro marcam sons ou indicações de quem fala."""
    linhas = (re.sub(r"\[[^\]]*\]", "", parte).strip() for parte in linha.splitlines())
    return "\n".join(parte for parte in linhas if parte)


def linha_do_tempo(plano, so_falas=False):
    cap = cv.VideoCapture(plano["video"])
    try:
        taxa = cap.get(cv.CAP_PROP_FPS)
        total = cap.get(cv.CAP_PROP_FRAME_COUNT)
        if not cap.isOpened() or not taxa or total <= 0:
            raise ValueError("Clipe falado sem duração válida.")
        duracao = q(total/taxa)
    finally:
        cap.release()
    fala = q(plano["inicio_video"])
    som = fala + duracao
    fim = som + q(plano["duracao_trilha"])
    cenas = [{"tipo": "abertura", "a": 0}, {"tipo": "fala", "a": fala}]
    cenas.extend({**c, "a": som+q(c["inicio"])} for c in plano["cenas"])
    for i, c in enumerate(cenas):
        c["b"] = cenas[i+1]["a"] if i+1 < len(cenas) else fim
        if c["b"] - c["a"] < FPS:
            raise ValueError("Tome pelo menos um segundo por cena e confira a ordem dos tempos.")
    legendas = []
    if not so_falas:
        legendas.append({"inicio": q(.32), "fim": min(fala-3, q(3.15)), "texto": plano["musica"][0]})
    for ini, end, linha in plano["legendas"]:
        if so_falas:
            linha = sem_indicacoes(linha)
            if not linha:
                continue
        if (q(ini) < 0 or q(end) > duracao or q(ini) >= q(end)
                or (legendas and q(ini) + fala < legendas[-1]["fim"])):
            raise ValueError(f"Tempos inválidos na legenda: {linha}")
        legendas.append({"inicio": fala+q(ini), "fim": fala+q(end), "texto": linha})
    if not so_falas:
        legendas.append({"inicio": som+q(.24), "fim": min(cenas[2]["b"]-MEIA, som+q(3.43)),
                         "texto": plano["musica"][1]})
    return cenas, {"fps": FPS, "frames": fim, "fotos": [], "legendas": legendas,
                   "inicio_video": fala, "inicio_musica": som, "so_falas": so_falas}


def tempo(n):
    s, ms = divmod(round(n*1000/FPS), 1000)
    m, s = divmod(s, 60)
    h, m = divmod(m, 60)
    return f"{h:02}:{m:02}:{s:02},{ms:03}"


def escrever_legendas(legendas, arquivo):
    partes = [f"{i}\n{tempo(l['inicio'])} --> {tempo(l['fim'])}\n{l['texto']}\n"
              for i, l in enumerate(legendas, 1)]
    arquivo.write_text("\n".join(partes), encoding="utf-8-sig")


def suave(t):
    x = max(0., min(t, 1.))
    return x*x*(3.-2.*x)


def camera(cena, i, n):
    # A ampliação máxima usa só o espaço da moldura. Nenhum pixel da foto sai da tela.
    t = suave((n-cena["a"]+MEIA)/(cena["b"]-cena["a"]+2*MEIA))
    zoom = .032 if cena["tipo"] == "fotos" else .018
    return 1.0 + zoom * (t if i % 2 == 0 else 1-t)


def posicao(caixa, z):
    x, y, w, h = caixa
    return [round((x-W/2)*z+W/2), round((y-H/2)*z+H/2), round(w*z), round(h*z)]


def preparar(plano, cena, i, manifesto):
    img, caixas = montar(plano, cena)
    meio = (cena["a"]+cena["b"])//2
    for nome, caixa in caixas:
        for n in (cena["a"]-MEIA, cena["b"]+MEIA):
            x, y, w, h = posicao(caixa, camera(cena, i, n))
            if min(x, y, W-x-w, H-y-h) < 16:
                raise ValueError(f"Sem margem segura para {nome}.")
        manifesto["fotos"].append({"nome": nome, "frame": meio,
                                  "caixa": posicao(caixa, camera(cena, i, meio))})
    return np.array(img)


def animar(img, cena, i, n, manifesto):
    z = camera(cena, i, n)
    m = cv.getRotationMatrix2D((W/2, H/2), 0, z)
    quadro = cv.warpAffine(img, m, (W, H), flags=cv.INTER_CUBIC)
    if i in (0, 2) and not manifesto.get("so_falas"):
        l = manifesto["legendas"][0 if i == 0 else -1]
        if l["inicio"] <= n < l["fim"]:
            x = 82 if i == 0 else 922
            quadro[889:961, x:x+842] = aviso(l["texto"])
    return quadro


def clipe(plano, cena, manifesto, amostra=False):
    # A barra usa espaço próprio incluso no 16:9. O vídeo inteiro cabe acima.
    cfg = "fps=30,scale=1600:900:force_original_aspect_ratio=decrease:flags=lanczos,"
    cfg += "pad=1600:900:(ow-iw)/2:(oh-ih)/2:color=0x061f35,setsar=1,tpad=stop_mode=clone:stop_duration=0.2"
    total = cena["b"]-cena["a"]
    # A reportagem também usa este enquadramento para trechos horizontais.
    busca = ["-ss", str(cena["origem"]/FPS)] if cena.get("origem") else []
    cmd = [FF, "-v", "error", *busca, "-i", plano["video"], "-an", "-vf", cfg,
           "-frames:v", str(min(100, total) if amostra else total), "-pix_fmt", "rgb24",
           "-f", "rawvideo", "pipe:1"]
    # Filtrar pelo intervalo preserva a primeira e a última fala sem avisos musicais.
    falas = [l for l in manifesto["legendas"] if cena["a"] <= l["inicio"] < cena["b"]]
    faixas = {s: faixa(s) for s in [""]+[l["texto"] for l in falas]}
    base = np.empty((H, W, 3), dtype=np.uint8)
    base[:900] = [6, 31, 53]
    base[:900, 155:160] = base[:900, 1760:1765] = [31, 70, 91]
    with subprocess.Popen(cmd, stdout=subprocess.PIPE) as proc:
        try:
            for n in range(cena["a"], cena["a"] + (min(total, 100) if amostra else total)):
                buf = proc.stdout.read(1600*900*3)
                if len(buf) != 1600*900*3:
                    raise RuntimeError("A leitura do clipe terminou antes do previsto.")
                base[:900, 160:1760] = np.frombuffer(buf, np.uint8).reshape(900, 1600, 3)
                leg = next((l["texto"] for l in falas
                            if l["inicio"] <= n < l["fim"]), "")
                base[900:] = faixas[leg]
                yield base.copy()
        finally:
            proc.stdout.close()
        if proc.wait():
            raise RuntimeError("O decodificador encerrou com erro.")


def gerar(plano, cenas, manifesto, enviar):
    anterior = None
    for i, cena in enumerate(cenas):
        a, b = cena["a"], cena["b"]
        print(f"{i+1}/{len(cenas)} {cena['tipo']}  {tempo(a)}", flush=True)
        inicio = a if i in (0, 1, 2) else a-MEIA
        ultimo = i == len(cenas)-1
        fim = b if ultimo or i < 2 else b-MEIA
        if i == 1:
            quadros = clipe(plano, cena, manifesto)
        else:
            img = preparar(plano, cena, i, manifesto)
            quadros = (animar(img, cena, i, n, manifesto) for n in range(inicio, fim))
        for n, atual in enumerate(quadros, inicio):
            if i == 0 and n < 14:
                atual = cv.convertScaleAbs(atual, alpha=suave(n/14))
            if i and n < a+(10 if i <= 2 else MEIA):
                # Dissolve entre fotos. Nas extremidades do clipe usa só tempo de respiro.
                if i <= 2:
                    t = suave((n-a+1)/10)
                    velho = anterior
                else:
                    t = suave((n-a+MEIA)/(MEIA*2))
                    velho = animar(anterior, cenas[i-1], i-1, n, manifesto)
                atual = cv.addWeighted(velho, 1-t, atual, t, 0)
            if ultimo and n >= b-48:
                atual = cv.convertScaleAbs(atual, alpha=suave((b-n-1)/47))
            enviar(n, atual)
        anterior = atual if i < 2 else img


def audio(plano, manifesto, arquivo):
    """Uma retomada da mesma gravação abre o filme e recua antes da primeira fala."""
    inicio = manifesto["inicio_video"]/FPS
    musica = manifesto["inicio_musica"]/FPS
    fim = manifesto["frames"]/FPS
    trecho = plano["trecho_inicial"]
    # O compressor contém a resposta coletiva. O limitador trabalha após a soma estéreo.
    grafo = (
        "[0:a]aresample=48000,asplit=2[tema][ap];"
        f"[ap]atrim=start={trecho}:duration={musica},asetpts=PTS-STARTPTS,"
        f"afade=t=in:d=0.38,afade=t=out:st={musica-4.3}:d=3.7,"
        f"volume='0.075+0.62*clip(({inicio+0.1}-t)/1.6,0,1)':eval=frame[ab];"
        f"[tema]atrim=duration={plano['duracao_trilha']},asetpts=PTS-STARTPTS,"
        f"volume=0.86,afade=t=in:d=0.09,afade=t=out:st={plano['duracao_trilha']-2}:d=2,"
        f"adelay={round(musica*1000)}:all=1[principal];"
        f"[1:a]aresample=48000,atrim=duration={musica-inicio},asetpts=PTS-STARTPTS,"
        "highpass=f=75,acompressor=threshold=0.135:ratio=3:attack=6:release=200:makeup=1.13,"
        f"afade=t=in:d=0.1,afade=t=out:st={musica-inicio-.13}:d=0.12,"
        f"adelay={round(inicio*1000)}:all=1[fala];"
        "[ab][principal][fala]amix=inputs=3:duration=longest:normalize=0,"
        "alimiter=limit=0.78:level=0:latency=1,asetpts=N/SR/TB,"
        f"atrim=end_sample={round(fim*48000)}[mix]"
    )
    subprocess.run([FF, "-v", "error", "-y", "-i", plano["trilha"], "-i", plano["video"],
                    "-filter_complex", grafo, "-map", "[mix]", "-ar", "48000", "-ac", "2",
                    "-c:a", "pcm_s16le", "-t", str(fim), "-fs", str(round(fim*192000)+65536),
                    str(arquivo)], check=True, timeout=120)
    if abs(arquivo.stat().st_size - fim * 192000) > 1000:
        raise ValueError("O áudio não corresponde à duração do vídeo.")


def exportar(plano, cenas, manifesto, arquivo, mix, gpu, gerador=gerar):
    """Permite outras sequências de cenas com as mesmas verificações de quadros."""
    video = ["-c:v", "h264_nvenc", "-preset", "p5", "-tune", "hq", "-rc", "vbr",
             "-cq", "17", "-b:v", "0"] if gpu else ["-c:v", "libx264", "-preset", "fast", "-crf", "17"]
    cmd = [FF, "-hide_banner", "-loglevel", "error", "-n", "-f", "rawvideo", "-s:v", "1920x1080",
           "-pix_fmt", "rgb24", "-framerate", str(FPS), "-i", "pipe:0", "-i", str(mix),
           "-map", "0:v:0", "-map", "1:a:0", "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
           *video, "-g", "60", "-profile:v", "high", "-colorspace", "bt709", "-color_trc", "bt709",
           "-color_primaries", "bt709", "-c:a", "aac", "-b:a", "224k", "-metadata:s:a:0", "language=por",
           "-metadata", "title="+plano["nome"], "-movflags", "+faststart", str(arquivo)]
    with subprocess.Popen(cmd, stdin=subprocess.PIPE) as encoder:
        enviados = 0

        def enviar(n, quadro):
            nonlocal enviados
            if n != enviados:
                raise RuntimeError(f"Quadro {enviados} ausente antes de {n}.")
            encoder.stdin.write(memoryview(quadro))
            enviados += 1

        try:
            gerador(plano, cenas, manifesto, enviar)
        finally:
            encoder.stdin.close()
        if encoder.wait() or enviados != manifesto["frames"]:
            raise RuntimeError("Não foi possível codificar o filme completo.")


def ensaio(plano, cenas, manifesto, pasta):
    """Uma miniatura por cena para detectar problemas antes da codificação."""
    pasta.mkdir(parents=True, exist_ok=True)
    for i, cena in enumerate(cenas):
        if i == 1:
            for quadro in clipe(plano, cena, manifesto, True):
                pass
        else:
            img = preparar(plano, cena, i, manifesto)
            meio = (cena["a"]+cena["b"])//2
            quadro = animar(img, cena, i, meio, manifesto)
        Image.fromarray(quadro).resize((960, 540), Image.Resampling.LANCZOS).save(
            pasta / f"{i:02}.jpg", quality=93)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("config", type=Path)
    parser.add_argument("trabalho", type=Path)
    parser.add_argument("destino", type=Path)
    parser.add_argument("--ensaio", action="store_true")
    parser.add_argument("--gpu", action="store_true")
    parser.add_argument("--so-falas", action="store_true", help="Omitir avisos e sons entre colchetes.")
    args = parser.parse_args()
    cv.setNumThreads(6)
    p = ler_config(args.config)
    cenas, m = linha_do_tempo(p, args.so_falas)
    args.trabalho.mkdir(parents=True, exist_ok=True)
    mix = args.trabalho / "mix.wav"
    audio(p, m, mix)
    if args.ensaio:
        ensaio(p, cenas, m, args.trabalho/"provas")
        return
    args.destino.mkdir(parents=True, exist_ok=True)
    nome = p["artefato"]
    if Path(nome).name != nome:
        raise ValueError("Informe um nome simples, sem caminho.")
    filme = args.destino / (nome+".mp4")
    srt = args.destino / (nome+" - legendas.srt")
    if filme.exists() or srt.exists():
        raise FileExistsError("Escolha um novo nome ou destino para preservar a edição anterior.")
    exportar(p, cenas, m, filme, mix, args.gpu)
    escrever_legendas(m["legendas"], srt)
    (args.trabalho/"roteiro.json").write_text(json.dumps(m, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"Filme gerado com {len(m['fotos'])} fotos em {tempo(m['frames'])}.")


if __name__ == "__main__":
    main()
