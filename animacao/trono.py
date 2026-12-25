"""Trono de safira e três degraus para a cena de Ezequiel 1:26-28.

O cenário principal fornece a iluminação e o resplendor sobre o assento.
Este módulo não representa a pessoa da visão.
"""

from math import cos, pi, sin

import bpy


def _material(nome, cor, metal, rugosidade, brilho, borda=None):
    """Simula a profundidade da safira sem traçar refrações por toda a peça."""
    material = bpy.data.materials.new("Trono · " + nome)
    material.diffuse_color = (*cor, 1)
    material.use_nodes = True
    nos, ligar = material.node_tree.nodes, material.node_tree.links.new
    p = nos.get("Principled BSDF")
    p.inputs["Base Color"].default_value = (*cor, 1)
    p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = rugosidade
    p.inputs["Coat Weight"].default_value = 0.38
    p.inputs["Coat Roughness"].default_value = 0.16
    p.inputs["Emission Color"].default_value = (*cor, 1)
    p.inputs["Emission Strength"].default_value = brilho
    if borda:
        # A mudança de tom acompanha o movimento da câmera. A luz que
        # atravessaria os chanfros é sugerida por um azul mais claro.
        angulo = nos.new("ShaderNodeLayerWeight")
        angulo.location = (-690, 40)
        curva = nos.new("ShaderNodeValToRGB")
        curva.location = (-480, 40)
        escala = curva.color_ramp.elements
        escala[0].color = (*cor, 1)
        escala[1].color = (*borda, 1)
        escala.new(0.45).color = (*(x * 0.56 for x in cor), 1)
        ligar(angulo.outputs["Facing"], curva.inputs["Fac"])
        for entrada in ("Base Color", "Emission Color"):
            ligar(curva.outputs[0], p.inputs[entrada])
    return material


def _malha(nome, aneis, materiais, faixas, bisel=0.012, triangular=False):
    """Une perfis fechados e aplica um acabamento polido em escala métrica."""
    n = len(aneis[0])
    vertices = [v for anel in aneis for v in anel]
    faces = [tuple(reversed(range(n)))]
    ids = [0]
    for i, material in enumerate(faixas):
        for j in range(n):
            a, b = i * n + j, i * n + (j + 1) % n
            if triangular:
                faces.extend(((a, b, b + n), (a, b + n, a + n)))
                ids.extend((material, (material + 1) % len(materiais)))
            else:
                faces.append((a, b, b + n, a + n))
                ids.append(material)
    faces.append(tuple(range(len(vertices) - n, len(vertices))))
    ids.append(0)
    dados = bpy.data.meshes.new(nome)
    dados.from_pydata(vertices, [], faces)
    for mat in materiais:
        dados.materials.append(mat)
    for face, indice in zip(dados.polygons, ids):
        face.material_index = indice
    dados.update()
    objeto = bpy.data.objects.new(nome, dados)
    bpy.context.collection.objects.link(objeto)
    objeto.location = (0, 4, 0)
    if bisel:
        bevel = objeto.modifiers.new("Arestas polidas", "BEVEL")
        bevel.width = bisel
        bevel.segments = 3
        bevel.angle_limit = 0.12
        bevel.harden_normals = True
        objeto.modifiers.new("Normais das faces", "WEIGHTED_NORMAL")
    return objeto


def _oitavado(w, h, c):
    """Retângulo com cantos lapidados para a base, os braços e os painéis."""
    a, b = w / 2, h / 2
    return (
        (-a + c, -b),
        (a - c, -b),
        (a, -b + c),
        (a, b - c),
        (a - c, b),
        (-a + c, b),
        (-a, b - c),
        (-a, -b + c),
    )


def _bloco(nome, x, y, perfis, materiais, faixas, bisel=0.012):
    aneis = [[(x + u, y + v, z) for u, v in _oitavado(w, h, c)] for z, w, h, c in perfis]
    _malha(nome, aneis, materiais, faixas, bisel)


def _facetas(nome, x, y, z, w, h, pedras):
    # Cada painel é uma única pedra retangular, com duas faixas de lapidação.
    c = min(w, h) * 0.24
    aneis = [
        [(x + u, y - d, z + v) for u, v in _oitavado(w - k, h - k, c - k * 0.28)]
        for d, k in ((0, 0), (0.032, c * 0.86), (0.049, c * 1.44))
    ]
    _malha(nome, aneis, pedras, [1, 2], 0.003, triangular=True)


