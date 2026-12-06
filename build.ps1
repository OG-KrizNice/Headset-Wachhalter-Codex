param([switch]$ThemePreview,[string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$dist=$OutputDirectory
$null=New-Item -ItemType Directory -Path $dist -Force
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe=Join-Path $dist 'Headset-Wachhalter.exe'
$defs=@();if($ThemePreview){$defs=@('/define:THEME_PREVIEW')}
& $compiler @defs /nologo /target:winexe /optimize+ ("/win32icon:"+(Join-Path $root 'Headset-Wachhalter.ico')) ("/resource:"+(Join-Path $root "Canva-Themes-Katalog.json")+",Canva-Themes-Katalog.json") /r:Microsoft.CSharp.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll "/out:$exe" (Join-Path $root 'Headset-Wachhalter.cs') (Join-Path $root 'Updates.cs') (Join-Path $root 'SharedThemes.cs') (Join-Path $root 'UserUi.cs')
if($LASTEXITCODE -ne 0){throw "Compiler exit $LASTEXITCODE"}