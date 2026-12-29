param([Parameter(Mandatory)] [string]$Wix, [Parameter(Mandatory)] [string]$Bin, [string]$Output="outputs")
$ErrorActionPreference="Stop"
$Bin=(Resolve-Path $Bin).Path
$Brand=(Resolve-Path "$PSScriptRoot\..\src").Path
New-Item -ItemType Directory -Force $Output|Out-Null
& "$Wix\candle.exe" -nologo -arch x64 "-dBin=$Bin" "-dBrand=$Brand" "-dArt=$PSScriptRoot" -out "$Output\NeoTerm.wixobj" "$PSScriptRoot\NeoTerm.wxs"
if($LASTEXITCODE){throw "WiX compile failed"}
& "$Wix\light.exe" -nologo -sval -ext WixUIExtension -ext WixUtilExtension -out "$Output\NeoTerm-Setup-0.4.0-x64.msi" "$Output\NeoTerm.wixobj"
if($LASTEXITCODE){throw "WiX link failed"}
