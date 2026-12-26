"""Acrescente um lote de mídia a uma seleção de fotos em uma pasta nova."""
import argparse
import hashlib
import json
import shutil
from fnmatch import fnmatch
from pathlib import Path, PureWindowsPath
from zipfile import ZipFile


FOTOS = {".jpg", ".jpeg", ".png", ".webp"}
VIDEOS = {".mp4", ".mov", ".m4v"}


def reunir(origem, filtro, lote):
    """Numere os ZIPs para distinguir os nomes de lotes diferentes."""
    fontes = {}
    numero = 0
    for arq in sorted(origem.iterdir(), key=lambda p: p.name.casefold()):
        if not arq.is_file() or not fnmatch(arq.name, filtro):
            continue
        if arq.suffix.lower() in FOTOS | VIDEOS:
            with arq.open("rb") as entrada, (lote / arq.name).open("xb") as saida:
                shutil.copyfileobj(entrada, saida)
            fontes[arq.name] = arq.name
        elif arq.suffix.lower() == ".zip":
            numero += 1
            with ZipFile(arq) as pacote:
                for item in pacote.infolist():
                    # Não aceite caminhos internos nem fluxos alternativos do Windows.
                    base = PureWindowsPath(item.filename).name
                    if item.is_dir() or Path(base).suffix.lower() not in FOTOS | VIDEOS:
                        continue
                    if ":" in base:
                        raise ValueError(f"Nome inválido no ZIP: {base}")
                    nome = f"{numero}-{base}"
                    with pacote.open(item) as entrada, (lote / nome).open("xb") as saida:
                        shutil.copyfileobj(entrada, saida)
                    fontes[nome] = f"{arq.name}/{item.filename}"
    if not fontes:
        raise ValueError("Nenhuma mídia encontrada com esse filtro.")
    return fontes


def complementar(anterior, origem, trabalho, filtro):
    if not anterior.is_dir() or not origem.is_dir():
        raise ValueError("Informe duas pastas de entrada existentes.")
    trabalho.mkdir(parents=True, exist_ok=False)
    lote = trabalho / "lote"
    lote.mkdir()
    fontes = reunir(origem, filtro, lote)
    for subpasta in ("Fotos", "Videos"):
        (trabalho / subpasta).mkdir()

    vistos = {}
    dados = {"anteriores": [], "fotos": [], "videos": []}

    def copiar(arq, grupo, codigo, nome):
        with arq.open("rb") as entrada:
            sha = hashlib.file_digest(entrada, "sha256").hexdigest()
        registro = {"id": codigo, "origem": arq.name, "sha256": sha}
        dados[grupo].append(registro)
        # Preserve todas as fotos já aprovadas, inclusive seus códigos.
        if grupo != "anteriores":
            registro["origem"] = fontes[arq.name]
            registro["lote"] = arq.name
            if sha in vistos:
                registro["duplicada_de"] = vistos[sha]
                return
        destino = trabalho / ("Videos" if grupo == "videos" else "Fotos") / nome
        with arq.open("rb") as entrada, destino.open("xb") as saida:
            shutil.copyfileobj(entrada, saida)
        vistos.setdefault(sha, codigo)
        registro["arquivo"] = destino.relative_to(trabalho).as_posix()

    for arq in sorted(anterior.iterdir(), key=lambda p: p.name.casefold()):
        if arq.is_file() and arq.suffix.lower() in FOTOS:
            copiar(arq, "anteriores", arq.stem, arq.name)
    # Numere antes de descartar duplicatas para não mudar os índices da conferência.
    for nome in sorted(fontes, key=str.casefold):
        ext = Path(nome).suffix.lower()
        grupo, prefixo = ("fotos", "N") if ext in FOTOS else ("videos", "V")
        codigo = f"{prefixo}{len(dados[grupo])+1:02}"
        copiar(lote / nome, grupo, codigo, codigo + ext)
    (trabalho / "inventario.json").write_text(
        json.dumps(dados, ensure_ascii=False, indent=2), encoding="utf-8")
    for grupo, itens in dados.items():
        print(f"{grupo}: {sum('arquivo' in i for i in itens)} de {len(itens)}")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    for nome in ("anterior", "origem", "trabalho"):
        cli.add_argument(nome, type=Path)
    cli.add_argument("--filtro", default="*", help="Padrão de nome para arquivos avulsos e ZIPs.")
    complementar(**vars(cli.parse_args()))
