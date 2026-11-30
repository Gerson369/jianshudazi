param([string]$Destination = (Join-Path $PSScriptRoot '发布'))
$ErrorActionPreference='Stop'
$framework=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$references=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { '/reference:'+(Join-Path $framework "WPF/$_.dll") }
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$platformLayouts=Join-Path $PSScriptRoot 'docs/keyboard-templates.xml'
if (!(Test-Path -LiteralPath $platformLayouts)) {
    $platformLayouts=Join-Path $PSScriptRoot '网站/keyboard-templates.xml'
}
$executable=Join-Path (Resolve-Path -LiteralPath $Destination) '键鼠搭子.exe'
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
    & (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 /optimize+ "/out:$executable" @references /reference:System.Xaml.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /win32manifest:pet.manifest /win32icon:pet.ico /resource:pet.ico,pet.ico /reference:System.Xml.Linq.dll /reference:System.IO.Compression.dll /reference:System.Web.Extensions.dll /resource:Settings.xaml,Settings.xaml /resource:layouts.xml,layouts.xml "/resource:$platformLayouts,platform-layouts.xml" /resource:characters.png,characters.png /resource:body.png,body.png /resource:paw.png,paw.png /resource:mouse.png,mouse.png /resource:box-hardware.bin,box-hardware.bin AppInfo.cs ReleaseUpdate.cs UpdateInstall.cs LoginStartup.cs LoginStartupCheck.cs Preferences.cs PetSettings.cs TrayMenu.cs Animal.cs Expressions.cs BoxAppearance.cs BoxBehavior.cs BoxMotion.cs BoxBehaviorCheck.cs Keyboard.cs DeviceInput.cs MouseWheel.cs MouseGrip.cs PetScene.cs Program.cs Check.cs
    if ($LASTEXITCODE -ne 0) {throw '桌宠编译失败'}
} finally {Pop-Location}
Write-Output $executable
