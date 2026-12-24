"""Numera a coleção, mede os arquivos e produz folhas de contato para revisão."""
import argparse
import json
import hashlib
import re
from pathlib import Path

import cv2 as cv
from PIL import Image, ImageDraw, ImageFont, ImageOps


def abrir(caminho):
    # A posição dos recortes deve coincidir com a orientação do visualizador.
    with Image.open(caminho) as imagem:
        return ImageOps.exif_transpose(imagem).convert("RGB")


def digest(caminho):
    with caminho.open("rb") as arquivo:
        return hashlib.file_digest(arquivo, "sha256").hexdigest()


def folhas(itens, pasta, prefixo, colunas=4, linhas=4, largura=405, altura=308):
    """Recebe pares (legenda, caminho). Cada página tem tamanho limitado."""
    fonte = ImageFont.load_default(size=17)
    limite = colunas * linhas
    for inicio in range(0, len(itens), limite):
        parte = itens[inicio:inicio + limite]
        n = (len(parte) + colunas - 1) // colunas
        tela = Image.new("RGB", (colunas * largura, n * altura), "#171c24")
        desenho = ImageDraw.Draw(tela)
        for i, (legenda, caminho) in enumerate(parte):
            x, y = i % colunas * largura, i // colunas * altura
            imagem = abrir(caminho)
            imagem.thumbnail((largura - 6, altura - 26))
            tela.paste(imagem, (x + (largura - imagem.width) // 2, y + (altura - 24 - imagem.height) // 2))
            desenho.text((x + 6, y + altura - 22), legenda, font=fonte, fill="white")
        tela.save(pasta / f"{prefixo}-{1 + inicio // limite:02}.jpg", quality=92)


def video(caminho, pasta, codigo):
    """Extrai amostras visuais para conferir o clipe sem mexer no vídeo ou no áudio."""
    cap = cv.VideoCapture(str(caminho))
    try:
        fps = cap.get(cv.CAP_PROP_FPS)
        total = int(cap.get(cv.CAP_PROP_FRAME_COUNT))
        if not cap.isOpened() or fps <= 0 or total < 1:
            raise ValueError(f"Vídeo ilegível: {caminho.name}")
        quadros = []
        for indice in range(12):
            pos = round((total - 1) * indice / 11)
            cap.set(cv.CAP_PROP_POS_FRAMES, pos)
            ok, frame = cap.read()
            if not ok:
                continue
            img = Image.fromarray(cv.cvtColor(frame, cv.COLOR_BGR2RGB))
            nome = pasta / f"{codigo}-{indice:02}.jpg"
            img.save(nome, quality=94)
            quadros.append((f"{codigo}   {pos / fps:.1f} s", nome))
        if not quadros:
            raise ValueError(f"Sem quadros válidos: {caminho.name}")
        folhas(quadros, pasta, f"video-{codigo}")
        return {"id": codigo, "origem": caminho.name, "largura": img.width, "altura": img.height,
                "segundos": round(total / fps, 3), "fps": round(fps, 3), "sha256": digest(caminho)}
    finally:
        cap.release()


def catalogar(origem, trabalho):
    trabalho.mkdir(parents=True, exist_ok=True)
    fotos, videos, itens = [], [], []
    for arq in sorted(origem.iterdir(), key=lambda p: p.name.casefold()):
        if not arq.is_file():
            continue
        if arq.suffix.lower() in {".mp4", ".mov", ".m4v"}:
            videos.append(video(arq, trabalho, f"V{len(videos)+1:02}"))
        if arq.suffix.lower() not in {".jpg", ".jpeg", ".png", ".webp"}:
            continue
        codigo = f"F{len(fotos)+1:02}"
        img = abrir(arq)
        # O dia do nome é apenas uma referência de organização, nunca prova de captura.
        data = re.search(r"\d{4}-(\d{2})-(\d{2})", arq.name)
        dia = f"{data[2]}/{data[1]}" if data else ""
        fotos.append({"id": codigo, "origem": arq.name, "largura": img.width, "altura": img.height,
                      "dia": dia, "sha256": digest(arq)})
        itens.append((f"{codigo}    {img.width} x {img.height}    {dia}", arq))
    folhas(itens, trabalho, "fotos")
    (trabalho / "inventario.json").write_text(json.dumps(
        {"fotos": fotos, "videos": videos}, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"{len(fotos)} fotos, {len(videos)} vídeos. Fotos únicas por bytes: {len({f['sha256'] for f in fotos})}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("origem", type=Path)
    parser.add_argument("trabalho", type=Path)
    args = parser.parse_args()
    catalogar(args.origem, args.trabalho)
