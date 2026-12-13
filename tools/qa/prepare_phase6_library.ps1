param([Parameter(Mandatory)][string]$ProjectZip,[Parameter(Mandatory)][string]$Phase5Zip,[Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
if(Test-Path -LiteralPath $Destination){throw 'Use an unused directory outside the repository'}
if((Get-FileHash -LiteralPath $ProjectZip).Hash -ne '632a83a1fb767bd28ef2618d71f03d44c75af785f3e4302086bc5f6dffc5559e'){throw 'Unexpected transfer package'}
if((Get-FileHash -LiteralPath $Phase5Zip).Hash -ne '625A4553EE2A4EBD3A0C3AC105AD0A440C3BDE29784985035431F31C3FE8B7A8'){throw 'Unexpected handoff package'}
$root=(New-Item -ItemType Directory -Path $Destination).FullName
$manifest=foreach($zip in $ProjectZip,$Phase5Zip){
    $archive=[IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach($entry in $archive.Entries){
            if($zip -eq $ProjectZip -and $entry.FullName -cmatch '^TERRACE Design Library/((?:interface-v2|1\.0)/[a-zA-Z0-9_.-]+)$'){$relative=$Matches[1]}
            elseif($zip -eq $Phase5Zip -and $entry.FullName -cmatch '^((?:05_ENVIRONMENT_ASSETS|06_STADIUM_RENDERER|07_CHARACTER_ASSETS)/[a-zA-Z0-9_.-]+\.(?:png|jpg|webp|svg))$'){$relative='phase5/'+$Matches[1]}
            else {continue}
            $file=Join-Path $root $relative
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$file)
            [pscustomobject]@{Path=$relative;SHA256=(Get-FileHash -LiteralPath $file).Hash;Source=[IO.Path]::GetFileName($zip);Eligibility='development-only';Release=$false}
        }
    }finally{$archive.Dispose()}
}
$index=Get-Content -LiteralPath (Join-Path $root 'interface-v2/index.json') -Raw | ConvertFrom-Json
$keys=@($index.PSObject.Properties)
if($keys.Count -ne 110){throw 'Unexpected art count'}
foreach($key in $keys){
    $match=@($manifest|Where-Object Path -eq ("interface-v2/"+$key.Name+".png"))
    if($match.Count -ne 1 -or $match[0].SHA256 -ne $key.Value){throw "Invalid art $($key.Name)"}
}
$manifest|Export-Csv (Join-Path $root 'eligibility.csv') -NoTypeInformation -Encoding UTF8
"Verified $($keys.Count) interface images. Set TERRACE_DEV_LIBRARY to $root for this development process."
