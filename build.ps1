$ErrorActionPreference = 'Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$bin = Join-Path $PSScriptRoot 'pro.mira\CreditRing.exe'
& "$fx\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ "/out:$bin" /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" "$PSScriptRoot\src\CreditRing.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
