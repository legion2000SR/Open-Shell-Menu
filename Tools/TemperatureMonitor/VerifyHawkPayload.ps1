$ErrorActionPreference = 'Stop'
# Verify the embedded driver in the exact pinned NuGet package. The published
# single-file host independently checks that same resource is present.
$packages = $env:NUGET_PACKAGES
if (-not $packages) { $packages = Join-Path $env:USERPROFILE '.nuget/packages' }
$assemblyPath = Join-Path $packages 'blacksharp.driver/1.0.1/lib/net8.0/BlackSharp.Driver.dll'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $assemblyPath).Path)
$resource = $assembly.GetManifestResourceStream('HAWK.sys.gz')
if ($null -eq $resource) { throw 'Missing embedded HAWK resource' }
$directory = Join-Path $env:RUNNER_TEMP ('hawkpkg-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $directory | Out-Null
$path = Join-Path $directory 'HAWK.sys'
try {
    $gzip = [IO.Compression.GZipStream]::new($resource, [IO.Compression.CompressionMode]::Decompress)
    try {
        $file = [IO.File]::Create($path)
        try { $gzip.CopyTo($file) } finally { $file.Dispose() }
    } finally { $gzip.Dispose() }
    $signature = Get-AuthenticodeSignature -LiteralPath $path
    if ($signature.Status -ne 'Valid') {
        throw "Embedded HAWK driver signature verification failed: $($signature.Status)"
    }
    Write-Host "HAWK signature verified: $($signature.SignerCertificate.Subject)"
} finally {
    $resource.Dispose()
    Remove-Item -LiteralPath $directory -Recurse -Force
}
