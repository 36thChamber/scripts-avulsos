"""Retira um bloco de fotos do plano e emenda a trilha em uma nova pasta."""
import argparse
import json
import shutil
import subprocess
from pathlib import Path

from montar import FF, FPS, ler_config, linha_do_tempo, q

TAXA = 48000


def revisar(origem, destino, primeira, ultima, quadros, fim_a, fusao, sufixo):
    p = ler_config(origem)
    _, antes = linha_do_tempo(p)
    cenas = p["cenas"]
    if not 1 < primeira <= ultima < len(cenas):
        raise ValueError("Mantenha o primeiro cartão e a última cena.")
    saida = cenas[primeira-1:ultima]
    if any(c["tipo"] != "fotos" for c in saida):
        raise ValueError("O intervalo deve conter apenas cenas do tipo fotos.")
    if quadros <= 0 or not sufixo.strip() or Path(sufixo).name != sufixo:
        raise ValueError("Informe uma redução positiva e um sufixo de arquivo simples.")

    # A emenda pode coincidir com um compasso próximo ao corte visual.
    # A diferença de tempo fica na cena anterior. As demais mantêm sua duração.
    del cenas[primeira-1:ultima]
    for c in cenas[primeira-1:]:
        c["inicio"] = (q(c["inicio"]) - quadros) / FPS
    p["artefato"] += " - " + sufixo
    p["duracao_trilha"] = (q(p["duracao_trilha"]) - quadros) / FPS
    fim = round(fim_a * TAXA)
    n = round(fusao * TAXA)
    salto = quadros * (TAXA // FPS)
    if not 0 < n < fim < p["duracao_trilha"] * TAXA:
        raise ValueError("Confira o fim do primeiro trecho e a duração da fusão.")

    # O segundo trecho começa antes do ponto de encaixe para compensar a sobreposição.
    inicio_b = fim + salto - n
    base = p["trecho_inicial"]
    if round(base * TAXA) >= fim + salto:
        p["trecho_inicial"] = (round(base * TAXA) - salto) / TAXA
    elif base + antes["inicio_musica"] / FPS > (fim - n) / TAXA:
        raise ValueError("A emenda atingiria a música da abertura ou da fala.")
    _, depois = linha_do_tempo(p)
    if antes["legendas"] != depois["legendas"]:
        raise ValueError("O ajuste mudaria o tempo das legendas.")

    # O plano, as fotos e o áudio originais permanecem em seus locais.
    destino = destino.resolve()
    destino.mkdir(parents=True, exist_ok=False)
    fotos = destino / "Fotos"
    fotos.mkdir()
    for cena in cenas:
        for nome in cena.get("fotos", []):
            shutil.copy2(Path(p["pasta"]) / nome, fotos / nome)
    trilha = destino / "instrumental.wav"
    grafo = (
        f"[0:a]aresample={TAXA},asplit=2[p][q];"
        f"[p]atrim=end_sample={fim},asetpts=PTS-STARTPTS[a];"
        f"[q]atrim=start_sample={inicio_b},asetpts=PTS-STARTPTS[b];"
        f"[a][b]acrossfade=ns={n}:c1=qsin:c2=qsin[out]"
    )
    subprocess.run([FF, "-v", "error", "-n", "-i", p["trilha"], "-filter_complex", grafo,
                    "-map", "[out]", "-ar", str(TAXA), "-c:a", "pcm_s16le", str(trilha)], check=True)
    p.update(pasta=fotos.as_posix(), trilha=trilha.as_posix())
    plano = destino / "plano.json"
    plano.write_text(json.dumps(p, indent=2, ensure_ascii=False), encoding="utf-8")
    ler_config(plano)
    print(f"{len(saida)} cenas retiradas. Novo plano em {plano}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("origem", type=Path)
    parser.add_argument("destino", type=Path)
    for campo in ("primeira", "ultima", "quadros"):
        parser.add_argument("--" + campo, type=int, required=True)
    parser.add_argument("--fim-a", type=float, required=True)
    parser.add_argument("--fusao", type=float, default=0.3)
    parser.add_argument("--sufixo", default="v2")
    revisar(**vars(parser.parse_args()))
