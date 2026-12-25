"""Formas e materiais parametrizados. Coordenadas em metros, eixo vertical Z, frente -Y."""

from functools import lru_cache
from math import cos, pi, sin

import bmesh
import bpy
from mathutils import Vector


def cor(c):
    """As cores da paleta são sRGB. Os nós do Blender recebem valores lineares."""
    vals = [int(c[i : i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple((x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4) for x in vals) + (1,)


@lru_cache(None)
def tinta(c, metal=0, rug=0.48, luz=0):
    m = bpy.data.materials.new(c)
    m.use_nodes = True
    m.diffuse_color = cor(c)
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = cor(c)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rug
    if luz:
        b.inputs["Emission Color"].default_value = cor(c)
        b.inputs["Emission Strength"].default_value = luz
    return m


def inserir(nome, data, p, pai=None):
    o = bpy.data.objects.new(nome, data)
    bpy.context.collection.objects.link(o)
    o.parent = pai
    o.location = p
    return o


def grupo(nome, p=(0, 0, 0), pai=None):
    return inserir(nome, None, p, pai)


def geo(nome, vertices, faces, mat, pai=None, pos=(0, 0, 0), suave=True, sub=0):
    m = bpy.data.meshes.new(nome)
    m.from_pydata(vertices, [], faces)
    m.materials.append(mat)
    m.update()
    if suave:
        m.polygons.foreach_set("use_smooth", [True] * len(m.polygons))
    o = inserir(nome, m, pos, pai)
    if sub:
        mod = o.modifiers.new("Suavizar", "SUBSURF")
        mod.levels = mod.render_levels = sub
    return o


@lru_cache(None)
def esfera(mat, n):
    mesh = bpy.data.meshes.new("Elipsoide")
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=n, v_segments=max(8, n // 2), radius=1.0)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    return mesh


def bola(p, s, mat, pai=None, ang=(0, 0, 0), n=24):
    o = inserir("Volume", esfera(mat, n), p, pai)
    o.scale = s
    o.rotation_euler = ang
    return o


def caixa(p, dimensoes, mat, pai=None, r=0, ang=(0, 0, 0)):
    x, y, z = [v / 2 for v in dimensoes]
    v = [(i * x, j * y, k * z) for k in [-1, 1] for j in [-1, 1] for i in [-1, 1]]
    f = [(0, 2, 3, 1), (4, 5, 7, 6), (1, 3, 7, 5), (0, 4, 6, 2), (0, 1, 5, 4), (2, 6, 7, 3)]
    o = geo("Bloco", v, f, mat, pai, p, False)
    o.rotation_euler = ang
    if r:
        bevel = o.modifiers.new("Borda suave", "BEVEL")
        bevel.width = r
        bevel.segments = 4
        bevel.harden_normals = True
        o.modifiers.new("Normais", "WEIGHTED_NORMAL")
    return o


def curva(ps, raio, mat, pai=None, rs=None, ciclo=False, res=4):
    m = bpy.data.curves.new("Traço", "CURVE")
    m.dimensions = "3D"
    m.resolution_u = res
    m.bevel_depth = raio
    m.bevel_resolution = 3
    m.use_fill_caps = True
    sp = m.splines.new("BEZIER")
    sp.bezier_points.add(len(ps) - 1)
    sp.use_cyclic_u = ciclo
    for i, (p, xyz) in enumerate(zip(sp.bezier_points, ps)):
        p.co = xyz
        p.handle_left_type = p.handle_right_type = "AUTO"
        p.radius = rs[i] if rs else 1
    m.materials.append(mat)
    return inserir("Contorno", m, (0, 0, 0), pai)


def perfil(linhas, mat, pai, n=40, pregas=0, sub=1, nome="Modelagem"):
    """Gera uma malha fechada de seções elípticas (z, raio x, raio y, centro y[, centro x])."""
    v, f = [], []
    for j, (z, rx, ry, y, *xx) in enumerate(linhas):
        for i in range(n):
            a = 2 * pi * i / n
            ond = 1 + pregas * (sin(14 * a + z * 0.9) + 0.33 * sin(23 * a + z * 1.7))
            v.append(((xx[0] if xx else 0) + rx * sin(a) * ond, y - ry * cos(a) * ond, z))
            if j:
                k = j * n + i
                l = j * n + (i + 1) % n
                f.append((k - n, l - n, l, k))
    f += [tuple(reversed(range(n))), tuple(range(len(v) - n, len(v)))]
    return geo(nome, v, f, mat, pai, sub=sub)


def elo(a, b, rx, ry, mat, pai=None, extra=0):
    d = Vector(b) - Vector(a)
    o = bola((Vector(a) + Vector(b)) * 0.5, (rx, ry, d.length * 0.5 + extra), mat, pai)
    o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    return o


def chave(o, t, rot=None, pos=None, escala=None):
    """O primeiro quadro começa em t=0. Cada cena pode ser renderizada separadamente."""
    f = round(t * bpy.context.scene.render.fps) + 1
    for prop, valor in [("rotation_euler", rot), ("location", pos), ("scale", escala)]:
        if valor is not None:
            setattr(o, prop, valor)
            o.keyframe_insert(data_path=prop, frame=f)


def luz(nome, p, alvo, energia, diametro, c="fff2df", tipo="AREA"):
    ar = bpy.data.lights.new(nome, tipo)
    ar.energy = energia
    ar.color = cor(c)[:3]
    if tipo == "AREA":
        ar.shape = "DISK"
        ar.size = diametro
    elif tipo == "SUN":
        ar.angle = diametro
    else:
        ar.shadow_soft_size = diametro
    o = inserir(nome, ar, p)
    o.rotation_euler = (Vector(alvo) - Vector(p)).to_track_quat("-Z", "Y").to_euler()
    return o
