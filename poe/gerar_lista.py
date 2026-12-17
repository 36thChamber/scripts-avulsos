"""Publica em Markdown e CSV o cruzamento dos catálogos de cosméticos de PoE."""

import argparse
import csv
from collections import Counter, defaultdict
from concurrent.futures import ThreadPoolExecutor
from datetime import date
from pathlib import Path

from armaduras import ESPACOS, identificar_conjuntos
from catalogo import cosmeticos
from fashion import fashion
from legado import nomes_historicos
from monge import escrever_monge
from refugios import refugios


# Os grupos distinguem a procedência documentada da compatibilidade atual.
GRUPOS = {
    "poe1": "Cosméticos com histórico documentado no PoE 1",
    "sem-data": "Cosméticos compartilhados com estreia sem identificação",
    "poe2": "Cosméticos compartilhados vinculados a lançamentos do PoE 2",
    "complementos": "Decoração padrão, perfil e registros com disponibilidade especial",
}
CAMPOS = {
    "nome_pt": "Nome em português", "nome_en": "Nome em inglês", "categoria": "Categoria no PoE 2",
    "conjunto": "Conjunto de armadura", "variante": "Variante", "lista": "Lista", "historico": "Histórico", "tema": "Tema", "origem": "Obtenção ou evento",
    "observacao": "Observação", "url_poe1": "Ficha PoE 1", "url_poe2": "Ficha PoE 2",
    "fonte_historica": "Fonte histórica",
}
CATEGORIAS = {
    "Amulet skin": "Amuletos", "Apparition": "Aparições", "Back attachment": "Asas e adornos dorsais",
    "Belt skin": "Cintos", "Body armour skin": "Armaduras de torso", "Boot skin": "Botas",
    "Character effect": "Efeitos de personagem", "Character skin": "Aparências de personagem",
    "Charge effect": "Efeitos de cargas", "Chest effect": "Efeitos ao abrir baús", "Cursor": "Cursores",
    "Dodge roll effect": "Efeitos de esquiva", "Finisher effect": "Efeitos de finalização",
    "Flask and charm skin": "Frascos e talismãs", "Footprints": "Pegadas", "Glove skin": "Luvas",
    "Helmet attachment": "Acessórios de elmo", "Helmet skin": "Elmos", "Hideout": "Bases de refúgio",
    "Hideout decoration": "Decorações de refúgio", "Hip attachment": "Acessórios de cintura",
    "Jewel skin": "Joias", "Level-up effect": "Efeitos ao subir de nível", "Map Device": "Dispositivos de mapas",
    "Pet": "Mascotes", "Portal effect": "Portais", "Portrait frame": "Molduras de retrato",
    "Ring skin": "Anéis", "Skill effect": "Efeitos de habilidades", "Tracking scroll": "Perfil e estatísticas",
    "Weapon effect": "Efeitos de arma", "Weapon skin": "Armas, aljavas e escudos",
    "Wyvern form skin": "Formas de serpe", "Bear form skin": "Formas de urso",
    "Wolf form skin": "Formas de lobo",
}
EVENTOS_2 = (
    "path of exile 2", "full release", "dawn of the hunt", "rise of the abyssal",
    "third edict", "last of the druids", "return of the ancients", "conquerors of wraeclast",
    "runes of aldur", "forbidden rites",
)
EXPANSOES_1 = {
    "archnemesis", "atlas of worlds", "bestiary", "betrayal", "blight", "closed beta",
    "crucible", "curse of the allflame", "delirium", "delve", "expedition", "forsaken masters",
    "harvest", "heist", "incursion", "keepers of the flame", "lake of kalandra", "legion",
    "mercenaries of trarthus", "metamorph", "mirage", "necropolis", "open beta", "release",
    "ritual", "scourge", "sentinel", "settlers of kalguur", "synthesis", "the fall of oriath",
    "the forbidden sanctum", "trial of the ancestors", "ultimatum", "war for the atlas",
    *(f"{ano} core" for ano in range(2019, 2025)),
}
DESAFIOS_1 = {
    "Perandus", "Prophecy", "Essence", "Breach", "Legacy", "Delve", "Metamorph", "Harvest",
    "Heist", "Expedition", "Scourge", "Archnemesis", "Settlers", "Phrecia", "Mercenaries",
    "Keepers", "Mirage", "Allflame", "Covens", "Aug2025Gauntlet", "Apr2026Gauntlet",
}
PADRAO = {"Alva", "Stash", "Guild Stash", "Waypoint", "Relic Locker"}
KIRAC = ("Archon of the Atlas ", "Echoes of the Maven ", "High Templar's War Regalia ", "Eradicator of Decay ")
# Anúncios da GGG identificam algumas origens que não constam nas fichas atuais.
ANUNCIOS_1 = {
    "3689054695001199075": {"Item Display Case"},
    "1688222120322246056": {"Miracle Map Device I", "Miracle Map Device II", "Miracle Map Device III"},
    "797827700287864952": {"Arcane Isle Hideout", "Eternal Champion of Theopolis Portrait Frame",
                            "Supreme Verdant Magus Portrait Frame"},
    "520867483423344387": {"Titan Apex Hideout"},
    "520867483423342866": {"Torture Mace", "Warden's Weapon Skin"},
    "500600020792246512": {"Imprisoned Djinn Merchant"},
    "697645183800443636": {"Allflame Crafting Bench"},
    "690899935132910180": {"Umbral Portal", "Umbral Tentacle Slam Rare Finisher Effect"},
}
HALLOWEEN_2025 = {"Devil Tail Hip Attachment", "Skeleton Skin", "Wide-brimmed Witch Hat",
                  "Severed Arm Weapon Skin", "Ghost Dog Pet", "Mummified Giant Sphynx Pet"}
