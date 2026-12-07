# 编译 定时播放.exe —— 不依赖 Visual Studio，只用 Windows 自带的 .NET Framework 4.0 编译器
# 用法：在仓库根目录执行  .\build.ps1

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
    $csc = Join-Path $fw 'csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) { throw '找不到 csc.exe，请确认已安装 .NET Framework 4.0 以上版本' }

$wpf = Join-Path $fw 'WPF'
foreach ($d in @('PresentationCore.dll', 'PresentationFramework.dll', 'WindowsBase.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $wpf $d))) { throw "缺少 $d，WPF 组件不可用" }
}

$xaml = Get-ChildItem -Path (Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Xaml') -Filter 'System.Xaml.dll' -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $xaml) { throw '找不到 System.Xaml.dll（GAC）' }

# csc 的 /out: 和 /win32icon: 不接受含空格或中文的路径
# （部分机器的 %TEMP% 本身就带空格/中文），因此固定用系统盘根目录下的纯 ASCII 临时目录
$tmp = Join-Path ($env:SystemDrive + '\') ('tp_build_' + [Guid]::NewGuid().ToString('N').Substring(0, 6))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'src\core.cs')   -Destination $tmp
Copy-Item -LiteralPath (Join-Path $root 'src\player.cs') -Destination $tmp
Copy-Item -LiteralPath (Join-Path $root 'src\ui.cs')     -Destination $tmp
Copy-Item -LiteralPath (Join-Path $root 'assets\app.ico') -Destination $tmp

$cscArgs = @(
    '/nologo'
    '/target:winexe'
    '/codepage:65001'
    '/optimize+'
    ('/out:' + (Join-Path $tmp 'out.exe'))
    ('/win32icon:' + (Join-Path $tmp 'app.ico'))
    '/r:System.dll'
    '/r:System.Core.dll'
    '/r:System.Drawing.dll'
    '/r:System.Windows.Forms.dll'
    ('/r:' + (Join-Path $wpf 'PresentationCore.dll'))
    ('/r:' + (Join-Path $wpf 'PresentationFramework.dll'))
    ('/r:' + (Join-Path $wpf 'WindowsBase.dll'))
    ('/r:' + $xaml.FullName)
    'core.cs'
    'player.cs'
    'ui.cs'
)

Push-Location $tmp
try {
    & $csc $cscArgs
    if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }
} finally {
    Pop-Location
}

$out = Join-Path $tmp 'out.exe'
if (-not (Test-Path -LiteralPath $out)) { throw '编译未产出 exe' }
Copy-Item -LiteralPath $out -Destination (Join-Path $root '定时播放.exe') -Force
Remove-Item -LiteralPath $tmp -Recurse -Force

$f = Get-Item -LiteralPath (Join-Path $root '定时播放.exe')
'编译完成：{0}  （{1:N0} 字节）' -f $f.FullName, $f.Length
