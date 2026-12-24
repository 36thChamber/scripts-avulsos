"""Confere um MP4 por amostragem sem escrever no filme nem na pasta de fotos."""

import argparse
import json
from collections import Counter
from pathlib import Path

import cv2 as cv
import numpy as np
from PIL import Image, ImageOps


def comparar(quadro, caixa, arquivo):
    """Mede o erro médio global e o da pior borda, em níveis de 0 a 255."""
    x, y, w, h = caixa
    if not (0 <= x < x + w <= quadro.shape[1] and 0 <= y < y + h <= quadro.shape[0]):
        raise ValueError("foto fora dos limites do quadro")
    with Image.open(arquivo) as img:
        foto = ImageOps.exif_transpose(img).convert("RGB")
        # Uma diferença de até dois pixels em cada extremidade pode ser arredondamento.
        if abs(w * foto.height - h * foto.width) > 4 * (foto.width + foto.height):
            raise ValueError("a caixa altera a proporção do original")
        referencia = cv.cvtColor(np.asarray(foto), cv.COLOR_RGB2BGR)

    # Reduzir ambos pelo mesmo método atenua pequenas diferenças de compressão.
    # As quatro faixas incluem a primeira e a última linha e coluna da imagem.
    def miniatura(imagem):
        return cv.resize(imagem, (96, 96), interpolation=cv.INTER_AREA)

    erro = cv.absdiff(miniatura(referencia), miniatura(quadro[y:y + h, x:x + w]))
    bordas = (erro[:8], erro[-8:], erro[:, :8], erro[:, -8:])
    return erro.mean(), max(b.mean() for b in bordas)


def validar(video, roteiro, pasta):
    fotos, legendas = roteiro["fotos"], roteiro["legendas"]
    arquivos = {p.name for p in pasta.iterdir() if p.is_file()
                and p.suffix.lower() in {".jpeg", ".jpg", ".png", ".webp"}}
    contagem = Counter(f["nome"] for f in fotos)
    if not arquivos or contagem != Counter(arquivos):
        repetidas = [k for k, n in contagem.items() if n > 1]
        raise ValueError(f"Faltam {arquivos - contagem.keys()}, sobram {contagem.keys() - arquivos}, "
                         f"repetidas {repetidas}")

    total, fps = roteiro["frames"], roteiro["fps"]
    for i, leg in enumerate(legendas, 1):
        if not (0 <= leg["inicio"] < leg["fim"] <= total and leg["texto"].strip()):
            raise ValueError(f"Legenda {i} vazia ou fora da duração")
    cap = cv.VideoCapture(str(video))
    erros, medidas = [], []
    try:
        tamanho = (cap.get(cv.CAP_PROP_FRAME_WIDTH), cap.get(cv.CAP_PROP_FRAME_HEIGHT))
        taxa, quadros = cap.get(cv.CAP_PROP_FPS), cap.get(cv.CAP_PROP_FRAME_COUNT)
        if (not cap.isOpened() or tamanho != (1920, 1080) or quadros != total
                or abs(taxa - fps) > 0.001):
            raise ValueError(f"Formato divergente: {tamanho}, {taxa} fps, {quadros} quadros")
        anterior = None
        for foto in sorted(fotos, key=lambda f: f["frame"]):
            n, nome = foto["frame"], foto["nome"]
            if not isinstance(n, int) or not 0 <= n < total:
                raise ValueError(f"{nome} com quadro inválido: {n}")
            if n != anterior:  # Fotos lado a lado compartilham uma única leitura.
                if not cap.set(cv.CAP_PROP_POS_FRAMES, n):
                    raise ValueError(f"Falha ao buscar o quadro {n}")
                ok, quadro = cap.read()
                if not ok:
                    raise ValueError(f"Quadro {n} ilegível")
                anterior = n
            try:
                media, borda = comparar(quadro, foto["caixa"], pasta / nome)
            except ValueError as exc:
                erros.append(f"{nome}, quadro {n}: {exc}")
                continue
            medidas.append((media, borda))
            # Limites de triagem para fotos estáveis, sem textos sobre a imagem.
            if media > 10 or borda > 16:
                erros.append(f"{nome}, quadro {n}: média {media:.2f}, pior borda {borda:.2f}")
    finally:
        cap.release()
    print(f"1920 × 1080, {total} quadros a {fps} fps, {len(fotos)} fotos, {len(legendas)} legendas")
    if medidas:
        media, borda = np.max(medidas, axis=0)
        print(f"Maiores erros absolutos médios em 255: imagem {media:.2f}, borda {borda:.2f}")
    if erros:
        raise ValueError("\n".join(erros))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for nome in ("filme", "roteiro", "pasta_das_fotos"):
        parser.add_argument(nome, type=Path)
    args = parser.parse_args()
    validar(args.filme, json.loads(args.roteiro.read_text(encoding="utf-8-sig")), args.pasta_das_fotos)
