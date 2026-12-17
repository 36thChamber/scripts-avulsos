"""Gera a seleção temática do Monge a partir dos cosméticos compartilhados."""

import csv
import json
from collections import defaultdict
from pathlib import Path

from armaduras import ESPACOS
from lojas_monge import ofertas


TEMAS = {
    "Artes marciais": "Bastões, golpes desarmados, sinos e ilusões evocam o treino do Artista Marcial.",
    "Espiritualidade": "Vestes de peregrino, relíquias e mosteiros situam o personagem em uma tradição monástica.",
    "Gelo e raio": "Cristais de gelo, faíscas e tempestades acompanham as técnicas elementais do Invocador.",
    "Chayula e caos": "Mãos da Fenda, sonhos e escuridão remetem ao pacto do Acólito de Chayula.",
}


def ler_confirmacoes():
    # Uma confirmação vale apenas para a peça, variante ou conjunto que a fonte identifica.
    # A primeira fonte tem preferência quando mais de uma documenta a mesma entrada.
    indices = {"nome_en": {}, "variante": {}}
    for tipo in ("loja", "notas", "pacotes", "outros"):
        arquivo = Path(__file__).with_name(f"monge_global_{tipo}.json")
        for registro in json.loads(arquivo.read_text(encoding="utf-8-sig")):
            if not registro["fonte"].startswith("https://") or not registro["evidencia"].strip():
                raise ValueError(f"Confirmação sem fonte ou descrição em {arquivo.name}")
            campo = registro["campo"]
            nomes = registro["valores"]
            if campo == "conjunto":
                # Um anúncio do conjunto cobre as quatro peças padrão. Capuzes,
                # elmos alternativos e peitorais especiais exigem menção própria.
                nomes = [f"{nome} {peca}" for nome in nomes for peca in ("Helmet", "Body Armour", "Gloves", "Boots")]
                campo = "nome_en"
            for nome in nomes:
                indices[campo].setdefault(nome, registro)
    return indices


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
    confirmacoes = ler_confirmacoes()
    selecionados = []
    for item in linhas:
        regra = regras["conjunto"].get(item["conjunto"]) or regras["nome_en"].get(item["nome_en"])
        if not regra:
            continue
        # As runas coloridas e as duas artes de Dream Fragments têm nomes iguais.
        # A confirmação de uma variante precisa identificar a arte correspondente.
        if item.get("variante"):
            prova = confirmacoes["variante"].get(item["variante"])
        else:
            prova = confirmacoes["nome_en"].get(item["nome_en"])
        if prova:
            selecionados.append(dict(item, afinidade=regra["tema"], motivo=regra["motivo"],
                                     evidencia_global=prova["evidencia"], fonte_global=prova["fonte"],
                                     origem_global=prova.get("fonte_origem", "")))
    return selecionados


def links_globais(item):
    links = f'[fonte]({item["fonte_global"]})'
    if item["origem_global"]:
        links += f' · [origem]({item["origem_global"]})'
    return links


def compra(oferta):
    return f'[{oferta["preco"]} pts · PoE {oferta["loja"]}]({oferta["compra"]})'


