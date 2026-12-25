"""Planeta ilustrado. Toda a textura é gerada localmente e acompanha o globo."""

from math import cos, pi, radians, sin

import bpy
import numpy as np
from forma import geo, grupo

# Silhuetas originais simplificadas em pares de longitude e latitude.
# São apenas desenhos para a animação, sem fronteiras ou finalidade cartográfica.
_COSTAS = (
    # América do Sul e istmo
    (
        (-83, 9),
        (-80, 8),
        (-79, 9),
        (-77, 8),
        (-75, 11),
        (-72, 12),
        (-71, 10),
        (-70, 12),
        (-65, 10),
        (-62, 11),
        (-61, 9),
        (-59, 8),
        (-57, 6),
        (-52, 4),
        (-50, 1),
        (-51, 0),
        (-48, -1),
        (-46, -1),
        (-44, -3),
        (-42, -3),
        (-39, -3),
        (-35, -5),
        (-35, -8),
        (-37, -11),
        (-39, -13),
        (-39, -17),
        (-40, -19),
        (-41, -22),
        (-43, -23),
        (-46, -24),
        (-48, -25),
        (-49, -28),
        (-51, -31),
        (-53, -33),
        (-54, -35),
        (-58, -35),
        (-57, -36),
        (-58, -38),
        (-62, -39),
        (-62, -41),
        (-65, -41),
        (-64, -43),
        (-66, -45),
        (-67, -46),
        (-66, -48),
        (-68, -50),
        (-69, -52),
        (-66, -55),
        (-71, -55),
        (-75, -52),
        (-74, -49),
        (-76, -47),
        (-73, -43),
        (-74, -40),
        (-72, -35),
        (-72, -32),
        (-71, -29),
        (-70, -23),
        (-71, -18),
        (-76, -15),
        (-78, -10),
        (-81, -6),
        (-80, -3),
        (-81, -1),
        (-79, 2),
        (-77, 4),
        (-78, 7),
        (-81, 7),
    ),
    # América do Norte
    (
        (-82, 8),
        (-86, 10),
        (-88, 13),
        (-92, 14),
        (-96, 16),
        (-101, 17),
        (-106, 22),
        (-109, 27),
        (-114, 32),
        (-112, 28),
        (-109, 23),
        (-111, 23),
        (-117, 31),
        (-121, 35),
        (-124, 41),
        (-124, 48),
        (-128, 51),
        (-131, 55),
        (-140, 59),
        (-148, 60),
        (-159, 56),
        (-165, 55),
        (-161, 59),
        (-167, 65),
        (-162, 66),
        (-166, 69),
        (-153, 71),
        (-141, 69),
        (-130, 70),
        (-118, 68),
        (-109, 68),
        (-101, 71),
        (-91, 68),
        (-84, 69),
        (-87, 63),
        (-93, 62),
        (-95, 59),
        (-92, 57),
        (-84, 55),
        (-81, 51),
        (-79, 55),
        (-77, 59),
        (-78, 63),
        (-72, 61),
        (-69, 58),
        (-65, 60),
        (-61, 55),
        (-55, 52),
        (-60, 50),
        (-67, 49),
        (-64, 47),
        (-60, 46),
        (-65, 44),
        (-68, 45),
        (-71, 41),
        (-75, 40),
        (-75, 36),
        (-80, 32),
        (-81, 30),
        (-80, 26),
        (-81, 25),
        (-83, 28),
        (-84, 30),
        (-89, 30),
        (-90, 29),
        (-94, 30),
        (-97, 27),
        (-98, 22),
        (-96, 19),
        (-91, 19),
        (-90, 21),
        (-87, 21),
        (-88, 16),
        (-83, 15),
        (-83, 11),
        (-81, 9),
    ),
    ((-90, 74), (-81, 73), (-76, 70), (-66, 67), (-64, 63), (-73, 64), (-80, 67)),
    ((-59, 48), (-55, 47), (-53, 48), (-56, 51)),
    ((-85, 22), (-81, 23), (-78, 22), (-74, 20), (-78, 20), (-81, 22)),
    ((-75, 19), (-71, 20), (-68, 18), (-74, 18)),
    (
        (-73, 78),
        (-56, 83),
        (-20, 82),
        (-12, 78),
        (-20, 74),
        (-21, 69),
        (-39, 64),
        (-44, 60),
        (-50, 61),
        (-54, 66),
        (-55, 73),
        (-62, 76),
    ),
    # África e Madagascar
    (
        (-17, 15),
        (-16, 20),
        (-13, 26),
        (-10, 29),
        (-9, 32),
        (-6, 35),
        (-2, 35),
        (3, 37),
        (10, 37),
        (11, 34),
        (15, 33),
        (19, 31),
        (22, 33),
        (27, 31),
        (32, 31),
        (35, 27),
        (38, 21),
        (40, 15),
        (43, 12),
        (45, 11),
        (51, 12),
        (49, 7),
        (45, 2),
        (42, 0),
        (39, -5),
        (40, -11),
        (41, -15),
        (36, -19),
        (35, -23),
        (33, -26),
        (31, -30),
        (26, -34),
        (19, -35),
        (16, -29),
        (14, -24),
        (12, -18),
        (13, -12),
        (12, -6),
        (9, -2),
        (9, 4),
        (5, 5),
        (1, 6),
        (-5, 5),
        (-9, 5),
        (-13, 9),
        (-16, 12),
    ),
    ((44, -16), (49, -12), (50, -16), (47, -24), (44, -25), (43, -20)),
    # Eurásia
    (
        (-9, 37),
        (-9, 43),
        (-2, 43),
        (-1, 46),
        (-5, 48),
        (1, 49),
        (6, 53),
        (9, 55),
        (9, 58),
        (12, 56),
        (16, 55),
        (22, 57),
        (24, 60),
        (17, 59),
        (13, 56),
        (5, 59),
        (9, 64),
        (17, 69),
        (26, 71),
        (32, 70),
        (42, 67),
        (38, 65),
        (42, 64),
        (55, 69),
        (69, 72),
        (72, 69),
        (83, 73),
        (104, 77),
        (112, 72),
        (130, 72),
        (144, 72),
        (151, 69),
        (164, 70),
        (179, 67),
        (178, 63),
        (165, 61),
        (157, 51),
        (159, 59),
        (146, 60),
        (139, 54),
        (140, 47),
        (134, 43),
        (130, 42),
        (128, 35),
        (125, 39),
        (121, 39),
        (122, 31),
        (119, 25),
        (110, 21),
        (107, 19),
        (109, 11),
        (104, 9),
        (100, 14),
        (103, 2),
        (99, 6),
        (97, 16),
        (91, 22),
        (87, 22),
        (81, 16),
        (78, 8),
        (74, 13),
        (72, 20),
        (66, 25),
        (58, 25),
        (50, 30),
        (53, 25),
        (57, 24),
        (59, 22),
        (55, 17),
        (45, 13),
        (40, 20),
        (34, 30),
        (36, 36),
        (29, 36),
        (27, 40),
        (33, 42),
        (40, 41),
        (39, 46),
        (31, 46),
        (28, 42),
        (24, 40),
        (24, 37),
        (21, 38),
        (19, 42),
        (13, 45),
        (16, 41),
        (18, 40),
        (16, 38),
        (13, 41),
        (9, 44),
        (4, 43),
        (1, 41),
        (-1, 38),
    ),
    ((-6, 50), (1, 51), (0, 54), (-3, 56), (-2, 58), (-6, 58), (-4, 54)),
    ((-10, 51), (-6, 52), (-6, 55), (-10, 54)),
    ((-24, 64), (-16, 63), (-14, 66), (-21, 67)),
    ((130, 32), (137, 35), (141, 41), (142, 45), (145, 43), (140, 35), (134, 33)),
    ((95, 6), (103, 1), (107, -6), (103, -5)),
    ((109, 6), (117, 7), (119, 2), (115, -4), (109, -2)),
    ((106, -6), (114, -7), (123, -8), (113, -9), (107, -8)),
    ((131, -2), (140, -2), (149, -6), (151, -10), (141, -8), (137, -5)),
    (
        (113, -22),
        (120, -18),
        (123, -14),
        (131, -12),
        (138, -16),
        (142, -10),
        (146, -17),
        (153, -26),
        (150, -35),
        (145, -39),
        (139, -35),
        (134, -32),
        (130, -31),
        (123, -34),
        (115, -35),
    ),
    ((167, -46), (174, -41), (177, -36), (178, -40), (170, -47)),
    (
        (-180, -72),
        (-139, -75),
        (-112, -73),
        (-87, -73),
        (-63, -63),
        (-58, -64),
        (-67, -71),
        (-53, -78),
        (-30, -74),
        (-19, -70),
        (26, -69),
        (57, -66),
        (100, -67),
        (161, -72),
        (180, -72),
        (180, -90),
        (-180, -90),
    ),
)


