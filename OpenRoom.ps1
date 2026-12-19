$ErrorActionPreference='Stop'
$editor='G:\Unity\Editor\6000.7.1f1\Editor\Unity.exe'
if (!(Test-Path -LiteralPath $editor)) { throw "Unity Editor 6000.7.1f1 missing at $editor" }
$cache='G:\Unity\Cache\DontLookAway'
$env:UPM_CACHE_ROOT=Join-Path $cache 'UPM'
$env:TEMP=Join-Path $cache 'Temp'
$env:TMP=$env:TEMP
New-Item -Path $env:TEMP,$env:UPM_CACHE_ROOT -ItemType Directory -Force | Out-Null
$scene=Join-Path $PSScriptRoot 'Assets\Nocturne\Nocturne.unity'
Start-Process -FilePath $editor -ArgumentList "-projectPath `"$PSScriptRoot`" -openfile `"$scene`" -force-d3d11"
