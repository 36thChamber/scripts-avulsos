"""Composição em Full HD. Só fundos, ilustrações e grafismos admitem sangria."""
import math
import os
from functools import lru_cache
from pathlib import Path

import cv2 as cv
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

W, H = 1920, 1080
AZUL, CREME, LARANJA, OURO = "#092e4f", "#fff8e4", "#cf481a", "#ffbf45"
FONTES = Path(os.getenv("FONTES_VIDEO", "C:/Windows/Fonts"))
TIPO = {"forte": "seguibl.ttf", "leve": "seguisb.ttf", "italico": "georgiaz.ttf",
        "romano": "georgia.ttf", "leg": "segoeuib.ttf"}


@lru_cache(maxsize=180)
def fonte(estilo, tam):
    return ImageFont.truetype(str(FONTES / TIPO[estilo]), tam)


def texto(tela, pos, frase, estilo, tamanho, cor, largura, ancora="lm", espaco=0):
    """Reduz a fonte do bloco por igual para preservar as quebras editoriais."""
    d = ImageDraw.Draw(tela)
    linhas = frase.splitlines()
    for tam in range(tamanho, 21, -1):
        f = fonte(estilo, tam)
        if all(d.textlength(l, font=f) <= largura for l in linhas):
            break
    else:
        raise ValueError("Texto longo demais para o espaço disponível")
    altura = tam * 1.18 + espaco
    for i, l in enumerate(linhas):
        y = pos[1] + (i - (len(linhas)-1)/2) * altura
        d.text((pos[0], round(y)), l, font=f, fill=cor, anchor=ancora)


def foto(caminho):
    with Image.open(caminho) as img:
        return ImageOps.exif_transpose(img).convert("RGB")


def arte(plano, chave):
    """A janela opcional só é aplicada ao material gráfico de referência."""
    item = plano["artes"][chave]
    if "segundo" in item:
        video = cv.VideoCapture(item["arquivo"])
        try:
            video.set(cv.CAP_PROP_POS_MSEC, item["segundo"] * 1000)
            ok, quadro = video.read()
            if not ok:
                raise ValueError("Não foi possível ler o quadro da referência")
            img = Image.fromarray(cv.cvtColor(quadro, cv.COLOR_BGR2RGB))
        finally:
            video.release()
    else:
        img = foto(item["arquivo"])
    if "janela" in item:
        img = img.crop(tuple(item["janela"]))
    return img


def gradiente(a, b):
    linha = Image.new("RGB", (1, 2))
    linha.putpixel((0, 0), a)
    linha.putpixel((0, 1), b)
    return linha.resize((W, H), Image.Resampling.BILINEAR)


def brilho(d, x, y, raio, cor):
    # Pequeno reflexo de quatro pontas usado nas páginas de abertura e encerramento.
    pontos = []
    for j in range(8):
        r = raio if j % 2 == 0 else raio * .28
        ang = math.pi * j / 4
        pontos.append((x + r * math.cos(ang), y + 1.24 * r * math.sin(ang)))
    d.polygon(pontos, fill=cor)


def ondas(d, cores):
    for i, cor in enumerate(cores):
        pontos = [(x, round(958 + i*34 + 44*math.sin(x/322 - i*.51)))
                  for x in range(0, W+4, 4)]
        d.polygon(pontos + [(W, H), (0, H)], fill=cor)


def quadro_arte(tela, img, centro, area, raio=50):
    """Moldura de cartaz. A borda fica fora da arte."""
    img = ImageOps.contain(img, area, Image.Resampling.LANCZOS)
    x = int(centro[0] - img.width/2)
    y = int(centro[1] - img.height/2)
    caixa = (x-10, y-10, x+img.width+9, y+img.height+9)
    sombra = Image.new("L", tela.size)
    ImageDraw.Draw(sombra).rounded_rectangle(caixa, raio+10, fill=68)
    tela.paste("#142635", (0, 14, W, H+14), sombra.filter(ImageFilter.GaussianBlur(24)))
    ImageDraw.Draw(tela).rounded_rectangle(caixa, raio+10, fill="#fffdf5")
    mascara = Image.new("L", img.size)
    ImageDraw.Draw(mascara).rounded_rectangle((0, 0, img.width-1, img.height-1), raio, fill=255)
    tela.paste(img, (x, y), mascara)


