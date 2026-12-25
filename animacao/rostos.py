"""Personagens originais. Pálpebras, sorrisos e pescoço têm controles independentes."""

import bpy
from forma import bola, chave, cos, curva, geo, grupo, perfil, pi, sin, tinta


def cabelo(h, tipo, base, mecha, detalhe):
    # A linha da testa é mais alta na frente. As mechas acompanham a calota.
    v, f = [], []
    for j in range(12):
        for i in range(48):
            a = i * pi / 24
            b = 0.025 + (0.93 + 1.34 * (1 - cos(a)) * 0.5 + 0.045 * cos(5 * a)) * j / 11
            v.append((0.184 * sin(a) * sin(b), 0.007 - 0.175 * cos(a) * sin(b), 0.016 + 0.214 * cos(b)))
            if j:
                k = j * 48 + i
                l = j * 48 + (i + 1) % 48
                f.append((k - 48, k, l, l - 48))
    f.append(tuple(range(48)))
    geo("Cabelo", v, f, base, h, sub=1)
    if tipo == "visitante":
        bola((0, 0.126, -0.007), (0.205, 0.129, 0.276), base, h)
        for i in range(-5, 6):
            x = i * 0.033
            bola(
                (x, 0.14, -0.106),
                (0.055, 0.09, 0.192 - 0.0019 * i * i),
                mecha if i % 3 == 0 else base,
                h,
                (0, -0.022 * i, 0),
            )
        for s in [-1, 1]:
            bola((s * 0.164, 0.01, -0.044), (0.043, 0.091, 0.215), base, h, (-0.04, -0.095 * s, 0))
            for i in range(5):
                curva(
                    [
                        (s * 0.06, -0.08, 0.206 - i * 0.003),
                        (s * (0.148 + i * 0.006), -0.08, 0.119),
                        (s * (0.168 + i * 0.006), -0.069, 0.009),
                        (s * (0.187 + i * 0.006), -0.042, -0.174),
                    ],
                    0.007,
                    mecha,
                    h,
                    [0.3, 0.7, 1, 0.08],
                )
    elif tipo == "publicadora":
        bola((0, 0.13, 0.08), (0.191, 0.112, 0.17), base, h)
        bola((0, 0.184, 0.182), (0.138, 0.119, 0.124), base, h)
        for i in range(13):
            a = i * 2 * pi / 13
            bola(
                (0.088 * sin(a), 0.183 + 0.086 * cos(a), 0.187 + 0.019 * sin(a * 3)),
                (0.066, 0.062, 0.09),
                mecha if i % 4 == 0 else base,
                h,
                (0.17 * cos(a), 0.3 * sin(a), a),
            )
        for i in range(9):
            curva(
                [(-0.128 + i * 0.03, 0.098, 0.123), (-0.135 + i * 0.033, 0.12, 0.191), (0, 0.092, 0.219)],
                0.006,
                detalhe,
                h,
                [0.1, 0.6, 0.05],
            )
    # Franja assimétrica esculpida em arcos que se sobrepõem, com riscos de luz.
    for i in range(11):
        t = i / 10
        a = [
            (-0.116 + 0.217 * t, -0.109 - 0.043 * sin(t * pi), 0.129 + 0.02 * sin(t * pi)),
            (-0.138 + 0.205 * t, -0.101 - 0.039 * sin(t * pi), 0.163 + 0.056 * sin(t * pi)),
            (-0.132 + 0.217 * t, -0.03, 0.158 + 0.077 * sin(t * pi)),
            (-0.088 + 0.177 * t, 0.105, 0.136 + 0.041 * sin(t * pi)),
        ]
        if tipo == "visitante":
            a = [(-x, y, z - 0.012) for x, y, z in a]
        curva(a, 0.027, mecha if i % 3 == 0 else base, h, [0.31, 1.1, 1, 0.05])
        curva([(x, y - 0.023, z + 0.008) for x, y, z in a], 0.0034, detalhe, h, [0.05, 0.86, 0.85, 0.1])
    for s in [-1, 1]:
        for i in range(6):
            curva(
                [
                    (s * (0.161 - i * 0.005), -0.062, 0.002 + 0.019 * i),
                    (s * (0.168 - i * 0.002), -0.056, 0.085 + 0.017 * i),
                    (s * (0.163 - i * 0.006), 0.059, 0.087 + 0.015 * i),
                    (s * 0.104, 0.138, 0.014 + 0.013 * i),
                ],
                0.021,
                base if i % 2 else mecha,
                h,
                [0.1, 1, 0.9, 0.09],
            )


