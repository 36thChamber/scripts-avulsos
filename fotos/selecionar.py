"""Valida a seleção revisada e monta um álbum com cópias integrais e índice local."""
import argparse
import csv
from collections import defaultdict
from pathlib import Path
from shutil import copyfile

from conferir import ler
from galeria import gerar
from inventario import digest, folhas


def escolhas(trabalho, fotos):
    # Exige uma decisão por arquivo, mesmo em caso de duplicatas exatas.
    decisoes = {}
    for linha in (trabalho / "escolhas.txt").read_text(encoding="utf-8-sig").splitlines():
        if not linha.strip():
            continue
        codigo, opcao, motivo = linha.split(maxsplit=2)
        if codigo in decisoes or opcao not in {"+", "-"}:
            raise ValueError(f"Escolha inválida: {linha}")
        decisoes[codigo] = (opcao == "+", motivo)
    ids = {f["id"] for f in fotos}
    if ids != decisoes.keys():
        raise ValueError(f"Confira os códigos: {ids ^ decisoes.keys()}")
    vistos = set()
    for foto in fotos:
        sim, foto["motivo"] = decisoes[foto["id"]]
        foto["arquivo"] = ""
        if sim:
            if foto["sha256"] in vistos:
                raise ValueError(f"Foto repetida na seleção: {foto['id']}")
            vistos.add(foto["sha256"])
            foto["arquivo"] = "Fotos/" + foto["id"] + Path(foto["origem"]).suffix.lower()


def revisar(trabalho, fotos, plano):
    """Confere todos os grupos, inclusive os formados só por fotos não escolhidas."""
    selecionadas = {f["id"] for f in fotos if f["arquivo"]}
    marcas = ler(trabalho / "rostos.json")
    excluir = set(plano.get("excluir", []))
    mover = {int(k): v for k, v in plano.get("mover", {}).items()}
    preferir = set(plano.get("preferir", []))
    incertos = set(plano.get("incertos", []))
    indices = {int(m["codigo"]) for m in marcas}
    invalidos = (excluir | preferir | incertos | mover.keys()) - indices
    if invalidos or excluir.intersection(mover):
        raise ValueError(f"Revise as referências no plano: {invalidos | excluir.intersection(mover)}")

    grupos = defaultdict(list)
    for m in marcas:
        n = int(m["codigo"])
        if n in excluir:
            continue
        grupo = mover.get(n, int(m["grupo"][1:]))
        m["recorte"] = str(trabalho / "recortes" / (m["codigo"] + ".jpg"))
        grupos[grupo].append(m)
    ausentes, catalogo = [], []
    for grupo, lista in grupos.items():
        ids = [m["foto"] for m in lista]
        if len(set(ids)) < len(ids):
            raise ValueError(f"Grupo {grupo} com duas ocorrências na mesma foto: {ids}")
        if not selecionadas.intersection(ids):
            ausentes.append((grupo, ids))
            continue

        def ordem(m):
            # Privilegia um retrato escolhido à mão e fotos que estarão no álbum.
            n = int(m["codigo"])
            return (m["foto"] in selecionadas, n in preferir, n not in incertos,
                    min(m["caixa"][2:]) * m["confianca"])

        lista.sort(key=ordem, reverse=True)
        melhor = lista[0]
        # "R" sinaliza a necessidade de revisão. O tamanho é uma heurística visual.
        incerto = (int(melhor["codigo"]) in incertos or min(melhor["caixa"][2:]) < 40
                   or melhor["confianca"] < .78)
        catalogo.append(("R" if incerto else "P", grupo, lista))
    if ausentes:
        raise ValueError(f"Grupos que precisam de foto na seleção: {ausentes}")
    contagem = {"P": 0, "R": 0}
    pessoas = {}
    for tipo, grupo, lista in sorted(catalogo):
        contagem[tipo] += 1
        pessoas[f"{tipo}{contagem[tipo]:03}"] = lista
    return pessoas


def copiar(origem, destino, item):
    """Copia sem recompressão. Os nomes de saída não dependem do nome de entrada."""
    arq = destino / item["arquivo"]
    arq.parent.mkdir(parents=True, exist_ok=True)
    copyfile(origem / item["origem"], arq)
    if digest(arq) != item["sha256"]:
        raise OSError(f"Cópia divergente: {item['id']}")


def tabela(destino, fotos, pessoas):
    por_foto = defaultdict(list)
    for codigo, lista in pessoas.items():
        for marca in lista:
            por_foto[marca["foto"]].append(codigo)
    with (destino / "Inventário.csv").open("w", encoding="utf-8-sig", newline="") as saida:
        csv_out = csv.writer(saida, delimiter=";")
        csv_out.writerow(["Foto", "Nome original", "Largura", "Altura", "Escolhida", "Motivo",
                          "Códigos visuais", "Arquivo", "SHA-256"])
        por_hash = {}
        for f in fotos:
            # Uma duplicata exata herda as marcações da primeira foto idêntica.
            ids = por_hash.setdefault(f["sha256"], por_foto[f["id"]])
            nome = f["origem"]
            if nome.lstrip().startswith(("=", "+", "-", "@")):
                nome = "'" + nome
            csv_out.writerow([f["id"], nome, f["largura"], f["altura"],
                              "Sim" if f["arquivo"] else "Não", f["motivo"],
                              " ".join(ids), f["arquivo"], f["sha256"]])


def montar(origem, trabalho, destino, titulo, simular=False):
    inv = ler(trabalho / "inventario.json")
    plano = ler(trabalho / "revisao.json")
    fotos = inv["fotos"]
    escolhas(trabalho, fotos)
    for item in fotos + inv["videos"]:
        nome = item["origem"]
        if Path(nome).name != nome or digest(origem / nome) != item["sha256"]:
            raise ValueError(f"Confira o arquivo de entrada: {nome}")
    pessoas = revisar(trabalho, fotos, plano)
    clipe = None
    if plano.get("video"):
        clipe = next(v for v in inv["videos"] if v["id"] == plano["video"])
        clipe["arquivo"] = "Vídeo/" + clipe["id"] + Path(clipe["origem"]).suffix.lower()
    selecionadas = [f for f in fotos if f["arquivo"]]
    if not selecionadas:
        raise ValueError("Seleção vazia.")
    print(len(selecionadas), "fotos selecionadas de", len(fotos))
    for tipo in ("P", "R"):
        print(tipo, sum(k.startswith(tipo) for k in pessoas))
    folhas([(f"{k}   {v[0]['foto']}   {v[0]['codigo']}", v[0]["recorte"]) for k, v in pessoas.items()],
           trabalho, "indice", 10, 8, 150, 162)
    if simular:
        return
    # Uma nova pasta impede que sobras de uma seleção anterior entrem na montagem.
    destino.mkdir(parents=True, exist_ok=False)
    for item in selecionadas:
        copiar(origem, destino, item)
    if clipe:
        copiar(origem, destino, clipe)
    tabela(destino, fotos, pessoas)
    gerar(destino, titulo, fotos, pessoas, clipe["arquivo"] if clipe else None)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for nome in ("origem", "trabalho", "destino"):
        parser.add_argument(nome, type=Path)
    parser.add_argument("--titulo", default="Álbum da semana")
    parser.add_argument("--simular", action="store_true")
    args = parser.parse_args()
    montar(args.origem, args.trabalho, args.destino, args.titulo, args.simular)
