# Isolamento de voz local

`isolar.py` tenta separar a fala em primeiro plano do ruído ambiente e de conversas simultâneas. Trabalha em memória com um arquivo inteiro por vez. Mantém a duração, a taxa de amostragem e a escala do áudio para facilitar a sincronização e a mixagem posterior. O resultado pode atenuar respostas distantes ou deixar conversas audíveis. Escute as entrevistas antes de montar o vídeo.

## Preparação

Use Python 3.10 ou mais recente com [NumPy](https://pypi.org/project/numpy/) e [ONNX Runtime](https://pypi.org/project/onnxruntime/) em ambiente virtual.

```console
python -m pip install numpy onnxruntime
```

Obtenha `pipeline.py` e `model.onnx` juntos na [pasta int8 do Voice Isolator ONNX](https://huggingface.co/moonbox-dev/voice-isolator-ONNX/tree/main/int8). Mantenha esses arquivos separados do código deste projeto. Use uma revisão confiável e inspecione o módulo, pois ele é executado pelo Python. Consulte a licença e os avisos da [distribuição ONNX](https://huggingface.co/moonbox-dev/voice-isolator-ONNX) e do [modelo original](https://huggingface.co/inworld/voice-isolator).

## Uso

Forneça um ou mais WAV mono PCM de 16 bits a 48 kHz com nomes distintos. Caso precise extrair o áudio de um vídeo, o [FFmpeg](https://ffmpeg.org/) pode preparar a entrada.

```console
ffmpeg -i entrevista.mp4 -vn -ac 1 -ar 48000 -c:a pcm_s16le entrevista.wav
python isolar.py pasta-do-modelo pasta-de-saida entrevista.wav outra-entrevista.wav
```

A saída é uma cópia processada de cada WAV, com o mesmo nome e número de amostras, sem os metadados originais. O script cria a pasta de saída se preciso e falha caso o destino de um arquivo já exista. Os originais permanecem intactos. O processamento padrão usa CPU e funciona offline após a preparação.

## DirectML opcional

No Windows com GPU compatível, use um ambiente virtual separado para [ONNX Runtime DirectML](https://pypi.org/project/onnxruntime-directml/), pois o pacote compartilha o nome de importação com a compilação para CPU. Baixe os dois arquivos da [variante fp16](https://huggingface.co/moonbox-dev/voice-isolator-ONNX/tree/main/fp16) para outra pasta. O modo `--dml` mantém a CPU disponível para operações que o DirectML não suporte.

```console
python -m venv ambiente-dml
ambiente-dml\Scripts\python.exe -m pip install numpy onnxruntime-directml==1.24.4
ambiente-dml\Scripts\python.exe isolar.py --dml modelo-fp16 saida-dml entrevista.wav
```
