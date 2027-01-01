"""Monte uma reportagem em 16:9 com depoimentos horizontais ou verticais e bastidores."""
import argparse
import json
import subprocess
from collections import Counter
from functools import lru_cache
from pathlib import Path

import cv2 as cv
import numpy as np
from PIL import Image, ImageDraw, ImageOps

from montar import (FF, FPS, animar, clipe, escrever_legendas, exportar, preparar, q,
                    sem_indicacoes, suave, tempo)
from quadros import (H, OURO, W, brilho, faixa, foto, fundo_foto, moldura, texto)
from som_reportagem import misturar


def organizar(p, so_falas=False):
    """Passe os tempos locais para o filme só depois de quantizar os cortes."""
    usadas = [nome for c in p["cenas"] for nome in c.get("fotos", [])]
    fotos = [i.name for i in Path(p["pasta"]).iterdir()
             if i.is_file() and i.suffix.lower() in (".jpg", ".jpeg", ".png", ".webp")]
    if not fotos or Counter(usadas) != Counter(fotos):
        raise ValueError("Use cada imagem da seleção exatamente uma vez.")
    if {c["id"] for c in p["cenas"] if "id" in c} != set(p["videos"]):
        raise ValueError("Confira a lista de clipes da montagem.")
    cenas, legendas, fim = [], [], 0
    for cena in p["cenas"]:
        a, b = fim, fim + q(cena["duracao"])
        if b - a < FPS:
            raise ValueError("Duração de cena inferior a um segundo.")
        c = dict(cena, a=a, b=b, origem=q(cena.get("de", 0)))
        tipo = c["tipo"]
        if tipo in ("fala", "bastidor", "ambiente"):
            if len(c.get("fotos", [])) != (2 if tipo == "bastidor" else 0):
                raise ValueError("Só o bastidor usa duas fotos laterais. Os demais clipes ficam sozinhos.")
            if c["origem"] < 0:
                raise ValueError("Tempo de origem negativo.")
        if tipo == "fala":
            for ini, end, frase in p["legendas"][c["id"]]:
                if so_falas:
                    frase = sem_indicacoes(frase)
                    if not frase:
                        continue
                i = max(a, a + q(ini) - c["origem"])
                f = min(b, a + q(end) - c["origem"])
                if f <= i:
                    continue
                if len(frase.splitlines()) > 2 or not frase.strip():
                    raise ValueError("Use uma ou duas linhas de legenda.")
                legendas.append(dict(inicio=i, fim=f, texto=frase))
        if "aviso" in c and not so_falas:
            if tipo != "texto" and not (tipo == "fotos" and len(c["fotos"]) == 1):
                raise ValueError("Aviso de música requer um cartão ou uma única foto.")
            legendas.append(dict(inicio=a+q(.25), fim=min(a+q(2.95), b-3), texto=c["aviso"]))
        cenas.append(c)
        fim = b
    if any(x["fim"] > y["inicio"] for x, y in zip(legendas, legendas[1:])):
        raise ValueError("Legendas sobrepostas.")
    return cenas, dict(fps=FPS, frames=fim, fotos=[], legendas=legendas, so_falas=so_falas)


