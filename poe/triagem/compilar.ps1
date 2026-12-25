# Compila o Prisma com o .NET Framework do Windows, sem SDK ou pacotes.
# O XAML fica embutido. Depois de compilar, basta copiar o executável.
[CmdletBinding()]
param([switch]$Testar, [switch]$Previas, [switch]$Mercado)
$ErrorActionPreference = 'Stop'

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'O compilador do .NET Framework 4.8 para Windows x64 nao foi encontrado.'
}
Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path bin -Force | Out-Null
    $common = @(
        '/nologo', '/codepage:65001', '/optimize+', '/platform:x64',
        '/reference:System.Xaml.dll', '/reference:System.Windows.Forms.dll',
        '/reference:System.Drawing.dll', '/reference:System.Web.Extensions.dll',
        '/reference:System.IO.Compression.dll', '/reference:System.IO.Compression.FileSystem.dll',
        "/reference:$framework\WPF\PresentationCore.dll", "/reference:$framework\WPF\PresentationFramework.dll",
        "/reference:$framework\WPF\WindowsBase.dll",
        '/resource:Prisma.xaml,Prisma.xaml', '/resource:Aviso.xaml,Aviso.xaml',
        '/resource:Painel.xaml,Painel.xaml',
        '/resource:Bau.xaml,Bau.xaml', '/resource:aba-exemplo.json,aba-exemplo.json',
        'Aba.cs', 'Bau.cs', 'Lote.cs', 'ConversorAba.cs', 'Publica.cs',
        'Painel.cs', 'Marcacoes.cs', 'Cliques.cs', 'Controle.cs',
        'Prisma.cs', 'Windows.cs', 'Motor.cs', 'Trade.cs', 'Perfis.cs', 'Afixos.cs',
        'Atributos.cs', 'Catalogo.cs', 'Vizinhos.cs', 'Fontes.cs', 'Mercado.cs'
    )
    if ($Testar -or $Previas -or $Mercado) {
        $tests = @('MotorTests.cs','TradeTests.cs','Testes.cs','CatalogoTests.cs','AtributosTests.cs',
            'MercadoTests.cs','PerfisTests.cs','AfixosTests.cs','CraftTests.cs','MarcacoesTests.cs',
            'CliquesTests.cs','ControleTests.cs','AbaTests.cs','ConversorAbaTests.cs','PublicaTests.cs','LoteTests.cs')
        & $compiler /target:exe /main:Triagem.Testes /out:bin\PrismaTests.exe @common @tests
        if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes.' }
        $options = @()
        if ($Previas) { $options += '--previas' }
        if ($Mercado) { $options += '--mercado' }
        & .\bin\PrismaTests.exe @options
        if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes.' }
    }
    & $compiler /target:winexe /win32icon:Prisma.ico /out:bin\Prisma.exe @common
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o Prisma. Feche a copia da pasta bin, se estiver aberta.' }
    Get-Item -LiteralPath .\bin\Prisma.exe | Select-Object FullName,Length
}
finally {
    Pop-Location
}
