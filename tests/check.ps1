$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$binary = Join-Path $root 'pro.mira\CreditRing.exe'
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($binary))
$ring = $assembly.GetType('CreditRing')
$parse = $ring.GetMethod('Parse',[Reflection.BindingFlags]'Static,NonPublic')
$ink = $ring.GetMethod('Ink',[Reflection.BindingFlags]'Static,NonPublic')
Add-Type -AssemblyName System.Web.Extensions
$serializer = New-Object Web.Script.Serialization.JavaScriptSerializer
function Test-QuotaValue([double]$used,[double]$budget,[int]$age=0){
    $raw = @{usage=@{ok=$true;source='relay-limits';capturedAt=[DateTime]::UtcNow.AddSeconds(-$age).ToString('o');windows=@(@{label='30d';used=$used;budget=$budget})}} | ConvertTo-Json -Depth 6
    $parse.Invoke($null,@($serializer.DeserializeObject($raw)))
}
foreach($p in @(0,5,10,20,50,75,100)){
    $sample=Test-QuotaValue (100-$p) 100
    if($sample.percent -ne $p -or $sample.left -ne ($p/100) -or $sample.total -ne 1){ throw "Invalid sample $p" }
}
if((Test-QuotaValue 151 100).left -ne 0 -or (Test-QuotaValue 0 0).percent -ne 0){ throw 'Bounds' }
if($null -ne (Test-QuotaValue 12 100 200)){throw 'Stale data'}
if($null -ne (Test-QuotaValue -1 100)){throw 'Invalid data'}
if((Test-QuotaValue 99.128 100).percent -ne 0.9){throw 'Rounding'}
foreach($dark in @($true,$false)){
    $colors=foreach($pct in @(10,20,50,100)){$ink.Invoke($null,@([double]$pct,$dark)).ToArgb()}
    if(($colors | Sort-Object -Unique).Count -ne 4){throw 'Color thresholds'}
}
'PASS: percentage, credit units, zero, stale and invalid samples, four color bands in both themes.'