def rosto(pai, pos, tipo):
    homem = tipo in ("rei", "anjo", "mensageiro")
    cabelos = {
        "publicadora": ("37212a", "52302a", "73432e"),
        "visitante": ("542a27", "73392b", "955334"),
        "rei": ("ddd9c9", "f2ede0", "fff8e9"),
        "anjo": ("e9e6d7", "fff4df", "fffcf3"),
        "mensageiro": ("c9c5ba", "e1e1d7", "fffbea"),
    }
    peles = {
        "rei": "c78457",
        "anjo": "ecb782",
        "mensageiro": "b47a55",
        "publicadora": "ad653f",
        "visitante": "f1ae80",
    }
    pele = tinta(peles[tipo], rug=0.54)
    cabelo1, mecha, detalhe = [tinta(k, rug=0.57) for k in cabelos[tipo]]
    h = grupo("Olhar • " + tipo, pos, pai)
    perfil(
        [
            (-0.19, 0.037, 0.05, -0.042),
            (-0.177, 0.089, 0.106, -0.033),
            (-0.13, 0.138, 0.138, -0.016),
            (-0.075, 0.163, 0.153, -0.009),
            (-0.025, 0.173, 0.162, -0.003),
            (0.048, 0.173, 0.16, 0.002),
            (0.12, 0.156, 0.146, 0.007),
            (0.187, 0.105, 0.097, 0.01),
            (0.211, 0.035, 0.031, 0.012),
        ],
        pele,
        h,
        48,
        sub=2,
        nome="Rosto",
    )
    branco = tinta("fff9ef", rug=0.29)
    iris = tinta("54331f" if tipo != "visitante" else "225462", rug=0.26)
    linha = tinta("452621" if not homem else "75462c")
    olho = tinta("1e1520", rug=0.24)
    reflexo = tinta("fffaff", luz=1.1)
    olhos, sobrancelhas = [], []
    for s in [-1, 1]:
        bola((s * 0.168, 0.003, -0.032), (0.031, 0.025, 0.05), pele, h)
        bola((s * 0.179, -0.018, -0.03), (0.015, 0.006, 0.029), tinta("ad624b"), h)
        if not homem:
            bola((s * 0.179, -0.023, -0.071), (0.012, 0.012, 0.013), tinta("ffdb8e", 0.68, 0.24), h)
        p = grupo("Pálpebra", (s * 0.069, -0.144, -0.015), h)
        p.rotation_euler.z = s * 0.36
        olhos.append(p)
        wx, wz = (0.043, 0.031) if homem else (0.049, 0.043)
        bola((0, 0, 0), (wx, 0.016, wz), branco, p, n=32)
        q = 0.022 if homem else 0.028
        for mat, y, r, d in [
            (olho, -0.011, q, 0.008),
            (iris, -0.014, q * 0.91, 0.007),
            (olho, -0.018, q * 0.64, 0.006),
        ]:
            bola((-s * 0.003, y, 0), (r, d, r * 1.05), mat, p, n=28)
        bola((-0.008 - s * 0.003, -0.025, 0.009), (0.006, 0.003, 0.006), reflexo, p, n=16)
        bola((0.006 - s * 0.003, -0.024, -0.005), (0.0023, 0.002, 0.0023), reflexo, p, n=12)
        curva(
            [
                (-s * wx, -0.002, 0),
                (-s * 0.015, -0.009, wz * 0.88),
                (s * 0.012, -0.009, wz * 0.93),
                (s * wx, -0.003, 0.005),
                (s * (wx + 0.009), 0, 0.01),
            ],
            0.0042 if homem else 0.0053,
            linha,
            p,
            [0.15, 0.82, 1, 0.79, 0.04],
        )
        b = grupo("Expressão", (s * 0.072, -0.144 if homem else -0.135, 0.042 if homem else 0.046), h)
        b.rotation_euler.z = s * 0.4
        sobrancelhas.append(b)
        curva(
            [
                (-s * 0.046, -0.007, 0),
                (-s * 0.012, -0.01, 0.01),
                (s * 0.018, -0.01, 0.013),
                (s * 0.052, 0.009, 0.002),
            ],
            0.010 if homem else 0.0075,
            tinta("836856") if homem else cabelo1,
            b,
            [0.5, 1, 0.87, 0.1],
        )
    # Ponte do nariz e dois volumes discretos nas asas.
    bola((0, -0.154, -0.034), (0.021, 0.022, 0.05), pele, h, (-0.18, 0, 0))
    bola((0, -0.175, -0.057), (0.028, 0.024, 0.019), pele, h)
    for s in [-1, 1]:
        bola((s * 0.019, -0.169, -0.061), (0.015, 0.014, 0.011), pele, h)
        bola((s * 0.016, -0.18, -0.069), (0.006, 0.004, 0.003), tinta("9b5940"), h)
    cabelo(h, tipo, cabelo1, mecha, detalhe)
    if homem:
        # Barba curta com contorno contínuo e linhas que seguem o maxilar.
        for s in [-1, 1]:
            curva(
                [
                    (s * 0.162, -0.059, 0.039),
                    (s * 0.146, -0.079, -0.075),
                    (s * 0.095, -0.127, -0.15),
                    (s * 0.054, -0.144, -0.175),
                    (0, -0.139, -0.178),
                ],
                0.041,
                cabelo1,
                h,
                [0.23, 0.61, 0.94, 1, 1],
            )
            curva(
                [
                    (0, -0.176, -0.081),
                    (s * 0.038, -0.169, -0.081),
                    (s * 0.074, -0.15, -0.099),
                    (s * 0.085, -0.142, -0.157),
                ],
                0.012,
                mecha,
                h,
                [0.66, 1, 0.83, 0.32],
            )
            for i in range(8):
                t = i / 8
                x = 0.015 + 0.134 * t
                curva(
                    [
                        (s * x, -0.169 + 0.089 * t * t, -0.137 + 0.076 * t**3),
                        (s * x * 0.89, -0.17 + 0.07 * t * t, -0.168 + 0.061 * t * t),
                        (s * x * 0.69, -0.153 + 0.04 * t * t, -0.219 + 0.045 * t * t),
                    ],
                    0.016,
                    mecha if i % 3 else cabelo1,
                    h,
                    [0.52, 1, 0.085],
                )
    # As pontas do sorriso acompanham a curvatura das bochechas.
    largura = 0.062 if homem else 0.056
    if homem:
        boca = curva(
            [
                (-largura, -0.153, -0.098),
                (-0.033, -0.163, -0.11),
                (0, -0.166, -0.112),
                (0.033, -0.163, -0.11),
                (largura, -0.153, -0.098),
            ],
            0.0048,
            tinta("783828"),
            h,
            [0.32, 0.81, 1, 0.81, 0.32],
        )
    else:
        # Os pontos de controle também teriam de ser animados em uma curva
        # Bézier de cinco pontos. Uma linha mais densa conserva o arco do sorriso.
        boca = curva(
            [(largura * i / 8, -0.16, -0.11) for i in range(-8, 9)],
            0.004,
            tinta("85332e"),
            h,
            [0.95 - 0.76 * (i / 8) ** 4 for i in range(-8, 9)],
        )
        for ponto in boca.data.splines[0].bezier_points:
            ponto.handle_left_type = ponto.handle_right_type = "VECTOR"
    return h, olhos, sobrancelhas, boca, pele


