[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$certificateDirectory = Join-Path $repositoryRoot '.certs'
$certificatePath = Join-Path $certificateDirectory 'spotify-manager.pem'
$privateKeyPath = Join-Path $certificateDirectory 'spotify-manager.key'

New-Item -ItemType Directory -Path $certificateDirectory -Force | Out-Null

Remove-Item -LiteralPath $certificatePath -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $privateKeyPath -Force -ErrorAction SilentlyContinue

dotnet dev-certs https --export-path $certificatePath --format Pem --no-password
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $certificatePath) -or -not (Test-Path -LiteralPath $privateKeyPath)) {
    throw 'Unable to export the HTTPS developer certificate for the web container.'
}

if ($env:OS -eq 'Windows_NT') {
    Import-Certificate -FilePath $certificatePath -CertStoreLocation 'Cert:\CurrentUser\Root' | Out-Null
} else {
    dotnet dev-certs https --trust
    if ($LASTEXITCODE -ne 0) {
        throw 'Unable to trust the ASP.NET HTTPS developer certificate.'
    }
}

dotnet dev-certs https --check --trust
if ($LASTEXITCODE -ne 0) {
    throw 'The ASP.NET HTTPS developer certificate exists but is not trusted.'
}

Write-Host 'Local HTTPS is ready.'
Write-Host 'Spotify redirect URI: https://localhost:4900/api/v1/auth/spotify/callback'

$environmentPath = Join-Path $repositoryRoot '.env'
if (Test-Path -LiteralPath $environmentPath) {
    $redirectLine = Get-Content -LiteralPath $environmentPath |
        Where-Object { $_ -match '^SPOTIFY_REDIRECT_URI=' } |
        Select-Object -First 1
    if ($redirectLine -match '^SPOTIFY_REDIRECT_URI=http://') {
        Write-Warning 'Update SPOTIFY_REDIRECT_URI in .env to the HTTPS URI shown above.'
    }
}
