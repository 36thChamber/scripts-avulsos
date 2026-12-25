"""Visão do trono e plano da Terra. Toda a luz é simbólica, sem traços humanos no trono."""

import random

import bpy
from celestiais import figura
from forma import (
    bola,
    caixa,
    chave,
    cor,
    cos,
    curva,
    geo,
    luz,
    pi,
    sin,
    tinta,
)


def brilho(nome, pos, faixas, intensidade=1, raios=False, ang=0):
    """Disco de luz com gradiente radial em geometria. Não projeta sombra no cenário."""
    m = bpy.data.materials.new(nome)
    m.use_nodes = True
    n = m.node_tree.nodes
    l = m.node_tree.links.new
    n.clear()
    at = n.new("ShaderNodeVertexColor")
    at.layer_name = "Intensidade"
    e = n.new("ShaderNodeEmission")
    e.inputs[1].default_value = intensidade
    l(at.outputs[0], e.inputs[0])
    ad = n.new("ShaderNodeAddShader")
    l(n.new("ShaderNodeBsdfTransparent").outputs[0], ad.inputs[0])
    l(e.outputs[0], ad.inputs[1])
    l(ad.outputs[0], n.new("ShaderNodeOutputMaterial").inputs[0])
    v, f, cores = [], [], []
    count = 480 if raios else 160
    rng = random.Random(827)
    tom = [rng.random() ** 3 if raios else 1 for _ in range(count)]
    for j, (r, c, forca) in enumerate(faixas):
        rgb = cor(c)[:3]
        for i in range(count):
            a = 2 * pi * i / count
            v.append((r * sin(a), 0, r * cos(a)))
            cores.append(tuple(k * forca * tom[i] for k in rgb) + (1,))
            if j:
                k = j * count + i
                q = j * count + (i + 1) % count
                f.append((k - count, k, q, q - count))
    o = geo(nome, v, f, m, None, pos)
    attr = o.data.color_attributes.new(name="Intensidade", type="FLOAT_COLOR", domain="POINT")
    for point, rgba in zip(attr.data, cores):
        point.color = rgba
    o.visible_shadow = o.visible_diffuse = o.visible_glossy = False
    o.rotation_euler.z = ang
    return o


def fundo(celeste=True):
    # Céu pintado por altura com filamentos de nuvens de três escalas.
    m = bpy.data.materials.new("Atmosfera")
    m.use_nodes = True
    n = m.node_tree.nodes
    l = m.node_tree.links.new
    n.clear()
    v = n.new("ShaderNodeTexCoord")
    sep = n.new("ShaderNodeSeparateXYZ")
    l(v.outputs["Generated"], sep.inputs[0])
    grad = n.new("ShaderNodeValToRGB")
    r = grad.color_ramp
    r.elements.remove(r.elements[1])
    for i, (t, c) in enumerate(
        [
            (0, "e48a57"),
            (0.32, "ffd08c"),
            (0.455, "ffe9b6"),
            (0.49, "f6bb83"),
            (0.568, "6398c1"),
            (0.69, "31537d"),
            (1, "24375a"),
        ]
        if celeste
        else [(0, "6882ae"), (0.38, "245489"), (0.57, "0f244a"), (1, "060d23")]
    ):
        a = r.elements[0] if i == 0 else r.elements.new(t)
        a.position = t
        a.color = cor(c)
    l(sep.outputs[2], grad.inputs[0])
    noise = n.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 12
    noise.inputs["Detail"].default_value = 6
    noise.inputs["Roughness"].default_value = 0.6
    l(v.outputs["Generated"], noise.inputs[0])
    rr = n.new("ShaderNodeValToRGB")
    rr.color_ramp.elements[0].position = 0.474
    rr.color_ramp.elements[1].position = 0.69
    l(noise.outputs[0], rr.inputs[0])
    mix = n.new("ShaderNodeMixRGB")
    mix.inputs[2].default_value = cor("fff2d6" if celeste else "264678")
    l(rr.outputs[0], mix.inputs[0])
    l(grad.outputs[0], mix.inputs[1])
    em = n.new("ShaderNodeEmission")
    em.inputs[1].default_value = 1.67 if celeste else 0.65
    l(mix.outputs[0], em.inputs[0])
    l(em.outputs[0], n.new("ShaderNodeOutputMaterial").inputs[0])
    o = geo("Horizonte", [(-65, 29, -30), (65, 29, -30), (65, 29, 35), (-65, 29, 35)], [(0, 1, 2, 3)], m)
    o.visible_shadow = o.visible_diffuse = False


