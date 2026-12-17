"""Pesquisa pontual de itens no PoE 2. Sem --consultar, apenas monta o link localmente."""

import argparse
import http.client
import json
import math
import re
import sys
from datetime import datetime, timezone
from urllib.parse import quote, urlencode

# Os caminhos do Trade são internos e podem mudar. O destino é fixo para não seguir
# redirecionamentos nem enviar parâmetros a servidores fornecidos na linha de comando.
HOST = "www.pathofexile.com"
MAX_BYTES = 2 * 1024 * 1024
ATRIBUTOS = {
    "vida": "explicit.stat_3299347043",
    "dano-frio": "explicit.stat_3291658075",
    "res-fogo": "explicit.stat_3372524247",
    "res-frio": "explicit.stat_4220027924",
}


class ErroTrade(Exception):
    """Falha de rede ou resposta incompatível. Nunca repetir ou relaxar a busca."""


def texto(valor):
    valor = valor.strip()
    if not valor or not valor.isprintable() or valor in (".", ".."):
        raise argparse.ArgumentTypeError("informe um valor não vazio e sem caracteres de controle")
    return valor


def numero(valor):
    try:
        n = float(valor.replace(",", "."))
    except ValueError:
        n = math.nan
    if not math.isfinite(n) or n <= 0:
        raise argparse.ArgumentTypeError("use um número positivo e finito")
    return int(n) if n.is_integer() else n


def modificador(valor):
    nome, separador, minimo = valor.partition("=")
    codigo = ATRIBUTOS.get(nome, nome)
    if not separador or not re.fullmatch(r"[a-z]+\.stat_[0-9]+", codigo):
        raise argparse.ArgumentTypeError("use vida=80 ou explicit.stat_3299347043=80")
    return {"id": codigo, "value": {"min": numero(minimo)}, "disabled": False}


def argumentos(argv):
    p = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    p.add_argument("--liga", required=True, type=texto, help="nome da liga em inglês")
    p.add_argument("--nome", type=texto, help="nome do único em inglês")
    p.add_argument("--base", type=texto, help="tipo-base em inglês, como Sapphire Ring")
    p.add_argument("--categoria", type=texto, help="código do Trade, como armour.boots")
    p.add_argument("--raridade", choices=["normal", "magic", "rare", "unique"])
    p.add_argument("--status", default="available", choices=["available", "securable", "online", "any"])
    p.add_argument("--mod", action="append", type=modificador, default=[], metavar="ATRIBUTO=MIN",
                   help="repita para exigir todos. Atalhos: " + ", ".join(ATRIBUTOS))
    p.add_argument("--nivel-max", type=int, help="nível máximo requerido pelo item, de 1 a 100")
    p.add_argument("--sem-corrupcao", action="store_true")
    p.add_argument("--moeda", choices=["exalted", "divine", "chaos"])
    p.add_argument("--preco-max", type=numero, help="teto na moeda especificada")
    p.add_argument("--limite", type=int, default=5, choices=range(1, 11))
    p.add_argument("--json", action="store_true", help="imprimir dados estruturados")
    p.add_argument("--consultar", action="store_true",
                   help="acessar o Trade diretamente, apenas com autorização da GGG")
    a = p.parse_args(argv)
    if not (a.nome or a.base or a.categoria):
        p.error("informe --nome, --base ou --categoria")
    if a.nivel_max is not None and not 1 <= a.nivel_max <= 100:
        p.error("--nivel-max deve estar entre 1 e 100")
    if a.preco_max is not None and not a.moeda:
        p.error("informe --moeda junto com --preco-max")
    if a.nome and a.raridade not in (None, "unique"):
        p.error("--nome é para únicos. Para raros, use --base ou --categoria")
    if len({m["id"] for m in a.mod}) != len(a.mod):
        p.error("cada modificador só pode ter um mínimo")
    return a


