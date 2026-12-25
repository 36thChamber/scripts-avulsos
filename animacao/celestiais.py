"""Figuras estilizadas, com túnicas plissadas e movimentos suaves de cabeça, mãos e asas."""

from math import radians

from forma import bola, chave, cos, curva, elo, geo, grupo, perfil, pi, sin, tinta
from rostos import expressao, rosto


def palma(pai, p, pele, s, gesto=False):
    """Palma em posição neutra, com polegar voltado para a frente."""
    mao = grupo("Mão", p, pai)
    bola((0, 0, -0.04), (0.034, 0.049, 0.066), pele, mao)
    for i in range(4):
        y = -0.033 + 0.022 * i
        l = [0.071, 0.081, 0.073, 0.061][i]
        curva(
            [(0, y, -0.068), (-0.004 * s, y * 1.09, -0.099), (-0.016 * s, y * 1.18, -0.079 - l)],
            0.012,
            pele,
            mao,
            [1.15, 1, 0.77],
        )
        bola((-0.016 * s, y * 1.18, -0.079 - l), (0.0095,) * 3, pele, mao, n=12)
    elo((s * 0.012, -0.026, -0.019), (s * 0.015, -0.076, -0.069), 0.019, 0.018, pele, mao, 0.007)
    if gesto:
        mao.rotation_euler = (radians(-105), -0.22 * s, 0.27 * s)
    return mao


def asas(pai, branco, seda, fase):
    # As penas primárias se abrem em leque. Cada uma tem nervura e ponta afilada.
    for s in [-1, 1]:
        raiz = grupo("Asa", (s * 0.11, 0.139, 1.46), pai)
        perfil_asa = [
            (0, 0, 0),
            (0.22, 0.054, 0.376),
            (0.49, 0.118, 0.645),
            (0.77, 0.223, 0.735),
            (1.01, 0.28, 0.592),
            (1.19, 0.306, 0.393),
        ]
        curva(
            [(s * x, y, z) for x, y, z in perfil_asa], 0.122, branco, raiz, [0.74, 1, 1, 0.81, 0.52, 0.09]
        )
        for camada in range(3):
            n = 19 - camada * 3
            for j in range(n):
                t = j / (n - 1)
                u = pi * t * 0.85
                x = 0.09 + 0.97 * t
                y = 0.22 * t - 0.047 * camada
                z = 0.058 + 0.62 * sin(u) - 0.018 * camada
                tam = (0.56 + 0.56 * t) * (1 - 0.29 * camada)
                d = 0.08 + 0.62 * t * t
                v = [
                    (s * x, y, z),
                    (s * (x + d * 0.35 * tam), y + 0.024, z - 0.34 * tam),
                    (s * (x + d * 0.77 * tam), y + 0.063, z - 0.72 * tam),
                    (s * (x + d * tam), y + 0.135, z - tam),
                ]
                curva(
                    v,
                    0.076 - camada * 0.006,
                    branco if (j + camada) % 4 else seda,
                    raiz,
                    [0.68, 1, 0.63, 0.02],
                )
                if not camada:
                    curva([(a, b - 0.05, c) for a, b, c in v], 0.005, seda, raiz, [0.2, 1, 0.55, 0.02])
        for j in range(18):
            t = j / 17
            bola(
                (s * (0.076 + 1 * t), 0.22 * t - 0.084, 0.082 + 0.6 * sin(t * pi * 0.85)),
                (0.095, 0.067, 0.14),
                branco,
                raiz,
                (0, 0.57 * s * cos(pi * t), 0),
                n=16,
            )
        for j in range(23):
            t = 1.52 * j
            chave(
                raiz,
                t,
                rot=(
                    0.055 * cos(1.03 * t + fase),
                    s * 0.074 * sin(1.08 * t + fase),
                    s * (0.31 + 0.14 * cos(t * 1.08 + fase)),
                ),
            )


