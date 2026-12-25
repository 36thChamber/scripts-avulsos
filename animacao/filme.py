"""Direção de fotografia, montagem dos planos 3D e renderização em lotes retomáveis."""

import argparse
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from forma import chave, cor, inserir

p = argparse.ArgumentParser()
p.add_argument("cena", choices=["trono", "mundo", "praca"])
p.add_argument("destino", type=Path)
p.add_argument("--largura", type=int, default=1280)
p.add_argument("--fps", type=int, default=24)
p.add_argument("--amostras", type=int, default=8)
p.add_argument("--teste", type=float, nargs="+", help="Segundos no filme completo")
p.add_argument("--salvar", action="store_true")
p.add_argument("--so-projeto", action="store_true", help="Salva apenas a cena editável, sem renderizar")
p.add_argument("--cpu", action="store_true")
p.add_argument("--refazer", action="store_true")
p.add_argument(
    "--intervalo", type=int, nargs=2, action="append", help="Quadros inicial e final, inclusivos"
)
args = p.parse_args(sys.argv[sys.argv.index("--") + 1 :])
if args.fps < 2 or args.fps % 2 or args.amostras < 1 or args.largura < 16 or args.largura % 16:
    p.error("Use fps par e positivo, ao menos uma amostra e largura múltipla de 16.")
pasta = args.destino.resolve()
pasta.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.name = args.cena
sc.render.engine = "CYCLES"
sc.render.fps = args.fps
sc.render.resolution_x = args.largura
sc.render.resolution_y = round(args.largura * 9 / 16)
sc.render.resolution_percentage = 100
sc.render.use_persistent_data = True
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_mode = "RGB"
sc.render.image_settings.compression = 15
sc.render.use_overwrite = args.refazer
sc.render.use_file_extension = True
sc.cycles.max_bounces = 3
sc.cycles.diffuse_bounces = 1
sc.cycles.glossy_bounces = 2
sc.cycles.transparent_max_bounces = 10
sc.cycles.samples = args.amostras
sc.cycles.use_adaptive_sampling = False
sc.cycles.use_denoising = True
sc.cycles.use_animated_seed = False
sc.cycles.sample_clamp_indirect = 3
if not args.cpu:
    pref = bpy.context.preferences.addons["cycles"].preferences
    for tipo in ("OPTIX", "CUDA", "METAL", "HIP"):
        try:
            pref.compute_device_type = tipo
        except TypeError:
            continue
        pref.refresh_devices()
        if not any(d.type == tipo for d in pref.devices):
            continue
        for d in pref.devices:
            d.use = d.type == tipo
        sc.cycles.device = "GPU"
        if tipo == "OPTIX":
            sc.cycles.denoiser = "OPTIX"
        break
sc.view_settings.view_transform = "AgX"
sc.view_settings.look = "AgX - Medium High Contrast"
sc.world = bpy.data.worlds.new("Luz do céu")
sc.world.use_nodes = True
bg = sc.world.node_tree.nodes.get("Background")
bg.inputs[0].default_value = cor("c4dfff" if args.cena != "mundo" else "adcaef")
bg.inputs[1].default_value = 0.73 if args.cena != "mundo" else 0.43
# O brilho é aplicado em luz linear, antes da transformação de cor.
sc.use_nodes = True
n = sc.node_tree.nodes
n.clear()
render = n.new("CompositorNodeRLayers")
bloom = n.new("CompositorNodeGlare")
bloom.glare_type = "FOG_GLOW"
bloom.quality = "LOW"
bloom.inputs["Threshold"].default_value = 1.65 if args.cena != "praca" else 2.3
bloom.inputs["Strength"].default_value = 0.43 if args.cena != "praca" else 0.2
bloom.inputs["Size"].default_value = 0.72
saida = n.new("CompositorNodeComposite")
sc.node_tree.links.new(render.outputs[0], bloom.inputs[0])
sc.node_tree.links.new(bloom.outputs[0], saida.inputs[0])


