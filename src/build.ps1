$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = $PSScriptRoot
$root = Split-Path -Parent $src
$out = Join-Path $root '课伴.exe'

$args = @(
  '/nologo',
  '/target:winexe',
  '/platform:x64',
  '/optimize+',
  '/utf8output',
  "/out:$out",
  "/win32icon:$src\app.ico",
  "/r:System.dll",
  "/r:System.Core.dll",
  "/r:System.Drawing.dll",
  "/r:System.Windows.Forms.dll",
  "/r:System.Web.Extensions.dll",
  "/r:System.Security.dll",
  "/r:System.Net.Http.dll",
  "/r:$root\Microsoft.Web.WebView2.Core.dll",
  "/r:$root\Microsoft.Web.WebView2.WinForms.dll",
  "$src\Program.cs",
  "$src\Models.cs",
  "$src\DeepSeekClient.cs",
  "$src\ChaoxingScripts.cs",
  "$src\DashboardHtml.cs",
  "$src\MainForm.cs"
)

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
Write-Host "BUILD SUCCESS -> $out ($((Get-Item $out).Length) bytes)"
