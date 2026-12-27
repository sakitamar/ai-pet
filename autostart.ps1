# Run from a built pet's folder: makes the pet open and close together with its client.  -Remove undoes it.
param([switch]$Remove)
$exe = Get-ChildItem $PSScriptRoot -Filter '*-pet.exe' | Select-Object -First 1
if (-not $exe) { throw 'Put this script next to gpt-pet.exe or gemini-pet.exe' }
$link = Join-Path ([Environment]::GetFolderPath('Startup')) "$($exe.BaseName) watch.lnk"
if ($Remove) { if (Test-Path $link) { Remove-Item $link }; "removed $link"; return }
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$s.TargetPath = $exe.FullName; $s.Arguments = '--watch-codex'; $s.WorkingDirectory = $PSScriptRoot; $s.Save()
explorer.exe $link
"added $link"
