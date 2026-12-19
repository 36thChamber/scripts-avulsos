"""Confere o swap de nível 45 de Sargetwo e cria um guia local para o PoE 2 1.0."""

import argparse
from collections import defaultdict
from copy import deepcopy
import json
from pathlib import Path
from zipfile import ZipFile


VARIANTE = "Lvl45WhirlingAssaultSwap"
TITULO = "Sargetwo - Monk 45+ - Giro e Oil Barrage"
RAIZES = {"Monk": "six704", "Martial Artist": "AscendancyMonk1Start"}
NOTAS = {
    "AscendancyMonk1Notable3": (
        "Primeira prioridade. Ative Hollow Focus nos dois conjuntos. "
        "Use Devour nos sinos antes de acertá-los com o giro."
    ),
    "AscendancyMonk1Notable5": (
        "Segunda prioridade. Use os encaixes extras de runas para cobrir "
        "resistências elementais e depois ganhar vida."
    ),
    "attack_speed36": "Deep Trance ajuda a sustentar a mana durante o giro e a rajada.",
    "attack_speed30": "Tenfold Attacks também dá 10 de Força. Confira o requisito do talismã.",
    "dexterity36": "Atributo exclusivo do talismã. Se faltar Força no conjunto II, escolha Força.",
}
# Apenas gemas ativas que podem ser gravadas diretamente. O cliente 1.0 não
# suporta Meta no planejador. Rend e Hollow Focus vêm da arma e da ascendência.
GEMAS = {
    "SkillGemWhirlingAssault": (
        "I | Quarterstaff. Gire pelos grupos. Se tiver apenas dois suportes, "
        "comece com Ancestral Call I e Heavy Swing."
    ),
    "SkillGemWyvernDevour": (
        "II | Talismã em Wyvern. Mire nos sinos de Hollow Focus ou nos cadáveres "
        "até juntar duas ou três Power Charges."
    ),
    "SkillGemOilBarrage": (
        "II | Acerte o chefe com Rend e guarde pelo menos uma carga para a rajada. "
        "Segure Oil Barrage. Solte para esquivar e use Devour para repor as cargas."
    ),
    "SkillGemChargedStaff": (
        "I | Opcional no giro. Consome todas as Power Charges. "
        "Reserve as cargas para Rend e Oil Barrage antes de um chefe."
    ),
}


def ler_exportacao(arquivo):
    """Lê apenas a variante solicitada, sem extrair caminhos fornecidos pelo ZIP."""
    if arquivo.suffix.lower() == ".build":
        return json.loads(arquivo.read_bytes())
    with ZipFile(arquivo) as pacote:
        itens = [f for f in pacote.infolist()
                 if Path(f.filename).name.startswith(VARIANTE + " - ")
                 and f.filename.endswith(".build")]
        if len(itens) != 1 or itens[0].file_size > 1_000_000:
            raise ValueError("Esperava uma única variante de nível 45 no ZIP.")
        return json.loads(pacote.read(itens[0]))


def indexar(arvore):
    """As conexões em tree.json podem aparecer em apenas uma das duas pontas."""
    dados = arvore["nodes"]
    nos, vizinhos = {}, defaultdict(set)
    for no in dados.values():
        if not no.get("stringId"):
            continue
        chave = no["stringId"]
        nos[chave] = no
        for ligacao in no.get("connections", []):
            destino = dados.get(str(ligacao["id"]), {}).get("stringId")
            if destino:
                vizinhos[chave].add(destino)
                vizinhos[destino].add(chave)
    return nos, vizinhos


def conferir_caminho(raiz, alvos, vizinhos):
    """Valida cada arma isoladamente para não aceitar um elo da outra arma."""
    vistos, fila = {raiz}, [raiz]
    while fila:
        atual = fila.pop()
        for proximo in (vizinhos[atual] & alvos) - vistos:
            vistos.add(proximo)
            fila.append(proximo)
    if alvos - vistos:
        raise ValueError(f"Nós sem caminho desde {raiz}: {sorted(alvos - vistos)}")