OFERTAS_POE2 = {
    "716782312047509511": {"Vampire's Weapon Effect", "Vampire's Portal", "Night Lotus Bow and Quiver Skin"},
    "498332362493394946": {"The Forgemaster's Map Device"},
    "537747742027418102": {"Prison Waygate Map Device"},
    "565894691447373944": {"Atziri's Royal Cache Stash (Unique)", "Atziri's Royal Cache Guild Stash (Unique)"},
}


def procedencia(item, arquivo):
    nome = item["nome_en"]
    ref = arquivo.get(nome.casefold())
    if ref:
        return "poe1", "Constava no PoE 1 antes do acesso antecipado do PoE 2", ref
    if nome.startswith(KIRAC):
        return "poe1", "Kirac's Vault Pass do PoE 1", "https://poedb.tw/us/Kiracs_Vault"
    if nome.startswith("Remidus Knight ") or nome in {"Remidus Weapon Skin", "Medi-Rhoa Pet", "Remidus Portrait Frame"}:
        return "poe1", "Pacote Remidus Knight do PoE 1", "https://store.steampowered.com/app/4941680/"
    if nome.startswith("Rhoa Race "):
        return "poe1", "Componente do Vastiri Racecourse Hideout", "https://pathofhideouts.com/bases/vastiri-racecourse-hideout/"
    if item["tipo"] == "Hideout Decoration" and nome.startswith(("Divergence ", "Heritage ")):
        return "poe1", "Coleção Harmony do PoE 1", "https://poedb.tw/us/Harmony"
    if nome == "Warp Rune" and item["variante"].startswith("WarpRunesHideoutDecoration"):
        cor = item["variante"].removeprefix("WarpRunesHideoutDecoration")
        return "poe1", "Decoração da loja do PoE 1", f"https://poedb.tw/us/{cor}_Warp_Rune_Hideout_Decoration"
    if item["tema"] == "Zodiac Dragon":
        return "poe1", "Coleção Zodiac Dragon do PoE 1 na China", "https://www.bilibili.com/video/BV1foN5zMEoD/"
    if nome in {"Wuzhiqi Cloak", "Wuzhiqi Weapon Skin", "Wuzhiqi Shield"}:
        return "poe1", "Coleção Wuzhiqi do PoE 1 na China", "https://poe.17173.com/content/08052024/172155712.shtml"
    for noticia, nomes in ANUNCIOS_1.items():
        if nome in nomes:
            return ("poe1", "Oferta ou recompensa anunciada para o PoE 1",
                    f"https://steamcommunity.com/games/238960/announcements/detail/{noticia}")
    for noticia, nomes in OFERTAS_POE2.items():
        if nome in nomes:
            return ("poe2", "Oferta ou recompensa anunciada para o PoE 2",
                    f"https://steamcommunity.com/games/2694490/announcements/detail/{noticia}")
    if nome.endswith(" Wraithpot Pet") or nome == "Shady Merchant":
        return ("poe2", "Caixa Return of the Ancients do PoE 2",
                "https://poe.fashion/mystery-boxes/return-of-the-ancients-mystery-box")
    if nome in HALLOWEEN_2025:
        return ("poe1", "Lançamento conjunto nos dois jogos no Halloween de 2025",
                "https://store.steampowered.com/news/posts/?appids=238960&enddate=1762476317&feed=steam_community_announcements")
    if nome in {"The Red Queen's Portal", "Blood Moon Level-up Extra Effect", "Crocolisk Helmet",
                "Crocolisk Gloves", "Crocolisk Boots", "Crocolisk Body Armour"}:
        return "poe2", "Habilitado posteriormente no PoE 1 na versão 3.28", "https://poedb.tw/us/Version_3.28.0"
    if item["tipo"] == "Race Reward Skin" or nome == "ExileCon 2023 Hideout":
        return "poe1", "Recompensa histórica do PoE 1", item["url_poe1"]
    origem, tema = item["origem"], item["tema"]
    dados = (origem + " " + tema).casefold()
    if any(evento in dados for evento in EVENTOS_2):
        return "poe2", "Lançamento ou coleção vinculada ao PoE 2", item["url_poe2"]
    pacote = origem.casefold().partition(" supporter pack:")[0]
    campanha = origem.removeprefix("Challenge Rewards: ")
    if (pacote in EXPANSOES_1 or campanha in DESAFIOS_1
            or tema.casefold() in EXPANSOES_1 or "curse of the allflame" in dados
            or origem.startswith("Twitch Drops:") and any(
                liga in dados for liga in ("secrets of the atlas", "keepers of the flame", "royale launch",
                                           "mirage", "necropolis", "lake of kalandra", "settlers of kalguur")
            )):
        return "poe1", "Pacote, evento ou coleção do PoE 1", item["url_poe1"]
    return "sem-data", "Compartilhado com estreia sem identificação", ""