def coroa(h, ouro, ouroclaro):
    # Diadema baixo com facetas e safiras. Uma faixa na testa distingue o Rei.
    n = 128
    v, f = [], []
    for j in range(4):
        for i in range(n):
            a = 2 * pi * i / n
            r = 0.187 if j in (1, 2) else 0.169
            z = 0.106 if j < 2 else 0.172 + 0.024 * (0.5 + 0.5 * cos(8 * a)) ** 2
            v.append((r * sin(a), -0.97 * r * cos(a), z))
    for j in range(4):
        for i in range(n):
            k = (i + 1) % n
            a = (j + 1) % 4
            f.append((j * n + i, j * n + k, a * n + k, a * n + i))
    o = geo("Diadema real", v, f, ouro, h)
    mod = o.modifiers.new("Luz nas bordas", "BEVEL")
    mod.width = 0.002
    mod.segments = 3
    for z in [0.108, 0.169]:
        curva(
            [(0.188 * sin(i * pi / 12), -0.183 * cos(i * pi / 12), z) for i in range(24)],
            0.004,
            ouroclaro,
            h,
            ciclo=True,
        )
    for j in range(16):
        a = j * pi / 8
        c = grupo("Filigrana", (0, 0, 0), h)
        c.rotation_euler.z = a
        if j % 2 == 0:
            bola((0, -0.18, 0.145), (0.023, 0.012, 0.031), ouroclaro, c)
            bola((0, -0.188, 0.145), (0.016, 0.009, 0.023), tinta("168ba7", 0.46, 0.2), c)
        else:
            bola((0, -0.181, 0.139), (0.01, 0.006, 0.01), ouroclaro, c)