def expressao(dados, piscar, expressoes, fala=()):
    _, olhos, sobrancelhas, boca, _ = dados
    for t in piscar:
        for o in olhos:
            for dt, h in [(-0.09, 1), (0, 0.045), (0.11, 1)]:
                chave(o, t + dt, escala=(1, 1, h))
    for t, alegria in expressoes:
        for s, b in zip([-1, 1], sobrancelhas):
            chave(b, t, rot=(0, s * (0.31 - 0.205 * alegria), s * 0.4))
        for i, p in enumerate(boca.data.splines[0].bezier_points):
            if len(boca.data.splines[0].bezier_points) == 5:
                p.co.z = -0.115 + (0.028 * alegria - 0.004) * ((i - 2) / 2) ** 2
            else:
                u = (i - 8) / 8
                p.co.z = -0.111 + (0.023 * alegria - 0.001) * u * u
                p.co.y = -0.160 + 0.010 * u * u - 0.14 * (p.co.z + 0.111)
            p.keyframe_insert(data_path="co", frame=1 + round(t * bpy.context.scene.render.fps))
    # A abertura acompanha o mesmo arco do sorriso. A ponta dos lábios
    # permanece fixa enquanto o centro se move na pronúncia das sílabas.
    for i, ponto in enumerate(boca.data.splines[0].bezier_points):
        raio = ponto.radius
        for t, v in fala:
            ponto.radius = raio + 2.6 * v * (1 - ((i - 8) / 8) ** 2) ** 2
            ponto.keyframe_insert(data_path="radius", frame=1 + round(t * bpy.context.scene.render.fps))
