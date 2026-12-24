"""Cria um álbum HTML portátil para conferir fotos e rostos antes da montagem."""

from html import escape
from pathlib import Path
from shutil import copyfile
from urllib.parse import quote

from PIL import Image, ImageOps


# Sem fontes remotas, scripts ou servidor. O índice funciona também em file://.
_CSS = """
* { box-sizing:border-box }
:root { --ink:#163c36; --muted:#516862; --rule:#cbd5cc; --link:#116652;
  --paper:#faf9f4; scroll-padding-top:5rem; font:100%/1.5 "Segoe UI",sans-serif }
body { margin:0; color:var(--ink); background:var(--paper) }
header,main,nav div,footer { width:min(92%,84rem); margin:auto }
header { padding:clamp(2rem,5vw,5rem) 0 1.7rem }
h1,h2,p { margin:0 }
h1,h2 { font:normal clamp(2.1rem,5vw,4.4rem)/1.12 Georgia,serif;
  letter-spacing:-.035em; overflow-wrap:anywhere }
h2 { font-size:clamp(1.7rem,3.3vw,2.6rem); margin-bottom:.65rem }
.eyebrow { font-weight:700; letter-spacing:.16em; text-transform:uppercase;
  color:var(--link); font-size:.75rem; margin-bottom:.85rem }
.eyebrow::before { content:""; display:inline-block; width:2.5rem; height:3px;
  vertical-align:middle; background:#b77b3d; margin-right:.75rem }
a { color:var(--link); text-underline-offset:.2em }
a:hover,summary:hover { color:#824812 }
a:focus-visible,summary:focus-visible,article:target { outline:3px solid #b77b3d;
  outline-offset:4px }
nav { position:sticky; top:0; z-index:1; background:var(--ink) }
nav div { display:flex; align-items:center; gap:clamp(.8rem,3vw,2.5rem);
  font-weight:600; font-size:clamp(.81rem,2.5vw,1rem); white-space:nowrap; overflow:auto }
nav a { display:block; text-decoration:none; padding:1rem 0; color:white }
nav a:hover,nav a:focus-visible { color:#ffe0ad; text-decoration:underline }
nav a:last-child { margin-left:auto }
section { margin:2.4rem 0 4rem }
.note { color:var(--muted); max-width:74ch; margin-bottom:1.5rem }
.photos,.faces { display:grid; gap:2rem 1.3rem;
  grid-template-columns:repeat(auto-fill,minmax(min(100%,19rem),1fr)) }
article { min-width:0; overflow-wrap:anywhere }
.frame { display:block; background:#e9ede6; border-radius:.5rem; overflow:hidden }
.frame img { width:100%; aspect-ratio:4/3; display:block; object-fit:contain }
.frame:hover { box-shadow:0 0 0 3px var(--link) }
.meta { display:flex; flex-wrap:wrap; gap:.8rem; align-items:baseline;
  margin:.75rem 0 .3rem; font-variant-numeric:tabular-nums }
.meta span { color:var(--muted); font-size:.88rem }
.pixels { margin-left:auto }
article p,details { font-size:.94rem }
summary { cursor:pointer; color:var(--link); padding:.55rem 0 }
#rostos,footer { border-top:1px solid var(--rule); padding:2rem 0 }
.faces { grid-template-columns:repeat(auto-fill,minmax(min(100%,10rem),1fr));
  gap:1.4rem 1rem }
.faces img { display:block; width:100%; aspect-ratio:1; object-fit:contain;
  background:#e9ede6; border-radius:.5rem; margin-bottom:.5rem }
.links { display:flex; flex-wrap:wrap; gap:.3rem; margin-top:.45rem }
.links a { padding:.3rem .5rem; background:#e2eee5; border-radius:.3rem;
  font-size:.87rem; text-decoration:none; font-weight:600 }
.links a:hover { color:white; background:var(--link) }
.absent { color:#904416; font-weight:600 }
footer { font-size:.9rem; color:var(--muted) }
@media(max-width:40rem) { .faces { grid-template-columns:repeat(2,minmax(0,1fr)) } }
@media print { nav,details { display:none } article { break-inside:avoid } }
"""


def _url(caminho: str) -> str:
    """Conserva links relativos mesmo com espaços, acentos e '#' no nome."""
    relativo = Path(caminho)
    if relativo.anchor or ".." in relativo.parts:
        raise ValueError("Use caminhos relativos dentro da pasta da seleção.")
    return quote(relativo.as_posix())


def _contar(n: int, singular: str, plural: str) -> str:
    return f"{n} {singular if n == 1 else plural}"


def _atalhos(ids: list[str], rosto: str | None = None) -> str:
    links = []
    for i in ids:
        alvo = (f"{_url('Conferência.html')}#{quote(i)}-{quote(rosto)}"
                if rosto else f"#{quote(i)}")
        links.append(f'<a href="{alvo}">{escape(i)}</a>')
    return f'<div class="links">{"".join(links)}</div>'