def astros(n, lim, espaco=False):
    rng = random.Random(845)
    claro = tinta("fff6d2", luz=4)
    for i in range(n):
        x, y, z = (rng.uniform(a, b) for a, b in lim)
        r = rng.uniform(0.004, 0.019)
        o = bola((x, y, z), (r,) * 3, claro, n=8)
        o.visible_shadow = o.visible_diffuse = False
        if not espaco:
            chave(o, 0, pos=(x, y, z))
            chave(o, 10, pos=(x + 0.22 * sin(i), y, z + rng.uniform(0.26, 1.22)))


def sala(cam):
    import trono

    trono.construir()
    fundo()
    luz("Amanhecer", (-4, -3, 7), (0, 2, 1), 970, 5, "fff0d6")
    luz("Recorte", (3, 4, 5), (0, 0, 1), 800, 3, "fff0d0")
    luz("Claridade", (0, 3.18, 3), (0, 0, 0), 690, 1.1, "ffdd8e", "POINT")
    piso = tinta("9dc6dc", 0.44, 0.26)
    caixa((0, 3, -0.101), (28, 24, 0.2), piso)
    # O núcleo encobre o centro da cadeira. O desenho não atribui um rosto a Jeová.
    nucleo = brilho(
        "Resplendor",
        (0, 2.75, 2.91),
        [
            (0, "ffffff", 14),
            (0.65, "fffbe6", 10),
            (0.97, "ffeaac", 3.15),
            (1.23, "ffdd78", 1.68),
            (1.76, "ffc665", 0.37),
            (2.8, "ffd58f", 0.13),
            (5.3, "ffde9b", 0),
        ],
    )
    nucleo.scale.z = 1.29
    veu = brilho(
        "Brilho junto ao assento",
        (0, 2.69, 1.94),
        [(0, "fff9e2", 5.2), (0.55, "fff5cd", 3.2), (1.16, "ffd87c", 0.3), (1.72, "ffca67", 0)],
    )
    veu.scale.z = 1.29
    lum = brilho(
        "Luz radiante",
        (0, 2.735, 2.91),
        [
            (0, "ffffff", 1),
            (0.92, "fff7d6", 3.4),
            (2.2, "ffecb8", 0.65),
            (4.6, "ffdda0", 0.13),
            (7.1, "fff6ca", 0),
        ],
        1,
        True,
    )
    chave(lum, 0, rot=(0, -0.055, 0))
    chave(lum, 10, rot=(0, 0.069, 0))
    arco = brilho(
        "Arco nas nuvens",
        (0, 5.5, 1.0),
        [
            (3.81, "aa7bf7", 0),
            (3.97, "a783ff", 0.5),
            (4.1, "639aff", 0.65),
            (4.21, "55ddfd", 0.72),
            (4.34, "46f09a", 0.62),
            (4.48, "fffd60", 0.66),
            (4.59, "ff9e4a", 0.77),
            (4.72, "ff5350", 0.68),
            (4.96, "ff6e52", 0),
        ],
    )
    arco.scale.x = 1.24
    # Nuvens arredondadas ao longe, alinhadas em camadas.
    rng = random.Random(15)
    nuvem = tinta("ffe6cf", rug=0.82, luz=0.23)
    luz("Luz sobre nuvens", (-7, 6, 5), (0, 9, 0), 1800, 5.5, "ffcf8a")
    for j in range(2):
        for i in range(65):
            x = rng.uniform(-17, 17)
            r = rng.uniform(0.65, 1.98)
            z = 0.15 * abs(x) + rng.uniform(-1, 0.5) - 1.03 * j
            bola((x, 13 - 5 * j + rng.uniform(-1, 1), z), (r * 1.7, r * 0.68, r * 0.71), nuvem, n=20)
    astros(310, [(-8, 8), (-2, 9), (0.06, 7)])
    rei, h = figura()
    rei.location = (1.67, -0.31, 0)
    for t, a, b in [
        (0, 3.55, -0.24),
        (3.15, 3.55, -0.23),
        (4.28, 3.81, -0.08),
        (6.4, 5.66, 0.037),
        (7, 5.68, 0.06),
        (8.85, 5.91, 0.254),
        (10, 5.99, 0.22),
    ]:
        chave(rei, t, rot=(0, 0, a))
        chave(h, t, rot=(b, 0.04 * sin(t), 0.24 * sin((t - 3.3) * 1.04) if 3 < t < 7 else -0.04))
    for j, s in enumerate([-1, 1]):
        o, _ = figura("anjo" if j == 0 else "mensageiro", 1.4 * j)
        o.scale = (0.93,) * 3
        for t in (0, 2.5, 5, 7.5, 10):
            chave(o, t, rot=(0, 0, -s * 0.68), pos=(s * 3.79, 1.28, 0.34 + 0.08 * cos(t + j)))
    cam(0, 6.5, (-1.94, -12.7, 2.41), (-0.93, -9.05, 1.68), (0, 2.3, 2.33), (0.32, 2.1, 2.06), 38)
    cam(
        6.5, 10, (0.57, -3.79, 1.66), (1.3, -3.27, 1.66), (1.43, -0.32, 1.56), (1.52, -0.34, 1.671), 65, 3.6
    )