def preparar(item, moda, arquivo):
    tipo = item["tipo"]
    if item.get("sinal_interno") or tipo == "Consumable" or moda == "Mystery box and account item":
        return None
    nome = item["nome_en"]
    grupo, historico, ref = procedencia(item, arquivo)
    categoria = CATEGORIAS.get(moda, item["tipo_pt"])
    if tipo in ("Map Device", "Hideout"):
        categoria = CATEGORIAS[tipo]
    if nome == "Hideout Music Player":
        categoria = "Música do refúgio"
    obs = ""
    if item["origem"] == "Free" or nome in PADRAO:
        grupo = "complementos"
        obs = "Objeto padrão ou decoração gratuita. Algumas peças acompanham um refúgio específico."
    elif (nome.startswith(("Tencent ", "White Lightning Wings ")) or nome.endswith((" Premium Pet", " Premium Expired Pet"))
          or item["tema"] in {"Zodiac Dragon", "Wuzhiqi", "Jingwei", "Chiyou"}):
        grupo = "complementos"
        obs = "Família regional ou variante de mascote premium. Oferta na versão global sem confirmação."
    elif moda == "Tracking scroll":
        grupo = "complementos"
        obs = "Exibe estatísticas no perfil."
    elif nome in {"Fractured Rhoa Mount Effect", "Karui Rhoa Mount Effect"}:
        obs = "Mascote no PoE 1. Aparência da montaria Rhoa no PoE 2."
    elif item["tema"] == "Dawn of the Hunt" and "Crossbow" in nome:
        obs = "Adorno dorsal no PoE 1 e aparência de besta no PoE 2."
    elif tipo == "Race Reward Skin":
        obs = "Arte alternativa de recompensa de corrida."
    elif tipo == "Quicksilver Flask Effect":
        obs = "Efeito de frasco de mercúrio no PoE 1 e de esquiva no PoE 2."
    origem = item["origem"]
    if origem == "Free":
        origem = "Gratuito no catálogo"
    if origem.startswith(("Category:", "Tags:")):
        origem = ""
    return dict(item, grupo=grupo, lista=GRUPOS[grupo], historico=historico, fonte_historica=ref,
                categoria=categoria, origem=origem, observacao=obs)


