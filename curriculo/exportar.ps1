# Converte o DOCX em PDF no Word para Windows, preservando links e marcadores.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Documento,
    [Parameter(Mandatory)][string]$Destino
)
$ErrorActionPreference = 'Stop'
$origem = (Resolve-Path -LiteralPath $Documento).ProviderPath
$pdf = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destino)
if ([IO.Path]::GetExtension($origem) -ne '.docx' -or [IO.Path]::GetExtension($pdf) -ne '.pdf') {
    throw 'Use uma entrada DOCX e uma saída PDF.'
}
if (Test-Path -LiteralPath $pdf) { throw 'A saída já existe.' }
if (-not (Test-Path -LiteralPath (Split-Path -Parent $pdf) -PathType Container)) {
    throw 'A pasta de destino precisa existir.'
}
# Cria uma instância separada e abre somente a cópia indicada, em modo de leitura.
$wordApp = New-Object -ComObject Word.Application
$doc = $null
try {
    $wordApp.Visible = $false
    $wordApp.DisplayAlerts = 0
    $wordApp.AutomationSecurity = 3
    $doc = $wordApp.Documents.Open($origem, $false, $true, $false)
    $doc.Repaginate()
    # 17 = PDF. Exporta o texto final, sem revisões nem propriedades do documento.
    $doc.ExportAsFixedFormat($pdf, 17, $false, 0, 0, 1, 1, 0, $false, $false, 1, $true)
    Write-Output ("Páginas no Word: {0}" -f $doc.ComputeStatistics(2))
} finally {
    if ($null -ne $doc) {
        $doc.Close(0)
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($doc)
    }
    $wordApp.Quit(0)
    [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($wordApp)
}
