"""Prepara a variante Rare Dagger de Locke para o Build Planner de PoE 2 1.0."""

import argparse
import json
from collections import Counter
from copy import deepcopy
from pathlib import Path
from zipfile import ZipFile

from preparar import conferir_caminho, indexar


VARIANTE = "Rare Dagger Decay Chayula Detonator"
TITULO = "Locke - Rare Dagger Decay - Chayula"
GUIA = "https://mobalytics.gg/poe-2/profile/fresh-mask-0j0z8d/builds/390c4825-b8f9-4de4-8159-4e60475570cf"


def ler(arquivo):
    """O ZIP contém também a variante experimental de crítico. Só lemos a de Decay."""
    if arquivo.suffix.lower() == ".build":
        plano = json.loads(arquivo.read_bytes())
    else:
        with ZipFile(arquivo) as zipado:
            opcoes = [f for f in zipado.infolist()
                      if Path(f.filename).name.startswith(VARIANTE)
                      and f.filename.endswith(".build")]
            if len(opcoes) != 1 or opcoes[0].file_size > 1_000_000:
                raise ValueError("Esperava um único guia Rare Dagger no ZIP.")
            plano = json.loads(zipado.read(opcoes[0]))
    if (not plano["name"].startswith(VARIANTE) or plano["link"] != GUIA
            or plano["ascendancy"] != "Monk3" or plano["author"] != "Locke"):
        raise ValueError("Confira a variante, o autor e a ascendência do guia.")
    return plano


def separar(entradas, nos):
    """Preserva a primeira ocorrência, pois as últimas repetem atributos sem a arma."""
    unicos = {}
    for p in entradas:
        chave = p["id"]
        if chave not in nos or p.get("weapon_set", 0) not in (0, 1, 2):
            raise ValueError(f"Passiva desconhecida ou conjunto incorreto em {chave}")
        # As recompensas de campanha não são alocações da árvore.
        if chave.startswith("QuestFlagRewardPassive"):
            continue
        if chave in unicos:
            anterior = unicos[chave].get("weapon_set", 0)
            if anterior and p.get("weapon_set") and anterior != p["weapon_set"]:
                raise ValueError(f"Dois conjuntos exclusivos em {chave}")
            continue
        unicos[chave] = p
    return list(unicos.values())


def grupo(p):
    return "asc" if p["id"].startswith("Ascendancy") else p.get("weapon_set", 0)


def validar_arvore(ativos, vizinhos):
    """Verifica os caminhos das armas separadamente, além dos oito pontos de Chayula."""
    if Counter(map(grupo, ativos)) != {0: 96, 1: 16, 2: 16, "asc": 8}:
        raise ValueError("A divisão da árvore mudou. Revise o guia de origem.")
    for arma in (0, 1, 2):
        alvos = {p["id"] for p in ativos if grupo(p) in (0, arma)}
        conferir_caminho("six704", alvos, vizinhos)
    conferir_caminho("AscendancyMonk3Start",
                     {p["id"] for p in ativos if grupo(p) == "asc"}, vizinhos)
    # As duas árvores continuam ligadas se os ramos forem trocados. Confira
    # também sua função para evitar sugerir Ignite no conjunto de adagas.
    por_id = {p["id"]: grupo(p) for p in ativos}
    esperados = {
        "passive_keystone_chaos_inoculation": 0,
        "passive_keystone_whispers_of_doom": 0,
        "decay2_": 1, "dagger17": 1, "area_attacks58": 2, "ignite17": 2,
        "AscendancyMonk3Notable5": "asc", "AscendancyMonk3Notable6_Choice": "asc",
        "AscendancyMonk3Notable9": "asc", "AscendancyMonk3Notable10": "asc",
    }
    if not esperados.items() <= por_id.items() or len(por_id) != len(ativos):
        raise ValueError("Revise os caminhos das armas e da ascendência.")


NOTAS = {
    "AscendancyMonk3Notable5": "1. Waking Dream concede Into the Breach. Colete as chamas.",
    "AscendancyMonk3Notable6_Choice": "2. Selecione Choice of Power para gerar as chamas roxas.",
    "AscendancyMonk3Notable9": (
        "3. Ative Herald of Chayula. Os ataques acumulam Decay. "
        "Use Dreamer's Wrath no conjunto II para detonar contra chefes."
    ),
    "AscendancyMonk3Notable10": "4. Archon of Chayula é a opção ofensiva. Use Morgana's Tempest.",
    "passive_keystone_chaos_inoculation": (
        "A vida passa a 1. Locke recomenda pelo menos 6.000 de escudo de energia na transição."
    ),
    "passive_keystone_whispers_of_doom": (
        "Libera a segunda maldição. Em Blasphemy, coloque Despair, Temporal Chains, "
        "Ritualistic Curse e Magnified Area II. Confira a reserva de Spirit."
    ),
}

