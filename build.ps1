param([string]$Destination = (Join-Path $PSScriptRoot '发布'))
$ErrorActionPreference='Stop'
$framework=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$references=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { '/reference:'+(Join-Path $framework "WPF/$_.dll") }
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$siteRoot=Join-Path $PSScriptRoot 'docs'
if (!(Test-Path -LiteralPath $siteRoot)) { $siteRoot=Join-Path $PSScriptRoot '网站' }
$platformLayouts=Join-Path $siteRoot 'keyboard-templates.xml'
$executable=Join-Path (Resolve-Path -LiteralPath $Destination) '键鼠搭子.exe'
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
    & (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 /optimize+ "/out:$executable" @references /reference:System.Xaml.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /win32manifest:pet.manifest /win32icon:pet.ico /resource:pet.ico,pet.ico /reference:System.Xml.Linq.dll /reference:System.IO.Compression.dll /reference:System.Web.Extensions.dll /resource:Settings.xaml,Settings.xaml /resource:layouts.xml,layouts.xml "/resource:$platformLayouts,platform-layouts.xml" /resource:characters.png,characters.png /resource:skin-icons.png,skin-icons.png /resource:body.png,body.png /resource:paw.png,paw.png /resource:mouse.png,mouse.png /resource:radio.png,radio.png /resource:camera.png,camera.png /resource:octopus.png,octopus.png "/resource:$siteRoot/art/shoulder-hardware.png,shoulder-hardware.png" "/resource:$siteRoot/art/mechanical-body-parts.png,mechanical-body-parts.png" /resource:box-hardware.bin,box-hardware.bin AppInfo.cs ReleaseUpdate.cs UpdateInstall.cs LoginStartup.cs LoginStartupCheck.cs Preferences.cs PetSettings.cs TrayMenu.cs Animal.cs MechanicalMotion.cs MechanicalCharacter.cs MechanicalBody.cs Expressions.cs BoxAppearance.cs BoxBehavior.cs BoxMotion.cs BoxBehaviorCheck.cs Keyboard.cs ControlAltRecovery.cs DeviceInput.cs MouseWheel.cs MouseGrip.cs OctopusAssist.cs OctopusActivity.cs OctopusAttention.cs OctopusIdle.cs OctopusKeys.cs OctopusArt.cs PetScene.cs PetScene.Octopus.cs PetScene.KeyFeedback.cs OctopusDrag.cs OctopusDragPreview.cs Program.cs Check.cs
    if ($LASTEXITCODE -ne 0) {throw '桌宠编译失败'}
} finally {Pop-Location}
Write-Output $executable
