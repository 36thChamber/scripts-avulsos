"""Misture falas tratadas com música nos intervalos, a 48 kHz e sem deriva."""
import subprocess
import wave

import numpy as np

from montar import FF, FPS

SR = 48000
PASSO = SR // FPS


def ler(arquivo, canais, filtro="anull"):
    """Converta sempre em ponto flutuante, evitando limitar antes da soma."""
    cmd = [FF, "-v", "error", "-i", str(arquivo), "-vn", "-af", filtro,
           "-ar", str(SR), "-ac", str(canais), "-f", "f32le", "pipe:1"]
    return np.frombuffer(subprocess.check_output(cmd), "<f4").reshape(-1, canais)


def preparar_voz(cfg):
    # Os arquivos de reforço precisam estar em sincronia com a versão principal.
    y = ler(cfg["voz"], 1).copy()
    if "apoio" in cfg:
        apoio = ler(cfg["apoio"], 1)
        n = min(len(y), len(apoio))
        peso = np.full(n, float(cfg["peso"]), dtype=np.float32)
        for a, b, valor in cfg.get("mescla", []):
            i, f = max(0, round(a*SR)), min(n, round(b*SR))
            if f <= i:
                raise ValueError("Intervalo de mistura inválido.")
            rampa = min(int(.075*SR), (f-i)//2)
            trecho = peso[i:f]
            if rampa:
                fade = np.linspace(0, 1, rampa)
                trecho[:rampa] += (valor-trecho[:rampa])*fade
                trecho[-rampa:] += (valor-trecho[-rampa:])*fade[::-1]
            trecho[rampa:len(trecho)-rampa] = valor
        if peso.min() < 0 or peso.max() > 1:
            raise ValueError("Peso de apoio fora de 0 a 1.")
        y[:n] += (apoio[:n]-y[:n])*peso[:, None]
    if "ganhos" in cfg:
        # Pontos de automação de ganho (tempo no original, dB).
        x, db = np.array(cfg["ganhos"]).T
        if np.any(np.diff(x) <= 0):
            raise ValueError("Os pontos de ganho devem estar em ordem crescente.")
        y *= np.power(10., np.interp(np.arange(len(y))/SR, x, db)/20.)[:, None]
    return y


def fala(p, c):
    cfg = p["videos"][c["id"]]
    inicio = c["origem"] * PASSO
    n = (c["b"]-c["a"])*PASSO
    trecho = preparar_voz(cfg)[inicio:inicio+n]
    # Contêineres de celular às vezes encerram o AAC antes do último quadro.
    if n - len(trecho) > PASSO:
        raise ValueError(f"Áudio curto demais em {c['id']}.")
    if len(trecho) < n:
        trecho = np.pad(trecho, ((0, n-len(trecho)), (0, 0)))
    # Mono duplicado nos dois canais soma 3 LU à medição integrada.
    filtro = ("highpass=f=84,acompressor=threshold=0.080:ratio=2.5:attack=6:release=170,"
              "loudnorm=I=-19:TP=-3.5:LRA=7,aresample=48000")
    cmd = [FF, "-v", "error", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i",
           "pipe:0", "-af", filtro, "-f", "f32le", "pipe:1"]
    dados = subprocess.check_output(cmd, input=trecho.astype("<f4").tobytes())
    audio = np.frombuffer(dados, "<f4")
    if abs(n-len(audio)) > PASSO:
        raise ValueError("O filtro alterou a duração da fala.")
    y = np.zeros(n, dtype=np.float32)
    y[:len(audio)] = audio[:n]
    y *= 10**(c.get("nivel_db", 0)/20)
    y[:1200] *= np.linspace(0, 1, 1200)
    y[-2160:] *= np.linspace(1, 0, 2160)
    return y[:, None]


def trecho_marcado(musica, duracao, marca):
    """Selecione uma frase da gravação na velocidade original, sem invadir falas."""
    inicio = round(marca["de"] * SR)
    entrada = round(marca["entrada"] * SR)
    saida = round(marca["saida"] * SR)
    if inicio < 0 or inicio + duracao > len(musica):
        raise ValueError("O trecho selecionado ultrapassa os limites da gravação.")
    if min(entrada, saida) < 2 or entrada + saida > duracao:
        raise ValueError("As transições precisam caber no intervalo sem fala.")
    trecho = musica[inicio:inicio+duracao].copy()
    # Suavize os dois extremos, inclusive quando o corte ocorrer fora do silêncio.
    for extremo, n in ((trecho, entrada), (trecho[::-1], saida)):
        t = np.linspace(0, 1, n, dtype=np.float32)
        extremo[:n] *= (t*t*(3-2*t))[:, None]
    return trecho


def repetir_trecho(fonte, marca):
    """Repita uma frase da gravação original e preserve o encerramento."""
    inicio, fim, n = (round(marca[k]*SR) for k in ("de", "ate", "fusao"))
    vezes = marca.get("vezes", 1)
    if type(vezes) is not int or vezes < 1:
        raise ValueError("Informe um número inteiro positivo de repetições.")
    if not 0 <= inicio < fim <= len(fonte) or not 2 <= n < fim-inicio:
        raise ValueError("Confira os limites da repetição e a duração da fusão.")
    if vezes > 1 and 2*n > fim-inicio:
        raise ValueError("As fusões de repetições consecutivas não podem se sobrepor.")

    # Seno e cosseno mantêm constante a soma dos quadrados dos ganhos.
    fase = np.linspace(0, np.pi/2, n, dtype=np.float32)[:, None]
    emenda = fonte[fim-n:fim]*np.cos(fase) + fonte[inicio:inicio+n]*np.sin(fase)
    meio = fonte[inicio+n:fim-n]
    partes = [fonte[:fim-n], emenda] + [meio, emenda]*(vezes-1)
    return np.concatenate(partes + [fonte[inicio+n:]])


def blocos(p, cenas, tamanho):
    """Cole áudio já mixado e novas falas nos limites exatos das cenas."""
    mix = np.zeros((tamanho, 2), np.float32)
    marcas = [c for c in cenas if "som" in c]
    if not marcas or marcas[0]["a"] != 0:
        raise ValueError("O primeiro bloco de áudio deve começar na primeira cena.")
    for i, c in enumerate(marcas):
        a = c["a"]*PASSO
        b = marcas[i+1]["a"]*PASSO if i+1 < len(marcas) else tamanho
        som = c["som"]
        if som == "voz":
            if c["tipo"] != "fala" or b != c["b"]*PASSO:
                raise ValueError("O bloco de voz deve ocupar exatamente uma cena de fala.")
            mix[a:b] = fala(p, c)
            continue
        # Uma mixagem anterior pode já incluir a voz de uma ou mais cenas.
        # A leitura começa no zero para conservar o alinhamento entre os cortes.
        ini = round(som.get("de", 0)*SR)
        fonte = ler(som["arquivo"], 2)
        if "repetir" in som:
            # Os pontos da emenda referem-se ao original, antes do corte inicial.
            fonte = repetir_trecho(fonte, som["repetir"])
        if ini < 0 or ini + b-a > len(fonte):
            raise ValueError(f"Bloco {i+1} fora dos limites da fonte.")
        trecho = mix[a:b]
        trecho[:] = fonte[ini:ini+b-a]
        del fonte
        trecho *= 10**(som.get("ganho_db", 0)/20)
        entrada, saida = (round(som.get(k, 0)*SR) for k in ("entrada", "saida"))
        if min(entrada, saida) < 0 or entrada + saida > len(trecho):
            raise ValueError(f"Transições inválidas no bloco {i+1}.")
        for extremo, n in ((trecho, entrada), (trecho[::-1], saida)):
            if n:
                t = np.linspace(0., 1., n, dtype=np.float32)
                extremo[:n] *= (t*t*(3-2*t))[:, None]
    return mix


def misturar(p, cenas, manifesto, arquivo):
    """Grave uma única faixa estéreo com a duração calculada em quadros."""
    if SR % FPS:
        raise ValueError("A taxa de vídeo precisa dividir a taxa de áudio.")
    tamanho = manifesto["frames"]*PASSO
    if any("som" in c for c in cenas):
        mix = blocos(p, cenas, tamanho)
    else:
        mix = intercalar(p, cenas, tamanho)
    pico = float(np.max(np.abs(mix)))
    if not 0 < pico < float("inf"):
        raise ValueError("Nível de áudio inválido.")
    mix *= min(1., .84/pico)
    with wave.open(str(arquivo), "wb") as wav:
        wav.setparams((2, 2, SR, tamanho, "NONE", ""))
        for bloco in range(0, tamanho, SR):
            wav.writeframesraw(np.rint(mix[bloco:bloco+SR]*32767).astype("<i2").tobytes())
    print(f"Pico antes do ajuste final: {pico:.3f}", flush=True)


def intercalar(p, cenas, tamanho):
    """Cada intervalo musical avança na gravação. As falas não consomem trilha."""
    faixas = []
    for c in cenas:
        if c["tipo"] != "fala":
            a, b = c["a"]*PASSO, c["b"]*PASSO
            if faixas and faixas[-1][1] == a:
                faixas[-1][1] = b
            else:
                faixas.append([a, b])
    mix = np.zeros((tamanho, 2), np.float32)
    musica = ler(p["trilha"], 2, "loudnorm=I=-19.5:TP=-4:LRA=8,aresample=48000")
    marcas = p.get("trechos_trilha")
    if marcas is not None and len(marcas) != len(faixas):
        raise ValueError(f"Informe um trecho musical por intervalo sem fala ({len(faixas)}).")
    pos = 0
    for indice, (a, b) in enumerate(faixas):
        if marcas is not None:
            mix[a:b] = trecho_marcado(musica, b-a, marcas[indice])
            pos += b-a
            continue
        # Deixe a cauda recolher suavemente sob o primeiro instante de fala e
        # a próxima frase instrumental surgir durante a respiração final.
        ini = min(a, pos, round(.55*SR))
        fim = min(tamanho-b, len(musica)-(pos+b-a), round(.48*SR))
        if fim < 0:
            raise ValueError("A trilha não cobre todos os blocos musicais.")
        trecho = musica[pos-ini:pos+b-a+fim].copy()
        for inicio, borda, segundos in [(True, ini, .85 if a else .10),
                                         (False, fim, 1.12 if b < tamanho else 1.45)]:
            k = min(len(trecho)//2, borda+round(segundos*SR))
            t = np.linspace(0., 1., k, dtype=np.float32)
            fator = (t*t*(3.-2.*t))[:, None]
            if inicio:
                trecho[:k] *= fator
            else:
                trecho[-k:] *= fator[::-1]
        mix[a-ini:b+fim] += trecho
        pos += b-a
    print(f"Trilha utilizada: {pos/SR:.3f} s", flush=True)
    for c in cenas:
        if c["tipo"] == "fala":
            mix[c["a"]*PASSO:c["b"]*PASSO] += fala(p, c)
    return mix
