"""Testa o arquivo local e as proteções do conversor sem tocar no personagem."""

import argparse
from copy import deepcopy
import json
from pathlib import Path
from zipfile import ZipFile

from preparar import ler_exportacao, preparar


def exigir(condicao, mensagem):
    if not condicao:
        raise ValueError(mensagem)


def conferir_ato4(origem, plano):
    """Mostra as diferenças da transição quando o ZIP inclui o estágio anterior."""
    if origem.suffix.lower() != ".zip":
        return
    with ZipFile(origem) as pacote:
        arquivos = [n for n in pacote.namelist() if Path(n).name.startswith("Act4 - ")]
        if len(arquivos) != 1:
            return
        anterior = json.loads(pacote.read(arquivos[0]))
    # O mesmo exportador também anexa atributos depois da ascendência do Ato 4.
    fim = max(i for i, p in enumerate(anterior["passives"])
              if p["id"].startswith("AscendancyMonk1"))
    antes = {p["id"] for p in anterior["passives"][:fim + 1]}
    depois = {p["id"] for p in plano["passives"] if not p.get("weapon_set")}
    print("Saem do Ato 4:", sorted(antes - depois))
    print("Entram na parte comum:", sorted(depois - antes))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for nome in ("origem", "arvore", "saida"):
        parser.add_argument(nome, type=Path)
    args = parser.parse_args()
    fonte = ler_exportacao(args.origem)
    arvore = json.loads(args.arvore.read_bytes())
    plano = json.loads(args.saida.read_text(encoding="utf-8"))
    exigir(plano == preparar(fonte, arvore), "O arquivo difere da conversão verificada.")
    exigir(len({p["id"] for p in plano["passives"]}) == 64, "Contagem de IDs inválida.")
    exigir([len(s["support_skills"]) for s in plano["skills"]] == [3, 2, 4, 2],
           "Os suportes mudaram. Confira a seleção do guia.")
    conferir_ato4(args.origem, plano)

    # Remover a cauda uma segunda vez deve deixar o mesmo resultado.
    limpo = deepcopy(fonte)
    limpo["passives"] = limpo["passives"][:64]
    exigir(preparar(limpo, arvore) == plano, "Tratamento inconsistente da cauda.")
    for caso in ("duplicado", "troca de armas", "ramo desconectado", "cauda inesperada"):
        copia = deepcopy(limpo)
        pontos = copia["passives"]
        if caso == "duplicado":
            pontos[1] = pontos[0].copy()
        elif caso == "troca de armas":
            for p in pontos:
                if p.get("weapon_set"):
                    p["weapon_set"] = 3 - p["weapon_set"]
        elif caso == "ramo desconectado":
            # Substitui a ligação inicial por uma passiva existente, distante.
            pontos[0]["id"] = "jewel_slot1996"
        else:
            pontos.append({"id": "dexterity41"})
        try:
            preparar(copia, arvore)
        except ValueError:
            continue
        raise ValueError(f"Entrada indevida aceita: {caso}")
    print("OK: arquivo, caminhos, suportes e quatro casos de erro.")


if __name__ == "__main__":
    main()
