# Builds NewComicsDay.exe with the C# compiler that ships with Windows.
param([string]$Out = "$PSScriptRoot\NewComicsDay.exe", [string]$Define = '')

$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$options = @(
    '/nologo', '/target:winexe', '/optimize+', '/codepage:65001', "/out:$Out"
    "/win32icon:$PSScriptRoot\app.ico", "/win32manifest:$PSScriptRoot\app.manifest"
    "/resource:$PSScriptRoot\MainWindow.xaml,MainWindow.xaml", "/resource:$PSScriptRoot\app.ico,app.ico"
    "/r:$fx\WPF\PresentationCore.dll", "/r:$fx\WPF\PresentationFramework.dll", "/r:$fx\WPF\WindowsBase.dll"
    "/r:$fx\System.Xaml.dll", "/r:$fx\System.Net.Http.dll"
)
if ($Define) { $options += "/define:$Define" }
& "$fx\csc.exe" @options "$PSScriptRoot\Program.cs" "$PSScriptRoot\ReleasePage.cs"
if ($LASTEXITCODE) { throw 'Build failed.' }
"Built $Out"