def abertura(plano):
    dados = plano["abertura"]
    tela = gradiente((255, 253, 239), (255, 231, 182))
    d = ImageDraw.Draw(tela)
    d.ellipse((1040, -230, 2350, 1060), fill="#ffcb5b")
    d.ellipse((1160, -183, 2250, 953), fill="#f99733")
    ondas(d, ["#f69232", "#0a786f", AZUL])
    quadro_arte(tela, arte(plano, dados["arte"]), (1360, 505), (985, 765), 65)
    d.line((100, 217, 181, 217), fill=LARANJA, width=8)
    texto(tela, (204, 215), dados["chamada"].upper(), "forte", 34, AZUL, 600)
    texto(tela, (94, 385), dados["titulo"][0], "italico", 127, LARANJA, 697)
    texto(tela, (94, 530), dados["titulo"][1], "italico", 117, AZUL, 706)
    d.arc((164, 616, 732, 705), 198, 339, fill="#e58521", width=8)
    texto(tela, (103, 733), dados["local"], "forte", 47, AZUL, 746)
    texto(tela, (104, 803), dados["periodo"], "leve", 37, "#2a5a64", 702)
    for x, y, r in [(825, 303, 22), (779, 262, 10), (1759, 115, 19), (1810, 144, 10)]:
        brilho(d, x, y, r, "#ffb42e" if x < 1000 else CREME)
    return tela


