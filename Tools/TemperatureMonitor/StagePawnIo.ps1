param(
    [Parameter(Mandatory = $true)]
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'

# Official namazso PawnIO.Setup v2.2.0 release. The checksum is published
# on the release's GitHub asset as well as in its release metadata.
$uri = 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe'
$expectedHash = '1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032'
$expectedSize = 3410960
$destination = [IO.Path]::GetFullPath($OutputPath)
$folder = [IO.Path]::GetDirectoryName($destination)
New-Item -Path $folder -ItemType Directory -Force | Out-Null
$download = Join-Path $env:RUNNER_TEMP ('PawnIO-2.2.0-' + [guid]::NewGuid().ToString('N') + '.exe')

try {
    Invoke-WebRequest -Uri $uri -OutFile $download -MaximumRedirection 10
    if ((Get-Item -LiteralPath $download).Length -ne $expectedSize) {
        throw 'Official PawnIO setup payload has an unexpected size.'
    }
    $actualHash = (Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash
    if ($actualHash -ne $expectedHash) {
        throw "Official PawnIO setup hash mismatch: $actualHash"
    }

    # In addition to pinning the official release hash, ensure Windows trusts
    # the downloaded release's Authenticode signature before distributing it.
    $signature = Get-AuthenticodeSignature -LiteralPath $download
    if ($signature.Status -ne 'Valid') {
        throw "Official PawnIO setup signature validation failed: $($signature.Status)"
    }

    Copy-Item -LiteralPath $download -Destination $destination -Force
    $finalHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
    if ($finalHash -ne $expectedHash) {
        throw 'Staged PawnIO setup failed its final integrity check.'
    }
    Write-Host "Verified official PawnIO 2.2.0 payload: $destination"
}
finally {
    Remove-Item -LiteralPath $download -Force -ErrorAction SilentlyContinue
}
