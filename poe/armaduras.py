"""Associa as peças de armadura pela família do visual e pelo espaço equipado."""

from collections import defaultdict


# A ordem também define as colunas das tabelas e a ordem das peças no CSV.
ESPACOS = {
    "Elmos": (" Alternate Helmet", " Helmet", " Hood", " Hat", " Crown"),
    "Armaduras de torso": (" Body Armour Upgraded", " Body Armour"),
    "Luvas": (" Gloves",),
    "Botas": (" Boots",),
}

# O Stormborne usa um único trio de elmo, luvas e botas com quatro peitorais.
NOMES_ESPECIAIS = {
    "Executioner Body": "Executioner",
    "Wild Cougar Helmet": "Wild",
    **{f"{variante} Stormborne Body Armour": "Stormborne"
       for variante in ("Chaotic", "Frigid", "Infernal", "Thunderous")},
}


def identificar_conjuntos(linhas):
    """Marca os conjuntos presentes e deixa em branco as peças sem associação."""
    candidatos = defaultdict(list)
    for item in linhas:
        item["conjunto"] = ""
        categoria = item["categoria"]
        if categoria not in ESPACOS:
            continue
        nome = item["nome_en"].removeprefix("Alternate ")
        familia = NOMES_ESPECIAIS.get(nome)
        if not familia:
            for sufixo in ESPACOS[categoria]:
                if nome.endswith(sufixo):
                    familia = nome.removesuffix(sufixo)
                    break
        if familia:
            candidatos[familia].append(item)

    for familia, itens in candidatos.items():
        # Duas posições com o mesmo nome identificam a família. Para estas duas
        # famílias documentadas, o catálogo contém somente um visual de cabeça.
        if len({item["categoria"] for item in itens}) >= 2 or familia in {"Glimmerwood", "Midnight Pact"}:
            for item in itens:
                item["conjunto"] = familia
