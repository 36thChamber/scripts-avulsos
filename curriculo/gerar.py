"""Gera um currículo editável a partir de dados locais, sem acessar a rede."""

import argparse
import json
import re
from pathlib import Path
from urllib.parse import urlsplit

from docx import Document
from docx.enum.text import WD_TAB_ALIGNMENT
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.opc.constants import RELATIONSHIP_TYPE as RT
from docx.shared import Inches, Pt, RGBColor


FONTE = "Times New Roman"
LINK = re.compile(r"\[([^\]\n]+)\]\((https://[^\s)]+|mailto:[^\s)]+)\)")


def escrever(paragrafo, texto, negrito=False):
    """Preserva o texto visível, inclusive em leitores que ignoram os links."""
    inicio = 0
    for achado in LINK.finditer(texto):
        nome, url = achado.groups()
        if url.startswith("https:") and not urlsplit(url).hostname:
            raise ValueError("Link sem servidor")
        paragrafo.add_run(texto[inicio:achado.start()]).bold = negrito
        # Mover o trecho para a relação de hiperlink evita duplicá-lo no Word.
        trecho = paragrafo.add_run(nome)
        trecho.bold = negrito
        trecho.font.color.rgb = RGBColor.from_string("154F70")
        trecho.underline = True
        link = OxmlElement("w:hyperlink")
        link.set(qn("r:id"), paragrafo.part.relate_to(url, RT.HYPERLINK, is_external=True))
        link.append(trecho._r)
        paragrafo._p.append(link)
        inicio = achado.end()
    paragrafo.add_run(texto[inicio:]).bold = negrito


def estilo(doc, nome, tamanho, antes=0, depois=4, negrito=False, entrelinha=1.1):
    estilo_doc = doc.styles[nome]
    estilo_doc.font.name = FONTE
    estilo_doc.font.size = Pt(tamanho)
    estilo_doc.font.bold = negrito
    estilo_doc.font.italic = False
    estilo_doc.font.color.rgb = RGBColor(0, 0, 0)
    fontes = estilo_doc.element.get_or_add_rPr().rFonts
    for atributo in list(fontes.attrib):
        if atributo.lower().endswith("theme"):
            del fontes.attrib[atributo]
    # O modelo padrão pode ampliar o espaço entre letras no subtítulo.
    # Remova esse ajuste para que a linha de contatos use a largura normal.
    for espaco in estilo_doc.element.xpath("w:rPr/w:spacing"):
        espaco.getparent().remove(espaco)
    formato = estilo_doc.paragraph_format
    formato.space_before = Pt(antes)
    formato.space_after = Pt(depois)
    formato.line_spacing = entrelinha
    for borda in estilo_doc.element.xpath("w:pPr/w:pBdr"):
        borda.getparent().remove(borda)


def linha(doc, esquerda, direita, categoria, tamanho):
    """Uma tabulação nativa mantém datas à direita sem criar colunas de texto."""
    paragrafo = doc.add_paragraph(style=categoria)
    escrever(paragrafo, esquerda, True)
    if direita:
        secao = doc.sections[0]
        largura = secao.page_width - secao.left_margin - secao.right_margin
        paragrafo.paragraph_format.tab_stops.add_tab_stop(largura, WD_TAB_ALIGNMENT.RIGHT)
        trecho = paragrafo.add_run("\t" + direita)
        trecho.font.size = Pt(tamanho)
        trecho.bold = categoria == "Title"
    return paragrafo


def montar(dados):
    doc = Document()
    secao = doc.sections[0]
    secao.page_width, secao.page_height = Inches(8.5), Inches(11)
    secao.top_margin = secao.bottom_margin = Inches(1)
    secao.left_margin = secao.right_margin = Inches(1)
    estilo(doc, "Normal", 12, depois=5)
    estilo(doc, "Title", 19, depois=3, negrito=True, entrelinha=1.0)
    estilo(doc, "Subtitle", 10.5, depois=8)
    estilo(doc, "Heading 1", 15, antes=9, depois=4, negrito=True)
    estilo(doc, "Heading 2", 12.5, antes=5, depois=3, negrito=True)
    estilo(doc, "List Bullet", 12, depois=3)
    doc.core_properties.author = dados["nome"]
    doc.core_properties.title = dados["nome"] + " — " + dados["foco"]
    doc.core_properties.comments = ""
    linha(doc, dados["nome"], dados["foco"], "Title", 14)
    contato = doc.add_paragraph(style="Subtitle")
    escrever(contato, "   ".join(dados["contatos"]))
    escrever(doc.add_paragraph(), dados["resumo"])
    for grupo in dados["secoes"]:
        doc.add_heading(grupo["titulo"], level=1)
        for item in grupo["itens"]:
            if "cargo" in item:
                linha(doc, item["cargo"], item.get("periodo", ""), "Heading 2", 11)
            for texto in item.get("atividades", []):
                paragrafo = doc.add_paragraph(style="List Bullet")
                formato = paragrafo.paragraph_format
                formato.left_indent, formato.first_line_indent = Pt(15), Pt(-15)
                formato.tab_stops.add_tab_stop(Pt(15))
                escrever(paragrafo, texto)
            if "texto" in item:
                paragrafo = doc.add_paragraph()
                if "destaque" in item:
                    escrever(paragrafo, item["destaque"] + "  ", True)
                escrever(paragrafo, item["texto"])
    return doc


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dados", type=Path)
    parser.add_argument("destino", type=Path)
    args = parser.parse_args()
    if args.destino.suffix.lower() != ".docx":
        parser.error("Use uma saída com extensão .docx")
    dados = json.loads(args.dados.read_text(encoding="utf-8-sig"))
    doc = montar(dados)
    args.destino.parent.mkdir(parents=True, exist_ok=True)
    # O arquivo de entrada pode trazer dados pessoais. Não os copie para logs.
    with args.destino.open("xb") as destino:
        doc.save(destino)


if __name__ == "__main__":
    main()
