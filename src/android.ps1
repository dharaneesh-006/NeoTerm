param($sdk=$env:ANDROID_HOME)
$ErrorActionPreference='Stop'
$b="$sdk\build-tools\34.0.0"
$j="$sdk\platforms\android-34\android.jar"
$env:Path="$env:JAVA_HOME\bin;$env:Path"
function CheckExit {if ($LASTEXITCODE) {throw "Build failed $LASTEXITCODE"}}
New-Item -ItemType Directory -Force build\classes,outputs | Out-Null
if (!$env:NEOTERM_SIGN_PASS) {
    if (Test-Path build\local.p12) {throw 'Set NEOTERM_SIGN_PASS to the password of your local signing key.'}
    throw 'Choose a local signing password with NEOTERM_SIGN_PASS before building.'
}
if (!(Test-Path build\local.p12)) {
 & "$env:JAVA_HOME\bin\keytool.exe" -genkeypair -keystore build\local.p12 -alias neo -storepass:env NEOTERM_SIGN_PASS -keyalg RSA -keysize 2048 -validity 7000 -dname 'CN=NeoTerm local build'
 CheckExit
}
& "$env:JAVA_HOME\bin\javac.exe" -g -encoding UTF-8 --release 8 -classpath $j -d build\classes "$PSScriptRoot\DisplayActivity.java"
CheckExit
Get-ChildItem build\classes -Recurse -Filter *.class | ForEach-Object {
 $enc=[Text.Encoding]::GetEncoding(28591)
 $data=$enc.GetString([IO.File]::ReadAllBytes($_.FullName)).Replace("MethodParameters","UnusedParameters")
 [IO.File]::WriteAllBytes($_.FullName,$enc.GetBytes($data))
}
& "$env:JAVA_HOME\bin\jar.exe" cf build\app.jar -C build\classes .
CheckExit
& "$env:JAVA_HOME\bin\java.exe" -cp "$b\lib\d8.jar" com.android.tools.r8.D8 --min-api 28 --lib $j --output build build\app.jar
CheckExit
& "$b\aapt.exe" package -f -S "$PSScriptRoot\res" -M "$PSScriptRoot\AndroidManifest.xml" -I $j -F build\base.apk
CheckExit
Push-Location build
try { & "$b\aapt.exe" add base.apk classes.dex; CheckExit } finally {Pop-Location}
& "$b\zipalign.exe" -f 4 build\base.apk build\aligned.apk
CheckExit
& "$env:JAVA_HOME\bin\java.exe" -jar "$b\lib\apksigner.jar" sign --ks build\local.p12 --ks-pass env:NEOTERM_SIGN_PASS --out outputs\NeoTerm-0.4.apk build\aligned.apk
CheckExit
& "$env:JAVA_HOME\bin\java.exe" -jar "$b\lib\apksigner.jar" verify --verbose outputs\NeoTerm-0.4.apk
CheckExit
