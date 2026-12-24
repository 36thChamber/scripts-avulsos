"""Gera provas numeradas para conferir detecções e acrescentar rostos à mão."""
import argparse
import json
from pathlib import Path

from PIL import ImageDraw, ImageFont

from inventario import abrir


def ler(caminho):
    return json.loads(caminho.read_text(encoding="utf-8-sig"))


def conferir(origem, trabalho, ids):
    fotos = ler(trabalho / "inventario.json")["fotos"]
    marcas = ler(trabalho / "rostos.json")
    for foto in fotos:
        if ids and foto["id"] not in ids:
            continue
        img = abrir(origem / foto["origem"])
        desenho = ImageDraw.Draw(img)
        for marca in marcas:
            if marca["foto"] != foto["id"]:
                continue
            x, y, w, h = marca["caixa"]
            tamanho = max(11, min(18, round(w * .45)))
            desenho.rectangle((x, y, x+w, y+h), outline="#10ffb4", width=1)
            desenho.text((x+w/2, y+h), marca["codigo"], font=ImageFont.load_default(size=tamanho),
                         anchor="mt", stroke_width=2, stroke_fill="black", fill="#ffff40")
        img.thumbnail((1800, 1600))
        img.save(trabalho / f"prova-{foto['id']}.jpg", quality=94)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("origem", type=Path)
    parser.add_argument("trabalho", type=Path)
    parser.add_argument("ids", nargs="*")
    args = parser.parse_args()
    conferir(args.origem, args.trabalho, args.ids)
