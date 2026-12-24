# Montagem de vídeo com legendas

`montar.py` combina uma abertura ilustrada, um clipe com som, uma sequência musical de fotos e cartões de texto e um encerramento. O resultado é um MP4 de 1920 × 1080 a 30 quadros por segundo, em H.264 com áudio AAC estéreo. As legendas ficam gravadas na imagem e também saem em SRT. Durante a fala, a música baixa e a legenda ocupa uma faixa abaixo do clipe.

`quadros.py` desenha as cenas. Cada foto mantém as proporções e a orientação EXIF, com margem para a pequena aproximação da câmera. Só a cópia desfocada no fundo preenche a tela. Os originais ficam intactos.

## Preparação

Em PowerShell, a partir de `fotos/video`, use Python 3.14 e as dependências fixadas em [requirements.txt](requirements.txt). O pacote imageio-ffmpeg fornece o FFmpeg. O programa procura as fontes Segoe UI e Georgia em `C:/Windows/Fonts`. Para usar outra pasta, defina `FONTES_VIDEO` com o diretório que contém `seguisb.ttf`, `seguibl.ttf`, `segoeuib.ttf`, `georgia.ttf` e `georgiaz.ttf`.

```powershell
$venv = Join-Path $env:LOCALAPPDATA 'montagem-video-venv'
python -m venv $venv
$py = Join-Path $venv 'Scripts\python.exe'
& $py -m pip install -r .\requirements.txt
$plano = 'D:\Evento\plano.json'
$trabalho = 'D:\Evento\Trabalho'
$destino = 'D:\Evento\Entrega'
Copy-Item -LiteralPath .\exemplo.json -Destination $plano -Confirm
```

Crie a pasta do evento antes de copiar o [exemplo fictício](exemplo.json). Guarde o plano preenchido, as mídias autorizadas, os testes e as saídas fora do repositório. Use caminhos absolutos no JSON, com barras normais ou barras invertidas duplicadas. As mídias e fontes ficam a cargo de quem executa.

## Como preencher o plano

- `nome` é o título nos metadados. `artefato` é o nome do arquivo sem extensão nem diretório.
- `pasta` contém apenas as fotos selecionadas. Inclua cada JPG, JPEG, PNG ou WebP uma única vez nas listas `fotos` das cenas. Use os nomes dos arquivos com extensão. A leitura ocorre no primeiro nível da pasta.
- `inicio_video` dá a duração da abertura em segundos. Depois entra o clipe completo de `video`, de preferência um MP4 horizontal com taxa de quadros constante e áudio. A duração é calculada pelo total de quadros e pela taxa informada pelo arquivo.
- Cada entrada em `legendas` contém início e fim em segundos desde o começo do clipe e o texto já transcrito. Use intervalos em ordem, sem sobreposição, com uma ou duas linhas curtas separadas por `\n`. Em `musica`, descreva os dois momentos de música, na abertura e após a fala.
- `trilha` aponta para uma gravação pronta, por exemplo um WAV estéreo. A sequência de fotos usa os primeiros `duracao_trilha` segundos. A abertura e a fala usam um trecho da mesma música a partir de `trecho_inicial`. A gravação precisa cobrir ambos os intervalos. O exemplo supõe um clipe de 8 segundos e música de pelo menos 24 segundos.
- Em `artes`, cada chave aponta para um `arquivo` de imagem ou para um vídeo com `segundo` indicando o quadro desejado. A opção `janela` delimita apenas a ilustração, em pixels, na ordem esquerda, topo, direita e base. Em `abertura` use duas linhas de título em uma lista. Em `final` use um título simples, com quebra de linha opcional.
- Em `cenas`, o tempo `inicio` em segundos é relativo ao fim do clipe. Cada cena dura até a próxima ou até o fim da música. Reserve ao menos um segundo por cena e cerca de quatro segundos para o primeiro cartão, que recebe a indicação musical.
- Comece no segundo zero com `tipo` igual a `texto`. Forneça `chamada`, `trecho`, `referencia` e uma foto ou uma chave `arte`. O campo global `edicao` aparece abaixo das referências. A opção `escuro` alterna a paleta. Para uma foto isolada ou várias lado a lado, use o tipo `fotos`. Termine com o tipo `final`.

