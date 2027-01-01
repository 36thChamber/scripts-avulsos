# Montagem de vídeo com legendas

Para alternar vários vídeos, fotos e vozes tratadas, consulte [Reportagem com várias entrevistas](#reportagem-com-várias-entrevistas).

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

### Legendar somente as falas

Use `--so-falas` em `montar.py` ou `reportagem.py` para omitir os avisos musicais da imagem e do SRT. Os programas retiram as indicações entre colchetes de cada fala e descartam as entradas que ficarem vazias. Assim, `[Em coro] Sim!` vira `Sim!`, mantendo os tempos originais. No roteiro de reportagem, o cartaz de abertura conserva o enquadramento que tinha com o aviso.

Os diálogos devem estar transcritos em `legendas`. Marque sons e indicações de locutor entre colchetes. Reserve `musica` e `aviso` para descrições musicais. Uma frase sem marcação em `legendas` é tratada como fala. Confira o texto antes de exportar. Os títulos, as fotos e os cartões continuam no filme.

Use pastas novas para preservar as versões anteriores. Os dois exemplos usam os respectivos planos descritos neste guia.

```powershell
& $py -B .\montar.py 'D:\Evento\plano.json' 'D:\Evento\TrabalhoFalas' 'D:\Evento\EntregaFalas' --so-falas
& $py -B .\reportagem.py 'D:\Evento\reportagem.json' 'D:\Evento\ReportagemFalas' --so-falas
```

Quando o filme já tiver uma mixagem final separada, mantenha a mesma duração e os mesmos cortes. O comando abaixo combina a imagem recém-gerada com o áudio da edição anterior, sem copiar uma possível faixa de letra. Confira se as duas somas de verificação do áudio coincidem. Guarde o novo SRT ao lado do MP4.

```powershell
$ff = & $py -c "import imageio_ffmpeg as f; print(f.get_ffmpeg_exe())"
$imagem = 'D:\Evento\ReportagemFalas\filme.mp4'
$anterior = 'D:\Evento\ComMusica.mp4'
$final = 'D:\Evento\ReportagemFalas\Final.mp4'
& $ff -v error -n -i $imagem -i $anterior -map 0:v:0 -map 1:a:0 -c copy -sn -movflags +faststart $final
foreach ($caminho in $anterior, $final) {
    & $ff -v error -i $caminho -map 0:a:0 -c copy -f hash -hash sha256 -
}
```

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

## Acrescentar mídias à seleção

Use `complemento.py` com Python 3.11 ou superior. Ele usa a biblioteca padrão. Informe a pasta com as fotos aprovadas, a pasta com novos arquivos e uma pasta de trabalho que ainda não exista. Se os lotes estiverem misturados, passe um filtro de nome para selecionar os arquivos avulsos e os ZIPs da nova entrega.

```powershell
$trabalho = 'D:\Evento\Acrescimos'
& $py -B .\complemento.py 'D:\Evento\Aprovadas' 'D:\Evento\Originais' $trabalho --filtro '*lote-02*'
& $py -B ..\inventario.py "$trabalho\lote" "$trabalho\Conferencia"
```

São aceitos JPG, JPEG, PNG, WebP, MP4, MOV e M4V. O programa examina o primeiro nível das pastas e as mídias em qualquer subpasta dos ZIPs selecionados. Ele copia para `lote` os arquivos soltos e os itens descompactados, usando um prefixo numérico por ZIP. Arquivos que disputem o mesmo nome interrompem a importação. Os originais ficam intactos.

Em `Fotos`, as imagens anteriores conservam o nome e as novas recebem códigos N01, N02 etc. Em `Videos`, os novos clipes recebem códigos V01, V02 etc. Confira `inventario.json` para localizar as origens e os códigos descartados por igualdade de SHA-256. Os números correspondem à ordem das folhas de contato, mesmo com lacunas. Compare visualmente as imagens parecidas. A data do nome pode ser a do envio.

Atualize o plano privado com a nova pasta de fotos e os vídeos escolhidos, incluindo os clipes da edição anterior que devem continuar no filme. Guarde as mídias, legendas, roteiros preenchidos e provas de conferência fora do Git.

## Reportagem com várias entrevistas

`reportagem.py` alterna depoimentos, cenas de bastidores, fotos e cartões. Produz um MP4 Full HD a 30 fps, uma cópia das legendas em SRT, um WAV da montagem e um manifesto para conferir as fotos. Usa o mesmo ambiente, as fontes e os cartões descritos acima. `som_reportagem.py` prepara o áudio. A entrada de cada fala é um WAV sincronizado com o clipe original. A trilha escolhida substitui o som dos bastidores. O programa não gera música nem transcreve as falas.

1. Para catalogar os originais, execute `& $py -B ..\inventario.py 'D:\Evento\Originais' 'D:\Evento\Catalogo'`. Compare os códigos SHA-256 do arquivo `inventario.json` para detectar cópias idênticas. Examine as folhas de contato e compare as fotos de enquadramento semelhante em tamanho natural. Copie uma seleção sem repetições para uma pasta separada, mantendo rostos e ângulos que não apareçam nas outras tomadas.
2. Escute os vídeos e escolha os trechos. Prepare um WAV mono de 48 kHz por vídeo falado. Use a gravação desde o início, incluindo as pausas, pois os cortes são feitos depois. O [guia de isolamento de voz](isolar.md) explica como usar o modelo ONNX para realçar quem fala em primeiro plano. Verifique em especial se ainda se ouve quem estava mais distante do microfone.
3. Como alternativa de apoio, use o executável [DeepFilterNet 0.5.6](https://github.com/Rikorose/DeepFilterNet/releases/tag/v0.5.6), instalado à parte. No exemplo, `-D` compensa o atraso do filtro. O pequeno silêncio no fim da extração ajuda a preservar o fim da fala.

```powershell
$ff = & $py -c "import imageio_ffmpeg as f; print(f.get_ffmpeg_exe())"
& $ff -n -i 'D:\Evento\fala.mp4' -vn -af 'highpass=f=82,apad=pad_dur=0.25' -ar 48000 -ac 1 -c:a pcm_s16le 'D:\Evento\fala.wav'
& $py -B .\isolar.py 'D:\Modelos\Voz' 'D:\Evento\Isolado' 'D:\Evento\fala.wav'
& 'D:\Ferramentas\deep-filter.exe' -D -a 25 -o 'D:\Evento\Apoio' 'D:\Evento\fala.wav'
```

### Plano local

Este exemplo fictício exige três fotos e dois clipes verticais. Para este plano, use pelo menos dez segundos de música, oito segundos do primeiro vídeo e onze segundos do segundo. Salve como JSON UTF-8 fora do repositório. Os caminhos de mídia não são relativos ao JSON. Use caminhos absolutos para evitar ambiguidades.

```json
{
  "nome": "Encontro de primavera",
  "pasta": "D:/Evento/Selecao",
  "trilha": "D:/Evento/instrumental.wav",
  "videos": {
    "entrevista": {
      "arquivo": "D:/Evento/fala.mp4",
      "voz": "D:/Evento/Isolado/fala.wav",
      "apoio": "D:/Evento/Apoio/fala.wav",
      "peso": 0.08,
      "mescla": [[3.2, 4.2, 0.2]],
      "ganhos": [[0, 0], [3, 0], [3.2, 2], [4.2, 2], [4.4, 0]]
    },
    "oficina": {"arquivo": "D:/Evento/oficina.mp4"}
  },
  "legendas": {
    "entrevista": [[2.2, 4.8, "Como foi o encontro?"], [5.0, 7.7, "Foi muito bom!"]]
  },
  "cenas": [
    {"tipo": "fotos", "duracao": 5, "fotos": ["inicio.jpg"], "aviso": "[Música instrumental]"},
    {"tipo": "fala", "id": "entrevista", "de": 2, "duracao": 6},
    {"tipo": "bastidor", "id": "oficina", "de": 6, "duracao": 5, "fotos": ["antes.jpg", "depois.jpg"]}
  ]
}
```

- `duracao` e `de` usam segundos. Cada cena tem no mínimo um segundo. Os tempos de legenda são relativos ao vídeo original. O programa corta as legendas com o trecho e verifica sobreposições. Use até duas linhas por fala. Confira à mão a velocidade de leitura e o texto.
- Em `fala`, a legenda fica abaixo do vídeo. Para gravações horizontais, use `"horizontal": true` na cena. Isso reserva uma área de 1600 × 900 para o vídeo inteiro. O padrão é vertical, com proporção 9:16. A opção `fusao` define a transição de entrada em quadros inteiros até metade da cena. Use zero para corte direto quando a primeira palavra já começa no primeiro quadro.
- Em `bastidor`, duas fotos ficam ao lado do vídeo vertical. A pasta de seleção deve conter somente as fotos do plano, uma ocorrência de cada. Os cartões `texto`, `abertura` e `final` usam as chaves de conteúdo de [exemplo.json](exemplo.json), aqui com duração explícita. O aviso opcional de música cabe nos cartões de texto e nas cenas de foto única.
- A opção `apoio` usa um WAV sincronizado e o `peso` de 0 a 1. Os trios em `mescla` indicam início, fim e peso temporário, com transições suaves. Para usar só a voz principal, retire esses três campos. Os pontos opcionais de `ganhos` controlam o volume antes da compressão em pares de tempo no original e dB. Para ajustar o volume de um corte já normalizado, use `nivel_db` na cena.
- Por padrão, a trilha deve cobrir a soma das cenas sem fala. O áudio avança onde há música, com pequenas transições sob as extremidades das falas. Confira o resultado em fones e em alto-falantes. A separação de voz pode introduzir artefatos.

### Variar os grupos que aparecem na sequência

O utilitário opcional `alternar.py` lê o plano da reportagem e as sugestões locais do [catálogo de fotos](../README.md). Ele usa apenas a biblioteca padrão do Python. Os passos anteriores de catalogação requerem o ambiente de imagens e os modelos YuNet e SFace descritos no guia. Use apenas material autorizado e mantenha o catálogo em uma pasta privada.

1. Gere `inventario.json` e `rostos.json` na mesma pasta de catálogo. Nomeie cada foto da seleção com o código correspondente, por exemplo `F01.jpg`. Guarde apenas uma cópia de cada foto idêntica na seleção. Os códigos devem continuar associados aos mesmos originais.
2. No plano de reportagem, marque cenas de tipo `fotos` que possam trocar de lugar com a mesma chave, como `"troca": "duplas"`. Para manter uma posição fixa, omita a chave. Coloque na mesma classe só conjuntos que caibam nos mesmos tempos. A lista de fotos de cada cena permanece unida.
3. Gere a sugestão em um arquivo novo. Os comandos abaixo partem de um plano local e de uma cópia dos originais. A opção de limiar só se aplica à catalogação.

```powershell
$catalogo = 'D:\Evento\Catalogo'
$originais = 'D:\Evento\Originais'
& $py -B ..\inventario.py $originais $catalogo
& $py -B ..\rostos.py $originais $catalogo 'D:\Modelos' --limiar 0.39
& $py -B .\alternar.py 'D:\Evento\Base.json' $catalogo 'D:\Evento\Alternada.json'
& $py -B .\reportagem.py 'D:\Evento\Alternada.json' 'D:\Evento\Provas' --ensaio --so-falas
```

O programa reduz repetições nas quatro cenas seguintes, dando mais peso a cenas adjacentes e rostos maiores. A pontuação impressa compara as ordens inicial e sugerida. Os tempos, áudios e cartões continuam nas mesmas posições. Revise a sequência nas miniaturas, especialmente as fotos de plateia, pessoas de perfil e cenários muito parecidos. Os grupos são aproximações visuais e podem conter erros. Faça os ajustes editoriais no plano antes de exportar.

### Vídeo de ambiente sobre a música

Use uma cena como `{"tipo":"ambiente","id":"intervalo","de":2,"duracao":5}` e declare o arquivo em `videos`. O quadro completo cabe em 1920 × 1080, com preenchimento nas bordas quando necessário. A cena acompanha a música, sem áudio de câmera nem faixa reservada para legendas. Para intercalar um passeio com fotografias, indique o mesmo vídeo em mais de uma cena e ajuste os pontos de entrada. Compare o último quadro de cada trecho com o primeiro do seguinte.

### Reaproveitar uma mixagem e inserir novas falas

Para conservar uma abertura ou uma música já mixada, marque o primeiro quadro de cada bloco de áudio com `som` na cena correspondente. Comece obrigatoriamente na primeira cena. Cada arquivo toca até o próximo bloco ou até o fim do filme, inclusive sobre eventuais entrevistas que já estejam na mixagem. Confira a sincronia dessas falas. Neste modo, os blocos substituem `trilha` e `trechos_trilha`.

Exemplo para a lista `cenas` do plano fictício acima, com uma gravação inicial de pelo menos cinco segundos e uma trilha de pelo menos quinze segundos.

```json
[
  {"tipo": "fotos", "duracao": 5, "fotos": ["inicio.jpg"],
   "som": {"arquivo": "D:/Evento/Abertura.wav", "saida": 0.4}},
  {"tipo": "fala", "id": "entrevista", "de": 2, "duracao": 6,
   "som": "voz", "nivel_db": -2, "fusao": 0},
  {"tipo": "bastidor", "id": "oficina", "de": 6, "duracao": 5, "fotos": ["antes.jpg", "depois.jpg"],
   "som": {"arquivo": "D:/Evento/Tema.wav", "de": 10, "entrada": 0.3, "saida": 1, "ganho_db": -3}}
]
```

Em um arquivo, `de`, `entrada` e `saida` indicam, em segundos, o ponto inicial e as durações das transições de volume. O padrão é zero, assim como o de `ganho_db`. A fonte precisa cobrir o bloco inteiro. Para usar o áudio da entrevista, marque `"som": "voz"` apenas nessa cena e inicie outro bloco na seguinte. O campo `voz` do vídeo pode apontar para o próprio MP4 quando a intenção é ouvir o grupo inteiro. O programa normaliza a fala e tolera até um quadro de diferença no fim do áudio, completando a lacuna com silêncio. Faça um ensaio de imagem e uma prévia de som antes de exportar.

### Prolongar uma música preservando o final

No modo de blocos, acrescente `repetir` ao objeto `som` do trecho musical. Por exemplo, para repetir uma passagem instrumental de uma faixa de pelo menos 40 segundos, use a configuração a seguir.

```json
{
  "arquivo": "D:/Evento/Musica.mp3",
  "de": 0.5,
  "ganho_db": -4,
  "repetir": {"de": 8.0, "ate": 32.15, "fusao": 0.15, "vezes": 1}
}
```

Os pontos internos `de` e `ate` são segundos na gravação original. O fim do trecho se mistura ao começo por `fusao` segundos com curvas de seno e cosseno. Cada repetição acrescenta `ate - de - fusao` segundos, 24 no exemplo. O padrão de `vezes` é uma repetição adicional. O parâmetro externo `de` recorta o início só depois de prolongar a fonte. Para ouvir a conclusão original, reserve tempo suficiente nas cenas do bloco.

Escolha pausas entre frases, com a mesma harmonia e o mesmo ponto do compasso nos dois lados da emenda. Verifique o resultado com `--som`, incluindo a volta do canto e o volume da fala seguinte. Quando uma gravação de celular termina o áudio antes do vídeo por mais de um quadro, use o preenchimento com silêncio mostrado na preparação dos arquivos WAV.

### Trechos musicais entre depoimentos

Para selecionar frases inteiras de uma canção, inclua a chave opcional `trechos_trilha` no mesmo nível de `cenas`. Informe um item por intervalo contínuo de cenas sem fala, na ordem do filme. Por exemplo, para os dois intervalos de cinco segundos do plano acima, esta configuração usa os segundos 3 a 8 e 16 a 21 de uma gravação com pelo menos 21 segundos.

```json
{
  "trechos_trilha": [
    {"de": 3, "entrada": 0.3, "saida": 0.6},
    {"de": 16, "entrada": 0.4, "saida": 1.0}
  ]
}
```

`de` indica onde começar na gravação. `entrada` e `saida` são as durações positivas das transições de volume, em segundos. Elas devem caber dentro do intervalo. A música conserva a velocidade original e fica em silêncio durante as falas. O programa rejeita trechos que ultrapassem a duração da gravação. Atualize os textos de `aviso` para identificar a nova trilha e faça uma exportação completa quando mudar esses textos, pois ficam impressos na imagem.

### Ensaio, exportação e conferência

```powershell
$plano = 'D:\Evento\reportagem.json'
$ensaio = 'D:\Evento\Ensaio'
$edicao = 'D:\Evento\Edicao'
& $py -B .\reportagem.py $plano $ensaio --ensaio
& $py -B .\reportagem.py $plano $ensaio --som
& $py -B .\reportagem.py $plano $edicao
& $py -B .\validar_video.py "$edicao\filme.mp4" "$edicao\roteiro.json" 'D:\Evento\Selecao'
```

`--ensaio` grava as miniaturas em `provas`, o roteiro e o SRT. `--som` grava somente `mix.wav`. Esses arquivos de trabalho podem ser substituídos. A exportação completa recusa um `filme.mp4` já existente. Acrescente `--gpu` para usar o codificador NVENC em máquina compatível. Sem essa opção o codificador é x264.

Se mudar apenas a limpeza ou o volume, mantendo exatamente as cenas, os tempos e as legendas, gere outra mixagem. O primeiro comando do FFmpeg abaixo copia a imagem sem perdas adicionais. O segundo produz uma cópia menor. Os dois recusam sobrescrever arquivos.

```powershell
$audio = 'D:\Evento\SomFinal'
& $py -B .\reportagem.py $plano $audio --som
& $ff -n -i "$edicao\filme.mp4" -i "$audio\mix.wav" -map 0:v:0 -map 1:a:0 -c:v copy -c:a aac -b:a 224k -metadata:s:a:0 language=por -movflags +faststart "$edicao\final.mp4"
& $ff -n -i "$edicao\final.mp4" -vf scale=1280:720:flags=lanczos -c:v libx264 -preset fast -crf 22 -c:a aac -b:a 160k -movflags +faststart "$edicao\menor.mp4"
& $py -B .\validar_video.py "$edicao\final.mp4" "$edicao\roteiro.json" 'D:\Evento\Selecao'
& $ff -v error -xerror -i "$edicao\menor.mp4" -f null -
```

Mantenha as entradas, os planos preenchidos e os arquivos de trabalho fora do repositório. Só compartilhe as mídias e gravações que tiver autorização para distribuir.
