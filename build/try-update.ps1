# On a Windows machine without Ideas Board: installs the newest published version, updates it to the new files, starts it.
param([Parameter(Mandatory)][string]$New, [Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$app = Join-Path $env:LOCALAPPDATA 'IdeasBoard'
function Installed { ([xml](Get-Content "$app\current\sq.version" -Raw)).package.metadata.version }
function Stop-App { Get-Process IdeasBoard -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 2 }
function Install($setup) {
    $p = Start-Process $setup '--silent' -PassThru
    if (-not $p.WaitForExit(120000)) { throw "$setup did not finish" }
    if ($p.ExitCode -ne 0) { throw "$setup ended with $($p.ExitCode)" }
    Stop-App
}
function Try-App {
    # Software drawing: this machine has no graphics card.
    Start-Process "$app\current\IdeasBoard.exe" '--software'
    Start-Sleep 12
    $p = Get-Process IdeasBoard -ErrorAction SilentlyContinue
    if (-not $p) { throw 'The app closed by itself after starting' }
    if (-not ($p | Where-Object MainWindowHandle -ne 0)) { throw 'The app runs but shows no window' }
    Write-Host "Version $(Installed) runs and shows its window"
    Stop-App
}

gh release download --repo $env:GITHUB_REPOSITORY --pattern IdeasBoard-Setup.exe --dir old
if ($LASTEXITCODE) { throw 'The published version could not be downloaded' }
Install (Resolve-Path old\IdeasBoard-Setup.exe)
$before = Installed
Write-Host "Installed the published version $before"

if ($before -ne $Version) {
    # The same steps as the Update button: find it in the list, check it, put it in place.
    $asset = (Get-Content "$New\releases.win.json" -Raw | ConvertFrom-Json).Assets | Where-Object { $_.Type -eq 'Full' -and $_.Version -eq $Version }
    if (-not $asset) { throw "Version $Version is not in releases.win.json" }
    $package = Resolve-Path (Join-Path $New $asset.FileName)
    if ((Get-FileHash $package -Algorithm SHA256).Hash -ne $asset.SHA256) { throw 'The package does not match releases.win.json' }
    $p = Start-Process "$app\Update.exe" @('--silent', 'apply', '--norestart', '--package', "`"$package`"") -PassThru
    if (-not $p.WaitForExit(120000)) { throw 'The update did not finish' }
    if ((Installed) -ne $Version) { throw "After the update it is still $(Installed)" }
    Write-Host "Updated from $before to $Version"
}
Try-App

# And the new installer by itself.
Start-Process "$app\Update.exe" '--silent uninstall' -Wait
Install (Resolve-Path "$New\IdeasBoard-Setup.exe")
if ((Installed) -ne $Version) { throw "The new installer installed $(Installed)" }
Try-App