def construir():
    """Cria o trono centrado em (0, 4), com frente para −Y e assento a 1,65 m."""
    azul = _material("Safira", (0.018, 0.155, 0.64), 0.34, 0.21, 0.26, (0.16, 0.88, 1))
    fundo = _material("Índigo", (0.009, 0.055, 0.29), 0.38, 0.24, 0.19, (0.05, 0.51, 0.91))
    claro = _material("Azul celeste", (0.035, 0.34, 0.83), 0.30, 0.18, 0.32, (0.34, 0.95, 1))
    ouro = _material("Ouro claro", (0.94, 0.545, 0.145), 0.72, 0.23, 0.25)
    agua = _material("Cristal", (0.46, 0.78, 0.98), 0.29, 0.22, 0.25, (0.7, 0.96, 1))
    pedras = [azul, fundo, claro]

    # Degraus baixos, de perfil contínuo, com uma lâmina de ouro sob cada borda.
    circulo = [(cos(i * pi / 96), sin(i * pi / 96)) for i in range(192)]
    for i, raio in enumerate((3.8, 3.2, 2.6)):
        perfil = (
            (-0.012, -0.058),
            (0.115, -0.058),
            (0.127, -0.012),
            (0.147, 0),
            (0.166, 0),
            (0.185, -0.022),
        )
        aneis = [
            [((raio + dr) * u, (raio + dr) * v, z + i * 0.185) for u, v in circulo] for z, dr in perfil
        ]
        _malha("Estrado de cristal", aneis, [agua, claro, azul, ouro], [1, 2, 3, 0, 0], 0.005)

    _bloco(
        "Base de safira",
        0,
        0,
        [
            (0.55, 3.36, 2.42, 0.22),
            (0.65, 3.36, 2.42, 0.22),
            (0.68, 3.33, 2.39, 0.22),
            (0.81, 3.12, 2.18, 0.16),
            (1.43, 3.12, 2.18, 0.16),
            (1.51, 3.24, 2.30, 0.21),
            (1.54, 3.24, 2.30, 0.21),
            (1.65, 3.12, 2.18, 0.16),
        ],
        [azul, fundo, claro, ouro],
        [1, 3, 2, 1, 0, 3, 2],
    )
    _facetas("Frente lapidada", 0, -1.085, 1.119, 2.12, 0.54, pedras)

    # As laterais estão integradas ao encosto. O centro fica sem ornamentos
    # para receber a luz difusa da visão no plano aberto.
    for lado in (-1, 1):
        x = lado * 1.425
        _bloco(
            "Braço",
            x,
            0,
            [
                (0.71, 0.46, 2.25, 0.094),
                (0.9, 0.42, 2.39, 0.084),
                (2.16, 0.42, 2.39, 0.084),
                (2.23, 0.55, 2.52, 0.1),
                (2.26, 0.55, 2.52, 0.1),
                (2.34, 0.55, 2.52, 0.1),
                (2.40, 0.45, 2.42, 0.084),
            ],
            [azul, fundo, claro, ouro],
            [0, 1, 2, 3, 0, 2],
        )
        _facetas("Aresta de safira", x, -1.19, 1.53, 0.25, 1.18, pedras)

    # Perfil elevado ao centro. O corte dos ombros mantém o contorno legível
    # mesmo quando o brilho do centro encobre quase todo o encosto.
    contorno = [
        (-1.65, 1.53),
        (1.65, 1.53),
        (1.65, 3.58),
        (1.39, 3.9),
        (0.66, 4.2),
        (-0.66, 4.2),
        (-1.39, 3.9),
        (-1.65, 3.58),
    ]
    aneis = [
        [(x * k, y, (z - 2.6) * k + 2.6) for x, z in contorno]
        for y, k in (
            (1.19, 0.95),
            (1.08, 1),
            (0.76, 1),
            (0.68, 0.964),
            (0.667, 0.944),
            (0.58, 0.854),
            (0.57, 0.79),
        )
    ]
    _malha("Encosto", aneis, [azul, fundo, claro, ouro], [2, 0, 2, 3, 0, 1])
