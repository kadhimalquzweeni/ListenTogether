$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    dotnet restore ListenTogether.slnx
    dotnet test ListenTogether.slnx --configuration Release
    dotnet publish ListenTogether.Server/ListenTogether.Server.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --output artifacts/server

    $payloadRoot = Join-Path $root "artifacts/home-server-payload"
    New-Item -ItemType Directory -Force (Join-Path $payloadRoot "scripts/home-server") | Out-Null
    New-Item -ItemType Directory -Force (Join-Path $payloadRoot "deploy") | Out-Null
    New-Item -ItemType Directory -Force (Join-Path $payloadRoot "artifacts/server") | Out-Null
    Copy-Item "scripts/home-server/*.ps1" (Join-Path $payloadRoot "scripts/home-server") -Force
    Copy-Item "deploy/Caddyfile.windows" (Join-Path $payloadRoot "deploy/Caddyfile.windows") -Force
    Copy-Item "artifacts/server/ListenTogether.Server.exe" (Join-Path $payloadRoot "artifacts/server/ListenTogether.Server.exe") -Force
    Compress-Archive -Path (Join-Path $payloadRoot "*") -DestinationPath "artifacts/home-server-payload.zip" -Force

    dotnet publish ListenTogether.App/ListenTogether.App.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --output artifacts/publish

    New-Item -ItemType Directory -Force artifacts/release | Out-Null
    Rename-Item artifacts/publish/ListenTogether.App.exe "Listen Together.exe"
    Copy-Item "artifacts/publish/Listen Together.exe" "artifacts/release/Listen Together.exe" -Force

    Write-Host "Created artifacts/release/Listen Together.exe"
}
finally {
    Pop-Location
}
