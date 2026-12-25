param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
  $fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
  $meta = "$env:windir\System32\WinMetadata"
  $refs = @('System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime','System.ObjectModel','System.Collections','System.Threading.Tasks','System.Drawing','System.Windows.Forms','System.Management','System.Web.Extensions','System.Xaml','WPF\WindowsBase','WPF\PresentationFramework','WPF\PresentationCore') | ForEach-Object { "/r:$fx\$_.dll" }
  $refs += @('Foundation','Storage','Media','Graphics','Globalization') | ForEach-Object { "/r:$meta\Windows.$_.winmd" }
  New-Item -ItemType Directory -Path bin -Force | Out-Null
  $opts = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/langversion:5','/resource:src\Island.xaml,Island.xaml')
  if(Test-Path src\island.ico){$opts+='/win32icon:src\island.ico'}
  & "$fx\csc.exe" @opts @refs /target:winexe /out:bin\FocusIsland.exe src\*.cs
  if ($LASTEXITCODE) { throw 'App build failed' }
  if ($Test) {
    & "$fx\csc.exe" @opts @refs /define:TEST /target:exe /out:bin\Tests.exe /main:Tests src\*.cs tests\*.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\bin\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
  }
} finally { Pop-Location }