def _mascara(w, h):
    """Preenche polígonos em projeção equiretangular por interseções de linha."""
    terra = np.zeros((h, w), dtype=np.float32)
    for poligono in _COSTAS:
        pontos = [((x + 180) * w / 360, (y + 90) * h / 180) for x, y in poligono]
        lados = list(zip(pontos, pontos[1:] + pontos[:1]))
        for y in range(h):
            cortes = sorted(
                round(x1 + (y - y1) * (x2 - x1) / (y2 - y1))
                for (x1, y1), (x2, y2) in lados
                if (y1 > y) != (y2 > y)
            )
            for a, b in zip(cortes[::2], cortes[1::2]):
                terra[y, a:b] = 1
    return terra


def _suave(mapa, passos):
    """Difusão curta para a orla de água rasa que contorna as costas."""
    for n in passos:
        for eixo in (0, 1):
            mapa = (2 * mapa + np.roll(mapa, n, eixo) + np.roll(mapa, -n, eixo)) * 0.25
    return mapa


def _atlas():
    # O mapa é calculado só na montagem da cena, sem volumes ou texturas externas.
    w, h = 2048, 1024
    mascara = _mascara(w, h)
    costa = _suave(mascara, (12, 8, 4, 2, 1, 1))
    terra = _suave(mascara, (2, 1))
    lat = (np.arange(h, dtype=np.float32)[:, None] / h - 0.5) * 180
    lon = (np.arange(w, dtype=np.float32)[None, :] / w - 0.5) * 360
    gerador = np.random.default_rng(103)

    def ruido(x, y, escala):
        # Interpolação de uma grade periódica de ruído na longitude.
        u, v = (x + 180) * escala / 360, (y + 90) * escala / 360
        a, b = np.floor(u).astype(np.int32), np.floor(v).astype(np.int32)
        u, v = u - a, v - b
        grade = gerador.random((escala, escala), dtype=np.float32)

        def linha(i):
            return grade[i % escala, a % escala] * (1 - u) + grade[i % escala, (a + 1) % escala] * u

        return ((1 - v) * linha(b) + v * linha(b + 1)).astype(np.float32)

    def mistura(a, b, t):
        t = np.clip(t, 0, 1).astype(np.float32)[:, :, None]
        return np.asarray(a, np.float32) * (1 - t) + np.asarray(b, np.float32) * t

    relevo = ruido(lon, lat, 52) * 0.59 + ruido(lon, lat, 177) * 0.26 + ruido(lon, lat, 466) * 0.15
    agua = mistura(
        (0.004, 0.035, 0.22), (0.008, 0.23, 0.52), relevo * 0.5 + 0.5 * np.cos(np.radians(lat * 2))
    )
    agua = mistura(agua, (0.05, 0.67, 0.73), costa * 1.5)
    solo = mistura((0.028, 0.21, 0.102), (0.38, 0.56, 0.15), relevo * 1.7 - 0.36)
    # Faixas de vegetação e areia, com uma faixa clara na cordilheira dos Andes.
    areia = np.exp(-(((abs(lat) - 25) / 11) ** 2)) * np.clip((lon + 30) / 20, 0, 1)
    andes = np.exp(-(((lon + 74 - 4 * np.sin(np.radians(8 * lat))) / 3) ** 2)) * np.clip(-lat / 12, 0, 1)
    solo = mistura(solo, (0.85, 0.60, 0.29), areia + andes * 0.68)
    solo = mistura(solo, (0.83, 0.94, 1), (abs(lat) - 61 + relevo * 10) / 14)
    cor = mistura(agua, solo, terra)

    # As faixas de nuvens têm direções diferentes conforme a latitude.
    x = lon + 31 * ruido(lon, lat, 17)
    y = 2 * lat + 21 * ruido(lon, lat, 22) + 4 * ruido(lon, lat, 68)
    frentes = 0.54 * ruido(x, y, 29) + 0.27 * ruido(x, y, 77) + 0.13 * ruido(x, y, 138) + 0.06 * relevo
    nuvem = np.clip((frentes - 0.555) * 5, 0, 0.93)
    cor *= 1 - 0.3 * np.roll(nuvem, (4, 3), axis=(0, 1))[:, :, None]
    cor = mistura(cor, (1, 0.998, 0.99), nuvem)
    rgba = np.ones((h, w, 4), np.float32)
    rgba[:, :, :3] = cor
    mapa = bpy.data.images.new("Aquarela da Terra", w, h, float_buffer=True)
    mapa.colorspace_settings.name = "Non-Color"
    mapa.pixels.foreach_set(rgba.ravel())
    mapa.pack()
    return mapa


