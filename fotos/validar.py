"""Confere o álbum final contra as entradas e localiza links quebrados."""
import argparse
from collections import Counter
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import unquote, urlsplit

from PIL import Image

from conferir import ler
from inventario import digest
from selecionar import escolhas, revisar


class Pagina(HTMLParser):
    def __init__(self, arquivo):
        super().__init__()
        self.ids = set()
        self.links = []
        self.feed(arquivo.read_text(encoding="utf-8"))
        self.close()

    def handle_starttag(self, tag, attrs):
        for k, v in attrs:
            if k == "id":
                if v in self.ids:
                    raise ValueError(f"Âncora repetida: {v}")
                self.ids.add(v)
            if k in ("href", "src"):
                self.links.append(v)


def conferir_links(destino):
    paginas = {arq.name: Pagina(arq) for arq in destino.glob("*.html")}
    if not {"Seleção.html", "Conferência.html"} <= paginas.keys():
        raise ValueError("Álbum incompleto.")
    for nome, pagina in paginas.items():
        for link in pagina.links:
            partes = urlsplit(link)
            arq = unquote(partes.path) or nome
            caminho = (destino / arq).resolve()
            if (partes.scheme or partes.netloc or not caminho.is_relative_to(destino.resolve())
                    or not caminho.is_file()):
                raise ValueError(f"Link inválido: {link}")
            if partes.fragment and unquote(partes.fragment) not in paginas[arq].ids:
                raise ValueError(f"Âncora ausente: {link}")
    for arq in (destino / "Prévia").glob("*.jpg"):
        with Image.open(arq) as img:
            img.verify()
    print(sum(len(p.links) for p in paginas.values()), "links e referências locais conferidos.")
    return paginas


def validar(origem, trabalho, destino):
    inv = ler(trabalho / "inventario.json")
    plano = ler(trabalho / "revisao.json")
    escolhas(trabalho, inv["fotos"])
    fotos = {f["id"]: f for f in inv["fotos"] if f["arquivo"]}
    pessoas = revisar(trabalho, inv["fotos"], plano)
    exclusivos = Counter()
    marcacoes = set()
    for codigo, lista in pessoas.items():
        ids = fotos.keys() & {m["foto"] for m in lista}
        if len(ids) == 1:
            exclusivos.update(ids)
        marcacoes.update(f"{i}-{codigo}" for i in ids)
    # Um código exclusivo pode ser uma pessoa que também aparece sob outro código.
    print("Foto, resolução e registros visuais sem outra foto selecionada:")
    for i, f in fotos.items():
        print(i, f["largura"], f["altura"], exclusivos[i])
    if destino is None:
        return
    for item in inv["fotos"] + inv["videos"]:
        if digest(origem / item["origem"]) != item["sha256"]:
            raise ValueError(f"Original modificado: {item['id']}")
    arquivos = {f["arquivo"]: f["sha256"] for f in fotos.values()}
    for v in inv["videos"]:
        if v["id"] == plano.get("video"):
            arquivos["Vídeo/" + v["id"] + Path(v["origem"]).suffix.lower()] = v["sha256"]
    obtidos = {arq.relative_to(destino).as_posix(): digest(arq)
               for pasta in ("Fotos", "Vídeo") for arq in (destino / pasta).glob("*") if arq.is_file()}
    if obtidos != arquivos:
        raise ValueError("Mídia ausente, excedente ou com conteúdo diferente.")
    paginas = conferir_links(destino)
    if not marcacoes <= paginas["Conferência.html"].ids:
        raise ValueError("Há ocorrência sem marcação.")
    if not (fotos.keys() | pessoas.keys()) <= paginas["Seleção.html"].ids:
        raise ValueError("Há fotos ou rostos sem entrada no álbum.")
    print(len(arquivos), "cópias idênticas,", len(marcacoes), "marcações,", len(pessoas), "códigos.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("origem", type=Path)
    parser.add_argument("trabalho", type=Path)
    parser.add_argument("destino", nargs="?", type=Path)
    args = parser.parse_args()
    validar(args.origem, args.trabalho, args.destino)
