"""O encontro é fictício. Apenas as pessoas conversam. Os anjos não são vistos por elas."""

from ambiente import construir
from celestiais import figura, palma
from ceu import brilho
from forma import (
    bola,
    caixa,
    chave,
    cos,
    curva,
    elo,
    grupo,
    luz,
    perfil,
    pi,
    sin,
    tinta,
)
from rostos import expressao, rosto


def biblia(pai):
    livro = grupo("Bíblia aberta", (0, -0.353, 0.758), pai)
    capa = tinta("37465a")
    papel = tinta("fff4d5")
    tipografia = tinta("846343")
    for s in [-1, 1]:
        pagina = grupo("Caderno", (0, 0, 0), livro)
        pagina.rotation_euler.y = -0.18 * s
        caixa((0.088 * s, 0, 0), (0.18, 0.236, 0.012), capa, pagina, 0.005)
        caixa((0.087 * s, 0, 0.021), (0.165, 0.221, 0.032), papel, pagina, 0.008)
        for i in range(3):
            caixa((0.088 * s, -0.111, 0.01 + 0.008 * i), (0.15, 0.001, 0.001), tinta("ceb693"), pagina)
        # Duas colunas de linhas, sem simular um texto bíblico legível.
        for col in range(2):
            for i in range(19):
                comprimento = 0.061 if (i + col) % 5 else 0.043
                caixa(
                    (s * (0.021 + col * 0.073 + comprimento / 2), 0.089 - 0.01 * i, 0.0375),
                    (comprimento, 0.0016, 0.0006),
                    tipografia,
                    pagina,
                )
    curva(
        [(0, 0.09, 0.036), (0, -0.084, 0.037), (0.011, -0.127, 0.028), (0.015, -0.132, -0.044)],
        0.004,
        tinta("b73c2f"),
        livro,
    )
    curva(
        [(0.01, 0.1, 0.026), (0.01, -0.104, 0.028), (0.023, -0.121, -0.021), (0.046, -0.133, -0.062)],
        0.003,
        tinta("eda840"),
        livro,
    )
    for t, x, z in [
        (14, -0.18, -0.07),
        (21, -0.18, -0.07),
        (24, -0.26, -0.07),
        (26.5, -0.25, -0.04),
        (28, -0.038, 0.21),
        (30, -0.04, 0.22),
        (32, -0.04, 0.23),
    ]:
        chave(livro, t, rot=(x, 0, z), pos=(0.25 * z, -0.373, 0.736 + 0.13 * (x + 0.18)))


def perna(raiz, cor, pele, s, saia):
    x = s * 0.105
    if not saia:
        elo((x, 0.072, 0.565), (x, -0.426, 0.568), 0.104, 0.107, cor, raiz, 0.046)
        bola((x, -0.4, 0.549), (0.09, 0.094, 0.095), cor, raiz)
    if saia:
        # Sob a saia só aparece a canela. O joelho fica coberto pelo tecido.
        perfil(
            [
                (0.065, 0.048, 0.052, -0.419, x),
                (0.11, 0.048, 0.052, -0.418, x),
                (0.25, 0.063, 0.064, -0.41, x),
                (0.33, 0.066, 0.062, -0.396, x),
                (0.379, 0.059, 0.053, -0.397, x),
            ],
            pele,
            raiz,
            n=28,
        )
    material = cor
    if not saia:
        perfil(
            [
                (0.068, 0.048, 0.052, -0.419, x),
                (0.104, 0.048, 0.052, -0.418, x),
                (0.244, 0.066, 0.067, -0.41, x),
                (0.331, 0.079, 0.077, -0.395, x),
                (0.45, 0.066, 0.067, -0.394, x),
                (0.568, 0.084, 0.078, -0.397, x),
                (0.606, 0.065, 0.058, -0.394, x),
            ],
            material,
            raiz,
            n=28,
        )
    sapato = tinta("824839" if saia else "fff3d4")
    bola((x, -0.467, 0.055), (0.068, 0.134, 0.055), sapato, raiz)
    bola((x, -0.464, 0.021), (0.07, 0.137, 0.023), tinta("442b2c" if saia else "e6c9a1"), raiz)
    if not saia:
        for i in range(3):
            curva(
                [
                    (x - 0.041, -0.487 - i * 0.019, 0.089),
                    (x, -0.495 - i * 0.019, 0.104 - i * 0.003),
                    (x + 0.041, -0.487 - i * 0.019, 0.089),
                ],
                0.004,
                tinta("b89169"),
                raiz,
            )