GEMAS = {
    "SkillGemWhirlingBlades": (
        "I | Duas adagas. Atravesse grupos e acumule Decay antes da detonação. "
        "Priorize a qualidade e use Dominus' Grasp."
    ),
    "SkillGemEtherealKnives": (
        "I | Contra chefes, ataque a partir de Shadowstep, use Whirling Blades "
        "e detone com Dreamer's Wrath no conjunto II."
    ),
    "SkillGemEclipse": "I | Ative com Glory cheia para manter a sequência de ataques.",
    "SkillGemShroud": "I | Prepare a emboscada com as adagas e use Shadowstep.",
    "SkillGemConvalescence": "Recuperação de escudo. Confira o Spirit livre antes de adicionar os suportes.",
    "SkillGemHeraldOfChayula": (
        "Herald of the Dreamer concede esta habilidade. Mantenha o efeito ativo. "
        "Vorana's Siege é um upgrade posterior."
    ),
    "SkillGemAscendancyIntoTheBreach": "Use as chamas roxas. Khatal's Rejuvenation pode ficar para depois.",
    "SkillGemEngulfInDarknessFromHitWithChaosSkills": "I | A adaga com o gatilho concede a habilidade.",
    "SkillGemTearThroughReality": "II | Habilidade concedida por Benevolence.",
    "SkillGemArchonOfChayula": "Ascendência ofensiva. Adicione Morgana's Tempest.",
}


def ajustar_gemas(habilidades):
    """O cliente não representa gemas Meta. Mostre as maldições como gemas ativas."""
    saida = []
    for gema in habilidades:
        nome = gema["id"].split("/")[-1]
        if nome == "SkillGemBlasphemy":
            internas = gema["support_skills"]
            if [s["id"].split("/")[-1] for s in internas] != [
                "SkillGemDespair", "SkillGemTemporalChains",
                "SupportGemRitualisticCurse", "SupportGemMagnifiedEffectTwo"
            ]:
                raise ValueError("A composição de Blasphemy mudou.")
            for maldicao in internas[:2]:
                maldicao["additional_text"] = NOTAS["passive_keystone_whispers_of_doom"]
                saida.append(maldicao)
        else:
            gema["additional_text"] = GEMAS[nome]
            saida.append(gema)
    if (len(saida) != len(GEMAS) + 2 or len({g["id"] for g in saida}) != len(saida)
            or sum(len(g.get("support_skills", [])) for g in saida) != 42):
        raise ValueError("Revise a lista de gemas e suportes de Locke.")
    return saida


def preparar_locke(fonte, arvore):
    nos, vizinhos = indexar(arvore)
    plano = deepcopy(fonte)
    ativos = separar(plano["passives"], nos)
    validar_arvore(ativos, vizinhos)
    for p in ativos:
        chave = p["id"]
        if chave in NOTAS:
            p["additional_text"] = NOTAS[chave]
        elif grupo(p) in (1, 2):
            arma = "I | Duas adagas" if grupo(p) == 1 else "II | Benevolence e Deathrattle"
            p["additional_text"] = f"{arma} • {nos[chave]['name']}"
        elif chave.startswith("jewel_slot"):
            p["additional_text"] = (
                "Use From Nothing com Withering Disintegration em um dos encaixes. "
                "Sapphires com escudo de energia são opções para os demais."
            )
    plano["name"] = TITULO
    plano["description"] = (
        "Guia de Locke em português. I • Acumule Decay com as adagas. "
        "II • Detone com Dreamer's Wrath. Selecione Choice of Power. "
        "Monte Blasphemy manualmente conforme a dica em Whispers of Doom."
    )
    plano["passives"] = ativos
    plano["skills"] = ajustar_gemas(plano["skills"])
    itens = {i["inventory_id"]: i for i in plano["inventory_slots"]}
    if (itens["Weapon2"].get("unique_name") != "Benevolence"
            or itens["Offhand2"].get("unique_name") != "Deathrattle"):
        raise ValueError("O conjunto II mudou. Confira a configuração de detonação.")
    return plano


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("origem", type=Path, help="ZIP do Mobalytics ou .build original Rare Dagger")
    parser.add_argument("arvore", type=Path, help="tree.json do Path of Building 2, versão 1.0")
    parser.add_argument("destino", type=Path, help="arquivo .build do jogador")
    parser.add_argument("--conferir", action="store_true", help="apenas conferir a cópia já instalada")
    args = parser.parse_args()
    if args.destino.suffix.lower() != ".build":
        parser.error("Use a extensão .build.")
    plano = preparar_locke(ler(args.origem), json.loads(args.arvore.read_bytes()))
    if not args.conferir:
        # A escrita exclusiva impede que um guia já instalado seja substituído.
        with args.destino.open("x", encoding="utf-8", newline="\n") as destino:
            json.dump(plano, destino, ensure_ascii=False, indent=2)
            destino.write("\n")
    if json.loads(args.destino.read_bytes()) != plano:
        raise ValueError("Arquivo diferente do guia validado.")
    print(TITULO, "• 96 comuns, 16 por arma, 8 de ascendência.",
          len(plano["skills"]), "habilidades e", len(plano["inventory_slots"]), "itens.")


if __name__ == "__main__":
    main()
