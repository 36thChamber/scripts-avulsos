"""Identifica nomes cadastrados no primeiro jogo antes do acesso antecipado do segundo."""

import json
import re
import ssl
import subprocess
import sys
from gzip import decompress
from html import unescape
from urllib.error import URLError
from urllib.request import urlopen


CAPTURA = "https://web.archive.org/web/20240827095832/https://poedb.tw/us/Microtransactions"
LOJA = (
    "https://gist.github.com/Shadow-Bot/9b64e0f0452001883cb341fee975c12b/"
    "b867a86f04dc9c075577c9119edfc3a9fee8315e"
)
JSON_LOJA = (
    "https://gist.githubusercontent.com/Shadow-Bot/9b64e0f0452001883cb341fee975c12b/"
    "raw/ff97c6514249a6410266dac9b83dee04fd17d286/data.json"
)


def _pagina_arquivada(url):
    try:
        with urlopen(url, timeout=60) as resposta:
            conteudo = resposta.read()
    except URLError as erro:
        if sys.platform != "win32" or not isinstance(erro.reason, ssl.SSLCertVerificationError):
            raise
        # O curl do Windows verifica o certificado com Schannel. Isso permite
        # usar a cadeia validada pelo sistema quando o OpenSSL do Python a rejeita.
        conteudo = subprocess.run(
            ["curl.exe", "--fail", "--location", "--silent", "--show-error",
             "--compressed", "--max-time", "60", url],
            check=True, stdout=subprocess.PIPE,
        ).stdout
    if conteudo.startswith(b"\x1f\x8b"):
        conteudo = decompress(conteudo)
    return conteudo.decode("utf-8")


def nomes_historicos():
    """Mapeia nomes em inglês (casefold) à evidência histórica mais direta.

    A captura de agosto de 2024 demonstra cadastro no PoE1, inclusive para
    recompensas. As ofertas de fevereiro de 2022 demonstram presença na loja.
    Ausência dessas fontes não determina o jogo nem a data de estreia.
    """
    # A reprodução id_ do Wayback entrega a marcação original, sem a barra do arquivo.
    captura = CAPTURA.replace("20240827095832/", "20240827095832id_/")
    pagina = _pagina_arquivada(captura)
    titulos = re.findall(
        r"<a class='whiteitem' data-hover='\?t=BaseItemTypes&(?:amp;)?c=[^']+' "
        r"href='[^']+'>([^<]+)</a>",
        pagina,
    )
    if len(titulos) < 5000:
        raise ValueError(f"Captura histórica do PoEDB incompleta: {len(titulos)} títulos")
    nomes = {unescape(titulo).strip().casefold(): CAPTURA for titulo in titulos}

    # A foto da loja tem menos nomes, mas confirma a oferta ao público quando coincidem.
    with urlopen(JSON_LOJA, timeout=45) as resposta:
        ofertas = json.load(resposta)["store_items"]
    nomes.update({oferta["name"].strip().casefold(): LOJA for oferta in ofertas})
    return nomes