def mulher(publicadora):
    # O quadril fica preso ao assento. A rotação do tronco é independente.
    s = 1 if publicadora else -1
    raiz = grupo("Publicadora" if publicadora else "Jovem", (-s * 0.485, -0.014, 0))
    raiz.rotation_euler.z = s * 0.305
    blusa = tinta("117f86" if publicadora else "d76346", rug=0.63)
    detalhe = tinta("8ad2c6" if publicadora else "ed875d")
    tecido = tinta("1b3956" if publicadora else "33567b", rug=0.69)
    torso = grupo("Tronco", (0, 0, 0.59), raiz)
    dados = rosto(torso, (0, -0.038, 0.687), "publicadora" if publicadora else "visitante")
    h, _, _, _, _, pele = dados
    bola((0, 0.022, 0.577), (0.219, 0.18, 0.109), tecido, raiz)
    for lado in (-1, 1):
        perna(raiz, tecido, pele, lado, publicadora)
    if publicadora:
        # A saia recobre os joelhos, fazendo uma dobra na mudança de direção.
        perfil(
            [
                (0.307, 0.24, 0.116, -0.389),
                (0.328, 0.241, 0.115, -0.39),
                (0.442, 0.231, 0.128, -0.38),
                (0.494, 0.229, 0.235, -0.25),
                (0.5, 0.225, 0.31, -0.17),
                (0.57, 0.223, 0.324, -0.166),
                (0.633, 0.206, 0.305, -0.156),
                (0.675, 0.202, 0.246, -0.099),
                (0.686, 0.201, 0.129, 0.001),
            ],
            tecido,
            raiz,
            64,
            0.018,
            sub=2,
        )
        biblia(raiz)
    bola((0, 0, 0.493), (0.081, 0.082, 0.123), pele, torso)
    perfil(
        [
            (-0.034, 0.221, 0.149, 0),
            (-0.01, 0.222, 0.15, 0),
            (0.12, 0.165, 0.116, 0),
            (0.282, 0.2, 0.141, -0.016),
            (0.366, 0.223, 0.136, -0.012),
            (0.411, 0.238, 0.122, 0),
            (0.455, 0.187, 0.11, 0.005),
            (0.482, 0.101, 0.081, 0),
        ],
        blusa,
        torso,
        48,
        sub=2,
    )
    if publicadora:
        # Decote com blusa clara e gola do casaquinho.
        bola((0, -0.118, 0.336), (0.106, 0.043, 0.121), tinta("fff0d9"), torso, (-0.29, 0, 0))
        for lado in (-1, 1):
            curva(
                [
                    (lado * 0.085, -0.062, 0.48),
                    (lado * 0.109, -0.118, 0.394),
                    (lado * 0.069, -0.154, 0.307),
                    (0, -0.137, 0.179),
                ],
                0.022,
                detalhe,
                torso,
                [0.53, 1, 0.76, 0.05],
            )
        for i in range(3):
            bola((0, -0.137, 0.163 - 0.049 * i), (0.012, 0.009, 0.012), tinta("f1ba69", 0.5), torso, n=14)
        curva(
            [(-0.091, -0.063, 0.458), (0, -0.163, 0.357), (0.091, -0.063, 0.458)],
            0.0025,
            tinta("efad46", 0.55),
            torso,
        )
        bola((0, -0.167, 0.348), (0.013, 0.006, 0.016), tinta("e89b2f", 0.59), torso, n=16)
    else:
        curva(
            [
                (0.122 * sin(i * pi / 10), -0.132 * cos(i * pi / 10), 0.459 - 0.046 * cos(i * pi / 10))
                for i in range(20)
            ],
            0.018,
            detalhe,
            torso,
            ciclo=True,
        )
        for i in range(3):
            curva(
                [
                    (-0.18, -0.082, 0.268 - i * 0.037),
                    (0, -0.157 + i * 0.006, 0.246 - i * 0.033),
                    (0.18, -0.082, 0.268 - i * 0.037),
                ],
                0.005,
                detalhe,
                torso,
            )
    for lado in [-1, 1]:
        # O eixo local -Z parte do cotovelo e segue o antebraço até a mão.
        cotovelo = (lado * 0.246, -0.071, 0.105)
        elo((lado * 0.196, 0.01, 0.399), cotovelo, 0.078, 0.078, blusa, torso, 0.053)
        bola((lado * 0.206, -0.006, 0.373), (0.074, 0.088, 0.081), blusa, torso)
        bola(cotovelo, (0.068,) * 3, blusa, torso)
        ante = grupo("Cotovelo", cotovelo, torso)
        perfil(
            [
                (-0.217, 0.051, 0.052, 0),
                (-0.204, 0.054, 0.054, 0),
                (-0.057, 0.067, 0.067, 0),
                (0.026, 0.068, 0.066, 0),
                (0.051, 0.049, 0.049, 0),
            ],
            blusa,
            ante,
            28,
        )
        perfil(
            [
                (-0.216, 0.054, 0.054, 0),
                (-0.212, 0.055, 0.055, 0),
                (-0.18, 0.06, 0.06, 0),
                (-0.176, 0.059, 0.059, 0),
            ],
            detalhe,
            ante,
            28,
        )
        mao = palma(ante, (0, 0, -0.21), pele, lado)
        mao.scale = (0.88,) * 3
        mao.rotation_euler.z = lado * 0.9
        if publicadora:
            gestos = [
                (14, -1.73, 0.32),
                (20, -1.73, 0.32),
                (22, -1.91, 0.36),
                (24.1, -2.34, 0.27),
                (25.1, -2.19, 0.26),
                (26, -2.33, 0.25),
                (27.2, -1.85, 0.36),
                (28.7, -1.84, 0.28),
                (30, -1.88, 0.32),
                (32, -1.82, 0.33),
            ]
            if lado < 0:
                gestos = [
                    (14, -1.74, 0.36),
                    (21, -1.74, 0.36),
                    (26, -1.76, 0.42),
                    (28.4, -1.746, 0.57),
                    (32, -1.753, 0.53),
                ]
        else:
            gestos = [
                (14, -1.35, 0.651),
                (21, -1.35, 0.65),
                (25, -1.39, 0.69),
                (27, -1.5, 0.71),
                (29, -1.58, 0.67),
                (31, -1.55, 0.71),
                (32, -1.48, 0.69),
            ]
        for t, ang, aber in gestos:
            chave(ante, t, rot=(ang, 0, -lado * aber))
    if publicadora:
        planos = [
            (14, 0.33, -0.19, 0.002),
            (17, 0.27, -0.12, 0),
            (18.7, 0.049, 0.41, -0.05),
            (20, 0.05, 0.57, -0.09),
            (22, -0.04, 0.535, -0.03),
            (24, 0.02, 0.521, -0.084),
            (25.65, -0.03, 0.53, -0.07),
            (26, 0.032, 0.58, -0.12),
            (26.4, -0.025, 0.5, -0.108),
            (27.25, 0.045, 0.49, -0.06),
            (28.47, 0.41, -0.005, -0.04),
            (30, 0.374, 0.018, 0.02),
            (31, 0.052, 0.525, -0.04),
            (32, 0.066, 0.55, -0.01),
        ]
        fala = [
            (24.62, 0),
            (24.78, 0.71),
            (24.92, 0.17),
            (25.06, 0.63),
            (25.18, 0.24),
            (25.35, 0.61),
            (25.45, 0.14),
            (25.59, 0.8),
            (25.82, 0),
            (26.02, 0.71),
            (26.28, 0),
            (29.03, 0),
            (29.18, 0.67),
            (29.36, 0.14),
            (29.51, 0.72),
            (29.73, 0),
        ]
        expressao(
            dados,
            [15.1, 18.27, 22.53, 25.84, 28.1, 30.61],
            [(14, 0.12), (19, 0.5), (23, 0.89), (28, 0.72), (31, 1)],
            fala,
        )
    else:
        planos = [
            (14, 0.44, 0.15, 0.09),
            (16, 0.47, 0.13, 0.1),
            (19, 0.43, 0.14, 0.11),
            (21, 0.38, 0.086, 0.094),
            (22.75, 0.35, -0.13, 0.08),
            (24, 0.081, -0.45, 0.021),
            (25.9, 0.045, -0.57, 0.08),
            (26.88, 0.013, -0.58, 0.081),
            (27.21, 0.2, -0.54, 0.034),
            (27.6, 0.035, -0.52, 0.03),
            (28.8, 0.28, -0.493, 0.044),
            (29.7, 0.35, -0.4, 0.02),
            (31.1, 0.075, -0.57, 0.04),
            (32, 0.032, -0.55, 0.067),
        ]
        expressao(
            dados,
            [15.9, 19.77, 23.18, 26.6, 28.23, 30.42],
            [(14, -0.52), (22, -0.52), (24, -0.08), (26, 0.24), (27.5, 0.63), (29, 0.37), (31.55, 0.99)],
        )
    for t, x, z, y in planos:
        chave(h, t, rot=(x, y, z))
        chave(torso, t, rot=(0.036 + 0.09 * x, 0.011 * cos(t), s * (0.09 if t < 18 else 0.179)))
    return raiz


