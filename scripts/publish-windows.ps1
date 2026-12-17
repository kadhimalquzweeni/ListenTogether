$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    dotnet restore ListenTogether.slnx
    dotnet test ListenTogether.slnx --configuration Release
    dotnet publish ListenTogether.App/ListenTogether.App.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --output artifacts/publish

    New-Item -ItemType Directory -Force artifacts/release | Out-Null
    Rename-Item artifacts/publish/ListenTogether.App.exe "Listen Together.exe"
    Compress-Archive -Path artifacts/publish/* -DestinationPath artifacts/release/Listen-Together-win-x64.zip -Force

    Write-Host "Created artifacts/release/Listen-Together-win-x64.zip"
}
finally {
    Pop-Location
}