def montar(a):
    filtros = {}
    tipo = {}
    if a.categoria:
        tipo["category"] = {"option": a.categoria}
    if a.raridade:
        tipo["rarity"] = {"option": a.raridade}
    if tipo:
        filtros["type_filters"] = {"filters": tipo}
    if a.nivel_max:
        filtros["req_filters"] = {"filters": {"lvl": {"max": a.nivel_max}}}
    if a.sem_corrupcao:
        filtros["misc_filters"] = {"filters": {"corrupted": {"option": "false"}}}
    if a.moeda:
        preco = {"option": a.moeda}
        if a.preco_max is not None:
            preco["max"] = a.preco_max
        filtros["trade_filters"] = {"filters": {"price": preco}}

    busca = {"status": {"option": a.status}, "filters": filtros, "stats": []}
    if a.nome:
        busca["name"] = a.nome
    if a.base:
        busca["type"] = a.base
    if a.mod:
        busca["stats"].append({"type": "and", "filters": a.mod})
    return {"query": busca, "sort": {"price": "asc"}}


def requisicao(caminho, corpo=None):
    # Uma conexão sem sessão por etapa. Não usa cookies, navegador ou credenciais.
    cabecalhos = {"Accept": "application/json", "User-Agent": "ConsultaPoE2/1.0 (manual CLI)"}
    if corpo is not None:
        cabecalhos["Content-Type"] = "application/json"
    conexao = http.client.HTTPSConnection(HOST, timeout=15)
    try:
        conexao.request("POST" if corpo is not None else "GET", caminho, corpo, cabecalhos)
        resposta = conexao.getresponse()
        if resposta.status == 429:
            espera = resposta.getheader("Retry-After")
            instrucoes = f"Aguarde {espera} s." if espera and espera.isdigit() else "Aguarde antes de consultar."
            raise ErroTrade(f"HTTP 429. Limite de requisições. {instrucoes}")
        if resposta.status in (401, 403):
            raise ErroTrade(f"HTTP {resposta.status}. Acesso recusado. Use o site oficial.")
        if resposta.status != 200:
            raise ErroTrade(f"HTTP {resposta.status}. Verifique a liga e os filtros no site.")
        dados = resposta.read(MAX_BYTES + 1)
        if len(dados) > MAX_BYTES:
            raise ErroTrade("Resposta maior que 2 MiB.")
        obj = json.loads(dados)
    except (OSError, http.client.HTTPException) as erro:
        raise ErroTrade(f"Falha de conexão com o Trade ({type(erro).__name__}).") from erro
    except (ValueError, RecursionError) as erro:
        raise ErroTrade("O site não retornou JSON válido.") from erro
    finally:
        conexao.close()
    if not isinstance(obj, dict) or not isinstance(obj.get("result"), list):
        raise ErroTrade("Formato de resposta inesperado.")
    return obj


def legivel(valor):
    # A resposta pode conter links de wiki como [identificador|rótulo].
    # Descartar também caracteres de controle antes de imprimir no terminal.
    if not isinstance(valor, str):
        return ""
    valor = re.sub(r"\[(?:[^\]|]+\|)?([^\]]+)\]", r"\1", valor)
    valor = re.sub(r"<[^<>]+>\{([^{}]*)\}", r"\1", valor)
    return "".join(c if c.isprintable() else " " for c in valor).strip()


def linhas(item, grupos):
    for grupo in grupos:
        entradas = item.get(grupo)
        if not isinstance(entradas, list):
            continue
        for entrada in entradas:
            rotulo = entrada
            if isinstance(entrada, dict):
                campos = ("description", "text", "line", "mod", "name")
                rotulo = next((entrada[c] for c in campos
                               if isinstance(entrada.get(c), str) and entrada[c]), "")
                valores = entrada.get("values")
                if rotulo and isinstance(valores, list) and valores:
                    partes = [str(v[0] if isinstance(v, list) and v else v) for v in valores]
                    # Modificadores podem já trazer os números na descrição.
                    # Nas propriedades, os valores também podem vir separados do rótulo.
                    if re.search(r"\{[0-9]+\}", rotulo):
                        for i, parte in enumerate(partes):
                            rotulo = rotulo.replace("{" + str(i) + "}", parte)
                    elif grupo in ("properties", "requirements"):
                        rotulo += " " + ", ".join(partes)
            if isinstance(rotulo, str):
                for linha in rotulo.splitlines():
                    if limpa := legivel(linha):
                        yield limpa


