"""Troca a música na parte final de uma montagem e preserva os quadros originais."""
import argparse
import json
import math
import subprocess
import wave
from pathlib import Path

from montar import FF, FPS, escrever_legendas, q

TAXA = 48000


def segundos(valor):
    """Valida números do plano antes de inseri-los em expressões do FFmpeg."""
    x = float(valor)
    if not math.isfinite(x):
        raise ValueError("Valor não finito no plano.")
    return x


def nivel(base, ajustes, limite):
    """Curvas locais em dB com subida e descida graduais para evitar estalos."""
    ganho = segundos(base)
    termos = [str(ganho)]
    for bloco in ajustes:
        a, b, db, subida, descida = map(segundos, bloco)
        if not (0 <= a < b <= limite and min(subida, descida) > 0 and subida + descida <= b-a):
            raise ValueError(f"Janela de volume inválida: {bloco}")
        termos.append(f"({db})*clip((t-{a})/{subida},0,1)*clip(({b}-t)/{descida},0,1)")
    # Uma avaliação por bloco de 5 ms mantém as rampas suaves mesmo com MP3.
    return "asetnsamples=n=240:p=0,volume='pow(10,(" + "+".join(termos) + ")/20)':eval=frame"


def mixar(p, anterior, roteiro, destino):
    fim = roteiro["frames"] / FPS
    inicio = segundos(p["entrada"])
    corte = segundos(p["fim_anterior"])
    fade = segundos(p["fade_anterior"])
    if not (roteiro["inicio_musica"]/FPS <= inicio < fim-1 and 0 < fade <= corte <= fim):
        raise ValueError("Mantenha o novo tema depois do recado e confira o fim da abertura.")
    vol_a = nivel(0, p.get("ajustes_anterior", []), corte)
    vol_b = nivel(p["ganho_db"], p.get("ajustes_musica", []), fim-inicio)
    amostras = round(fim*TAXA)
    # A faixa vocal só entra depois da fala. Não há repetição nem mudança de andamento.
    grafo = (
        f"[0:a:0]aresample={TAXA},atrim=end={corte},asetpts=PTS-STARTPTS,{vol_a},"
        f"afade=t=out:st={corte-fade}:d={fade}:curve=hsin[a];"
        f"[1:a:0]aresample={TAXA},atrim=end={fim-inicio},asetpts=PTS-STARTPTS,{vol_b},"
        f"afade=t=in:d=0.12,afade=t=out:st={fim-inicio-1}:d=1,"
        f"adelay={round(inicio*TAXA)}S:all=1[b];"
        "[a][b]amix=inputs=2:duration=longest:normalize=0,"
        "alimiter=limit=0.79:level=0:latency=1,"
        f"atrim=end_sample={amostras}[mix]"
    )
    subprocess.run([FF, "-v", "error", "-xerror", "-n", "-i", str(anterior), "-i", p["musica"],
                    "-filter_complex", grafo, "-map", "[mix]", "-map_metadata", "-1",
                    "-ar", str(TAXA), "-ac", "2", "-c:a", "pcm_s16le", str(destino)], check=True)
    # A gravação precisa chegar ao último quadro, inclusive no fim da reverberação.
    with wave.open(str(destino), "rb") as audio:
        if audio.getnframes() != amostras:
            raise ValueError("A música não cobre o fim do vídeo. Reveja o ponto de entrada.")


def preparar_letra(p, roteiro):
    # O SRT avulso tem todas as falas. No MP4, só a letra é opcional, pois o
    # recado e os avisos instrumentais já estão gravados nos quadros originais.
    fim = roteiro["legendas"][-1]["fim"]
    letra = []
    for ini, end, linha in p.get("letra", []):
        a = q(segundos(p["entrada"])+segundos(ini))
        b = q(segundos(p["entrada"])+segundos(end))
        if segundos(ini) < 0 or not fim <= a < b <= roteiro["frames"] or not linha.strip():
            raise ValueError(f"Reveja os tempos da legenda musical em {ini} s.")
        letra.append({"inicio": a, "fim": b, "texto": linha})
        fim = b
    return letra


def hash_video(arquivo):
    """Compara os pacotes de imagem antes e depois, sem decodificar ou recomprimir."""
    return subprocess.check_output([FF, "-v", "error", "-xerror", "-i", str(arquivo),
                                    "-map", "0:v:0", "-c:v", "copy", "-f", "streamhash", "-"])


