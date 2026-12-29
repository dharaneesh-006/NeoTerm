Remove-Module PSReadLine -ErrorAction SilentlyContinue
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
$global:NeoPosh = Join-Path $env:NEOTERM_HOME 'oh-my-posh.exe'
$global:NeoTheme = Join-Path $env:NEOTERM_HOME 'probua.minimal.omp.json'
$global:NeoColors = @{
    '38;2;255;221;134' = 'Yellow'
    '38;2;66;169;255' = 'Blue'
    '38;2;152;195;121' = 'Green'
    '38;2;209;105;113' = 'Red'
}
function global:prompt {
    $ok = $?
    $last = $global:LASTEXITCODE
    $exitStatus = if ($ok) { 0 } else { 1 }
    try {
        # Render only when PowerShell asks for a prompt. Avoid a background process.
        $lines = & $global:NeoPosh print primary --shell uni --config $global:NeoTheme --pwd $PWD.Path --status $exitStatus --terminal-width 90 2>$null
        if (!$lines -or $LASTEXITCODE -ne 0) { throw 'No prompt' }
        $rendered = ($lines -join [Environment]::NewLine).TrimEnd()
        $parts = [regex]::Split($rendered, '\x1b\[([0-9;]*)m')
        $color = 'Gray'
        for ($i = 0; $i -lt $parts.Length; $i++) {
            if ($i % 2) {
                $color = $global:NeoColors[$parts[$i]]
                if (!$color) { $color = 'Gray' }
            } elseif ($parts[$i]) {
                Write-Host -NoNewline -ForegroundColor $color -Object $parts[$i]
            }
        }
        return ' '
    } catch {
        return "PS $PWD> "
    } finally {
        $global:LASTEXITCODE = $last
    }
}
Clear-Host