## Ensaio, exportação e verificação

```powershell
& $py -B .\montar.py $plano $trabalho $destino --ensaio
& $py -B .\montar.py $plano $trabalho $destino
& $py -B .\validar_video.py "$destino\Encontro.mp4" "$trabalho\roteiro.json" 'D:\Evento\Fotos'
```

O ensaio cria `mix.wav` e uma miniatura JPEG por cena em `provas`. Ouça a mistura e examine os textos antes de exportar. Acrescente `--gpu` ao comando de exportação para usar uma GPU NVIDIA com suporte a H.264 NVENC. O padrão usa libx264 na CPU.

Use uma pasta de trabalho por edição. O programa reutiliza essa pasta e pode substituir as provas, a mistura de áudio e o manifesto `roteiro.json`. A entrega do exemplo contém `Encontro.mp4` e `Encontro - legendas.srt`. A exportação recusa sobrescrever qualquer um deles.

`validar_video.py` verifica formato, número de quadros, tempos das legendas e presença única das fotos. Compara a imagem decodificada no meio de cada cena com o original, incluindo as quatro bordas. Sinaliza diferenças médias maiores que 10 em 255 no conjunto ou 16 em 255 em qualquer borda. A verificação por amostra deve ser acompanhada de uma revisão visual das transições e de uma escuta das falas.

### Cópia opcional em 720p

O comando preserva o áudio e as legendas já gravadas. A última linha decodifica o arquivo inteiro para detectar erros de leitura.

```powershell
$ff = & $py -c "import imageio_ffmpeg; print(imageio_ffmpeg.get_ffmpeg_exe())"
$compacto = Join-Path $destino 'Encontro - 720p.mp4'
& $ff -v error -n -i "$destino\Encontro.mp4" -vf "scale=1280:720:flags=lanczos" -c:v libx264 -crf 21 -preset fast -threads 8 -pix_fmt yuv420p -profile:v high -g 60 -c:a copy -movflags +faststart $compacto
& $ff -hide_banner -nostats -v error -xerror -i $compacto -f null -
```

## Retirar uma sequência de fotos de uma edição

Use `revisar.py` para preparar uma segunda montagem com as mesmas falas e legendas. Ele cria uma pasta nova com `plano.json`, `Fotos` e `instrumental.wav`. O clipe e as artes continuam nos caminhos originais. A revisão usa o plano e as fontes para evitar que restem pedaços de fotos nas dissolvências.

No plano de exemplo, a cena 2 contém duas fotos e dura quatro segundos. Os comandos abaixo retiram essa cena e encurtam a trilha em 120 quadros. O ponto de emenda da música é independente da troca de fotos. Escolha dois momentos com ritmo e harmonia compatíveis e ouça o ensaio antes de exportar.

```powershell
$rev = 'D:\Evento\Revisao'
& $py -B .\revisar.py $plano $rev --primeira 2 --ultima 2 --quadros 120 --fim-a 16.5 --fusao 0.3
& $py -B .\montar.py "$rev\plano.json" $rev "$rev\Entrega" --ensaio
& $py -B .\montar.py "$rev\plano.json" $rev "$rev\Entrega"
& $py -B .\validar_video.py "$rev\Entrega\Encontro - v2.mp4" "$rev\roteiro.json" "$rev\Fotos"
```

