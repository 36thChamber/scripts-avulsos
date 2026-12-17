"""Publica as ofertas de todas as classes sem links externos às lojas."""

import csv
from collections import defaultdict
from datetime import date
from pathlib import Path

from fashion import fashion
from lojas_monge import ofertas
from monge import ler_confirmacoes


PASTA = Path(__file__).parent / "lista"


def selecionar():
    provas = ler_confirmacoes()
    comuns = {x["nome_en"] for x in fashion() if x["compartilhado"]}
    itens = []
    with (PASTA / "cosmeticos.csv").open(encoding="utf-8-sig") as arquivo:
        for pt, en, categoria, conjunto, variante, *_ in list(csv.reader(arquivo))[1:]:
            # Uma confirmação por nome não distingue artes homônimas.
            ok = (variante in provas["variante"] if variante else
                  en in comuns or en in provas["nome_en"])
            if variante and not ok and en != "Warp Rune":
                continue
            itens.append(dict(nome_pt=pt, nome_en=en, categoria=categoria,
                              conjunto=conjunto, variante=variante, confirmado=ok))
    return ofertas(itens, somente_global=True)


def link(x):
    return f"[{x['preco']} pts · PoE {x['loja']}]({x['compra']})"


def publicar(itens):
    conjuntos, categorias = defaultdict(list), defaultdict(list)
    for x in itens:
        if x["conjunto"]:
            conjuntos[x["conjunto"]].append(x)
        else:
            categorias[x["categoria"]].append(x)
    # Um elmo avulso não representa uma oferta do conjunto inteiro.
    for nome, grupo in list(conjuntos.items()):
        if len(grupo) == 1 and not grupo[0]["oferta_conjunto"]:
            categorias[grupo[0]["categoria"]].extend(conjuntos.pop(nome))
    hoje = date.today().strftime("%d/%m/%Y")
    linhas = ["# Cosméticos à venda para PoE 1 e PoE 2", "",
              "[Loja do PoE 1](https://www.pathofexile.com/shop) · [Loja do PoE 2](https://pathofexile2.com/shop)", "",
              f"**{len(itens)} peças e variantes** em {hoje}, incluindo **{len(conjuntos)} conjuntos de armadura**. Todas as classes.", "",
              "Clique no preço para abrir a loja. Se houver variantes, selecione o nome em inglês indicado. "
              "Use a mesma subconta no PC. Confira o tipo de arma ou habilidade exigido. Os preços podem mudar.", "",
              "## Conjuntos de armadura", "",
              "O preço de cada pacote cobre as peças incluídas. Vendas individuais aparecem separadamente.", "",
              "| Conjunto | Pacote | Peças e opções avulsas |", "|---|---|---|"]
    for nome, grupo in sorted(conjuntos.items()):
        pacotes, partes = {}, []
        for x in grupo:
            pacote = x["oferta_conjunto"]
            if pacote:
                pacotes[pacote["produto"]] = link(pacote)
            partes.append(x["nome_en"] + ("" if x["pacote"] else " " + link(x)))
        links = "<br>".join(f"{k} {v}" for k, v in pacotes.items())
        linhas.append(f"| {nome} | {links or '—'} | {'<br>'.join(partes)} |")
    for categoria, grupo in sorted(categorias.items()):
        linhas.extend(["", f"## {categoria}", "", "| Cosmético | Oferta na loja | Comprar |", "|---|---|---|"])
        for x in sorted(grupo, key=lambda i: i["produto"]):
            linhas.append(f"| {x['nome_pt'] or x['nome_en']} | {x['produto']} | {link(x)} |")
    (PASTA / "compras.md").write_text("\n".join(linhas) + "\n", encoding="utf-8")
    with (PASTA / "compras.csv").open("w", newline="", encoding="utf-8-sig") as arquivo:
        tabela = csv.writer(arquivo, lineterminator="\n")
        tabela.writerow(["Categoria", "Conjunto", "Nome", "Nome em inglês", "Oferta", "Pontos", "Loja", "Compra", "Data"])
        for x in itens:
            tabela.writerow([x[k] for k in ("categoria", "conjunto", "nome_pt", "nome_en", "produto",
                                             "preco", "loja", "compra")] + [hoje])


if __name__ == "__main__":
    publicar(selecionar())
