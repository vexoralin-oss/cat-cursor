# Run on Windows with the .NET SDK and .NET Framework 4.8.
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'CatCursor.csproj'
$build = Join-Path $PSScriptRoot 'bin/Release/net48'
$exe = Join-Path $build 'Cat Cursor.exe'
$out = New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot 'out')
$icon = Join-Path $out.FullName 'Tinsley.ico'
$zip = Join-Path $out.FullName 'Tinsley-Cursor-Windows.zip'

dotnet build $project -c Release -nologo -v q
if ($LASTEXITCODE) { throw 'Initial build failed' }
$proc = Start-Process -FilePath $exe -ArgumentList '--icon', ('"' + $icon + '"') -WindowStyle Hidden -Wait -PassThru
if ($proc.ExitCode) { throw 'Could not generate the Tinsley icon' }
dotnet build $project -c Release -nologo -v q --no-restore -t:Rebuild "-p:ApplicationIcon=$icon"
if ($LASTEXITCODE) { throw 'Build with icon failed' }

# Write a BOM so even older versions of Notepad read the Chinese text as UTF-8.
$readme = Join-Path $out.FullName 'Readme.txt'
$text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Tinsley-Windows.txt'))
[IO.File]::WriteAllText($readme, $text, [Text.UTF8Encoding]::new($true))
Compress-Archive -LiteralPath $exe, "$exe.config", $readme -DestinationPath $zip -Force
Get-FileHash -LiteralPath $zip -Algorithm SHA256
