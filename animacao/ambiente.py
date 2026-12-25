"""Praça brasileira em escala métrica para Blender 4.5.

O banco olha para -Y. O piso está em z=0 e a face superior do assento em
z=0,47. A câmera e a luz ficam a cargo da direção do curta.
"""

from functools import lru_cache
from math import cos, sin, tau
from random import Random

import bmesh
import bpy
from mathutils import Matrix, Vector


def _linear(c):
    c /= 255
    return c / 12.92 if c < 0.04045 else ((c + 0.055) / 1.055) ** 2.4


@lru_cache(None)
def _molde(tipo, dimensoes, raio):
    """Calcula cada molde uma vez. O chanfro das ripas é dado em metros."""
    malha = bmesh.new()
    if tipo == "caixa":
        bmesh.ops.create_cube(malha, size=1)
        bmesh.ops.scale(malha, vec=Vector(dimensoes), verts=malha.verts[:])
        if raio:
            bmesh.ops.bevel(malha, geom=malha.edges[:], offset=raio, segments=3, affect="EDGES")
    else:
        bmesh.ops.create_icosphere(malha, subdivisions=tipo, radius=1)
    malha.verts.index_update()
    vertices = [v.co.copy() for v in malha.verts]
    faces = [tuple(v.index for v in f.verts) for f in malha.faces]
    malha.free()
    return vertices, faces


class _Grupo:
    """Combina as pequenas peças estáticas em uma malha por conjunto."""

    def __init__(self, nome, cena):
        self.nome = nome
        self.cena = cena
        self.v, self.f, self.cores, self.suave = [], [], [], []
        self.paleta = {}

    def inserir(self, cor, pontos, faces, suave=True):
        base = len(self.v)
        self.v.extend(pontos)
        self.f.extend(tuple(i + base for i in face) for face in faces)
        indice = self.paleta.setdefault(cor, len(self.paleta))
        self.cores.extend([indice] * len(faces))
        self.suave.extend([suave] * len(faces))

    def caixa(self, cor, p, tamanho, raio=0, giro=None):
        v, f = _molde("caixa", tamanho, raio)
        centro = Vector(p)
        pontos = [centro + (giro @ a if giro else a) for a in v]
        self.inserir(cor, pontos, f, False)

    def bola(self, cor, p, raios, detalhe=2, giro=None):
        v, f = _molde(detalhe, (), 0)
        escala = Matrix.Diagonal(Vector(raios))
        matriz = giro @ escala if giro else escala
        centro = Vector(p)
        self.inserir(cor, [centro + matriz @ a for a in v], f)

    def tubo(self, cor, caminho, raios, lados=10):
        """Anéis com orientação contínua para galhos e ferragens curvas."""
        linha = [Vector(p) for p in caminho]
        if isinstance(raios, (int, float)):
            raios = [raios] * len(linha)
        eixo = None
        pontos, faces = [], []
        for j, p in enumerate(linha):
            t = (linha[min(j + 1, len(linha) - 1)] - linha[max(j - 1, 0)]).normalized()
            if eixo is None:
                eixo = t.orthogonal().normalized()
            normal = t.cross(eixo).normalized()
            eixo = normal.cross(t).normalized()
            for i in range(lados):
                a = i * tau / lados
                pontos.append(p + (eixo * cos(a) + normal * sin(a)) * raios[j])
                if j:
                    k = (j - 1) * lados + i
                    l = (j - 1) * lados + (i + 1) % lados
                    faces.append((k, l, l + lados, k + lados))
        ultimo = len(pontos) - lados
        faces += [tuple(reversed(range(lados))), tuple(range(ultimo, len(pontos)))]
        self.inserir(cor, pontos, faces)

    def finalizar(self):
        malha = bpy.data.meshes.new(self.nome)
        malha.from_pydata(self.v, [], self.f)
        for cor in self.paleta:
            malha.materials.append(self.cena.material(cor))
        malha.polygons.foreach_set("material_index", self.cores)
        malha.polygons.foreach_set("use_smooth", self.suave)
        malha.update()
        objeto = bpy.data.objects.new(self.nome, malha)
        self.cena.colecao.objects.link(objeto)
        return objeto


