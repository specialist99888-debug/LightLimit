param(
    [Parameter(Mandatory)] [string] $Compiler,
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Player
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a semantic version' }
$compilerPath = (Resolve-Path -LiteralPath $Compiler).Path
$payload = (Resolve-Path -LiteralPath $Player).Path
if (!(Test-Path -LiteralPath (Join-Path $payload 'LightLimit.exe'))) { throw 'Windows player missing' }
$root = Split-Path $PSScriptRoot
$manifest = Join-Path $root 'Artifacts\windows-uninstall.nsh'
[void][IO.Directory]::CreateDirectory((Split-Path $manifest))
$contents = @(
    foreach ($item in (Get-ChildItem -LiteralPath $payload -Recurse -File)) {
        'Delete "$INSTDIR\' + $item.FullName.Substring($payload.Length + 1) + '"'
    }
    foreach ($item in (Get-ChildItem -LiteralPath $payload -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending)) {
        'RMDir "$INSTDIR\' + $item.FullName.Substring($payload.Length + 1) + '"'
    }
)
[IO.File]::WriteAllLines($manifest,$contents,[Text.UTF8Encoding]::new($true))
$output = Join-Path $root 'Builds\LightLimit-Windows-x64.exe'
& $compilerPath /INPUTCHARSET UTF8 "/DVERSION=$Version" "/DPAYLOAD=$payload" "/DOUTPUT_EXE=$output" "/DREMOVE_LIST=$manifest" (Join-Path $PSScriptRoot 'LightLimit.nsi')
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' }
