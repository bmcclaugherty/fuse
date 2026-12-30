param([switch]$Installer)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (Test-Path '.tools\dotnet\dotnet.exe') {
        $env:DOTNET_ROOT = (Resolve-Path '.tools\dotnet').Path
        $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
        $env:DOTNET_CLI_HOME = (Resolve-Path '.tools').Path
    }
    dotnet run --project Tests -c Release
    if ($LASTEXITCODE) { throw "Layout tests failed" }
    dotnet publish Fuse -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o dist
    if ($LASTEXITCODE) { throw "Publish failed" }
    if ($Installer) {
        if (!(Test-Path '.tools\wix\wix.exe')) {
            dotnet tool install wix --version 5.0.2 --tool-path .tools/wix
            if ($LASTEXITCODE) { throw "Cannot provision WiX" }
        }
        $env:DOTNET_ROLL_FORWARD = 'Major'
        $version = ([xml](Get-Content -Raw Fuse/Fuse.csproj)).Project.PropertyGroup.Version
        .\.tools\wix\wix.exe build Setup/Fuse.wxs -d "FuseVersion=$version" -arch x64 -o dist/Fuse-Setup.msi -intermediateFolder .tools/obj -pdbtype none
        if ($LASTEXITCODE) { throw "Installer build failed" }
    }
} finally { Pop-Location }
