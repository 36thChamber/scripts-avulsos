"""Cruza os índices de microtransações de PoEDB e PoE2DB por item e variante."""

from collections import Counter, defaultdict
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from html import unescape
from pathlib import PurePosixPath
import re
from urllib.request import Request, urlopen


POE1 = "https://poedb.tw"
POE2 = "https://poe2db.tw"

# Os dois detalhes apontam para MicrotransactionWitchCorpseSlamFinisherEffect.
# No índice do PoE1 o nome inglês do mesmo item tem um erro de digitação.
ALIAS_POE1 = {
    "Umbral_Tentacle_Slam_Rare_Finisher_Effect": "Umbral_Tentacle_Slame_Rare_Finisher_Effect",
}

# Dois componentes de refúgio têm ficha marcada para os dois jogos, mas
# não aparecem no índice do PoE1. Para o controlador, a fonte do primeiro
# jogo é a lista de decorações da base, que o chama de Maze Hideout Controller.
COMPONENTES_REFUGIO = {
    "Ornate_Carpet": ("https://poedb.tw/pt/Ornate_Carpet", "Apex of Divinity Hideout"),
    "Labyrinth_Controller": ("https://pathofhideouts.com/bases/labyrinth-hideout/", "Labyrinth Hideout"),
}


@dataclass(frozen=True)
class Item:
    slug: str
    nome: str
    icone: str
    marcadores: tuple[str, ...]
    origem: str
    descricao: str


def _baixar(url):
    pedido = Request(url, headers={"User-Agent": "Mozilla/5.0"})
    with urlopen(pedido, timeout=45) as resposta:
        return resposta.read().decode("utf-8")


def _texto(fragmento):
    return " ".join(unescape(re.sub(r"<[^>]+>", "", fragmento)).split())


def _valor(expressao, bloco):
    resultado = re.search(expressao, bloco, re.S)
    return resultado[1] if resultado else ""


def _indice(url):
    pagina = _baixar(url)
    itens = []
    for cartao in pagina.split('<div class="col">')[1:]:
        titulo = re.search(r'<div class="fw-bold"><a class="MTXTypes" href="([^"]+)">(.*?)</a>', cartao)
        if not titulo:
            continue
        icone = _valor(r'<img\b[^>]*src="[^"]*/image/([^"]+)"', cartao)
        propriedades = re.findall(r'<div class="property">(.*?)</div>', cartao, re.S)
        marcadores, origens = (), []
        for propriedade in propriedades:
            valor = _texto(propriedade)
            if re.search(r"^(Cost|Custo|Category|Categoria|Tags):", valor, re.I):
                continue
            if ":" in valor or valor in {"Free", "Grátis", "Gratuito"}:
                origens.append(valor)
            else:
                marcadores = tuple(parte.strip() for parte in valor.split(", "))
        descricao = _texto(_valor(r'<div class="implicitMod">(.*?)</div>', cartao))
        itens.append(Item(unescape(titulo[1]), _texto(titulo[2]), icone, marcadores,
                          " | ".join(origens), descricao))
    # A contagem declarada detecta páginas incompletas e mudanças na marcação.
    total = _valor(r'<h5 class="card-header">[^<>]+?/(\d+)\s*</h5>', pagina)
    if not total or len(itens) != int(total):
        raise ValueError(f"Índice incompleto em {url}: {len(itens)} itens, total informado {total}")
    return itens


def _icones_compartilhados(slug):
    # Nomes idênticos às vezes designam objetos diferentes (como Goddess Statue).
    # Quando as artes divergem, conferimos os dois campos no detalhe da variante.
    detalhe = _baixar(f"{POE2}/us/{slug}")
    resultado = set()
    for bloco in detalhe.split('<div class="itemboximage">')[1:]:
        icone = _valor(r'<img\b[^>]*src="[^"]*/image/([^"]+)"', bloco)
        flags = re.findall(r'Path of Exile ([12])</div>\s*<div class="value">([01?])</div>', bloco)
        if icone and dict(flags) == {"1": "1", "2": "1"}:
            resultado.add(icone)
    return resultado


