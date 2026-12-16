"""Lê as categorias e os indicadores de compatibilidade da wiki pública poe.fashion."""

import json
import re
import time
from concurrent.futures import ThreadPoolExecutor
from html.parser import HTMLParser
from urllib.error import HTTPError
from urllib.request import Request, urlopen


SITE = "https://poe.fashion"
INDEX = "/cosmetics-wiki"


class WikiPage(HTMLParser):
    """Recolhe links publicados e os dados que alimentam o filtro 'Usable in'."""

    def __init__(self):
        super().__init__()
        self.links = {}
        self.items = None
        self.href = None
        self.label = []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "a":
            self.href = attrs.get("href")
            self.label = []
        if tag == "astro-island" and "/CosmeticGrid." in attrs.get("component-url", ""):
            props = json.loads(attrs["props"])
            # Astro serializa as propriedades como pares [tipo, valor].
            self.items = [item for _, item in props["cosmetics"][1]]

    def handle_data(self, data):
        if self.href and data.strip():
            self.label.append(data.strip())

    def handle_endtag(self, tag):
        if tag == "a" and self.href:
            if self.label:
                self.links[self.href] = self.label
            self.href = None


def _fetch(path):
    request = Request(SITE + path, headers={"User-Agent": "Mozilla/5.0"})
    for attempt in range(3):
        try:
            with urlopen(request, timeout=30) as response:
                return response.read().decode("utf-8")
        except HTTPError as error:
            if error.code not in (429, 502, 503, 504) or attempt == 2:
                raise
            delay = error.headers.get("Retry-After", "")
            time.sleep(int(delay) if delay.isdigit() else 2**attempt)


def _page(path):
    parsed = WikiPage()
    parsed.feed(_fetch(path))
    parsed.close()
    return parsed


def _flag(item, field):
    # Campos ausentes/nulos são desconhecidos. Um false significa somente que
    # a wiki não marcou disponibilidade para o jogo ao montar sua listagem.
    value = item.get(field, [0, None])[1]
    if value is not None and type(value) is not bool:
        raise ValueError(f"Valor inesperado para {field}: {value!r}")
    return value


def _category(entry):
    path, label = entry
    page = _page(path)
    if not page.items:
        raise ValueError(f"Categoria sem registros legíveis: {SITE}{path}")
    rows = []
    for item in page.items:
        slug = item["slug"][1]
        detail = f"{path}/{slug}"
        if detail not in page.links:
            raise ValueError(f"Ficha sem link na página da categoria: {detail}")
        first = _flag(item, "poe1Available")
        second = _flag(item, "poe2Available")
        rows.append({
            "nome_en": item["name"][1],
            "tipo": label,
            "slug": slug,
            "url_fashion": SITE + detail,
            # A grade não publica URLs do PoE2DB nem a origem histórica do MTX.
            "url_poe2": "",
            "tema": "",
            "origem": "",
            "poe1_disponivel": first,
            "poe2_disponivel": second,
            "compartilhado": first is True and second is True,
        })
    return rows


def fashion():
    """Lista os itens de todas as categorias, inclusive os sem indicação para ambos os jogos."""
    index = _page(INDEX)
    categories = {path: label[0] for path, label in index.links.items()
                  if re.fullmatch(r"/cosmetics-wiki/[a-z0-9-]+", path)}
    if not categories:
        raise ValueError("O índice do poe.fashion não retornou categorias.")
    # A página inicial omite 'Uncategorized'. A busca global também relaciona
    # as categorias sem destaque, como a que contém o Hideout Music Player.
    for item in json.loads(_fetch("/cosmetics-search.json")):
        key = item["categoryKey"]
        if not re.fullmatch(r"[a-z0-9-]+", key):
            raise ValueError(f"Chave de categoria inválida: {key!r}")
        categories.setdefault(f"{INDEX}/{key}", item["category"]["displayName"])
    # Limita as requisições simultâneas ao servidor público.
    with ThreadPoolExecutor(max_workers=3) as pool:
        return [row for category in pool.map(_category, categories.items()) for row in category]