def coletar():
    # Cada site fornece uma informação distinta. Só gravamos após a leitura de todos.
    with ThreadPoolExecutor(max_workers=4) as pool:
        tarefas = [pool.submit(funcao) for funcao in (cosmeticos, refugios, fashion, nomes_historicos)]
        itens, bases, moda, arquivo = [t.result() for t in tarefas]
    tipos = {x["nome_en"]: x["tipo"] for x in moda}
    linhas = []
    for item in itens + bases:
        row = preparar(item, tipos.get(item["nome_en"]), arquivo)
        if row:
            linhas.append(row)
    return sorted(linhas, key=lambda x: (x["categoria"], x["nome_en"].casefold(), x.get("variante", "")))


def texto_md(valor):
    return valor.replace("|", "\\|").replace("[", "\\[").replace("]", "\\]")


def tabela_armaduras(conjuntos):
    tabela = ["## Conjuntos de armadura", "",
              "Cada linha reúne os visuais do mesmo conjunto. Um travessão indica que o catálogo "
              "não registra uma peça para aquele espaço. Clique no nome da peça para abrir a ficha no PoE 2.", "",
              "| Conjunto | Elmo | Peitoral | Luvas | Botas |", "| --- | --- | --- | --- | --- |"]
    for familia, pecas in sorted(conjuntos.items(), key=lambda par: par[0].casefold()):
        links = defaultdict(list)
        for item in pecas:
            pt = texto_md(item["nome_pt"] or item["nome_en"])
            en = item["nome_en"].replace('"', '&quot;')
            links[item["categoria"]].append(f'[{pt}]({item["url_poe2"]} "{en}")')
        celulas = ["<br>".join(links[categoria]) or "—" for categoria in ESPACOS]
        tabela.append("| **" + texto_md(familia) + "** | " + " | ".join(celulas) + " |")
    return tabela


