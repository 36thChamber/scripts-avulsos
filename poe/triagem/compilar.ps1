# Compila o Prisma com o .NET Framework do Windows, sem SDK ou pacotes.
# O XAML fica embutido. Depois de compilar, basta copiar o executável.
[CmdletBinding()]
param([switch]$Testar, [switch]$Previas)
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
        "/reference:$framework\WPF\PresentationCore.dll", "/reference:$framework\WPF\PresentationFramework.dll",
        "/reference:$framework\WPF\WindowsBase.dll",
        '/resource:Prisma.xaml,Prisma.xaml', '/resource:Aviso.xaml,Aviso.xaml',
        'Prisma.cs', 'Windows.cs', 'Motor.cs', 'Trade.cs'
    )
    if ($Testar -or $Previas) {
        & $compiler /target:exe /main:Triagem.Testes /out:bin\PrismaTests.exe @common MotorTests.cs TradeTests.cs Testes.cs
        if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes.' }
        if ($Previas) { & .\bin\PrismaTests.exe --previas }
        else { & .\bin\PrismaTests.exe }
        if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes.' }
    }
    & $compiler /target:winexe /win32icon:Prisma.ico /out:bin\Prisma.exe @common
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o Prisma. Feche a copia da pasta bin, se estiver aberta.' }
    Get-Item -LiteralPath .\bin\Prisma.exe | Select-Object FullName,Length
}
finally {
    Pop-Location
}
