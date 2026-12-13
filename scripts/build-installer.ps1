param(
    [ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')]
    [string]$Version = '1.2.0'
)
$ErrorActionPreference = 'Stop'
$v = [version]$Version
if ($v.Major -gt 255 -or $v.Minor -gt 255 -or $v.Build -gt 65535) {
    throw 'Versao fora do intervalo MSI (255.255.65535).'
}
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'artifacts'
$payload = Join-Path $out ('staging-' + [guid]::NewGuid())
Push-Location $root
try {
    foreach ($project in 'src/NitroTray/NitroTray.csproj','tools/NitroKey/NitroKey.csproj') {
        dotnet publish $project -c Release -r win-x64 --self-contained true `
            "-p:Version=$Version" -p:DebugType=None -p:DebugSymbols=false -o $payload
        if ($LASTEXITCODE) { throw "Falha ao publicar $project" }
    }
    dotnet build installer/NitroTray.wixproj -c Release "-p:ReleaseVersion=$Version" `
        "-p:Payload=$payload" -o $out
    if ($LASTEXITCODE) { throw 'Falha ao gerar o MSI.' }
    $msi = Join-Path $out "NitroTray-$Version-win-x64.msi"
    if (-not (Test-Path -LiteralPath $msi)) {
        $built = Get-ChildItem -LiteralPath $out -Filter "NitroTray-$Version-win-x64.msi" -Recurse |
            Select-Object -First 1
        if (-not $built) { throw "MSI não encontrado em $out." }
        Move-Item -LiteralPath $built.FullName -Destination $msi -Force
        Remove-Item -LiteralPath (Split-Path $built.FullName -Parent) -Recurse -Force
    }
    $hash = (Get-FileHash -LiteralPath $msi -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$msi.sha256" -Encoding ascii -Value "$hash  $([IO.Path]::GetFileName($msi))"
    Write-Output $msi
} finally {
    if (Test-Path -LiteralPath $payload) { Remove-Item -LiteralPath $payload -Recurse -Force }
    Pop-Location
}
