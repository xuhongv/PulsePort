[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$WindowTest
)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
$previousWindowTest = $env:PULSEPORT_WINDOW_TEST
try {
    $sdk = dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 8 } | Select-Object -Last 1
    if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw 'Install .NET SDK 8 or newer.' }
    $csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $refs = 'mscorlib', 'System', 'System.Core', 'System.Xml', 'System.Xaml',
        'System.Web.Extensions', 'WPF\WindowsBase', 'WPF\PresentationCore',
        'WPF\PresentationFramework' | ForEach-Object { "/r:$fw\$_.dll" }

    $src = 'src\PulsePort'
    $files = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
    New-Item -ItemType Directory -Force -Path bin | Out-Null
    $options = @('/target:winexe', '/out:bin\PulsePort.exe')
    if ($Test -or $WindowTest) {
        $options = @('/target:exe', '/define:TEST', '/out:bin\Tests.exe')
        $files += 'tests\Tests.cs'
        if ($WindowTest) { $env:PULSEPORT_WINDOW_TEST = '1' }
    }
    $resources = @("/win32manifest:$src\app.manifest", "/win32icon:$src\PulsePort.ico", "/resource:$src\Theme.xaml,Theme.xaml")
    dotnet $csc /nologo /nostdlib /langversion:latest /utf8output /codepage:65001 /optimize+ /deterministic @resources @refs @options @files
    if ($LASTEXITCODE) { throw 'Build failed.' }

    if ($Test -or $WindowTest) {
        & .\bin\Tests.exe
        if ($LASTEXITCODE) { throw 'Tests failed.' }
    } else {
        Write-Output "Built $PSScriptRoot\bin\PulsePort.exe"
    }
} finally {
    $env:PULSEPORT_WINDOW_TEST = $previousWindowTest
    Pop-Location
}