class _Praca:
    # A pequena variação de cor nas tábuas e no piso acompanha a escala real.
    madeiras = ("C88344", "C87B3F", "CF8849", "D58E4E")
    pedras = ("E8CDB0", "EBCFB3", "E6C6A8", "E3C2A6")
    ferro = "275556"

    def __init__(self):
        self.colecao = bpy.data.collections.new("Praça • jardim e cidade")
        bpy.context.scene.collection.children.link(self.colecao)
        self.materiais = {}
        # O cenário permanece igual entre tomadas e não interfere na animação.
        self.r = Random(8271)

    def material(self, cor):
        if cor in self.materiais:
            return self.materiais[cor]
        m = bpy.data.materials.new("Praça " + cor)
        m.use_nodes = True
        nos, ligar = m.node_tree.nodes, m.node_tree.links.new
        bsdf = nos.get("Principled BSDF")
        rgb = tuple(_linear(c) for c in bytes.fromhex(cor))
        m.diffuse_color = (*rgb, 1)
        bsdf.inputs["Base Color"].default_value = (*rgb, 1)
        bsdf.inputs["Roughness"].default_value = 0.77
        if cor in (self.ferro, "D9AC66"):
            bsdf.inputs["Metallic"].default_value = 0.42
            bsdf.inputs["Roughness"].default_value = 0.33
        if cor == "FFEDBF":
            bsdf.inputs["Emission Color"].default_value = (*rgb, 1)
            bsdf.inputs["Emission Strength"].default_value = 0.85
        if cor in self.madeiras + self.pedras:
            madeira = cor in self.madeiras
            bsdf.inputs["Roughness"].default_value = 0.42 if madeira else 0.73
            coord = nos.new("ShaderNodeTexCoord")
            escala = nos.new("ShaderNodeVectorMath")
            escala.operation = "MULTIPLY"
            escala.inputs[1].default_value = (0.9, 35, 35) if madeira else (7, 7, 7)
            ruido = nos.new("ShaderNodeTexNoise")
            ruido.inputs["Scale"].default_value = 2.7
            ruido.inputs["Detail"].default_value = 2.5
            rampa = nos.new("ShaderNodeValToRGB")
            escuro, claro = rampa.color_ramp.elements
            escuro.color = (*(c * (0.66 if madeira else 0.88) for c in rgb), 1)
            claro.color = (*(c * 1.1 for c in rgb), 1)
            relevo = nos.new("ShaderNodeBump")
            relevo.inputs["Distance"].default_value = 0.0012
            relevo.inputs["Strength"].default_value = 0.22
            ligar(coord.outputs["Object"], escala.inputs[0])
            ligar(escala.outputs[0], ruido.inputs["Vector"])
            ligar(ruido.outputs["Fac"], rampa.inputs["Fac"])
            ligar(rampa.outputs[0], bsdf.inputs["Base Color"])
            ligar(ruido.outputs["Fac"], relevo.inputs["Height"])
            ligar(relevo.outputs[0], bsdf.inputs["Normal"])
            for i, no in enumerate((coord, escala, ruido, rampa, relevo)):
                no.location = (-1320 + min(i, 3) * 250, -350 if i == 4 else 120)
        self.materiais[cor] = m
        return m

    def banco(self):
        g, ferro = _Grupo("Banco • madeira e ferro", self), self.ferro
        inclinacao = Matrix.Rotation(-0.16, 3, "X")
        for i in range(5):
            g.caixa(self.madeiras[i % 4], (0, -0.2 + 0.1 * i, 0.447), (2.6, 0.095, 0.046), 0.009)
        for i in range(4):
            z = 0.584 + i * 0.129
            y = 0.276 + (z - 0.52) * 0.16
            g.caixa(self.madeiras[(i + 2) % 4], (0, y, z), (2.6, 0.05, 0.117), 0.01, inclinacao)
            for x in (-1.144, 1.144):
                g.bola("D9AC66", (x, y - 0.025, z), (0.014, 0.005, 0.014))
        for x in (-1.144, 1.144):
            # As duas pernas arqueadas apoiam a travessa sob o assento.
            g.caixa(ferro, (x, 0, 0.4), (0.083, 0.49, 0.048), 0.012)
            for lado in (-1, 1):
                g.tubo(
                    ferro,
                    [
                        (x, lado * y, z)
                        for y, z in ((0.242, 0.024), (0.201, 0.10), (0.158, 0.27), (0.17, 0.403))
                    ],
                    (0.046, 0.035, 0.032, 0.044),
                    12,
                )
                g.caixa(ferro, (x, lado * 0.242, 0.018), (0.119, 0.15, 0.036), 0.015)
            g.tubo(
                ferro, [(x, 0.147, 0.307), (x, 0.247, 0.392), (x, 0.324, 0.57), (x, 0.398, 1.014)], 0.032
            )
            # Braços contínuos, com friso de latão.
            caminho = [
                (-0.19, 0.42),
                (-0.238, 0.532),
                (-0.232, 0.599),
                (-0.20, 0.647),
                (-0.145, 0.671),
                (-0.055, 0.683),
                (0.14, 0.69),
                (0.293, 0.684),
            ]
            g.tubo(ferro, [(x, y, z) for y, z in caminho], 0.031, 16)
            g.tubo("D9AC66", [(x, -0.229, 0.509), (x, -0.238, 0.531)], 0.034, 16)
            g.bola(ferro, (x, 0.398, 1.014), (0.032, 0.032, 0.032))
        g.tubo(ferro, [(-1.15, 0.156, 0.25), (1.15, 0.156, 0.25)], 0.024)
        g.finalizar()

    def piso(self):
        g = _Grupo("Alameda • placas e meio-fio", self)
        g.caixa("95BD65", (0, 8, -0.135), (100, 45, 0.22))
        g.caixa("C7A68A", (0, -2.55, -0.038), (24, 7.1, 0.062))
        # Juntas discretas e desencontradas para não formar uma grade rígida.
        for j in range(13):
            y = 0.70 - j * 0.54
            for i in range(-12, 13):
                x = (i - (j % 2) * 0.5) * 0.94
                g.caixa(self.r.choice(self.pedras), (x, y, -0.026), (0.935, 0.535, 0.052), 0.003)
        for i in range(-15, 16):
            g.caixa("F2DEC7", (i * 0.77, 1.063, 0.025), (0.764, 0.17, 0.124), 0.013)
        g.caixa("EBCA9C", (0, 5, -0.034), (60, 1.8, 0.08))
        g.finalizar()

    def arvore(self, x, y, altura, lado, flores=()):
        r = self.r
        g = _Grupo("Ipê" if flores else "Árvore", self)

        def local(a, b, c):
            return Vector((x + lado * a * altura, y + b * altura, c * altura))

        casca = r.choice(("875945", "855D48", "765545"))
        g.tubo(
            casca,
            [
                local(*p)
                for p in (
                    (0, 0, -0.03),
                    (0.01, 0.005, 0.07),
                    (0, 0, 0.3),
                    (0.036, 0.012, 0.47),
                    (0.015, 0.018, 0.62),
                    (0.08, 0.021, 0.8),
                )
            ],
            [altura * i for i in (0.086, 0.05, 0.037, 0.035, 0.027, 0.01)],
            12,
        )
        for i in range(6):
            a = i * tau / 6
            g.tubo(
                casca,
                [
                    local(0, 0, 0.065),
                    local(0.068 * cos(a), 0.068 * sin(a), 0.005),
                    local(0.12 * cos(a), 0.12 * sin(a), -0.012),
                ],
                (0.12, 0.066, 0.006),
            )
        verdes = ("418558", "65A455", "79B456", "559759", "96BA52")
        for i in range(8):
            a = tau * i / 8 + 0.3
            dx, dy = cos(a) * 0.29, sin(a) * 0.29
            z = r.uniform(0.67, 0.85)
            g.tubo(
                casca,
                [
                    local(0.03, 0, 0.407 + i * 0.021),
                    local(dx * 0.47, dy * 0.46, z - 0.15),
                    local(dx * 0.75, dy * 0.76, z - 0.11),
                    local(dx, dy, z),
                ],
                [altura * b for b in (0.023, 0.017, 0.013, 0.009)],
                8,
            )
            for j in range(5):
                centro = (
                    local(
                        dx + r.uniform(-0.15, 0.15),
                        dy + r.uniform(-0.12, 0.12),
                        z + r.uniform(-0.055, 0.066),
                    )
                    if j
                    else local(dx * 0.46, dy * 0.45, z + 0.11)
                )
                rad = altura * r.uniform(0.106, 0.185)
                cor = r.choice(flores if flores and r.random() < 0.64 else verdes)
                g.bola(cor, centro, (rad * 1.12, rad, rad * 0.85))
                # Silhuetas menores desfazem o contorno uniforme da copa.
                for k in range(3):
                    t = k * tau / 3 + a
                    p = centro + Vector((rad * cos(t), rad * sin(t), -0.39 * rad))
                    g.bola(cor, p, (0.44 * rad, 0.4 * rad, 0.43 * rad), 1)
        g.finalizar()

    def vegetacao(self):
        g, r = _Grupo("Jardim • folhas e margaridas", self), self.r
        for i in range(62):
            x = -0.5 + (i - 30) * 0.286
            y = r.uniform(1.68, 2.36)
            altura = r.uniform(0.23, 0.46) * (1.24 if abs(x) > 2.6 else 0.94)
            cor = r.choice(("3D825B", "6BA548", "49955C", "78AC55"))
            g.bola(cor, (x, y, 0.09), (0.4, 0.38, altura))
            for j in range(10):
                a = tau * j / 10
                p = Vector((x + 0.265 * cos(a), y + 0.254 * sin(a), altura * 0.61 + r.uniform(0.02, 0.13)))
                g.bola(cor, p, (0.169, 0.161, 0.172), 1)
        for i in range(80):
            x = (i - 40) * 0.155
            y = r.uniform(1.27, 1.69)
            for j in range(7):
                a = tau * j / 7 + r.uniform(-0.25, 0.25)
                h = r.uniform(0.105, 0.225)
                alpha = r.uniform(0.3, 1.25)
                rot = Matrix.Rotation(a, 3, "Z") @ Matrix.Rotation(alpha, 3, "Y")
                p = Vector((x, y, -0.025)) + rot @ Vector((0, 0, h * 0.95))
                g.bola(r.choice(("5EAA58", "8DB944", "86C267", "39885A")), p, (0.029, 0.058, h), 1, rot)
            if r.random() < 0.78:
                petala = r.choice(("FFF2CC", "FFBE38", "FF8062", "F590AD", "FFD446"))
                for j in range(r.randint(2, 5)):
                    ponto = Vector(
                        (x + r.uniform(-0.123, 0.123), y + r.uniform(-0.12, 0.12), r.uniform(0.27, 0.48))
                    )
                    g.tubo("579547", [(x, y, 0), ponto], 0.0055, 5)
                    inclinacao = Matrix.Rotation(r.uniform(0.39, 1.35), 3, "X")
                    for k in range(6):
                        rot = inclinacao @ Matrix.Rotation(tau * k / 6, 3, "Z")
                        p = ponto + rot @ Vector((0.037, 0, 0))
                        g.bola(petala, p, (0.039, 0.025, 0.013), 1, rot)
                    g.bola("FBA632", ponto, (0.026, 0.026, 0.022), 1)
        for i in range(86):
            x, y = r.uniform(-21, 21), r.uniform(7, 11)
            g.bola(
                r.choice(("749C5F", "609661", "77AD6B", "7EB265")),
                (x, y, 0.15),
                (1.34, 1.28, r.uniform(0.4, 0.99)),
            )
        # A folhagem ao longe ganha tons mais frios.
        for i in range(58):
            x, y = i * 0.78 - 22, r.uniform(13, 18)
            g.bola(
                r.choice(("82AA8C", "96BE7A", "A3C48B", "74AA87")),
                (x, y, 0.41),
                (1.38, 1.26, r.uniform(0.77, 1.73)),
            )
        g.finalizar()

    def postes(self):
        g, ferro = _Grupo("Luminárias", self), self.ferro
        for x, y in ((2.39, 3.63), (-5.6, 3.63), (8.9, 6.34)):
            g.tubo(
                ferro,
                [(x, y, z) for z in (0, 0.08, 0.12, 0.47, 0.54, 1.94, 2.03)],
                (0.155, 0.155, 0.109, 0.105, 0.061, 0.045, 0.103),
                16,
            )
            g.tubo("D9AC66", [(x, y, 0.43), (x, y, 0.475)], 0.108, 16)
            g.tubo("D9AC66", [(x, y, 2.005), (x, y, 2.05)], 0.11, 16)
            g.bola("FFEDBF", (x, y, 2.245), (0.225, 0.225, 0.233), 3)
            g.tubo(
                ferro, [(x, y, z) for z in (2.363, 2.393, 2.473, 2.535)], (0.227, 0.227, 0.065, 0.026), 24
            )
            g.bola("D9AC66", (x, y, 2.54), (0.043, 0.043, 0.053))
        g.finalizar()

    def cidade(self):
        g, r = _Grupo("Bairro • varandas e janelas", self), self.r
        for i in range(-9, 10):
            # A abertura ao centro evita uma fileira contínua de fachadas.
            if i == 0:
                continue
            x, y = i * 6.1 + (1 if i < 0 else -1), r.uniform(31, 40)
            pisos = r.choice((2, 3)) if abs(i) == 1 else r.randint(3, 6)
            largura = r.uniform(4.59, 6.05)
            altura = 2.61 * pisos
            reboco = r.choice(("F8CE98", "F7D9C8", "F9E7C7", "BDD7D0", "EFB29D", "BCD6E2"))
            g.caixa(reboco, (x, y + 3, altura / 2), (largura, 6, altura))
            g.caixa("FFF2D6", (x, y + 3, altura), (largura + 0.25, 6.22, 0.23))
            g.caixa(reboco, (x - 0.49, y + 3, altura + 0.47), (2.57, 3, 0.85))
            for j in range(pisos):
                z = j * 2.61 + 1.39
                for lado in (-1, 1):
                    px = x + lado * largura * 0.215
                    g.caixa("FFEDDA", (px, y - 0.066, z), (1.71, 0.152, 1.82))
                    for meio in (-1, 1):
                        vidro = r.choice(("80A9B7", "93B6BC", "9BBCC3", "7F9EA4"))
                        g.caixa(vidro, (px + meio * 0.407, y - 0.15, z), (0.751, 0.045, 1.651))
                    if lado == 1:
                        g.caixa("FFF1DC", (px, y - 0.431, z - 0.596), (2.21, 0.905, 0.535))
                        g.caixa("E7CDB0", (px, y - 0.45, z - 0.89), (2.27, 0.948, 0.097))
                    else:
                        g.caixa("FFF1DC", (px, y - 0.132, z - 0.925), (1.94, 0.393, 0.111))
        g.finalizar()


def construir():
    """Adiciona apenas a geometria do ambiente à cena ativa."""
    praca = _Praca()
    praca.banco()
    praca.piso()
    praca.vegetacao()
    praca.postes()
    amarelo = ("FCD650", "FFC144", "F5BB3E")
    rosa = ("E58DAC", "F8A1BF", "E273A4")
    praca.arvore(-2.78, 3.16, 3.84, 1, amarelo)
    praca.arvore(3.28, 3.52, 4.28, -1)
    praca.arvore(-6.97, 3.15, 6.30, -1)
    praca.arvore(7.32, 3.21, 6.03, 1, rosa)
    for i, x in enumerate((-18, -13, -9, -5, 4.01, 6.73, 11, 16)):
        praca.arvore(
            x,
            8.1 + praca.r.uniform(-1, 1),
            praca.r.uniform(3.7, 5.27),
            (-1) ** i,
            rosa if i in (3, 4) else (),
        )
    praca.cidade()