def _material():
    m = bpy.data.materials.new("Terra e atmosfera")
    m.use_nodes = True
    nos, ligar = m.node_tree.nodes, m.node_tree.links.new
    p = nos.get("Principled BSDF")
    p.inputs["Roughness"].default_value = 0.52
    tex = nos.new("ShaderNodeTexImage")
    tex.image = _atlas()
    tex.location = (-590, 320)
    ligar(tex.outputs[0], p.inputs["Base Color"])
    # O fresnel realça o azul na borda até no hemisfério em sombra.
    angulo = nos.new("ShaderNodeLayerWeight")
    angulo.location = (-900, -100)
    curva = nos.new("ShaderNodeValToRGB")
    curva.location = (-590, -100)
    escala = curva.color_ramp.elements
    escala[0].color = (0.001, 0.003, 0.012, 1)
    escala[1].color = (0.44, 1.5, 2.35, 1)
    escala.new(0.51).color = (0.001, 0.023, 0.115, 1)
    escala.new(0.83).color = (0.01, 0.16, 0.57, 1)
    ligar(angulo.outputs["Facing"], curva.inputs[0])
    ligar(curva.outputs[0], p.inputs["Emission Color"])
    p.inputs["Emission Strength"].default_value = 1
    return m


def construir(centro, raio):
    """Devolve o pivô do planeta. A rotação zero mostra a América do Sul em −Y."""
    pai = grupo("Terra · rotação", centro)
    n, m = 192, 96
    vertices, faces, uvs = [], [], []
    for j in range(m + 1):
        lat = pi * (j / m - 0.5)
        for i in range(n):
            lon = 2 * pi * (i / n - 0.5) + radians(43)
            vertices.append((sin(lon) * cos(lat), -cos(lon) * cos(lat), sin(lat)))
            if j:
                a, b = (j - 1) * n + i, (j - 1) * n + (i + 1) % n
                faces.append((a, b, b + n, a + n))
                uvs += [i / n, (j - 1) / m, (i + 1) / n, (j - 1) / m, (i + 1) / n, j / m, i / n, j / m]
    globo = geo("Terra", vertices, faces, _material(), pai)
    globo.data.uv_layers.new(name="Mapa").data.foreach_set("uv", uvs)
    globo.scale = (raio,) * 3
    globo.rotation_euler.x = radians(-14)
    return pai