def jardim(cam):
    construir()
    luz("Manhã", (-5, -3, 7), (0, 1, 0), 2.25, 0.19, "ffe3b3", "SUN")
    luz("Janela de luz", (-3, -4, 5), (0, 0, 1), 325, 4.5, "fff4df")
    luz("Recorte", (2.5, 2, 4), (0, 0, 1), 460, 3, "fff0b7")
    mulher(True)
    mulher(False)
    # Os dois anjos são visíveis só para o espectador. Acompanhamos o gesto
    # de um deles até a publicadora ver que a pessoa ao lado está desanimada.
    for i, s in enumerate([-1, 1]):
        a, h = figura("anjo" if s < 0 else "mensageiro", i * 1.61, True)
        a.scale = (0.625,) * 3
        claridade = brilho(
            "Luz suave",
            (0, -0.59, 0.85),
            [
                (0, "fff6dc", 0.56),
                (0.53, "fff5c4", 0.49),
                (0.8, "ffdc80", 0.32),
                (1.29, "ffeeba", 0.17),
                (1.75, "fff3cb", 0),
            ],
        )
        claridade.parent = a
        for t, z, ang in [
            (14, 1.86, 0.13),
            (15.75, 1.564, 0.23),
            (17.95, 1.26, 0.35),
            (19.5, 1.29, 0.19),
            (20.55, 1.6, 0.15),
            (22.35, 3.74, 0),
            (32, 6, 0),
        ]:
            chave(
                a,
                t,
                pos=(s * (0.893 + 0.048 * sin(t)), 0.46 + i * 0.18, z + 0.18 * i),
                rot=(0.08, 0, -s * ang),
            )
            chave(h, t, rot=(0.31 + 0.062 * cos(t), -0.038 * s, 0.228 * sin(t * 1.12) + 0.06))
    cam(14, 18.5, (-0.35, -5.43, 2.48), (0.06, -5.65, 1.95), (0, 0.45, 2.58), (0.008, 0.19, 1.64), 42, 5)
    cam(
        18.5, 21.5, (0.06, -5.65, 1.95), (0.3, -4.47, 1.48), (0.008, 0.19, 1.64), (0.04, 0.06, 1.074), 42, 5
    )
    cam(
        21.5,
        24.5,
        (-0.78, -2.52, 1.395),
        (-0.56, -2.32, 1.327),
        (0.392, -0.095, 1.193),
        (0.361, -0.11, 1.216),
        60,
        3.6,
    )
    cam(
        24.5,
        27,
        (0.87, -2.52, 1.463),
        (0.6, -2.24, 1.43),
        (-0.32, -0.134, 1.25),
        (-0.32, -0.118, 1.265),
        59,
        3.8,
    )
    cam(27, 32, (0.078, -3.09, 1.87), (-0.16, -3.8, 1.45), (-0.01, -0.129, 1.09), (0, -0.13, 1.032), 52, 5)