def _mapa(destino: Path, titulo: str, fotos: list[dict], por_foto: dict) -> None:
    """Marca um rosto de cada vez sobre o original, sem alterar a imagem."""
    album = _url("Seleção.html")
    cenas = []
    for foto in fotos:
        chave = foto["id"]
        if not por_foto[chave]:
            continue
        largura, altura = int(foto["largura"]), int(foto["altura"])
        original = _url(foto["arquivo"])
        marcas = []
        for codigo, caixa in por_foto[chave].items():
            # A caixa foi medida com a orientação EXIF aplicada. Limitamos os
            # cantos à foto para que as detecções de borda não criem rolagem.
            x, y, w, h = caixa
            x1, y1 = max(0, x) / largura, max(0, y) / altura
            x2, y2 = min(1, (x + w) / largura), min(1, (y + h) / altura)
            estilo = (f"left:{x1:.4%};top:{y1:.4%};"
                      f"width:{x2-x1:.4%};height:{y2-y1:.4%}")
            # Ancore a etiqueta pelo lado com mais espaço livre.
            lado = "left" if x1 + x2 < 1 else "right"
            sentido = "top" if y1 + y2 < 1 else "bottom"
            marcas.append(f"""
            <a class="mark" id="{escape(chave)}-{escape(codigo)}" style="{estilo}"
               href="{album}#{quote(codigo)}" aria-label="Voltar ao retrato {escape(codigo)}">
              <b style="{lado}:-3px;{sentido}:calc(100% + 5px)">{escape(codigo)} ↩</b>
            </a>""")
        cenas.append(f"""
        <article style="width:min(100%,max(34rem,{82 * largura / altura:.2f}vh))">
          <div class="meta"><strong>Foto {escape(chave)}</strong>
            <a href="{album}#{quote(chave)}">Ver no álbum</a>
            <a class="pixels" href="{original}" target="_blank" rel="noopener">Abrir original ↗</a>
          </div>
          <div class="scene">
            <img src="{original}" alt="Foto {escape(chave)}" loading="lazy"
                 width="{largura}" height="{altura}">
            {''.join(marcas)}
          </div>
        </article>""")

    # Mesmo sem suporte a :has(), o navegador pode rolar até a marca :target.
    pagina = f"""<!doctype html>
<html lang="pt-BR">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>{escape(titulo)} · Conferência de rostos</title>
  <style>{_CSS}
    article {{ margin:1rem auto 3rem }}
    .scene {{ position:relative }}
    .scene img {{ display:block; width:100%; height:auto; image-orientation:from-image }}
    .mark {{ position:absolute; visibility:hidden; scroll-margin-top:32vh;
      border-radius:12%; box-shadow:0 0 0 3px #ffdc54,0 0 0 5px #173732 }}
    .mark:target {{ visibility:visible }}
    .mark b {{ position:absolute; background:#ffdc54; color:#112e29; font-size:.9rem;
      white-space:nowrap; padding:.18rem .45rem; border-radius:.25rem }}
    main:has(.mark:target) article:not(:has(.mark:target)) {{ display:none }}
    nav span {{ color:white; font-weight:400; white-space:normal; text-align:right }}
  </style>
</head>
<body>
  <nav aria-label="Conferência de rostos"><div>
    <a href="{album}#rostos">← Índice de rostos</a>
    <span style="margin-left:auto">Toque no código para voltar ao retrato.</span>
  </div></nav>
  <main>{''.join(cenas)}</main>
</body>
</html>
"""
    (destino / "Conferência.html").write_text(pagina, encoding="utf-8")