def resumir(registro):
    # Lista de campos permitidos. Nunca imprimir contas, mensagens ou tokens de viagem.
    item, anuncio = registro["item"], registro["listing"]
    preco = anuncio.get("price")
    if not isinstance(preco, dict):
        preco = {}
    valor = preco.get("amount")
    moeda = legivel(preco.get("currency"))
    if type(valor) not in (int, float) or not 0 < valor < math.inf or not moeda:
        valor = moeda = None
    grupos = ("implicitMods", "explicitMods", "runeMods", "enchantMods", "fracturedMods",
              "desecratedMods", "craftedMods")
    return {
        "nome": legivel(item.get("name")),
        "base": legivel(item.get("typeLine") or item.get("baseType")),
        "nivel_item": item.get("ilvl") if type(item.get("ilvl")) is int else None,
        "corrompido": bool(item.get("corrupted")),
        "preco": valor, "moeda": moeda, "indexado": legivel(anuncio.get("indexed")) or None,
        "propriedades": list(linhas(item, ("properties", "requirements"))),
        "mods": list(linhas(item, grupos)),
    }


def executar(a):
    liga = quote(a.liga, safe="")
    pagina = f"https://{HOST}/trade2/search/poe2/{liga}"
    corpo = json.dumps(montar(a), ensure_ascii=False, separators=(",", ":"))
    if not a.consultar:
        return {"modo": "local", "liga": a.liga, "url": pagina + "?" + urlencode({"q": corpo})}

    busca = requisicao(f"/api/trade2/search/poe2/{liga}", corpo.encode("utf-8"))
    chave = busca.get("id")
    total = busca.get("total")
    if not isinstance(chave, str) or not chave or chave in (".", "..") or type(total) is not int or total < 0:
        raise ErroTrade("A busca não retornou uma chave e um total válidos.")
    resultado = {"modo": "consulta", "liga": a.liga, "url": pagina + "/" + quote(chave, safe=""),
                 "hora_utc": datetime.now(timezone.utc).isoformat(timespec="seconds"),
                 "total": total, "ofertas": []}
    # Uma única página. Um item pode sair de venda entre a busca e os detalhes.
    ids = busca["result"][:a.limite]
    if not ids:
        return resultado
    if not all(isinstance(i, str) and re.fullmatch(r"[A-Za-z0-9_-]+", i) for i in ids):
        raise ErroTrade("A busca retornou um identificador de anúncio inválido.")
    parametros = urlencode({"query": chave, "realm": "poe2"})
    detalhes = requisicao("/api/trade2/fetch/" + ",".join(ids) + "?" + parametros)
    por_id = {r["id"]: r for r in detalhes["result"] if isinstance(r, dict) and r.get("id") in ids}
    for codigo in ids:
        registro = por_id.get(codigo)
        if registro and isinstance(registro.get("item"), dict) and isinstance(registro.get("listing"), dict):
            resultado["ofertas"].append(resumir(registro))
    return resultado


def principal(argv=None):
    a = argumentos(argv)
    try:
        resultado = executar(a)
    except ErroTrade as erro:
        print(erro, file=sys.stderr)
        return 1
    if a.json:
        print(json.dumps(resultado, ensure_ascii=False, indent=2, allow_nan=False))
        return 0
    if not a.consultar:
        print("Link preparado localmente. Nenhuma requisição enviada.")
    else:
        print(f"{a.liga} | {resultado['hora_utc']} | {resultado['total']} resultados | "
              f"{len(resultado['ofertas'])} ofertas lidas")
        for i, r in enumerate(resultado["ofertas"], 1):
            preco = f"{r['preco']} {r['moeda']}" if r["preco"] is not None else "sem preço"
            nome = " ".join(filter(None, [r["nome"], r["base"]]))
            nivel = f" | ilvl {r['nivel_item']}" if r["nivel_item"] is not None else ""
            print(f"{i}. {preco} | {nome}{nivel}" + (" | corrompido" if r["corrompido"] else ""))
            if r["propriedades"]:
                print("   " + " · ".join(r["propriedades"]))
            for mod in r["mods"]:
                print("   " + mod)
    print(resultado["url"])
    return 0


if __name__ == "__main__":
    # Saída redirecionada no Windows também fica em UTF-8.
    for fluxo in (sys.stdout, sys.stderr):
        fluxo.reconfigure(encoding="utf-8", errors="replace")
    raise SystemExit(principal())