def _classificar(item, local):
    # Em pets e itens do refúgio, a primeira propriedade pode ser apenas o tema.
    # A pasta da arte e a descrição distinguem esses casos dos itens equipáveis.
    tags = item.marcadores
    traduzidas = local.marcadores if local else ()
    tema = ", ".join(tags)
    if item.slug in ("Fractured_Rhoa_Mount_Effect", "Karui_Rhoa_Mount_Effect"):
        return "Rhoa Mount Effect", "Efeito de montaria Rhoa", ", ".join(tags[1:])
    if "/Pets/" in item.icone or item.descricao.startswith("Summons your pet"):
        return "Pet", "Mascote", ", ".join(t for t in tags if t != "Pet")
    if ("/Hideout/" in item.icone or item.slug == "Hideout_Music_Player"
            or item.descricao.startswith("Creates an object in your hideout")):
        if "Map Device" in item.nome:
            return "Map Device", "Dispositivo de mapas", tema
        return "Hideout Decoration", "Decoração de refúgio", tema
    if tags == ("Race Rewards",):
        return "Race Reward Skin", "Visual de recompensa de corrida", tema
    if item.nome == "Golden Path" and "/Footprints/" in item.icone:
        return "Footprints Effect", "Efeito de pegadas", tema
    return (tags[0] if tags else "", traduzidas[0] if traduzidas else "", ", ".join(tags[1:]))


def cosmeticos():
    """Devolve registros presentes nos dois índices, com os nomes e links localizados.

    Inclui consumíveis e registros internos para que o chamador aplique seu escopo.
    O campo variante diferencia artes distintas publicadas sob o mesmo nome.
    """
    urls = (f"{POE1}/us/Microtransactions", f"{POE2}/us/Microtransactions",
            f"{POE2}/pt/Microtransactions")
    with ThreadPoolExecutor(max_workers=3) as grupo:
        primeiro, segundo, portugues = grupo.map(_indice, urls)
    por_slug = defaultdict(list)
    for item in primeiro:
        por_slug[item.slug].append(item)
    locais = {(item.slug, item.icone): item for item in portugues}

    candidatos = []
    a_conferir = set()
    for item in segundo:
        pares = por_slug.get(item.slug) or por_slug.get(ALIAS_POE1.get(item.slug))
        if not pares:
            if item.slug in COMPONENTES_REFUGIO:
                a_conferir.add(item.slug)
                candidatos.append((item, None, True))
            continue
        par = next((p for p in pares if p.icone == item.icone), None)
        if not par:
            a_conferir.add(item.slug)
        candidatos.append((item, par or pares[0], par is None))
    with ThreadPoolExecutor(max_workers=4) as grupo:
        conferidos = dict(zip(a_conferir, grupo.map(_icones_compartilhados, a_conferir)))

    resultados = {}
    for item, par, conferir in candidatos:
        if conferir and item.icone not in conferidos[item.slug]:
            continue
        chave = (item.slug, item.icone)
        if chave in resultados:
            continue
        local = locais.get(chave)
        tipo, tipo_pt, tema = _classificar(item, local)
        interno = re.search(r'\[DNT[^\]]*\]|\bTest Pole\b', item.nome + " " + item.descricao, re.I)
        if item.slug in COMPONENTES_REFUGIO:
            url_poe1, origem = COMPONENTES_REFUGIO[item.slug]
        else:
            url_poe1, origem = f"{POE1}/pt/{par.slug}", item.origem or par.origem
        resultados[chave] = {
            "nome_pt": local.nome if local else "",
            "nome_en": item.nome,
            "tipo": tipo,
            "tipo_pt": tipo_pt,
            "tema": tema,
            "origem": origem,
            "url_poe1": url_poe1,
            "url_poe2": f"{POE2}/{'pt' if local else 'us'}/{item.slug}",
            "variante": "",
            "sinal_interno": interno[0] if interno else "",
        }

    por_nome = Counter(slug for slug, _ in resultados)
    for (slug, icone), dados in resultados.items():
        if por_nome[slug] > 1:
            dados["variante"] = PurePosixPath(icone).stem
    return list(resultados.values())