def escrever_monge(pasta, linhas, hoje, campos):
    itens = ofertas(selecionar(linhas))
    if not itens:
        raise ValueError("Nenhuma oferta do Monge encontrada nas lojas")
    campos_csv = {**campos, "afinidade": "Tema do Monge", "motivo": "Afinidade com o Monge",
                  "evidencia_global": "Confirmação no PoE 2 global", "fonte_global": "Fonte da confirmação global",
                  "origem_global": "Fonte complementar da distribuição global",
                  "produto": "Oferta em inglês", "preco": "Preço em pontos", "loja": "Loja (1 ou 2)",
                  "compra": "Link de compra", "tipo_venda": "Tipo de venda", "consulta": "Data dos preços"}
    with (pasta / "monge.csv").open("w", encoding="utf-8-sig", newline="") as arquivo:
        csvout = csv.writer(arquivo)
        csvout.writerow(campos_csv.values())
        for item in sorted(itens, key=lambda i: (i["afinidade"], i["conjunto"], i["categoria"], i["nome_en"])):
            item["tipo_venda"] = "Pacote completo" if item["pacote"] else "Individual"
            item["consulta"] = hoje.strftime("%d/%m/%Y")
            csvout.writerow([item.get(k, "") for k in campos_csv])

    total_catalogo = f"{len(linhas):,}".replace(",", ".")
    familias = {item["conjunto"] for item in itens if item["conjunto"]}
    avulsos_total = sum(not item["conjunto"] for item in itens)
    com_historico = sum(item["grupo"] == "poe1" for item in itens)
    pagina = ["# Cosméticos para o Monge no PoE 2 global", "",
              "[Abrir a loja oficial do PoE 1](https://www.pathofexile.com/shop)", "",
              f"**{len(familias)} conjuntos de armadura e {avulsos_total} cosméticos avulsos** "
              f"entre os {total_catalogo} registros compartilhados de Path of Exile 1 e 2 "
              f"com preços consultados em {hoje:%d/%m/%Y}.",
              "", f"Contando cada peça ou variante uma vez, a seleção reúne **{len(itens)} registros**. "
              f"Destes, **{com_historico}** estão na lista com histórico documentado do PoE 1 e aparecem primeiro em cada tabela.",
              "", "Clique no preço para abrir a oferta oficial. **PoE 1** e **PoE 2** identificam a loja. "
              "Todos os visuais têm uso confirmado no PoE 2 global. Use a mesma subconta no PC. "
              "Nas páginas com variantes, escolha o modelo indicado. Os preços podem mudar após a consulta.",
              "", "O preço de um pacote cobre todas as peças incluídas. No CSV, o valor se repete por peça. "
              "Elmos alternativos vendidos à parte têm preço próprio.",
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
                           "| Conjunto | Comprar em pontos | Peças e fontes no PoE 2 global | Afinidade |", "| --- | --- | --- | --- |"])
            for conjunto, pecas in sorted(conjuntos.items(), key=lambda par: (
                    all(p["grupo"] != "poe1" for p in par[1]), par[0].casefold())):
                por_espaco = defaultdict(list)
                precos = {}
                for p in pecas:
                    oferta = p["oferta_conjunto"]
                    if oferta:
                        precos[oferta["produto"]] = compra(oferta)
                    if not p["pacote"]:
                        precos[p["produto"]] = compra(p)
                    por_espaco[p["categoria"]].append(f'[{p["nome_pt"] or p["nome_en"]}]({p["url_poe2"]}) '
                                                     f'({links_globais(p)})')
                links = "<br>".join(" · ".join(por_espaco[c]) for c in ESPACOS if c in por_espaco)
                compras = "<br>".join(f"{nome}<br>{link}" for nome, link in sorted(precos.items()))
                motivos = " ".join(dict.fromkeys(p["motivo"] for p in pecas))
                secoes.append(f"| **{conjunto}** | {compras} | {links} | {motivos} |")
        if avulsos:
            secoes.extend(["", "### Peças, efeitos e outros cosméticos", "",
                           "| Categoria | Cosmético | Comprar em pontos | Afinidade | PoE 2 global |", "| --- | --- | --- | --- | --- |"])
            for p in sorted(avulsos, key=lambda i: (i["grupo"] != "poe1", i["categoria"],
                                                    i["nome_en"], i.get("variante", ""))):
                nome = p["nome_pt"] or p["nome_en"]
                oferta = compra(p)
                if p["pacote"]:
                    oferta += f'<br>Pacote {p["produto"]}'
                modelo = p["nome_en"] if p["pacote"] else p["produto"]
                secoes.append(f'| {p["categoria"]} | [{nome}]({p["url_poe2"]})<br>{modelo} '
                              f'| {oferta} | {p["motivo"]} | {links_globais(p)} |')
    (pasta / "monge.md").write_text("\n".join(pagina + secoes) + "\n", encoding="utf-8")
