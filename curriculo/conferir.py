"""Compara o texto e os links da versão editável com a exportação em PDF."""

import argparse
import re
import unicodedata
from pathlib import Path

from docx import Document
from docx.opc.constants import RELATIONSHIP_TYPE as RT
from pypdf import PdfReader


def normalizar(texto):
    # O Word pode incluir na extração marcadores, ligaturas e quebras visuais.
    # Comparamos o conteúdo alfanumérico em ordem, sem imprimir dados privados.
    return re.sub(r"[\W_]", "", unicodedata.normalize("NFKC", texto))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("docx", type=Path)
    parser.add_argument("pdf", type=Path)
    parser.add_argument("--paginas", type=int)
    parser.add_argument("--mostrar-links", action="store_true", help="Exibe URLs na tela local")
    args = parser.parse_args()
    doc = Document(args.docx)
    pdf = PdfReader(args.pdf)
    texto = normalizar(" ".join(p.text for p in doc.paragraphs))
    exportado = normalizar(" ".join(p.extract_text() for p in pdf.pages))
    if not texto or texto != exportado:
        raise SystemExit("O texto extraído diverge. Revise as duas versões.")
    if args.paginas is not None and len(pdf.pages) != args.paginas:
        raise SystemExit(f"Paginação inesperada. Total de páginas: {len(pdf.pages)}")
    # Um único link que cruza linhas pode gerar várias anotações no PDF.
    esperados = {r.target_ref for r in doc.part.rels.values() if r.reltype == RT.HYPERLINK}
    destinos = set()
    for pagina in pdf.pages:
        for ref in pagina.get("/Annots", []):
            acao = ref.get_object().get("/A")
            if acao and "/URI" in acao.get_object():
                destinos.add(str(acao.get_object()["/URI"]))
    if args.mostrar_links:
        print("Somente no Word", sorted(esperados - destinos))
        print("Somente no PDF", sorted(destinos - esperados))
    if esperados != destinos:
        raise SystemExit("Os destinos dos links divergem entre os arquivos.")
    print(f"Texto conferido. Páginas: {len(pdf.pages)}. Destinos distintos: {len(destinos)}.")


if __name__ == "__main__":
    main()