def final(plano):
    dados = plano["final"]
    tela = gradiente((11, 20, 29), (10, 13, 17))
    d = ImageDraw.Draw(tela)
    # A arte original escura tem sua própria textura. A máscara só suaviza o fundo.
    img = ImageOps.contain(arte(plano, dados["arte"]), (940, 805), Image.Resampling.LANCZOS)
    largura, altura = img.size
    borda = min(largura, altura) * .10
    x = np.minimum(np.arange(largura), np.arange(largura)[::-1])
    y = np.minimum(np.arange(altura), np.arange(altura)[::-1])
    alfa = np.clip(np.minimum(y[:, None], x[None, :]) / borda, 0, 1)
    mascara = Image.fromarray(np.uint8(255*alfa*alfa*(3-2*alfa)))
    tela.paste(img, (1425-largura//2, 535-altura//2), mascara)
    for x, y, r in [(1100, 220, 16), (1170, 172, 9), (1760, 170, 22),
                    (1792, 224, 9), (1730, 875, 10), (1670, 901, 18), (1070, 808, 12)]:
        brilho(d, x, y, r, "#fbc566")
    texto(tela, (122, 246), dados["chamada"].upper(), "forte", 36, OURO, 850)
    texto(tela, (112, 455), dados["titulo"], "italico", 112, CREME, 874)
    d.line((126, 660, 282, 660), fill=OURO, width=6)
    texto(tela, (125, 752), dados["assinatura"], "leve", 49, CREME, 875)
    return tela


def moldura(tela, img, x, y, w, h):
    """As fotos têm cantos retos, sem máscara e sem sobreposição de texto."""
    img = img.resize((w, h), Image.Resampling.LANCZOS)
    d = ImageDraw.Draw(tela)
    d.rectangle((x-6, y-6, x+w+5, y+h+5), fill="#fffbee")
    tela.paste(img, (x, y))


def cartao(plano, cena):
    escuro = cena.get("escuro", False)
    if escuro:
        tela = gradiente((8, 60, 83), (5, 30, 59))
        cor, contraste = CREME, OURO
        cores = ["#165572", "#0a786f", "#ffb849"]
    else:
        tela = gradiente((255, 252, 238), (253, 233, 198))
        cor, contraste = AZUL, LARANJA
        cores = ["#ffb849", "#0a786f", AZUL]
    d = ImageDraw.Draw(tela)
    ondas(d, cores)
    caixas = []
    if cena.get("fotos"):
        nome = cena["fotos"][0]
        img = ImageOps.contain(foto(Path(plano["pasta"])/nome), (755, 944), Image.Resampling.LANCZOS)
        x, y = 450-img.width//2, 529-img.height//2
        moldura(tela, img, x, y, *img.size)
        caixas.append((nome, (x, y, *img.size)))
    else:
        quadro_arte(tela, arte(plano, cena["arte"]), (470, 502), (805, 851), 28)
    texto(tela, (942, 218), cena["chamada"].upper(), "forte", 34, contraste, 855)
    d.line((943, 280, 1086, 280), fill=contraste, width=6)
    texto(tela, (936, 505), cena["trecho"], "italico", 85, cor, 892, espaco=8)
    texto(tela, (942, 769), cena["referencia"], "forte", 49, contraste, 834)
    texto(tela, (943, 830), plano["edicao"], "leve", 30, cor, 835)
    return tela, caixas


def fundo_foto(img):
    # Apenas a textura de fundo usa preenchimento. A cópia nítida entra inteira.
    base = ImageOps.fit(img, (192, 108), Image.Resampling.BILINEAR)
    base = base.filter(ImageFilter.GaussianBlur(8)).resize((W, H), Image.Resampling.BICUBIC)
    return Image.blend(base, gradiente((4, 43, 63), (4, 20, 42)), .71)


def galeria(plano, cena):
    nomes = cena["fotos"]
    imagens = [foto(Path(plano["pasta"])/nome) for nome in nomes]
    tela = fundo_foto(imagens[0])
    gap = 30
    proporcoes = [i.width/i.height for i in imagens]
    h = int(min(974, (1790 - gap*(len(nomes)-1))/sum(proporcoes)))
    widths = [round(a*h) for a in proporcoes]
    x = (W - sum(widths) - gap*(len(nomes)-1))//2
    y = (H-h)//2
    caixas = []
    # A sombra separa as bordas claras sem invadir o interior das fotos.
    sombra = Image.new("L", (W, H))
    ImageDraw.Draw(sombra).rectangle((x-9, y-2, W-x+8, y+h+22), fill=142)
    tela.paste("#05101f", (0, 0, W, H), sombra.filter(ImageFilter.GaussianBlur(21)))
    for nome, img, w in zip(nomes, imagens, widths):
        moldura(tela, img, x, y, w, h)
        caixas.append((nome, (x, y, w, h)))
        x += w + gap
    return tela, caixas


def montar(plano, cena):
    tipo = cena["tipo"]
    if tipo == "abertura":
        return abertura(plano), []
    if tipo == "final":
        return final(plano), []
    if tipo == "texto":
        return cartao(plano, cena)
    if tipo == "fotos":
        return galeria(plano, cena)
    raise ValueError(tipo)


def faixa(frase):
    # O filme falado ocupa os primeiros 900 px. Toda a legenda fica abaixo.
    tela = Image.new("RGB", (W, 180), "#061f35")
    d = ImageDraw.Draw(tela)
    d.line((0, 0, W, 0), fill=OURO, width=4)
    if frase:
        texto(tela, (W//2, 83), frase, "leg", 54, "#ffffff", 1710, "mm", 0)
    return np.array(tela)


@lru_cache(maxsize=4)
def aviso(frase):
    """Sinal sonoro de abertura e retomada, no lado reservado ao texto."""
    tela = Image.new("RGB", (842, 72), "#061f35")
    texto(tela, (421, 34), frase, "leg", 38, "#fff8e4", 788, "mm")
    return np.array(tela)
