"""Sugere correspondências locais e cria pranchas para conferência humana."""
import argparse
import json
from pathlib import Path

import cv2 as cv
import numpy as np

from inventario import abrir, digest, folhas


def detectar(imagem, detector):
    # Dois tamanhos ajudam tanto em selfies quanto em fileiras ao fundo.
    h, w = imagem.shape[:2]
    candidatos = []
    for alvo in (800, 1920):
        escala = min(alvo / max(h, w), 2.0)
        img = cv.resize(imagem, None, fx=escala, fy=escala, interpolation=cv.INTER_LINEAR)
        detector.setInputSize((img.shape[1], img.shape[0]))
        _, achados = detector.detect(img)
        if achados is not None:
            achados[:, :-1] /= escala
            candidatos.extend(achados)
    if not candidatos:
        return []
    manter = cv.dnn.NMSBoxes([p[:4].tolist() for p in candidatos],
                             [float(p[-1]) for p in candidatos], 0.60, 0.32)
    return sorted((candidatos[i] for i in np.ravel(manter)), key=lambda p: p[0] + p[2] / 2)


def recortar(img, caixa, arq):
    """Preserva a cabeça toda, inclusive nas laterais da imagem."""
    x, y, w, h = caixa
    lado = min(max(w * 1.65, h * 1.48), img.width, img.height)
    x0 = round(max(0, min(img.width - lado, x + (w - lado) / 2)))
    y0 = round(max(0, min(img.height - lado, y + (h - lado) / 2)))
    quadrado = img.crop((x0, y0, x0 + round(lado), y0 + round(lado)))
    quadrado.thumbnail((240, 240))
    quadrado.save(arq, quality=96)


def sugerir(marcas, vetores, limiar):
    """Fusão por similaridade média, com veto a duas faces da mesma foto."""
    if not marcas:
        return []
    matriz = np.asarray(vetores)
    sim = matriz @ matriz.T
    grupos = [[i] for i in range(len(marcas))]
    origem = np.array([p['foto'] for p in marcas])
    sim[origem[:, None] == origem[None, :]] = -2
    while True:
        a, b = np.unravel_index(np.argmax(sim), sim.shape)
        if sim[a, b] < limiar:
            break
        # Propaga o veto para a união, mesmo quando há uma foto em comum no grupo.
        na, nb = len(grupos[a]), len(grupos[b])
        recusar = (sim[a] < -1) | (sim[b] < -1)
        media = (na * sim[a] + nb * sim[b]) / (na + nb)
        media[recusar] = -2
        sim[a] = sim[:, a] = media
        sim[b] = sim[:, b] = -2
        grupos[a].extend(grupos[b])
        grupos[b].clear()
    return sorted((sorted(g) for g in grupos if g), key=lambda g: (-len(g), g[0]))


def processar(origem, trabalho, modelos, limiar):
    if not 0 < limiar <= 1:
        raise ValueError("Use limiar maior que zero e menor ou igual a 1.")
    inv = json.loads((trabalho / "inventario.json").read_text(encoding="utf-8"))
    detector = cv.FaceDetectorYN.create(str(modelos / "yunet.onnx"), "", (320, 320), 0.60)
    descritor = cv.FaceRecognizerSF.create(str(modelos / "sface.onnx"), "")
    marcas, vetores, vistos = [], [], set()
    pasta = trabalho / "recortes"
    pasta.mkdir(exist_ok=True)
    for foto in inv["fotos"]:
        if foto["sha256"] in vistos:
            continue
        vistos.add(foto["sha256"])
        caminho = origem / foto["origem"]
        if digest(caminho) != foto["sha256"]:
            raise ValueError(f"Arquivo alterado: {caminho.name}")
        img = abrir(caminho)
        rgb = cv.cvtColor(np.asarray(img), cv.COLOR_RGB2BGR)
        for ponto in detectar(rgb, detector):
            caixa = [round(k) for k in ponto[:4].tolist()]
            codigo = f"{len(marcas) + 1:03}"
            recortar(img, caixa, pasta / f"{codigo}.jpg")
            # Os vetores servem só para a comparação desta execução e não são gravados.
            alinhada = descritor.alignCrop(rgb, ponto)
            feat = descritor.feature(alinhada).flatten()
            vetores.append(feat / max(1e-9, np.linalg.norm(feat)))
            marcas.append({"codigo": codigo, "foto": foto["id"], "caixa": caixa,
                           "confianca": round(float(ponto[-1]), 3)})
    grupos = sugerir(marcas, vetores, limiar)
    itens = []
    for i, grupo in enumerate(grupos, 1):
        for indice in grupo:
            marca = marcas[indice]
            marca["grupo"] = f"G{i:03}"
            cod = marca["codigo"]
            itens.append((f"{i} / {cod} {marca['foto']}", pasta / f"{cod}.jpg"))
    (trabalho / "rostos.json").write_text(json.dumps(marcas, indent=2), encoding="utf-8")
    folhas(itens, trabalho, "grupos", 10, 8, 142, 157)
    print(f"{len(marcas)} detecções e {len(grupos)} grupos antes da revisão.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for nome in ("origem", "trabalho", "modelos"):
        parser.add_argument(nome, type=Path)
    parser.add_argument("--limiar", type=float, default=0.42)
    args = parser.parse_args()
    processar(args.origem, args.trabalho, args.modelos, args.limiar)