def escrever(pasta, linhas, hoje):
    pasta.mkdir(parents=True, exist_ok=True)
    identificar_conjuntos(linhas)
    # O CSV conserva as fichas e a procedência de cada peça, em linhas contíguas por conjunto.
    ordem_espacos = {categoria: i for i, categoria in enumerate(ESPACOS)}
    linhas_csv = sorted(linhas, key=lambda i: (not i["conjunto"], i["conjunto"].casefold(),
                        ordem_espacos[i["categoria"]] if i["conjunto"] else 0))
    with (pasta / "cosmeticos.csv").open("w", encoding="utf-8-sig", newline="") as arquivo:
        csvout = csv.writer(arquivo)
        csvout.writerow(CAMPOS.values())
        csvout.writerows([item.get(k, "") for k in CAMPOS] for item in linhas_csv)
    indice = ["# Cosméticos de Path of Exile 1 utilizáveis em Path of Exile 2", "",
              "[Ofertas para todas as classes com preços em pontos](compras.md)", "",
              f"Consulta de {hoje:%d/%m/%Y}. **{len(linhas):,} registros** com nomes em português e inglês."
              .replace(",", "."),
              "", "[Abrir a lista inteira em CSV](cosmeticos.csv) · [Cosméticos para o Monge](monge.md) · [Fontes e critérios](../README.md)", "",
              "| Lista | Registros | Conjuntos de armadura |", "| --- | ---: | ---: |"]
    for grupo, titulo in GRUPOS.items():
        categorias = defaultdict(list)
        conjuntos = defaultdict(list)
        itens_grupo = [item for item in linhas if item["grupo"] == grupo]
        for item in itens_grupo:
            if item["conjunto"]:
                conjuntos[item["conjunto"]].append(item)
            else:
                categorias[item["categoria"]].append(item)
        total = len(itens_grupo)
        # Mantém os destinos dos links antigos mesmo quando uma categoria inteira
        # passa a fazer parte da tabela de conjuntos.
        categorias_originais = dict.fromkeys(item["categoria"] for item in itens_grupo)
        ancoras = {cat: f"categoria-{n}" for n, cat in enumerate(categorias_originais, 1)}
        link_conjuntos = f"[{len(conjuntos)}]({grupo}.md#conjuntos-de-armadura)" if conjuntos else "0"
        indice.append(f"| [{titulo}]({grupo}.md) | {total} | {link_conjuntos} |")
        pagina = [f"# {titulo}", "", f"[Voltar ao índice](README.md) · [Cosméticos para o Monge](monge.md) · {total} registros em {hoje:%d/%m/%Y}.", "",
                  "| Categoria | Registros |", "| --- | ---: |"]
        if conjuntos:
            pagina.append(f"| [Conjuntos de armadura ({len(conjuntos)})](#conjuntos-de-armadura) "
                          f"| {sum(map(len, conjuntos.values()))} peças |")
        for categoria, itens in categorias.items():
            pagina.append(f"| [{categoria}](#{ancoras[categoria]}) | {len(itens)} |")
        if conjuntos:
            pagina += [""] + [f'<a id="{ancoras[c]}"></a>' for c in categorias_originais if c not in categorias]
            pagina += ["", *tabela_armaduras(conjuntos)]
        for categoria, itens in categorias.items():
            pagina += ["", f'<a id="{ancoras[categoria]}"></a>', "", f"## {categoria}", "",
                       "| Nome em português | Nome em inglês | Detalhes |", "| --- | --- | --- |"]
            for item in itens:
                detalhes = [item.get(c, "") for c in ("variante", "origem", "observacao")]
                nome = texto_md(item["nome_pt"] or item["nome_en"])
                en = texto_md(item["nome_en"])
                p1, p2 = item["url_poe1"], item["url_poe2"]
                pagina.append(f"| [{nome}]({p2}) | [{en}]({p1}) | "
                              + " · ".join(texto_md(d) for d in detalhes if d) + " |")
        (pasta / f"{grupo}.md").write_text("\n".join(pagina) + "\n", encoding="utf-8")
    indice += ["", "O CSV permite filtrar categoria, tema e histórico. As fichas indicam o jogo e a variante. "
               "O catálogo inclui aparências obtidas em pacotes, eventos, desafios e corridas. "
               "A disponibilidade para compra pode mudar.", "", "## Total por categoria", "",
               "| Categoria no PoE 2 | Registros |", "| --- | ---: |"]
    for categoria, total in sorted(Counter(i["categoria"] for i in linhas).items()):
        indice.append(f"| {categoria} | {total} |")
    (pasta / "README.md").write_text("\n".join(indice) + "\n", encoding="utf-8")
    escrever_monge(pasta, linhas, hoje, CAMPOS)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--saida", type=Path, default=Path(__file__).resolve().parent / "lista",
                        help="Pasta destinada ao CSV e às listas Markdown.")
    parser.add_argument("--precos-monge", action="store_true", help="Atualiza as ofertas usando o catálogo local.")
    argumentos = parser.parse_args()
    if argumentos.precos_monge:
        # A atualização de preços só depende do catálogo salvo e das duas lojas.
        grupos = {titulo: chave for chave, titulo in GRUPOS.items()}
        with (argumentos.saida / "cosmeticos.csv").open(encoding="utf-8-sig", newline="") as arquivo:
            linhas = [{k: registro[coluna] for k, coluna in CAMPOS.items()} for registro in csv.DictReader(arquivo)]
        for item in linhas:
            item["grupo"] = grupos[item["lista"]]
        escrever_monge(argumentos.saida, linhas, date.today(), CAMPOS)
    else:
        escrever(argumentos.saida, coletar(), date.today())
