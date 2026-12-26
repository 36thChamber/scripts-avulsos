# Currículo editável

O gerador lê um JSON local e cria um DOCX em uma coluna. O Word mantém os títulos, as listas, as datas alinhadas por tabulação e os links editáveis. A exportação em PDF é opcional.

## Como executar

Use Python 3.10 ou superior. A partir desta pasta, com um ambiente virtual ativo, execute os comandos abaixo. A exportação requer Windows, PowerShell 7 e Microsoft Word instalado. A geração do DOCX e a conferência também funcionam sem o Word.

```powershell
python -m pip install "python-docx>=1.2,<2" "pypdf>=6,<7"
python gerar.py exemplo.json ../modelo.docx
./exportar.ps1 -Documento ../modelo.docx -Destino ../modelo.pdf
python conferir.py ../modelo.docx ../modelo.pdf --paginas 1
```

Os caminhos de exemplo gravam os dois arquivos na pasta superior. Os programas de criação recusam sobrescrever um destino existente. Para documentos reais, copie o [exemplo fictício](exemplo.json) para uma pasta fora do repositório e use caminhos externos também para as saídas. O nome é gravado como autor do DOCX. O exportador abre uma instância separada do Word em modo de leitura e a fecha ao terminar.

## Conteúdo e revisão

Informe `nome`, `foco`, uma lista de `contatos`, `resumo` e uma lista de `secoes`. Cada seção tem `titulo` e `itens`. Os itens aceitam `cargo`, `periodo` e uma lista de `atividades`, ou um `texto` com `destaque` opcional. Use o formato `[rótulo](https://example.org/)` ou `[rótulo](mailto:contato@example.org)` nos textos. Prefira endereços com o domínio em minúsculas, pois o Word pode normalizar o domínio ao exportar.

O verificador compara os caracteres alfanuméricos em ordem e os destinos distintos dos links. Omita `--paginas` para aceitar qualquer total. A opção `--mostrar-links` imprime os endereços divergentes, que podem incluir contatos pessoais. Uma divergência encerra o comando com erro. O verificador não abre sites nem confere a diagramação. Revise cada página do PDF antes do envio.