def figura(tipo="rei", fase=0, gesticular=False):
    raiz = grupo("Rei" if tipo == "rei" else "Anjo")
    rei = tipo == "rei"
    branco = tinta("fffbef", rug=0.56, luz=0.11 if rei else 0.37)
    seda = tinta("f6e6ca", rug=0.42, luz=0.12)
    ouro = tinta("eca137", 0.76, 0.235)
    claro = tinta("ffda79", 0.61, 0.27, luz=0.075)
    manto = tinta("f1ae4f", 0.28, 0.39)
    rig = grupo("Respiração", (0, 0, 1.12), raiz)
    perfil(
        [
            (0.036, 0.346, 0.236, 0.05),
            (0.05, 0.345, 0.235, 0.05),
            (0.24, 0.322, 0.21, 0.03),
            (0.7, 0.257, 0.164, 0.02),
            (1.05, 0.227, 0.15, 0),
            (1.22, 0.185, 0.122, 0),
        ],
        branco,
        raiz,
        96,
        0.048,
        nome="Túnica",
    )
    perfil(
        [
            (0.056, 0.346, 0.236, 0.05),
            (0.061, 0.346, 0.236, 0.05),
            (0.082, 0.344, 0.234, 0.05),
            (0.084, 0.344, 0.234, 0.05),
        ],
        claro if rei else seda,
        raiz,
        96,
        0.048,
    )
    perfil(
        [
            (-0.08, 0.215, 0.144, 0),
            (0.062, 0.215, 0.143, 0),
            (0.28, 0.265, 0.168, 0),
            (0.39, 0.31, 0.152, 0),
            (0.463, 0.237, 0.13, 0),
            (0.501, 0.12, 0.107, 0.001),
        ],
        branco,
        rig,
        96,
        0.018,
    )
    perfil(
        [
            (-0.064, 0.224, 0.155, 0),
            (-0.049, 0.225, 0.156, 0),
            (0.049, 0.225, 0.154, 0),
            (0.054, 0.222, 0.153, 0),
        ],
        ouro if rei else seda,
        rig,
    )
    for z in [-0.047, 0.037]:
        curva(
            [(0.224 * sin(i * pi / 12), -0.155 * cos(i * pi / 12), z) for i in range(24)],
            0.006,
            claro,
            rig,
            ciclo=True,
        )
    dados = rosto(rig, (0, -0.009, 0.675), tipo)
    h, _, _, _, _, pele = dados
    bola((0, 0, 0.487), (0.092, 0.089, 0.148), pele, rig)
    if rei:
        coroa(h, ouro, claro)
        # Manto dourado com dobras radiais e fecho sobre o peito.
        perfil(
            [
                (-1.062, 0.42, 0.166, 0.227),
                (-1.049, 0.416, 0.168, 0.227),
                (-0.7, 0.377, 0.14, 0.215),
                (0.02, 0.308, 0.103, 0.153),
                (0.39, 0.285, 0.111, 0.104),
                (0.47, 0.208, 0.093, 0.053),
            ],
            manto,
            rig,
            84,
            0.072,
        )
        for s in [-1, 1]:
            for j in range(5):
                i = j / 4
                curva(
                    [
                        (0, -0.184, 0.278 + i * 0.042),
                        (s * 0.16, -0.158, 0.277 + 0.148 * i),
                        (s * 0.283, -0.063, 0.318 + 0.113 * i),
                        (s * 0.267, 0.07, 0.35 + 0.054 * i),
                        (s * 0.153, 0.125, 0.356),
                    ],
                    0.033,
                    manto if j != 4 else claro,
                    rig,
                    [0.71, 0.95, 1, 0.84, 0.37],
                )
            curva(
                [
                    (0, -0.2, 0.29),
                    (s * 0.14, -0.177, 0.26),
                    (s * 0.29, -0.071, 0.3),
                    (s * 0.303, 0.09, 0.295),
                    (s * 0.31, 0.119, 0.02),
                    (s * 0.41, 0.069, -1.028),
                ],
                0.009,
                claro,
                rig,
            )
        bola((0, -0.203, 0.294), (0.063, 0.023, 0.063), ouro, rig)
        bola((0, -0.221, 0.294), (0.049, 0.02, 0.049), claro, rig)
        bola((0, -0.237, 0.294), (0.029, 0.012, 0.029), tinta("167297", 0.55, 0.17), rig)
    else:
        asas(raiz, branco, seda, fase)
    for s in [-1, 1]:
        braco = grupo("Ombro", (0.259 * s, 0, 0.35), rig)
        perfil(
            [
                (-0.34, 0.095, 0.092, 0),
                (-0.301, 0.1, 0.094, 0),
                (-0.09, 0.11, 0.111, 0),
                (0.02, 0.103, 0.104, 0),
                (0.078, 0.072, 0.08, 0),
                (0.09, 0.039, 0.03, 0),
            ],
            branco,
            braco,
            56,
            0.023,
        )
        ante = grupo("Gesto", (0, 0, -0.297), braco)
        perfil(
            [
                (-0.325, 0.116, 0.119, 0),
                (-0.305, 0.119, 0.119, 0),
                (-0.22, 0.101, 0.108, 0),
                (0, 0.096, 0.094, 0),
                (0.071, 0.068, 0.071, 0),
                (0.086, 0.035, 0.03, 0),
            ],
            branco,
            ante,
            56,
            0.034,
        )
        perfil(
            [
                (-0.308, 0.12, 0.12, 0),
                (-0.3, 0.121, 0.121, 0),
                (-0.276, 0.116, 0.116, 0),
                (-0.271, 0.114, 0.114, 0),
            ],
            claro if rei else seda,
            ante,
            56,
            0.034,
        )
        palma(ante, (0, 0, -0.302), pele, s)
        for i in range(24):
            t = 1.49 * i
            incl = 0.5 + 0.5 * sin(t * 0.98 + fase)
            estende = gesticular and s == (1 if tipo == "anjo" else -1)
            a = 0.19 + 0.08 * incl + (0.24 if estende else 0)
            chave(braco, t, rot=(-a, -s * (0.17 + 0.065 * incl + (0.24 if estende else 0)), 0.038 * s))
            chave(ante, t, rot=(-0.27 - 0.16 * incl - (0.77 if estende else 0), s * 0.051, 0))
    for j in range(23):
        t = 1.52 * j
        chave(
            rig, t, pos=(0, 0, 1.12 + 0.008 * sin(t * 1.43 + fase)), rot=(0.013 * cos(t * 1.2 + fase), 0, 0)
        )
        if not rei:
            chave(
                h,
                t,
                rot=(
                    0.24 + 0.079 * sin(t * 1.41 + fase),
                    0.032 * cos(t + fase),
                    0.14 * sin(0.82 * t + fase),
                ),
            )
    expressao(
        dados,
        [2.51 + fase, 6.51 + fase, 9.33 + fase, 12.4 + fase, 15.31 + fase, 19.2 + fase, 23 + fase],
        [(0, 0.55), (8, 0.67), (12, 1), (22, 0.67)],
    )
    return raiz, h
