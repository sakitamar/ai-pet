# Build one or both pets into dist\.   powershell -ExecutionPolicy Bypass -File build.ps1 [-Pet gpt|gemini|all]
# Needs a .NET SDK (6 or newer) for its C# compiler, and the .NET Framework 4.8 that ships with Windows.
# The WebView2 SDK is downloaded once from nuget.org into build\ ; -WebView2Dir uses an unpacked copy instead.
param([ValidateSet('gpt','gemini','all')][string]$Pet = 'all', [string]$WebView2Dir, [string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"

$sdk = & $Dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]$') { throw 'No .NET SDK found. Install one from https://dotnet.microsoft.com/download' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"

if (-not $WebView2Dir) {
  $v = '1.0.3537.50'
  $WebView2Dir = Join-Path $root "build\webview2-$v"
  if (-not (Test-Path "$WebView2Dir\lib\net462\Microsoft.Web.WebView2.Core.dll")) {
    New-Item -ItemType Directory -Force "$root\build" | Out-Null
    $zip = "$root\build\webview2.zip"
    [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$v/microsoft.web.webview2.$v.nupkg" -OutFile $zip -UseBasicParsing
    Expand-Archive $zip $WebView2Dir -Force
  }
}
# NuGet layout, or a flat folder that already holds the three DLLs, runtimes\ and the two licence texts
$lib = if (Test-Path "$WebView2Dir\lib\net462") { "$WebView2Dir\lib\net462" } else { $WebView2Dir }
$lic = @{}
foreach ($n in 'LICENSE','NOTICE') {
  $lic[$n] = "$WebView2Dir\$n.txt", "$WebView2Dir\WebView2-$n.txt" | Where-Object { Test-Path $_ } | Select-Object -First 1
  if (-not $lic[$n]) { throw "WebView2 $n text not found in $WebView2Dir" }
}
$wv = 'Core','Wpf','WinForms' | ForEach-Object { "$lib\Microsoft.Web.WebView2.$_.dll" }

$names = if ($Pet -eq 'all') { 'gpt','gemini' } else { ,$Pet }
foreach ($n in $names) {
  $name = "$n-pet"; $src = "$root\$name"; $out = "$root\dist\$name"; $obj = "$root\build\$name"
  if (Test-Path $out) { Remove-Item $out -Recurse -Force }
  New-Item -ItemType Directory -Force $out, $obj | Out-Null
  $ver = (Get-Content "$src\VERSION" -Raw).Trim()
  @"
[assembly: System.Reflection.AssemblyTitle("$name")]
[assembly: System.Reflection.AssemblyProduct("$name")]
[assembly: System.Reflection.AssemblyVersion("$ver.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
"@ | Set-Content "$obj\AssemblyInfo.cs" -Encoding UTF8
  $rsp = @('-nologo','-nostdlib+','-target:winexe','-platform:anycpu','-optimize+','-deterministic+','-debug-','-unsafe+','-langversion:latest','-utf8output','-nowarn:1701,1702',
    "-pathmap:`"$root`"=.", "-out:`"$out\$name.exe`"", "-win32icon:`"$src\AppIcon.ico`"", "-win32manifest:`"$src\app.manifest`"")
  foreach ($d in 'mscorlib','System','System.Core','System.Xaml','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.Net.Http','System.Management','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp','System.Runtime','System.Xml','System.Xml.Linq','System.Data','netstandard') {
    if (Test-Path "$fw\$d.dll") { $rsp += "-r:`"$fw\$d.dll`"" } }
  foreach ($d in 'PresentationCore','PresentationFramework','WindowsBase','UIAutomationProvider','UIAutomationTypes') { $rsp += "-r:`"$fw\WPF\$d.dll`"" }
  foreach ($d in $wv) { $rsp += "-r:`"$d`"" }
  $rsp += "`"$obj\AssemblyInfo.cs`""
  Get-ChildItem "$src\src\*.cs" | ForEach-Object { $rsp += "`"$($_.FullName)`"" }
  $rsp | Set-Content "$obj\build.rsp" -Encoding UTF8
  & $Dotnet $csc -noconfig "@$obj\build.rsp"
  if ($LASTEXITCODE) { throw "compile failed: $name" }

  Copy-Item $wv $out
  foreach ($a in 'win-x64','win-x86','win-arm64') {
    New-Item -ItemType Directory -Force "$out\runtimes\$a\native" | Out-Null
    Copy-Item "$WebView2Dir\runtimes\$a\native\WebView2Loader.dll" "$out\runtimes\$a\native\"
  }
  foreach ($k in $lic.Keys) { Copy-Item $lic[$k] "$out\WebView2-$k.txt" }
  Copy-Item "$src\web", "$src\characters" $out -Recurse
  Copy-Item "$src\AppIcon.ico", "$src\VERSION", "$root\LICENSE", "$root\NOTICE.md", "$root\autostart.ps1" $out
  Copy-Item "$root\licenses" $out -Recurse
  Copy-Item "$src\App.config" "$out\$name.exe.config"
  New-Item -ItemType File "$out\codex-mode" | Out-Null   # turns on the follow-the-client mode of the shared code
  "built $out"
}
