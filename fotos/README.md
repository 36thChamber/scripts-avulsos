# Seleção local de fotos para vídeo

Depois da seleção, a pasta de fotos pode ser usada na [montagem opcional de um vídeo com legendas](video/README.md).

O utilitário organiza uma coleção sem editar os originais. Ele compara as dimensões, detecta cópias exatas e sugere associações entre rostos. A pessoa que faz a seleção revê as imagens, indica as fotos a manter e registra os motivos. O programa confere se cada grupo de rostos tem pelo menos uma foto escolhida antes de copiar os arquivos.

Os códigos são referências visuais para revisão. Uma mesma pessoa pode receber vários códigos e pessoas diferentes podem ser agrupadas por engano. Perfis, reflexos, cartazes, grupos distantes e pessoas de costas exigem inspeção direta. Examine também as fotos sem detecções. O vídeo recebe apenas uma folha de amostras visuais e pode ser copiado inteiro à parte.

## Preparação

Use uma coleção autorizada e diretórios privados fora do repositório para entrada, trabalho, modelos e álbum. A pasta de trabalho contém recortes individuais e dados sobre as fotos. A galeria também contém retratos. Guarde esses materiais somente pelo tempo necessário. Os vetores de comparação permanecem em memória. Os programas de produção funcionam sem rede após a instalação.

Testado com Python 3.14 no Windows. Os scripts usam Python 3.11 ou superior e exigem versões compatíveis das dependências. Execute os comandos abaixo a partir desta pasta. No PowerShell, defina os caminhos conforme o ambiente.

```powershell
$base = Join-Path $env:LOCALAPPDATA 'selecao-fotos'
$origem = 'D:\Fotos\Evento'
$trabalho = Join-Path $base 'revisao'
$modelos = Join-Path $base 'modelos'
$destino = 'D:\Albuns\Evento'
python -m venv "$base\venv"
$py = Join-Path $base 'venv\Scripts\python.exe'
& $py -m pip install -r requirements.txt
New-Item -ItemType Directory -Path $modelos -Force
```

Obtenha os modelos diretamente do [OpenCV Zoo](https://github.com/opencv/opencv_zoo) e respeite os termos de cada distribuição. Os pesos ficam fora do Git.

| Modelo e licença | Arquivo de origem | Nome em `$modelos` |
| --- | --- | --- |
| [YuNet](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet) | [face_detection_yunet_2023mar.onnx](https://media.githubusercontent.com/media/opencv/opencv_zoo/main/models/face_detection_yunet/face_detection_yunet_2023mar.onnx) | `yunet.onnx` |
| [SFace](https://github.com/opencv/opencv_zoo/tree/main/models/face_recognition_sface) | [face_recognition_sface_2021dec.onnx](https://media.githubusercontent.com/media/opencv/opencv_zoo/main/models/face_recognition_sface/face_recognition_sface_2021dec.onnx) | `sface.onnx` |

## Inventário e revisão

Use uma pasta de trabalho nova para cada lote. A leitura considera somente o primeiro nível da pasta de entrada, com fotos JPEG, PNG ou WebP e vídeos MP4, MOV ou M4V que o OpenCV consiga decodificar. Mantenha os arquivos e nomes estáveis até terminar. A numeração depende da ordem alfabética e as detecções podem mudar com os modelos e versões.

```powershell
& $py inventario.py $origem $trabalho
& $py rostos.py $origem $trabalho $modelos
& $py conferir.py $origem $trabalho
```

1. Confira `inventario.json`, as folhas `fotos-*.jpg` e as amostras de vídeo. A data exibida vem de um trecho AAAA-MM-DD do nome do arquivo, quando disponível. Os hashes SHA-256 identificam duplicatas exatas.
2. Em `grupos-*.jpg`, cada legenda indica grupo, número da detecção e foto. Compare os recortes com as imagens numeradas `prova-*.jpg`. Para gerar provas específicas, acrescente os códigos das fotos ao comando de `conferir.py`, por exemplo `F01 F03`. As coordenadas em `rostos.json` correspondem à imagem orientada por EXIF. A opção `--limiar` de `rostos.py` controla a semelhança mínima média, com padrão 0,42. Aumentá-la tende a separar mais grupos. Reveja as associações sempre que mudar esse valor.
3. Crie `escolhas.txt` em UTF-8 na pasta de trabalho. Inclua uma linha por foto com o código, o sinal de inclusão ou exclusão e uma justificativa. Entre fotos equivalentes, priorize a mais definida, bem iluminada e com melhor enquadramento. Mantenha fotos menores se forem necessárias para incluir alguém.

```text
F01 + As duas fileiras aparecem inteiras e em foco.
F02 - Cópia idêntica da F01.
F03 + O enquadramento inclui quem estava atrás da câmera na primeira foto.
```

4. Crie `revisao.json` na mesma pasta. Use `{}` para manter todas as sugestões e omitir o vídeo. As chaves são opcionais. O exemplo é fictício.

```json
{
  "excluir": [2],
  "mover": {"3": 1},
  "incertos": [4],
  "preferir": [1],
  "video": "V01"
}
```

`excluir` lista detecções descartadas na revisão, como retratos impressos. `mover` associa o número de uma detecção ao número do grupo correto. Use um grupo novo para separar uma associação incorreta. `incertos` marca recortes que pedem conferência e `preferir` sugere as melhores miniaturas. Use números sem zeros à esquerda. O campo `video` escolhe um único clipe do inventário.

## Geração e testes

```powershell
& $py selecionar.py $origem $trabalho $destino --simular
& $py validar.py $origem $trabalho
& $py selecionar.py $origem $trabalho $destino --titulo 'Encontro · Dezembro'
& $py validar.py $origem $trabalho $destino
```

A simulação cria folhas do índice na pasta de trabalho e aponta grupos sem foto. A validação sem destino indica quais imagens são a única referência para algum código. Confira as escolhas antes da geração. A pasta de destino deve ser nova para evitar a mistura de lotes.

O módulo `galeria.py` escreve `Seleção.html` e `Conferência.html`. Abra o primeiro no navegador. Os links sob cada retrato destacam o rosto na foto completa. A marcação fica sobre a imagem somente na página de conferência. O prefixo P indica mais detalhes e R sinaliza revisão por tamanho, confiança ou indicação manual. O arquivo `Inventário.csv` registra todas as escolhas, nomes, dimensões, códigos e hashes. As pastas `Fotos` e `Vídeo` guardam cópias sem recompressão. A pasta `Prévia` guarda miniaturas.

`validar.py` com destino confere os hashes, as páginas, as âncoras e as referências de mídia. Para testar também a navegação em duas larguras de tela, use Node.js com Playwright instalado em um ambiente local e Chrome disponível. A variável `CANAL` permite escolher outro canal compatível. O teste requer um álbum com ao menos um rosto. Um segundo argumento opcional indica uma pasta privada para capturas de tela.

```powershell
npm install --prefix "$base\testes" playwright
$env:NODE_PATH = Join-Path $base 'testes\node_modules'
node testar-galeria.cjs $destino
```
