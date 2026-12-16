"""Gera a seleção temática do Monge a partir dos cosméticos compartilhados."""

import csv
import json
from collections import defaultdict
from pathlib import Path

from armaduras import ESPACOS


TEMAS = {
    "Artes marciais": "Bastões, golpes desarmados, sinos e ilusões evocam o treino do Artista Marcial.",
    "Espiritualidade": "Vestes de peregrino, relíquias e mosteiros situam o personagem em uma tradição monástica.",
    "Gelo e raio": "Cristais de gelo, faíscas e tempestades acompanham as técnicas elementais do Invocador.",
    "Chayula e caos": "Mãos da Fenda, sonhos e escuridão remetem ao pacto do Acólito de Chayula.",
}
HISTORICOS = {"poe1": "PoE 1", "poe2": "Coleção do PoE 2", "sem-data": "Estreia incerta",
              "complementos": "Especial"}


def selecionar(linhas):
    # O nome exato inclui as variantes homônimas já identificadas no catálogo.
    # Uma regra de conjunto mantém juntas as peças e as variantes de armadura.
    regras = {"conjunto": {}, "nome_en": {}}
    for nome in ("monge_equipamento.json", "monge_efeitos.json"):
        arquivo = Path(__file__).with_name(nome)
        for regra in json.loads(arquivo.read_text(encoding="utf-8")):
            if regra["tema"] not in TEMAS:
                raise ValueError(f"Tema desconhecido em {nome}: {regra['tema']}")
            indice = regras[regra["campo"]]
            for valor in regra["valores"]:
                if valor in indice:
                    raise ValueError(f"Seleção duplicada em {nome}: {valor}")
                indice[valor] = regra
    selecionados = []
    for item in linhas:
        regra = regras["conjunto"].get(item["conjunto"]) or regras["nome_en"].get(item["nome_en"])
        if regra:
            selecionados.append(dict(item, afinidade=regra["tema"], motivo=regra["motivo"]))
    return selecionados


def historico(item):
    if "regional" in item["observacao"].casefold():
        return "Oferta global incerta"
    if item["origem"] == "Gratuito no catálogo":
        return "Decoração gratuita"
    return HISTORICOS[item["grupo"]]


def escrever_monge(pasta, linhas, hoje, campos):
    itens = selecionar(linhas)
    campos_csv = {**campos, "afinidade": "Tema do Monge", "motivo": "Afinidade com o Monge"}
    with (pasta / "monge.csv").open("w", encoding="utf-8-sig", newline="") as arquivo:
        csvout = csv.writer(arquivo)
        csvout.writerow(campos_csv.values())
        for item in sorted(itens, key=lambda i: (i["afinidade"], i["conjunto"], i["categoria"], i["nome_en"])):
            csvout.writerow([item.get(k, "") for k in campos_csv])

    total_catalogo = f"{len(linhas):,}".replace(",", ".")
    familias = {item["conjunto"] for item in itens if item["conjunto"]}
    avulsos_total = sum(not item["conjunto"] for item in itens)
    com_historico = sum(item["grupo"] == "poe1" for item in itens)
    pagina = ["# Cosméticos para o Monge", "",
              f"**{len(familias)} conjuntos de armadura e {avulsos_total} cosméticos avulsos** "
              f"entre os {total_catalogo} registros compartilhados de Path of Exile 1 e 2 "
              f"no catálogo de {hoje:%d/%m/%Y}.",
              "", f"Contando cada peça ou variante uma vez, a seleção reúne **{len(itens)} registros**. "
              f"Destes, **{com_historico}** estão na lista com histórico documentado do PoE 1 e aparecem primeiro em cada tabela.",
              "", "O critério é visual. Cada escolha traz o motivo e um link para a ficha da peça. "
              "Os conjuntos reúnem as variantes disponíveis de elmo, peitoral, luvas e botas. "
              "O CSV traz a origem e as observações de disponibilidade de cada peça.",
              "", "[Filtrar no CSV](monge.csv) · [Catálogo geral](README.md) · "
              "[Habilidades do Monge](https://poe2db.tw/pt/Monk) · "
              "[Artista Marcial](https://poe2db.tw/pt/Martial_Artist) · "
              "[Invocador](https://poe2db.tw/pt/Invoker) · "
              "[Acólito de Chayula](https://poe2db.tw/pt/Acolyte_of_Chayula)", "",
              "| Estilo | Conjuntos | Cosméticos avulsos |", "| --- | ---: | ---: |"]
    secoes = []
    for n, (tema, descricao) in enumerate(TEMAS.items(), 1):
        conjuntos = defaultdict(list)
        avulsos = []
        for item in itens:
            if item["afinidade"] == tema:
                if item["conjunto"]:
                    conjuntos[item["conjunto"]].append(item)
                else:
                    avulsos.append(item)
        pagina.append(f"| [{tema}](#estilo-{n}) | {len(conjuntos)} | {len(avulsos)} |")
        secoes.extend(["", f'<a id="estilo-{n}"></a>', "", f"## {tema}", "", descricao])
        if conjuntos:
            secoes.extend(["", "### Conjuntos", "",
                           "| Conjunto | Peças no PoE 2 | Afinidade | Histórico |", "| --- | --- | --- | --- |"])
            for conjunto, pecas in sorted(conjuntos.items(), key=lambda par: (
                    all(p["grupo"] != "poe1" for p in par[1]), par[0].casefold())):
                por_espaco = defaultdict(list)
                for p in pecas:
                    por_espaco[p["categoria"]].append(f'[{p["nome_pt"] or p["nome_en"]}]({p["url_poe2"]})')
                links = "<br>".join(" · ".join(por_espaco[c]) for c in ESPACOS if c in por_espaco)
                origens = " · ".join(sorted({historico(p) for p in pecas}))
                motivos = " ".join(dict.fromkeys(p["motivo"] for p in pecas))
                secoes.append(f"| **{conjunto}** | {links} | {motivos} | {origens} |")
        if avulsos:
            secoes.extend(["", "### Peças, efeitos e outros cosméticos", "",
                           "| Categoria | Cosmético | Afinidade | Histórico |", "| --- | --- | --- | --- |"])
            for p in sorted(avulsos, key=lambda i: (i["grupo"] != "poe1", i["categoria"],
                                                    i["nome_en"], i.get("variante", ""))):
                nome = p["nome_pt"] or p["nome_en"]
                variante = f' · {p["variante"]}' if p.get("variante") else ""
                secoes.append(f'| {p["categoria"]} | [{nome}]({p["url_poe2"]})<br>{p["nome_en"]}{variante} '
                              f'| {p["motivo"]} | {historico(p)} |')
    (pasta / "monge.md").write_text("\n".join(pagina + secoes) + "\n", encoding="utf-8")