- `--primeira` e `--ultima` contam as entradas de `cenas` a partir de 1, inclusive. Só podem sair cenas consecutivas do tipo `fotos`. A primeira e a última entrada do plano são preservadas.
- `--quadros` indica quanto encurtar o filme a 30 quadros por segundo. A cena anterior absorve uma eventual diferença entre esse valor e a duração retirada. Mantenha ao menos um segundo em cada cena.
- `--fim-a` é o instante em segundos na trilha em que termina a primeira parte da emenda. A segunda parte começa nesse instante mais a redução em segundos, menos a duração de `--fusao` (padrão de 0,3 segundo). As duas partes se sobrepõem durante a fusão. A emenda deve ficar fora do trecho reaproveitado na abertura e na fala.
- `--sufixo` distingue o nome do filme revisado. O padrão é `v2`. Use uma pasta de revisão que ainda não exista.

## Substituir a música depois do recado

Use `sonorizar.py` para trocar a trilha da parte fotográfica sem recomprimir a imagem. A abertura e a fala vêm de `mix.wav` da montagem anterior. O programa usa o relógio de `roteiro.json` para manter a duração e as legendas. Os dois arquivos devem corresponder exatamente aos vídeos de entrada. Confira se os avisos de som já gravados nos quadros continuam válidos. Uma alteração desses avisos exige gerar os quadros novamente.

Crie um JSON privado, por exemplo `D:\Evento\som.json`, seguindo este modelo ilustrativo. O diretório `origem` é a pasta de trabalho usada na exportação anterior. Os MP4 devem ser edições sincronizadas do mesmo filme. A cópia em 720p, os ajustes de volume e a letra são opcionais.

```json
{
  "origem": "D:/Evento/Trabalho",
  "video": "D:/Evento/Entrega/Encontro.mp4",
  "compacto": "D:/Evento/Entrega/Encontro - 720p.mp4",
  "musica": "D:/Evento/Nova faixa.mp3",
  "nome": "Encontro com música",
  "entrada": 17,
  "fim_anterior": 17.2,
  "fade_anterior": 1.5,
  "ganho_db": -5,
  "ajustes_anterior": [[10, 13.5, 2, 0.2, 0.3]],
  "ajustes_musica": [[0, 5, 1, 0.2, 1]],
  "letra": [[0.6, 3.7, "♪ O dia amanheceu ♪"]]
}
```

- `entrada` marca o início do novo áudio em segundos desde o início do filme. Deve cair depois da fala. `fim_anterior` marca o fim da mistura anterior. O volume dela cai gradualmente durante os últimos `fade_anterior` segundos. Ouça a passagem para evitar coincidência de vozes ou um intervalo de silêncio.
- `ganho_db` ajusta o volume da música em decibéis. Cada ajuste adicional contém início, fim, variação em decibéis, tempo de entrada e tempo de saída. Os quatro tempos são em segundos. Para `ajustes_anterior`, conte a partir do início do filme. Para `ajustes_musica` e `letra`, conte desde o começo da música.
- Cada linha de `letra` contém início, fim e texto. Use os tempos da gravação original, inclusive o silêncio inicial. O vídeo mantém sua legenda fixa e ganha a letra em uma faixa de texto opcional, desativada por padrão. O SRT externo reúne a fala e a letra.
- A música deve cobrir o tempo restante. O programa usa o andamento original, termina com uma saída gradual e descarta o áudio que ultrapassar o fim do vídeo. Ajuste a entrada depois de escutar o desfecho para preservar a última frase cantada.

Com o mesmo ambiente Python, use uma pasta de trabalho nova e um destino que não contenha os nomes escolhidos.

```powershell
$novo = 'D:\Evento\NovoSom'
$saida = 'D:\Evento\EntregaComMusica'
& $py -B .\sonorizar.py 'D:\Evento\som.json' $novo $saida
& $py -B .\validar_video.py "$saida\Encontro com música.mp4" "$novo\roteiro.json" 'D:\Evento\Fotos'
```

A nova pasta de trabalho guarda a mistura estéreo PCM de 48 kHz, o roteiro e, quando houver, a letra. O programa gera um MP4 com áudio AAC por resolução fornecida e compara a faixa de imagem de cada resultado com a do original. A marca de seleção automática da legenda é ajustada somente nos novos arquivos. Guarde gravações, letras, receitas preenchidas e resultados fora do repositório.