def camera(inicio, fim, origem, destino, alvo_a, alvo_b, lente, abertura=0):
    """As câmeras independentes mantêm o eixo de olhar entre dois cortes."""
    dados = bpy.data.cameras.new("Objetiva")
    cam = inserir("Plano " + str(inicio), dados, origem)
    if sc.camera is None:
        sc.camera = cam
    mk = sc.timeline_markers.new(cam.name, frame=1 + round(inicio * args.fps))
    mk.camera = cam
    dados.lens = lente
    dados.dof.use_dof = bool(abertura)
    dados.dof.aperture_fstop = abertura or 5.6
    for t, orig, alvo in [(inicio, origem, alvo_a), (fim, destino, alvo_b)]:
        d = Vector(alvo) - Vector(orig)
        chave(cam, t, pos=orig, rot=d.to_track_quat("-Z", "Y").to_euler())
        dados.dof.focus_distance = d.length
        dados.dof.keyframe_insert("focus_distance", frame=1 + round(t * args.fps))
    return cam


inicio, fim = {"trono": (0, 10), "mundo": (10, 14), "praca": (14, 32)}[args.cena]
sc.frame_start = round(inicio * args.fps) + 1
sc.frame_end = round(fim * args.fps)
if args.cena == "trono":
    from ceu import sala

    sala(camera)
elif args.cena == "mundo":
    from ceu import espaco

    espaco(camera)
else:
    from encontro import jardim

    jardim(camera)
sc.frame_set(sc.frame_start)
sc.render.filepath = str(pasta / "quadro-####")
if args.salvar or args.so_projeto:
    # A janela inicial fica enquadrada na câmera ativa e sem fios de controle.
    for area in bpy.context.screen.areas:
        if area.type == "VIEW_3D":
            tela = area.spaces.active
            tela.region_3d.view_perspective = "CAMERA"
            tela.shading.color_type = "MATERIAL"
            tela.overlay.show_overlays = False
    # Caminho relativo para que o projeto continue editável ao mudar de pasta.
    sc.render.filepath = "//quadros/quadro-####"
    bpy.ops.wm.save_as_mainfile(filepath=str(pasta / (args.cena + ".blend")), compress=True)
    sc.render.filepath = str(pasta / "quadro-####")
if args.so_projeto:
    sys.exit(0)

# Curvas de cabelo e asas são rígidas no seu referencial local. A conversão
# para malhas, só na cópia em memória, evita retesselar cada fio a cada quadro.
# As curvas de expressão, animadas ponto a ponto, ficam intactas.
bpy.ops.object.select_all(action="DESELECT")
ativos = [
    o
    for o in sc.objects
    if (o.type == "CURVE" and not o.data.animation_data) or (o.type == "MESH" and len(o.modifiers))
]
if ativos:
    for o in ativos:
        o.select_set(True)
    bpy.context.view_layer.objects.active = ativos[0]
    bpy.ops.object.convert(target="MESH")
    # Agrupa os elementos rígidos do mesmo osso para reutilizar os índices de
    # aceleração da GPU. Preservamos os pivôs, materiais e volumes animados.
    grupos = {}
    for o in ativos:
        if o.type == "MESH" and o.parent and not o.animation_data and not o.children:
            grupos.setdefault(o.parent, []).append(o)
    bpy.ops.object.select_all(action="DESELECT")
    for conjunto in grupos.values():
        if len(conjunto) > 1:
            with bpy.context.temp_override(active_object=conjunto[0], selected_editable_objects=conjunto):
                bpy.ops.object.join()
if args.teste:
    for t in args.teste:
        sc.frame_set(round(t * args.fps) + 1)
        sc.render.filepath = str(pasta / f"teste-{t:g}.png")
        bpy.ops.render.render(write_still=True)
else:
    primeiro, ultimo = sc.frame_start, sc.frame_end
    for a, b in args.intervalo or [(primeiro, ultimo)]:
        if not primeiro <= a <= b <= ultimo:
            p.error(f"Use um intervalo entre os quadros {primeiro} e {ultimo}.")
        sc.frame_start, sc.frame_end = a, b
        bpy.ops.render.render(animation=True)
