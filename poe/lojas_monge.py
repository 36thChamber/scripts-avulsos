"""Consulta as ofertas pessoais em pontos para cosméticos já confirmados no PoE 2."""

import json
from concurrent.futures import ThreadPoolExecutor
from urllib.request import Request, urlopen


CATEGORIAS = {
    "ArmourEffects": "armour-effects", "BackAttachments": "back-attachments",
    "WeaponEffects": "weapon-effects", "FinisherEffects": "finisher-effects",
    "Portals": "portals", "CharacterEffects": "character-effects",
    "FootprintEffects": "footprint-effects", "Pets": "pets", "Hideout": "hideout",
    "AlternateSkillEffects": "alternate-skill-effects", "Bundles": "bundles",
}


def consultar(jogo):
    url = f"https://pathofexile2.com/api/shop-microtransactions?game=poe{jogo}"
    with urlopen(Request(url, headers={"User-Agent": "Mozilla/5.0"}), timeout=35) as resposta:
        dados = json.load(resposta)
    if dados["meta"]["game"] != f"poe{jogo}" or not dados["data"]:
        raise ValueError(f"Loja inválida para PoE {jogo}")
    return dados["data"]


def pagina(jogo, grupo):
    # O endereço abre o seletor quando várias cores ou modelos usam a mesma página.
    if jogo == 2:
        return "https://pathofexile2.com/shop/item/" + grupo["id"]
    categoria = next((CATEGORIAS[tag] for tag in grupo["tags"] if tag in CATEGORIAS), "new-items")
    return f"https://www.pathofexile.com/shop/category/{categoria}#microtransaction-{grupo['id']}"


def nome_loja(item):
    if item["nome_en"] == "Warp Rune":
        cor = item["variante"].removeprefix("WarpRunesHideoutDecoration")
        return f"{cor} Warp Rune Hideout Decoration"
    return item["nome_en"]


def ofertas(itens, somente_global=False):
    # Comparação por nome exato, com sufixos que diferem entre a loja e a ficha.
    por_nome = {}
    for item in itens:
        nome = nome_loja(item)
        for alias in (nome, nome + " Effect", nome + " Decoration", nome.removesuffix(" Footprints Effect") + " Footprints"):
            por_nome[alias] = nome
    candidatos = {}
    globais = set()
    with ThreadPoolExecutor(2) as pool:
        lojas = list(pool.map(consultar, (2, 1)))
    for jogo, loja in zip((2, 1), lojas):
        for grupo in loja:
            for produto in grupo.get("variants", [grupo]):
                if not produto.get("forsale") or produto.get("guild") or produto.get("isMysteryPack"):
                    continue
                preco = produto.get("cost")
                if not preco or produto.get("visibleOnlyInPackage"):
                    continue
                # Apenas pacotes com conteúdo garantido. Uma peça interna pode
                # ter preço próprio nos dados mesmo sem venda avulsa.
                pacote = produto["name"].endswith("Armour Pack")
                nomes = [produto["name"]]
                if pacote:
                    nomes = [parte["item"]["name"] for parte in produto["items"]]
                for nome in nomes:
                    if nome not in por_nome:
                        continue
                    chave = (por_nome[nome], pacote)
                    # A presença na loja global do segundo jogo também valida
                    # uma oferta mais barata para o mesmo visual na primeira.
                    if jogo == 2 or any(t.startswith("PoE2") for t in grupo["tags"]):
                        globais.add(chave[0])
                    if chave not in candidatos or preco < candidatos[chave]["preco"]:
                        candidatos[chave] = dict(preco=preco, loja=jogo, produto=produto["name"],
                                                 compra=pagina(jogo, grupo), pacote=pacote)
    resultado = []
    for item in itens:
        nome = nome_loja(item)
        if somente_global and nome not in globais and not item.get("confirmado"):
            continue
        avulso = candidatos.get((nome, False))
        conjunto = candidatos.get((nome, True))
        if avulso or conjunto:
            resultado.append(dict(item, **(avulso or conjunto), oferta_conjunto=conjunto))
    return resultado