def espaco(cam):
    import terra

    fundo(False)
    astros(1100, [(-14, 14), (10, 24), (-9, 11)], True)
    luz("Sol", (-5, -1, 7), (1, 7, 0), 3.6, 0.15, "fff6e5", "SUN")
    luz("Borda", (-1, 2, 3), (-1, 0, 1), 510, 3, "ffdda1")
    planeta = terra.construir((1.95, 7, -0.04), 2.42)
    for t, a in [(10, -0.11), (14, 0.15)]:
        chave(planeta, t, rot=(0, 0.036, a))
    o, h = figura()
    o.location = (-0.68, 0, 0)
    o.rotation_euler.z = 2.824
    # No contraplano, as mechas da nuca e a sobreposição do manto ficam visíveis.
    for j in range(19):
        ang = (j - 9) * 0.127
        x, y = sin(ang), cos(ang)
        curva(
            [
                (0.141 * x, 0.14 * y, 0.141),
                (0.166 * x, 0.166 * y, 0.091),
                (0.179 * x, 0.176 * y, 0.027),
                (0.157 * x, 0.155 * y, -0.062 - 0.046 * y),
            ],
            0.018,
            tinta("ede8da" if j % 3 else "d9d5c8"),
            h,
            [0.06, 0.9, 1, 0.07],
        )
    curva(
        [
            (-0.294, 0.048, 1.456),
            (-0.265, 0.137, 1.515),
            (0, 0.19, 1.572),
            (0.265, 0.137, 1.515),
            (0.294, 0.048, 1.456),
        ],
        0.054,
        tinta("f1ae4f", 0.28, 0.39),
        o,
    )
    chave(h, 10, rot=(0.12, 0, -0.075))
    chave(h, 14, rot=(0.21, 0, 0.07))
    cam(10, 14, (-0.16, -2.31, 1.93), (-0.04, -1.97, 1.86), (0.42, 2.9, 1.27), (0.445, 3, 1.12), 37)
