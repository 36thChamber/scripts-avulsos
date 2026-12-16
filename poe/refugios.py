"""Recolhe bases de refúgio compartilhadas, que têm um catálogo próprio fora das MTX."""

from html.parser import HTMLParser
from urllib.parse import urljoin
from urllib.request import Request, urlopen


CATALOGO = "https://pathofhideouts.com/bases/"
INDICE_POE1 = "https://poedb.tw/pt/Hideout"
INDICE_POE2 = "https://poe2db.tw/pt/Hideout"

# A mesma base pode ter um nome interno diferente no catálogo do segundo jogo.
# Os ícones nos dois índices identificam TempleOfChaosHideout e Exilecon2026Hideout.
ALIAS_POE2 = {
    "apex-of-divinity-hideout": "estate-hideout",
    "exilecon-2026-hideout": "gardens-hideout",
}

# O índice agrupa ofertas avulsas e caixas como "Store". Os catálogos das
# caixas em https://poe.fashion/mystery-boxes identificam a origem de cada base.
CAIXAS = {
    "The Last of the Druids": (
        "alpine-plateau-hideout", "civic-square-hideout", "mausoleum-hideout",
        "vastiri-plains-hideout",
    ),
    "Return of the Ancients": (
        "jungle-clearing-hideout", "overgrown-apex-hideout", "sacrificial-apex-hideout",
        "volcanic-cave-hideout",
    ),
    "Curse of the Allflame": (
        "frozen-lake-hideout", "the-sovereign-hideout", "wildfire-clearing-hideout",
    ),
}

# As fichas em https://pathofhideouts.com/bases/<chave>/ identificam o nome do
# pacote e a edição. O meio de obtenção e a edição ficam em colunas distintas.
PACOTES = {
    "apex-of-divinity-hideout": ("Path of Exile 2 Full Release", "Archon of Divinity"),
    "arcane-isle-hideout": ("Keepers of the Flame", "Supreme Verdant Magus"),
    "beacon-of-salvation-hideout": ("Path of Exile 2 Early Access", "Liberator of Wraeclast"),
    "bloodreaver-manor-hideout": ("Return of the Ancients", "Eternal Bloodreaver"),
    "krakens-cove-hideout": ("The Last of the Druids", "Kalguuran Captain"),
    "labyrinth-hideout": ("Path of Exile 2 Full Release", "Archon of Ash"),
    "plateau-of-the-gods-hideout": ("Rise of the Abyssal", "Herald of Justice"),
    "saints-end-monastery-hideout": ("Curse of the Allflame", "Remidus Saint"),
    "the-dreadnought-hideout": ("Path of Exile 2 Early Access", "King of the Faridun"),
    "titan-apex-hideout": ("Mirage", "Supreme Curator of Wisdom"),
    "vastiri-racecourse-hideout": ("Settlers of Kalguur", "Sacred Paladin"),
}


class LinksDoCatalogo(HTMLParser):
    """Captura links de uma classe e seus rótulos visíveis, na ordem de exibição."""

    def __init__(self, classe):
        super().__init__()
        self.classe = classe
        self.links = []
        self.href = ""
        self.rotulos = []

    def handle_starttag(self, tag, attrs):
        if tag == "a":
            atributos = dict(attrs)
            if self.classe in atributos.get("class", "").split():
                self.href = atributos["href"]
                self.rotulos = []

    def handle_data(self, data):
        if self.href and data.strip():
            self.rotulos.append(data.strip())

    def handle_endtag(self, tag):
        if tag == "a" and self.href:
            self.links.append((self.href, self.rotulos))
            self.href = ""


def links(url, classe):
    leitor = LinksDoCatalogo(classe)
    pedido = Request(url, headers={"User-Agent": "CatalogoPoE/1.0"})
    with urlopen(pedido, timeout=45) as resposta:
        leitor.feed(resposta.read().decode("utf-8"))
    leitor.close()
    if not leitor.links:
        raise ValueError(f"Não foram encontrados links da classe {classe!r} em {url}")
    return leitor.links


def indice_de_nomes(url):
    return {
        href.lower().replace("_", "-"): (rotulos[0], urljoin(url, href))
        for href, rotulos in links(url, "WorldAreas")
        if rotulos
    }


def refugios():
    """Retorna as bases marcadas para ambos os jogos no Path of Hideouts.

    O índice de áreas de cada cliente também contém locais sem disponibilização
    pública comprovada, como Sunken Palace Hideout em dezembro de 2026. O diretório
    comunitário identifica as bases oferecidas aos jogadores e o meio de obtenção.
    A descrição de origem registra como a base foi oferecida historicamente.
    """
    nomes_poe1 = indice_de_nomes(INDICE_POE1)
    nomes_poe2 = indice_de_nomes(INDICE_POE2)
    origens = {
        "Store": "Loja",
        "Supporter pack": "Pacote de apoiador",
        "Event reward": "Recompensa de evento",
        "League reward": "Recompensa de liga",
        "Free": "Desbloqueio gratuito no jogo",
    }
    historico = {
        chave: (caixa, f"Caixa misteriosa — {caixa}")
        for caixa, chaves in CAIXAS.items()
        for chave in chaves
    }
    historico.update({
        chave: (edicao, f"Pacote de apoiador — {pacote}")
        for chave, (edicao, pacote) in PACOTES.items()
    })
    for ano in (2023, 2026):
        historico[f"exilecon-{ano}-hideout"] = (f"ExileCon {ano}", "Recompensa de evento")
    bases = []
    for href, rotulos in links(CATALOGO, "base-card"):
        nome, aquisicao, jogos = rotulos[:3]
        if set(jogos.split(" · ")) != {"PoE 1", "PoE 2"}:
            continue
        chave = href.rstrip("/").rsplit("/", 1)[-1]
        nome_pt, url_poe1 = nomes_poe1[chave]
        _, url_poe2 = nomes_poe2[ALIAS_POE2.get(chave, chave)]
        origem = "Loja" if aquisicao.endswith(" points") else origens.get(aquisicao, aquisicao)
        tema, origem = historico.get(chave, ("Edição de estreia sem identificação", origem))
        bases.append({
            "nome_pt": nome_pt,
            "nome_en": nome,
            "tipo": "Hideout",
            "tipo_pt": "Refúgio",
            "tema": tema,
            "origem": origem,
            "url_poe1": url_poe1,
            "url_poe2": url_poe2,
        })
    if not bases:
        raise ValueError(f"Nenhum refúgio compartilhado encontrado em {CATALOGO}")
    return bases