def preparar(fonte, arvore):
    if not fonte["name"].startswith(VARIANTE) or fonte.get("ascendancy") != "Monk1":
        raise ValueError("Selecione o swap de Whirling Assault do Martial Artist.")
    nos, vizinhos = indexar(arvore)
    plano = deepcopy(fonte)
    entradas = plano["passives"]
    # Na exportação conferida, a lista de escolhas de atributos foi anexada
    # DEPOIS das quatro passivas de ascendência, inclusive com nós de outras
    # etapas. Só removemos essa cauda se a estrutura for a conhecida.
    ativos, cauda = entradas[:64], entradas[64:]
    ids = {p["id"] for p in ativos}
    if len(ids) != 64 or not ids.issubset(nos):
        raise ValueError("IDs repetidos, ausentes ou incompatíveis com a árvore.")
    if cauda and not (
        len(cauda) == 23
        and sum(p["id"] in ids for p in cauda) == 13
        and all(nos[p["id"]]["name"] == "Attribute" and not p.get("weapon_set")
                for p in cauda)
    ):
        raise ValueError("Fim da exportação diferente. Revise a variante antes de gerar.")

    grupos = defaultdict(set)
    for p in ativos:
        chave = p["id"]
        no, conjunto = nos[chave], p.get("weapon_set", 0)
        if no.get("ascendancyName"):
            if conjunto or no["ascendancyName"] != "Martial Artist":
                raise ValueError("Ascendência incompatível.")
            conjunto = "asc"
        grupos[conjunto].add(chave)
        dica = NOTAS.get(chave, "")
        if conjunto in (1, 2):
            rotulo = "I | Quarterstaff" if conjunto == 1 else "II | Talismã"
            dica = f"{rotulo} • {dica or no['name']}"
        elif no["name"] == "Attribute":
            dica = "Atributo comum. Confira os requisitos das duas armas e das gemas antes de escolher."
        if dica:
            p["additional_text"] = dica
    if {k: len(v) for k, v in grupos.items()} != {0: 50, 1: 5, 2: 5, "asc": 4}:
        raise ValueError("Contagem de passivas diferente do estágio esperado.")
    if not ({"area_attacks59", "area_attacks51"} <= grupos[1]
            and {"ranged30_", "dexterity36"} <= grupos[2]):
        raise ValueError("A divisão entre as armas mudou.")
    if not set(NOTAS) <= ids or "passive_keystone_hollow_palm_technique" in ids:
        raise ValueError("A árvore mudou. Confira as anotações antes de usar.")
    for grupo in (0, 1, 2):
        conferir_caminho(RAIZES["Monk"], grupos[0] | grupos[grupo], vizinhos)
    conferir_caminho(RAIZES["Martial Artist"], grupos["asc"], vizinhos)

    plano["passives"] = ativos
    plano["name"] = TITULO
    plano["description"] = (
        "Adaptação em português do swap de Sargetwo. I: quarterstaff para grupos. "
        "II: talismã Wyvern para chefes. Hollow Focus, Devour, Rend e Oil Barrage."
    )
    selecionadas = {s["id"].split("/")[-1]: s for s in plano["skills"]}
    plano["skills"] = []
    for nome, texto in GEMAS.items():
        gema = selecionadas[nome]
        gema["additional_text"] = texto
        plano["skills"].append(gema)
    return plano


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("origem", type=Path, help="ZIP original ou .build do swap")
    parser.add_argument("arvore", type=Path, help="tree.json do PoB 2, versão 1.0")
    parser.add_argument("destino", type=Path, help="novo arquivo .build")
    args = parser.parse_args()
    if args.destino.suffix.lower() != ".build":
        parser.error("A saída precisa terminar em .build")
    plano = preparar(ler_exportacao(args.origem), json.loads(args.arvore.read_bytes()))
    texto = json.dumps(plano, ensure_ascii=False, indent=2) + "\n"
    # O modo exclusivo preserva inclusive o guia já em uso pelo jogador.
    with args.destino.open("x", encoding="utf-8", newline="\n") as saida:
        saida.write(texto)
    print(plano["name"], "- 50 comuns, 5 por arma e 4 de ascendência.")


if __name__ == "__main__":
    main()
