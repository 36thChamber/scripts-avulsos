"""Testes locais com respostas fictícias. Bloqueiam também conexões acidentais."""

import io
import json
import unittest
from contextlib import redirect_stdout, redirect_stderr
from unittest.mock import Mock, patch
from urllib.parse import parse_qs, urlsplit

import consultar


def resposta(obj=None, status=200, espera=None):
    simulada = Mock(status=status)
    simulada.getheader.return_value = espera
    simulada.read.return_value = obj if isinstance(obj, bytes) else json.dumps(obj).encode()
    return simulada


def oferta(codigo, valor):
    return {
        "id": codigo,
        "item": {
            "name": "Passo de Teste", "baseType": "Boots", "ilvl": 55,
            "properties": [{"name": "Evasion", "values": [["121", 0]]}],
            "explicitMods": ["+80 to [Life|Life]", {"description": "+{0}% to Cold Resistance",
                                                   "values": [["28", 1]]}],
        },
        "listing": {
            "price": {"amount": valor, "currency": "exalted"},
            "account": {"name": "conta-ficticia"},
            "whisper": "texto-privado", "hideout_token": "token-ficticio",
        },
    }


class ConsultaTest(unittest.TestCase):
    def setUp(self):
        self.enterContext(patch("socket.getaddrinfo", side_effect=AssertionError("DNS proibido")))
        self.enterContext(patch("socket.socket.connect", side_effect=AssertionError("Rede proibida")))
        self.https = self.enterContext(patch("consultar.http.client.HTTPSConnection"))
        self.argv = ["--liga", "Liga Teste", "--categoria", "armour.boots"]
        self.conexao = self.https.return_value

    def simular(self, *respostas, args=()):
        self.conexao.getresponse.side_effect = respostas
        opcoes = consultar.argumentos([*self.argv, "--consultar", *args])
        return consultar.executar(opcoes)

    def test_padrao_so_gera_link(self):
        saida = io.StringIO()
        with redirect_stdout(saida):
            rc = consultar.principal([*self.argv, "--mod", "vida=80", "--mod", "res-frio=25",
                                      "--raridade", "rare", "--sem-corrupcao", "--nivel-max", "58",
                                      "--moeda", "divine", "--preco-max", "1,5", "--json"])
        self.assertEqual(rc, 0)
        self.https.assert_not_called()
        url = urlsplit(json.loads(saida.getvalue())["url"])
        self.assertEqual(url.path, "/trade2/search/poe2/Liga%20Teste")
        corpo = json.loads(parse_qs(url.query)["q"][0])
        self.assertEqual(corpo["sort"], {"price": "asc"})
        consulta = corpo["query"]
        filtros = consulta["filters"]
        self.assertEqual(filtros["trade_filters"]["filters"]["price"], {"option": "divine", "max": 1.5})
        self.assertEqual(filtros["type_filters"]["filters"]["rarity"]["option"], "rare")
        self.assertEqual(filtros["req_filters"]["filters"]["lvl"]["max"], 58)
        self.assertEqual(filtros["misc_filters"]["filters"]["corrupted"]["option"], "false")
        self.assertEqual(consulta["stats"][0]["type"], "and")
        self.assertEqual([m["value"]["min"] for m in consulta["stats"][0]["filters"]], [80, 25])

    def test_sem_consulta_por_abreviacao_ou_filtro_invalido(self):
        for args in (["--cons"], ["--limite", "11"], ["--preco-max", "3"],
                     ["--mod", "vida=nan"], ["--mod", "res-frio=3", "--mod", "res-frio=4"]):
            with self.subTest(args=args), redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                consultar.principal([*self.argv, *args])
        self.https.assert_not_called()

    def test_consulta_limitada_em_duas_etapas(self):
        busca = resposta({"id": "pesquisa", "total": 84, "result": ["a", "b", "c", "d"]})
        # b já sumiu. O servidor pode responder fora de ordem ou com dados a mais.
        detalhes = resposta({"result": [None, oferta("c", 4), oferta("a", 2), oferta("d", 9)]})
        res = self.simular(busca, detalhes, args=["--limite", "3", "--status", "securable"])
        post, get = self.conexao.request.call_args_list
        self.assertEqual(post.args[:2], ("POST", "/api/trade2/search/poe2/Liga%20Teste"))
        self.assertEqual(json.loads(post.args[2])["query"]["status"]["option"], "securable")
        self.assertEqual(get.args[:3], ("GET", "/api/trade2/fetch/a,b,c?query=pesquisa&realm=poe2", None))
        for chamada in (post, get):
            self.assertFalse({"Authorization", "Cookie"} & chamada.args[3].keys())
        self.assertEqual(res["total"], 84)
        self.assertTrue(res["url"].endswith("/Liga%20Teste/pesquisa"))
        self.assertEqual([r["preco"] for r in res["ofertas"]], [2, 4])
        self.assertEqual(res["ofertas"][0]["mods"], ["+80 to Life", "+28% to Cold Resistance"])
        self.assertEqual(res["ofertas"][0]["propriedades"], ["Evasion 121"])
        for texto in ("conta-ficticia", "texto-privado", "token-ficticio"):
            self.assertNotIn(texto, json.dumps(res))

    def test_sem_resultados_termina_na_busca(self):
        res = self.simular(resposta({"id": "x", "total": 0, "result": []}))
        self.assertEqual(res["ofertas"], [])
        self.conexao.request.assert_called_once()

    def test_mods_multilinha_e_valores_ja_formatados(self):
        registro = oferta("x", 3)
        registro["item"]["explicitMods"] = [
            {"line": "+14 to <stat>{[Life]}\n+9 to Mana", "values": [["14", 1]]},
            {"mod": "Adds {0} to {1} Fire Damage", "values": [[5, 0], [10, 0]]},
        ]
        self.assertEqual(consultar.resumir(registro)["mods"],
                         ["+14 to Life", "+9 to Mana", "Adds 5 to 10 Fire Damage"])

    def test_unico_e_base_em_ingles(self):
        a = consultar.argumentos(["--liga", "Standard", "--nome", "Astramentis",
                                  "--base", "Stellar Amulet", "--raridade", "unique"])
        busca = consultar.montar(a)["query"]
        self.assertEqual(busca["name"], "Astramentis")
        self.assertEqual(busca["type"], "Stellar Amulet")
        self.assertEqual(busca["status"]["option"], "available")
        self.assertNotIn("trade_filters", busca["filters"])

    def test_preco_invalido_nao_vira_oferta_gratis(self):
        for valor in (None, 0, -1, "?", True):
            self.assertIsNone(consultar.resumir(oferta("x", valor))["preco"])

    def test_bloqueio_ou_erro_sem_nova_tentativa(self):
        for status in (302, 400, 401, 403, 429, 503):
            self.conexao.reset_mock()
            with self.subTest(status=status), self.assertRaisesRegex(consultar.ErroTrade, str(status)):
                self.simular(resposta(status=status))
            self.conexao.request.assert_called_once()

    def test_limite_na_segunda_etapa(self):
        with self.assertRaisesRegex(consultar.ErroTrade, "Aguarde 45 s"):
            self.simular(resposta({"id": "x", "total": 1, "result": ["a"]}), resposta(status=429, espera="45"))
        self.assertEqual(self.conexao.request.call_count, 2)

    def test_erro_de_formato_ou_rede(self):
        for dado in (b"<html>", {}, {"result": [], "id": None}, {"id": "x", "total": 1, "result": ["../"]}):
            with self.subTest(dado=dado), self.assertRaises(consultar.ErroTrade):
                self.simular(resposta(dado))
        with self.assertRaises(consultar.ErroTrade):
            self.simular(TimeoutError())

    def test_saida_legivel_sem_nome_de_vendedor(self):
        self.conexao.getresponse.side_effect = [
            resposta({"id": "x", "total": 1, "result": ["a"]}), resposta({"result": [oferta("a", 2)]})
        ]
        saida = io.StringIO()
        with redirect_stdout(saida):
            self.assertEqual(consultar.principal([*self.argv, "--consultar"]), 0)
        self.assertIn("2 exalted | Passo de Teste Boots", saida.getvalue())
        self.assertNotIn("conta-ficticia", saida.getvalue())


if __name__ == "__main__":
    unittest.main()
