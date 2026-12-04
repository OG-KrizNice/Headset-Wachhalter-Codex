$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$dist=Join-Path $root 'dist'
$null=New-Item -ItemType Directory -Path $dist -Force
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe=Join-Path $dist 'Headset-Wachhalter.exe'
& $compiler /nologo /target:winexe /optimize+ /r:Microsoft.CSharp.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll "/out:$exe" (Join-Path $root 'Headset-Wachhalter.cs') (Join-Path $root 'Updates.cs')
if($LASTEXITCODE -ne 0){throw "Compiler exit $LASTEXITCODE"}