def caixas(mp4, inicio, fim, tipo):
    """Lê os limites das caixas ISO BMFF sem carregar o conteúdo de áudio e vídeo."""
    while inicio < fim:
        mp4.seek(inicio)
        tamanho = int.from_bytes(mp4.read(4), "big")
        nome = mp4.read(4)
        if tamanho == 1:
            tamanho = int.from_bytes(mp4.read(8), "big")
        elif tamanho == 0:
            tamanho = fim - inicio
        if not mp4.tell() <= inicio + tamanho <= fim:
            raise ValueError("Caixa MP4 com tamanho inválido.")
        if nome == tipo:
            yield mp4.tell(), inicio + tamanho
        inicio += tamanho


def letra_opcional(produto):
    """Ajusta apenas a faixa de letra no arquivo recém-criado pelo multiplexador."""
    # Algumas versões de FFmpeg habilitam automaticamente a única faixa de cada
    # tipo no MP4, inclusive com -disposition 0. Limpar track_enabled em tkhd
    # evita que a letra cubra o vídeo por padrão. A trilha continua selecionável.
    with produto.open("r+b") as mp4:
        moov, = caixas(mp4, 0, produto.stat().st_size, b"moov")
        faixas = []
        for trilha in caixas(mp4, *moov, b"trak"):
            midia, = caixas(mp4, *trilha, b"mdia")
            (hdlr, limite), = caixas(mp4, *midia, b"hdlr")
            if hdlr + 12 > limite:
                raise ValueError("Identificador de faixa ausente.")
            mp4.seek(hdlr + 8)
            if mp4.read(4) in (b"sbtl", b"text", b"subt"):
                faixas.extend(caixas(mp4, *trilha, b"tkhd"))
        if len(faixas) != 1 or faixas[0][1] - faixas[0][0] < 4:
            raise ValueError("Esperada uma única faixa de texto.")
        posicao = faixas[0][0] + 3
        mp4.seek(posicao)
        flags = mp4.read(1)[0]
        mp4.seek(posicao)
        mp4.write(bytes([flags & ~1]))


def combinar(original, som, canto, destino):
    comando = [FF, "-v", "error", "-n", "-xerror", "-i", str(original), "-i", str(som)]
    if canto:
        comando += ["-i", str(canto)]
    comando += ["-map", "0:v:0", "-map", "1:a:0", "-c:v", "copy",
                "-c:a", "aac", "-b:a", "224k", "-metadata:s:a:0", "language=por"]
    if canto:
        comando += ["-map", "2:s:0", "-c:s", "mov_text", "-disposition:s:0", "0",
                    "-metadata:s:s:0", "language=por", "-metadata:s:s:0", "handler_name=Letra da música"]
    subprocess.run(comando + ["-movflags", "+faststart", str(destino)], check=True)
    if canto:
        letra_opcional(destino)
    if hash_video(original) != hash_video(destino):
        raise RuntimeError("A faixa de vídeo não corresponde à original.")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("plano", type=Path)
    cli.add_argument("trabalho", type=Path)
    cli.add_argument("destino", type=Path)
    args = cli.parse_args()
    p = json.loads(args.plano.read_text(encoding="utf-8-sig"))
    origem = Path(p["origem"])
    roteiro = json.loads((origem/"roteiro.json").read_text(encoding="utf-8-sig"))
    nome = p["nome"]
    if not nome or nome != Path(nome).name or roteiro["fps"] != FPS:
        raise ValueError("Use um nome simples e uma montagem gerada a 30 fps.")
    letra = preparar_letra(p, roteiro)
    arquivos = [Path(p["video"])]
    if p.get("compacto"):
        arquivos.append(Path(p["compacto"]))
    produtos = [args.destino / (nome+s) for s in (".mp4", " - 720p.mp4")[:len(arquivos)]]
    srt = args.destino / (nome+" - legendas.srt")
    if any(a.exists() for a in produtos+[srt]):
        raise FileExistsError("Escolha outro destino ou nome para esta versão.")
    args.trabalho.mkdir(parents=True, exist_ok=False)
    som = args.trabalho / "mix.wav"
    mixar(p, origem/"mix.wav", roteiro, som)
    canto = args.trabalho / "letra.srt" if letra else None
    if canto:
        escrever_legendas(letra, canto)
    args.destino.mkdir(parents=True, exist_ok=True)
    for original, produto in zip(arquivos, produtos):
        combinar(original, som, canto, produto)
        print(f"Imagem preservada em {produto.name}.")
    roteiro["legendas"].extend(letra)
    escrever_legendas(roteiro["legendas"], srt)
    (args.trabalho/"roteiro.json").write_text(json.dumps(roteiro, indent=2, ensure_ascii=False),
                                               encoding="utf-8")


if __name__ == "__main__":
    main()
