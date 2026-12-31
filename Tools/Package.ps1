param([ValidateSet('Win64','Source')] [string]$Kind='Win64',[string]$Output='Releases')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=Split-Path $PSScriptRoot
$dir=[IO.Path]::GetFullPath((Join-Path $root $Output))
[IO.Directory]::CreateDirectory($dir)|Out-Null
$base="SubwayRun-1.0.0-$Kind"
$archive=Join-Path $dir "$base.zip"
if(Test-Path -LiteralPath $archive){throw 'Output exists. Select a new -Output directory.'}
$files=@{}
if($Kind -eq 'Win64'){
    $build=Join-Path $root 'Builds\Windows'
    foreach($item in Get-ChildItem -LiteralPath $build -File -Recurse){
        $rel=$item.FullName.Substring($build.Length+1)
        if($rel -match 'DontShip|DoNotShip|\.pdb$|\.log$|^metro-|^Preview\\'){continue}
        $files[$rel]=$item.FullName
    }
    foreach($required in 'SubwayRun.exe','UnityPlayer.dll','SubwayRun_Data\Managed\Assembly-CSharp.dll'){
        if(!$files.ContainsKey($required)){throw "Missing $required"}
    }
    $files['README.txt']=Join-Path $root 'Docs\Release\README.txt'
}else{
    foreach($folder in 'Assets','ProjectSettings','Packages','Tools','Docs\Release'){
        foreach($item in Get-ChildItem -LiteralPath (Join-Path $root $folder) -File -Recurse -Force){
            $files[$item.FullName.Substring($root.Length+1)]=$item.FullName
        }
    }
    $files['.gitignore']=Join-Path $root '.gitignore'
}
$zip=[IO.Compression.ZipFile]::Open($archive,'Create')
try{
    foreach($rel in $files.Keys|Sort-Object){
        $entry="$base/"+$rel.Replace('\','/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$files[$rel],$entry,'Optimal')|Out-Null
    }
}finally{$zip.Dispose()}
$zip=[IO.Compression.ZipFile]::OpenRead($archive)
try{
    if($zip.Entries.Count -ne $files.Count){throw 'Wrong file count'}
    foreach($entry in $zip.Entries){
        $rel=$entry.FullName.Substring($base.Length+1).Replace('/','\')
        $stream=$entry.Open()
        try{$actual=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash}finally{$stream.Dispose()}
        if($actual -ne (Get-FileHash -LiteralPath $files[$rel] -Algorithm SHA256).Hash){throw "File mismatch $rel"}
    }
}finally{$zip.Dispose()}
Write-Output "$Kind verified $($files.Count) files"
Get-FileHash -LiteralPath $archive -Algorithm SHA256