def gerar(destino: Path, titulo: str, fotos: list[dict],
          pessoas: dict[str, list[dict]], video: str | None = None) -> None:
    """Gera o álbum, as prévias e o mapa. Os arquivos escolhidos já devem existir."""
    previa = destino / "Prévia"
    previa.mkdir(parents=True, exist_ok=True)
    escolhidas = [foto for foto in fotos if foto["arquivo"]]
    por_foto = {foto["id"]: {} for foto in escolhidas}
    retratos = {"P": [], "R": []}
    cobertos = 0

    for numero, (codigo, ocorrencias) in enumerate(pessoas.items(), 1):
        # Uma foto conta uma única vez por código. Preserve a ordem do álbum.
        vistas = {}
        for item in ocorrencias:
            vistas.setdefault(item["foto"], item["caixa"])
        ids = [i for i in por_foto if i in vistas]
        for i in ids:
            por_foto[i][codigo] = vistas[i]
        cobertos += bool(ids)
        # O primeiro recorte foi escolhido na revisão. Só a cópia local é ligada
        # ao índice, sem expor o caminho da pasta de trabalho.
        nome = f"rosto-{numero:03d}.jpg"
        copyfile(ocorrencias[0]["recorte"], previa / nome)
        links = _atalhos(ids, codigo) if ids else '<p class="absent">Sem foto na seleção</p>'
        retratos["R" if codigo.startswith("R") else "P"].append(f"""
        <article id="{escape(codigo)}">
          <img src="{_url('Prévia/' + nome)}" loading="lazy" alt="Rosto {escape(codigo)}">
          <strong>{escape(codigo)}</strong>{links}
        </article>""")

    quadros = []
    for numero, foto in enumerate(escolhidas, 1):
        chave = foto["id"]
        codigo = escape(chave)
        original = _url(foto["arquivo"])
        nome = f"foto-{numero:03d}.jpg"
        with Image.open(destino / foto["arquivo"]) as imagem:
            # Aplique a orientação antes de descartar EXIF. Evite cortes na
            # prévia, pois alguém pode aparecer bem na borda de uma foto.
            mini = ImageOps.exif_transpose(imagem)
            mini.thumbnail((960, 960), Image.Resampling.LANCZOS)
            mini.convert("RGB").save(previa / nome, quality=88)
        pessoas_na_foto = list(por_foto[chave])
        detalhes = ""
        if pessoas_na_foto:
            rotulo = _contar(len(pessoas_na_foto), "código", "códigos")
            detalhes = (f"<details><summary>{rotulo} nesta foto</summary>"
                        f"{_atalhos(pessoas_na_foto)}</details>")
        dia = f'<span>{escape(foto["dia"])}</span>' if foto["dia"] else ""
        quadros.append(f"""
        <article id="{codigo}">
          <a class="frame" href="{original}" target="_blank" rel="noopener">
            <img src="{_url('Prévia/' + nome)}" loading="lazy"
                 alt="Abrir foto {codigo} em tamanho original em nova aba">
          </a>
          <div class="meta"><strong>{codigo}</strong>{dia}
            <span class="pixels">{int(foto['largura'])} × {int(foto['altura'])} px</span>
          </div>
          <p>{escape(foto['motivo'])}</p>{detalhes}
        </article>""")

    clipe = (f'<a href="{_url(video)}" target="_blank" rel="noopener">Vídeo ↗</a>'
             if video else "")
    fotos_texto = _contar(len(escolhidas), "foto", "fotos")
    # O subtítulo é opcional. Separá-lo evita uma palavra solta sob um título longo.
    nome_album, _, periodo = titulo.partition(" · ")
    chamada = "Seleção para o vídeo" + (" · " + periodo if periodo else "")
    trechos = []
    for tipo, subtitulo in (("P", "Retratos"), ("R", "Rostos para conferir")):
        if retratos[tipo]:
            trechos.append(f'<h3 id="lista-{tipo}">{subtitulo} · {len(retratos[tipo])}</h3>'
                           f'<div class="faces">{"".join(retratos[tipo])}</div>')
    atalho = (' <a href="#lista-R">Ir aos casos para conferir ↓</a>' if retratos["R"] else "")
    pagina = f"""<!doctype html>
<html lang="pt-BR">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>{escape(titulo)} · Seleção de fotos</title>
  <style>{_CSS}</style>
</head>
<body id="inicio">
  <header><p class="eyebrow">{escape(chamada)}</p><h1>{escape(nome_album)}</h1></header>
  <nav aria-label="Navegação do álbum"><div>
    <a href="#fotos">{fotos_texto}</a>
    <a href="#rostos">Índice de rostos</a>
    {clipe}
    <a href="#inicio">Topo ↑</a>
  </div></nav>
  <main>
    <section id="fotos">
      <h2>Fotos selecionadas</h2>
      <p class="note">Abra uma foto para vê-la em tamanho original em outra aba.
      Os códigos abaixo de cada foto levam ao índice de rostos.</p>
      <div class="photos">{''.join(quadros)}</div>
    </section>
    <section id="rostos">
      <h2>Índice de rostos</h2>
      <p class="note"><strong>Códigos com foto na seleção · {cobertos} de {len(pessoas)}</strong><br>
      Escolha uma foto abaixo de um retrato para localizar o rosto em destaque.</p>
      <p class="note"><strong>P</strong> indica um retrato com mais detalhes.
      <strong>R</strong> indica um rosto pequeno, de perfil ou com correspondência incerta.
      Os códigos não equivalem a uma contagem de pessoas distintas. A comparação visual
      pode confundir pessoas ou atribuir vários códigos à mesma pessoa. Alguns rostos
      podem ter ficado fora do índice.{atalho}</p>
      {''.join(trechos)}
    </section>
  </main>
  <footer>Material de revisão pessoal · <a href="#inicio">Voltar ao início ↑</a></footer>
</body>
</html>
"""
    _mapa(destino, titulo, escolhidas, por_foto)
    (destino / "Seleção.html").write_text(pagina, encoding="utf-8")
