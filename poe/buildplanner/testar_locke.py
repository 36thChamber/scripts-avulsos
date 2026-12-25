"""Confere o guia do Locke com dados locais, sem escrever na pasta do jogador."""

import argparse
import json
from copy import deepcopy
from pathlib import Path

from locke import ler, preparar_locke


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("origem", type=Path)
    parser.add_argument("arvore", type=Path)
    args = parser.parse_args()
    fonte = ler(args.origem)
    arvore = json.loads(args.arvore.read_bytes())
    plano = preparar_locke(fonte, arvore)
    passivas = {p["id"]: p.get("weapon_set", 0) for p in plano["passives"]}
    # Atributos da arma II aparecem de novo no fim do ZIP como se fossem comuns.
    if (len(passivas) != 136 or passivas["intelligence45"] != 2
            or passivas["intelligence54"] != 2 or passivas["dexterity9"] != 0):
        raise ValueError("Divisão de atributos incorreta.")
    if plano["inventory_slots"] != fonte["inventory_slots"]:
        raise ValueError("Mudança inesperada em equipamentos.")
    ids = {g["id"].split("/")[-1] for g in plano["skills"]}
    if "SkillGemBlasphemy" in ids or not {"SkillGemDespair", "SkillGemTemporalChains"} <= ids:
        raise ValueError("A adaptação das maldições falhou.")
    # A primeira cópia de cada nó deve bastar para reproduzir a mesma árvore.
    limpo = deepcopy(fonte)
    limpo["passives"] = plano["passives"]
    if preparar_locke(limpo, arvore) != plano:
        raise ValueError("O resultado depende das entradas repetidas.")
    for caso in ("armas invertidas", "elo ausente", "maldição ausente", "arma errada"):
        copia = deepcopy(fonte)
        if caso == "armas invertidas":
            for p in copia["passives"]:
                if p.get("weapon_set"):
                    p["weapon_set"] = 3 - p["weapon_set"]
        elif caso == "elo ausente":
            # Preserva a contagem para que a validação de conectividade seja testada.
            for p in copia["passives"]:
                if p["id"] == "intelligence59":
                    p["id"] = "passive_keystone_withering_disintegration"
        elif caso == "maldição ausente":
            meta = next(g for g in copia["skills"] if g["id"].endswith("SkillGemBlasphemy"))
            meta["support_skills"].pop(0)
        else:
            item = next(i for i in copia["inventory_slots"] if i["inventory_id"] == "Weapon2")
            item["unique_name"] = "Outro"
        try:
            preparar_locke(copia, arvore)
        except ValueError:
            continue
        raise ValueError(f"Erro não detectado em {caso}")
    print("Guia conferido. Quatro entradas inválidas foram rejeitadas.")


if __name__ == "__main__":
    main()