def registrar(m, nome, caixa, c):
    x, y, w, h = caixa
    if min(x, y, W-x-w, H-y-h) < 16:
        raise ValueError(f"Sem margem para {nome}")
    m["fotos"].append(dict(nome=nome, caixa=caixa, frame=(c["a"]+c["b"])//2))


def cartaz(p, c, m):
    """Reserve uma faixa fora do cartaz para avisar sobre o início da trilha."""
    nome = c["fotos"][0]
    img = foto(Path(p["pasta"])/nome)
    tela = fundo_foto(img)
    img = ImageOps.contain(img, (1800, 912), Image.Resampling.LANCZOS)
    x, y = (W-img.width)//2, 493-img.height//2
    caixa = (x, y, *img.size)
    moldura(tela, img, *caixa)
    registrar(m, nome, caixa, c)
    return np.array(tela)


@lru_cache(maxsize=4)
def indicacao(frase):
    tarja = Image.new("RGB", (560, 68), "#061f35")
    texto(tarja, (280, 32), frase, "leg", 39, "#fffbee", 520, "mm")
    return np.array(tarja)


def fixos(p, c, m, i, amostra):
    poster = "aviso" in c and c["tipo"] == "fotos"
    # Preserve o tamanho original do cartaz mesmo ao omitir o aviso de música.
    mostrar_aviso = "aviso" in c and not m.get("so_falas")
    # As posições 0 e 2 do gerador de foto original têm avisos próprios.
    img = cartaz(p, c, m) if poster else preparar(p, c, i+4, m)
    for n in ([(c["a"]+c["b"])//2] if amostra else range(c["a"], c["b"])):
        frame = img.copy() if poster else animar(img, c, i+4, n, m)
        if mostrar_aviso and q(.25) <= n-c["a"] < min(q(2.95), c["b"]-c["a"]-3):
            x, y = (680, 966) if poster else (1090, 885)
            frame[y:y+68, x:x+560] = indicacao(c["aviso"])
        yield frame


def palco(inicial, p, c, m):
    """O centro é sempre o vídeo integral. Não se aplica zoom a esta composição."""
    if c["tipo"] == "fala":
        w, h = 486, 864
        x, y = (W-w)//2, (900-h)//2
        tela = fundo_foto(inicial)
        d = ImageDraw.Draw(tela)
        # Os detalhes gráficos ficam nas laterais, longe da boca e das legendas.
        for lado in (0, W-1):
            sinal = 1 if not lado else -1
            for dy, cor in [(0, "#12605f"), (35, "#0b3955")]:
                curva = [(lado+sinal*t, 763+dy+int(137*(t/640)**.65)) for t in range(0, 646, 5)]
                d.polygon(curva + [(lado+sinal*645, 900), (lado, 900)], fill=cor)
                if not dy:
                    d.line(curva, fill=OURO, width=3)
            for u, v, r in [(102, 683, 16), (142, 718, 8)]:
                brilho(d, lado+sinal*u, v, r, OURO)
    else:
        fotos = [foto(Path(p["pasta"])/n) for n in c["fotos"]]
        proporcoes = [f.width/f.height for f in fotos]
        h = 16 * int(min(976, 1736/(sum(proporcoes)+9/16))/16)
        w, y = 9*h//16, (H-h)//2
        if h < 16:
            raise ValueError("Proporção incompatível com o painel triplo.")
        l, r = [round(h*ar) for ar in proporcoes]
        x = (W-l-r-w)//2 + l
        tela = fundo_foto(inicial)
        for f, nome, caixa in zip(fotos, c["fotos"], [(x-28-l, y, l, h), (x+w+28, y, r, h)]):
            moldura(tela, f, *caixa)
            registrar(m, nome, caixa, c)
    ImageDraw.Draw(tela).rectangle((x-6, y-6, x+w+5, y+h+5), fill="#fffbee")
    return np.array(tela), x, y, w, h


def movimento(p, c, m, amostra):
    arquivo = p["videos"][c["id"]]["arquivo"]
    total = c["b"]-c["a"]
    if c["tipo"] == "fala" and c.get("horizontal"):
        # Reaproveita o palco de 1600 x 900, com legendas fora da imagem.
        # No ensaio, consome a amostra inteira e guarda um único quadro.
        for j, img in enumerate(clipe({"video": arquivo}, c, m, amostra)):
            if not amostra or j == min(total//2, 55):
                yield img
        return
    # O vídeo de ambiente já tem música na montagem. Use toda a tela, sem
    # reservar espaço para legendas nem recortar as extremidades da imagem.
    inteiro = c["tipo"] == "ambiente"
    largura, altura = (W, H) if inteiro else (576, 1024)
    tamanho = largura*altura*3
    salto = min(total//2, 55) if amostra else 0
    quantidade = 1 if amostra else total
    filtro = (f"fps={FPS},scale={largura}:{altura}:force_original_aspect_ratio=decrease:flags=lanczos,"
              f"pad={largura}:{altura}:(ow-iw)/2:(oh-ih)/2:color=0x061f35,setsar=1,"
              "tpad=stop_mode=clone:stop_duration=0.10")
    cmd = [FF, "-v", "error", "-ss", str((c["origem"]+salto)/FPS), "-i", arquivo,
           "-an", "-vf", filtro, "-frames:v", str(quantidade), "-pix_fmt", "rgb24",
           "-f", "rawvideo", "pipe:1"]
    linhas = [l for l in m["legendas"] if c["a"] <= l["inicio"] < c["b"]]
    tarjas = {s: faixa(s) for s in [""]+[l["texto"] for l in linhas]}
    with subprocess.Popen(cmd, stdout=subprocess.PIPE) as proc:
        with proc.stdout as canal:
            for j in range(quantidade):
                dados = canal.read(tamanho)
                if len(dados) != tamanho:
                    raise ValueError(f"Fim prematuro do clipe {c['id']} em {j}.")
                imagem = np.frombuffer(dados, np.uint8).reshape(altura, largura, 3)
                if inteiro:
                    yield imagem.copy()
                    continue
                if j == 0:
                    base, x, y, w, h = palco(Image.fromarray(imagem), p, c, m)
                base[y:y+h, x:x+w] = cv.resize(imagem, (w, h), interpolation=cv.INTER_AREA)
                if c["tipo"] == "fala":
                    n = c["a"]+salto+j
                    frase = next((l["texto"] for l in linhas if l["inicio"] <= n < l["fim"]), "")
                    base[900:] = tarjas[frase]
                yield base.copy()
        if proc.wait():
            raise RuntimeError("Erro na leitura do clipe.")


def sequencia(p, cenas, m, enviar, amostra=False):
    anterior = None
    for i, c in enumerate(cenas):
        print(f"{i+1}/{len(cenas)} {tempo(c['a'])} {c.get('id', c['tipo'])}", flush=True)
        filme = c["tipo"] in ("bastidor", "fala", "ambiente")
        frames = movimento(p, c, m, amostra) if filme else fixos(p, c, m, i, amostra)
        fala = c["tipo"] == "fala"
        # A primeira palavra de um vídeo de celular pode começar no quadro zero.
        duracao = c.get("fusao", 6 if fala else 12)
        if not isinstance(duracao, int) or not 0 <= duracao <= (c["b"]-c["a"])//2:
            raise ValueError(f"Duração de transição inválida na cena {i+1}.")
        for j, frame in enumerate(frames):
            n = c["a"]+j
            if amostra:
                enviar(i, frame)
                continue
            if not i and n < 12:
                frame = cv.convertScaleAbs(frame, alpha=suave(n/12))
            if i and j < duracao:
                # Faça a fusão só na imagem quando já houver uma fala legendada.
                h = 900 if fala else H
                t = suave((j+1)/duracao)
                frame[:h] = cv.addWeighted(anterior[:h], 1-t, frame[:h], t, 0)
            if i == len(cenas)-1 and n >= c["b"]-38:
                frame = cv.convertScaleAbs(frame, alpha=suave((c["b"]-1-n)/37))
            enviar(n, frame)
        anterior = frame


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("plano", type=Path)
    cli.add_argument("trabalho", type=Path)
    cli.add_argument("--gpu", action="store_true")
    cli.add_argument("--so-falas", action="store_true", help="Omitir avisos e sons entre colchetes.")
    modo = cli.add_mutually_exclusive_group()
    modo.add_argument("--ensaio", action="store_true")
    modo.add_argument("--som", action="store_true")
    args = cli.parse_args()
    cv.setNumThreads(6)
    p = json.loads(args.plano.read_text(encoding="utf-8-sig"))
    cenas, m = organizar(p, args.so_falas)
    pasta = args.trabalho
    pasta.mkdir(parents=True, exist_ok=True)
    mix = pasta/"mix.wav"
    if args.ensaio:
        provas = pasta/"provas"
        provas.mkdir(exist_ok=True)

        def miniatura(i, frame):
            Image.fromarray(frame).resize((800, 450), Image.Resampling.LANCZOS).save(
                provas/f"{i:02}.jpg", quality=93)
        sequencia(p, cenas, m, miniatura, True)
    else:
        if not args.som and (pasta/"filme.mp4").exists():
            raise FileExistsError("Escolha uma pasta de trabalho nova.")
        misturar(p, cenas, m, mix)
        if args.som:
            return
        exportar(p, cenas, m, pasta/"filme.mp4", mix, args.gpu, gerador=sequencia)
    escrever_legendas(m["legendas"], pasta/"legendas.srt")
    (pasta/"roteiro.json").write_text(json.dumps(dict(m, cenas=cenas), ensure_ascii=False,
                                                  indent=2), encoding="utf-8")
    print(f"{tempo(m['frames'])} | {len(m['fotos'])} fotos | {len(m['legendas'])} legendas")


if __name__ == "__main__":
    main()
