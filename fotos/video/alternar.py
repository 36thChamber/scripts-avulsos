"""Separe grupos visualmente parecidos sem mexer na duração das cenas."""
import argparse
import json
from collections import Counter, defaultdict
from itertools import combinations
from math import sqrt
from pathlib import Path


def pontuar(cenas, catalogo):
    """Compare os códigos locais de rostos. Um rosto distante pesa menos."""
    inv = json.loads((catalogo / "inventario.json").read_text(encoding="utf-8-sig"))
    marcas = json.loads((catalogo / "rostos.json").read_text(encoding="utf-8-sig"))
    tamanhos = {f["id"]: (f["largura"], f["altura"]) for f in inv["fotos"]}
    grupos = defaultdict(dict)
    for m in marcas:
        foto = m["foto"]
        w, h = tamanhos[foto]
        _, _, a, b = m["caixa"]
        grupos[foto][m["grupo"]] = min(1., 7*sqrt(a*b/(w*h)))

    pesos = []
    for c in cenas:
        itens = Counter()
        for nome in c.get("fotos", []):
            foto = Path(nome).stem
            if foto not in tamanhos:
                raise ValueError(f"Foto sem código no inventário: {foto}")
            itens |= Counter(grupos[foto])
        pesos.append(itens)
    # O teto evita que uma foto de plateia domine todas as trocas.
    return {(i, j): min(4., sum(pesos[i][g]*pesos[j][g] for g in pesos[i].keys()
                               & pesos[j].keys()))
            for i, j in combinations(range(len(cenas)), 2)}


def alternar(cenas, catalogo):
    """Faça trocas que melhoram o plano, apenas entre posições autorizadas."""
    pares = pontuar(cenas, catalogo)
    ordem = list(range(len(cenas)))
    classes = defaultdict(list)
    for i, c in enumerate(cenas):
        if c.get("troca"):
            if c["tipo"] != "fotos":
                raise ValueError("Marque apenas cenas de fotos para troca.")
            classes[c["troca"]].append(i)
    candidatas = [ij for pos in classes.values() for ij in combinations(pos, 2)]
    janela = [(i, i+d, peso) for d, peso in enumerate((0, 10, 3, 1, .35)) if d
              for i in range(len(ordem)-d)]

    def custo():
        return sum(pares[tuple(sorted((ordem[i], ordem[j])))]*p for i, j, p in janela)

    def trocar(i, j):
        ordem[i], ordem[j] = ordem[j], ordem[i]

    inicial = atual = custo()
    while True:
        melhor, escolha = atual, None
        for i, j in candidatas:
            trocar(i, j)
            novo = custo()
            trocar(i, j)
            if novo < melhor - 1e-7:
                melhor, escolha = novo, (i, j)
        if escolha is None:
            break
        trocar(*escolha)
        atual = melhor
    print(f"Índice de repetição nas quatro cenas seguintes: {inicial:.2f} → {atual:.2f}")
    # Mova só a lista de imagens. As marcas de som e os tempos ficam no lugar.
    return [dict(c, fotos=cenas[ordem[i]]["fotos"]) if c.get("troca") else c
            for i, c in enumerate(cenas)]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for nome in ("plano", "catalogo", "destino"):
        parser.add_argument(nome, type=Path)
    args = parser.parse_args()
    plano = json.loads(args.plano.read_text(encoding="utf-8-sig"))
    plano["cenas"] = alternar(plano["cenas"], args.catalogo)
    with args.destino.open("x", encoding="utf-8") as arquivo:
        json.dump(plano, arquivo, ensure_ascii=False, indent=2)
