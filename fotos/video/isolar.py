"""Isole a voz em WAV mono PCM16 a 48 kHz sem alterar a duração ou normalizar o ganho."""
import argparse
import importlib.util
import wave
from pathlib import Path

import numpy as np


def carregar(pasta: Path, dml: bool):
    """Use a implementação e o modelo ONNX da mesma versão, fornecidos à parte."""
    # O módulo externo é executado localmente. Use só um pacote revisado e confiável.
    arquivo = pasta / "pipeline.py"
    spec = importlib.util.spec_from_file_location("isolador_externo", arquivo)
    if spec is None or spec.loader is None:
        raise ImportError(arquivo)
    modulo = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modulo)
    if dml:
        import onnxruntime as ort
        if "DmlExecutionProvider" not in ort.get_available_providers():
            raise RuntimeError("Use o pacote onnxruntime-directml para --dml")
        # DirectML usa execução sequencial, sem reutilizar padrões de memória.
        opcoes = ort.SessionOptions()
        opcoes.enable_mem_pattern = False
        opcoes.execution_mode = ort.ExecutionMode.ORT_SEQUENTIAL
        provedores = ["DmlExecutionProvider", "CPUExecutionProvider"]
        modelo = modulo.VoiceIsolator(pasta, providers=provedores, session_options=opcoes)
        if "DmlExecutionProvider" not in modelo.session.get_providers():
            raise RuntimeError("O modelo não foi carregado com DirectML")
        return modelo
    return modulo.VoiceIsolator(pasta)


def processar(modelo, origem: Path, destino: Path):
    with wave.open(str(origem), "rb") as leitor:
        if leitor.getparams()[:3] != (1, 2, 48000):
            raise ValueError(f"{origem} deve ser WAV mono PCM16 a 48 kHz")
        n = leitor.getnframes()
        dados = np.frombuffer(leitor.readframes(n), dtype="<i2")
    if not n or dados.size != n:
        raise ValueError(f"WAV vazio ou incompleto em {origem}")

    voz = modelo.isolate(dados.astype(np.float32) / 32768.0)
    if voz.shape != dados.shape or not np.isfinite(voz).all():
        raise ValueError(f"Saída inválida para {origem}")
    # Manter a escala absoluta evita ampliar ruído nas pausas entre respostas.
    pcm = np.clip(np.rint(voz * 32768), -32768, 32767).astype("<i2")
    # Criação exclusiva protege originais e outros resultados de mesmo nome.
    with destino.open("xb") as saida, wave.open(saida, "wb") as escritor:
        escritor.setparams((1, 2, 48000, n, "NONE", "not compressed"))
        escritor.writeframes(pcm.tobytes())
    print(f"{destino.name}  {n} amostras  {n / 48000:.3f} s", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dml", action="store_true", help="Usar DirectML no Windows")
    parser.add_argument("modelo", type=Path, help="Pasta com pipeline.py e model.onnx")
    parser.add_argument("destino", type=Path, help="Pasta de saída")
    parser.add_argument("entradas", type=Path, nargs="+", help="Arquivos WAV de origem")
    args = parser.parse_args()
    args.destino.mkdir(exist_ok=True, parents=True)
    # Uma inferência pode ser demorada. Detectar conflitos antes de carregar o modelo.
    destinos = [args.destino / origem.name for origem in args.entradas]
    if len(set(destinos)) != len(destinos):
        parser.error("As entradas devem ter nomes diferentes")
    for caminho in destinos:
        if caminho.exists():
            parser.error(f"O destino já existe: {caminho}")
    modelo = carregar(args.modelo, args.dml)
    for origem, destino in zip(args.entradas, destinos):
        processar(modelo, origem, destino)


if __name__ == "__main__":
    main()
