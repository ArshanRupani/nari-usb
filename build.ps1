[CmdletBinding()]
param([switch]$Test)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Install .NET Framework 4.8 on x64 Windows.' }
    New-Item -ItemType Directory -Path out -Force | Out-Null
    $common = @('/nologo', '/platform:x64', '/optimize+', '/codepage:65001',
        '/reference:System.ServiceProcess.dll', '/resource:Source\Kemar48.bin,Nari.Kemar48')
    $sources = @(Get-ChildItem -Path Source\*.cs -File | ForEach-Object { $_.FullName })
    & $compiler @common /target:winexe /out:out\NariUSB.exe @sources
    if ($LASTEXITCODE) { throw 'Application build failed.' }
    Copy-Item -LiteralPath LICENSE,THIRD_PARTY.md -Destination out -Force
    Write-Host 'Built out\NariUSB.exe'
    if ($Test) {
        foreach ($name in 'CheckInputs','Test71','CheckRoom','CheckLink','CheckPresets','ProfileTest') {
            $units = $sources
            if ($name -eq 'ProfileTest') {
                # Replace the HID implementation with the in-memory test double.
                $units = @($sources | Where-Object { (Split-Path $_ -Leaf) -ne 'Headset.cs' })
            }
            $entry = if ($name -eq 'CheckRoom') { 'ValidateRoom' } else { $name }
            $exe = "out\$name.exe"
            & $compiler @common /target:exe "/main:$entry" "/out:$exe" /define:SIMULATED_HEADSET @units "Tests\$name.cs"
            if ($LASTEXITCODE) { throw "Compilation failed for $name." }
            & ".\$exe"
            if ($LASTEXITCODE) { throw "$name failed with code $LASTEXITCODE." }
        }
    }
} finally {
    Pop-Location
}
