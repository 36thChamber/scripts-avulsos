# Não estamos sozinhos na pregação

Curta independente de 32 segundos para tela horizontal. A câmera parte de um trono envolto em luz, acompanha Jesus observando a Terra e chega a uma praça onde uma publicadora percebe que a pessoa ao seu lado está triste. A história é contada com música instrumental e nove legendas em português brasileiro.

## Como reproduzir

Use o **Blender 4.5 LTS** com Cycles e o Python que acompanha o Blender para as cenas. Para a montagem, use Python 3.10 ou mais recente e FFmpeg com libass, libx264, AAC e o filtro `gradients`. O teste foi feito com Blender 4.5.9, Python 3.12 e FFmpeg 9.0.2. O texto usa Segoe UI e Segoe UI Semibold, instaladas no Windows. Se necessário, ajuste as fontes no bloco `ESTILO` de [montar.py](montar.py).

A única entrada externa é uma faixa instrumental em WAV, preferencialmente estéreo a 48 kHz, de 32 segundos, que você tenha direito de usar. A trilha original, os arquivos de edição e os resultados de renderização ficam na pasta local do curta. A criação dos modelos, materiais, câmeras e animações dispensa downloads, serviços web e extensões do Blender.

Abra o PowerShell nesta pasta, ajuste o caminho do WAV e use uma pasta de saída própria. Os exemplos pressupõem que `blender` e `python` estão no PATH. Se o FFmpeg não estiver no PATH, use `--ffmpeg CAMINHO` na montagem ou instale `imageio-ffmpeg` com `python -m pip install imageio-ffmpeg`.

```powershell
$quadros = Join-Path $env:TEMP "curta-quadros"
$saida = Join-Path $HOME "Videos/Curta"
$musica = Join-Path $saida "audio/trilha.wav"

# Conferir enquadramento e cores antes da sequência completa.
blender -b -q --factory-startup --python-exit-code 1 --python filme.py -- trono $quadros --teste 1 8 --largura 800 --amostras 4

# As três cenas compartilham a numeração dos quadros, de 1 até 768.
foreach ($cena in "trono", "mundo", "praca") {
    $amostras = if ($cena -eq "trono") { 7 } else { 8 }
    blender -b -q --factory-startup --python-exit-code 1 --python filme.py -- $cena $quadros --salvar --amostras $amostras
    if ($LASTEXITCODE -ne 0) { throw "Erro ao renderizar $cena" }
}

# Conferir as legendas e em seguida exportar o vídeo.
python montar.py $quadros $musica $saida --previa 1 8 11 18.5 23 25 29
python montar.py $quadros $musica $saida
```

### Arquivos e opções

- [filme.py](filme.py) dirige a animação e escolhe o dispositivo de renderização disponível. `--cpu` força o uso do processador. O padrão é 1280 × 720 a 24 quadros por segundo. Cada execução renderiza uma cena. Os quadros em PNG ocupam algumas centenas de megabytes.
- Com `--salvar`, o Blender grava também uma cena editável em `.blend`. Para gerar apenas esse arquivo, use `--so-projeto`. Para conferir um ou mais instantes, `--teste` recebe segundos contados desde o início do filme.
- O render pode ser retomado sem substituir os quadros existentes. Use `--refazer` ou outra pasta após mudar parâmetros. Para limitar a renderização a um trecho específico da cena, use, por exemplo, `--intervalo 592 632` na praça. Os limites são inclusivos e a opção aceita repetição. A taxa de quadros precisa ser par e igual nos dois programas. A largura de renderização deve ser múltipla de 16.
- [montar.py](montar.py) verifica os PNGs, aplica o degradê e as legendas, mistura a música e decodifica o resultado para detectar erros. Cria ou substitui `Não estamos sozinhos na pregação.mp4` (HD, H.264, AAC) e `Legendas.srt`. O MP4 já exibe o texto, e o SRT serve para edição. Para mudar as falas e os tempos na montagem, edite `LEGENDAS`. O ganho de +8 dB foi escolhido para uma trilha suave com pico em −13,6 dB. Ajuste `--ganho` conforme a gravação. `--previa` grava só imagens de conferência.
- [forma.py](forma.py), [rostos.py](rostos.py) e [celestiais.py](celestiais.py) modelam a geometria, as expressões e os movimentos. [ceu.py](ceu.py), [trono.py](trono.py) e [terra.py](terra.py) constroem os dois primeiros ambientes. A costa dos continentes é uma aproximação desenhada para a cena. [ambiente.py](ambiente.py) e [encontro.py](encontro.py) criam a praça e animam as duas mulheres.

## Referências e escolhas artísticas

O curta é uma interpretação pessoal. Os desenhos, os personagens e a música são originais. A cena celestial combina elementos de duas visões bíblicas. A cena na praça é fictícia.

- [Daniel 7:9, 10, 13, 14](https://www.jw.org/pt/biblioteca/biblia/nwt/livros/daniel/7/) e a explicação sobre [o Filho de Deus como Rei](https://www.jw.org/pt/biblioteca/livros/Estudo-Perspicaz-das-Escrituras/Soberania/) orientaram a posição de Jesus diante do trono.
- O azul da safira, o arco-íris e a luz que encobre os detalhes da figura no trono vêm de [Ezequiel 1:26-28](https://www.jw.org/pt/biblioteca/biblia/nwt/livros/ezequiel/1/) e de [Adoração Pura, capítulo 3, parágrafos 23 e 24](https://www.jw.org/pt/biblioteca/livros/adoracao-pura/ceus/visoes-de-deus/).
- [Apocalipse 14:6](https://www.jw.org/pt/biblioteca/biblia/nwt/livros/apocalipse/14/) e [A Sentinela de maio de 2025, estudo 19, parágrafo 8](https://wol.jw.org/pt/wol/d/r5/lp-t/2025400) orientaram a cena de pregação. As duas mulheres conversam entre si. Só o espectador vê os anjos. O episódio ilustra uma possibilidade.
- As citações curtas de [Mateus 28:20](https://www.jw.org/pt/biblioteca/biblia/nwt/livros/mateus/28/) e [Salmo 34:18](https://www.jw.org/pt/biblioteca/biblia/nwt/livros/salmos/34/) foram extraídas da *Tradução do Novo Mundo da Bíblia Sagrada*, revisão de 2015. Os direitos das publicações e ilustrações consultadas permanecem com seus titulares.
