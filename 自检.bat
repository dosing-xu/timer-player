@echo off
chcp 936 >nul 2>nul
setlocal enabledelayedexpansion
title 定时播放 - 运行环境自检
color 0F

set "DIR=%~dp0"
set "EXE=%DIR%定时播放.exe"
set "EXPECT_SIZE=152064"
set "EXPECT_SHA=B6F437DDA8E59557386C0F7CC4015C90F2E2A1201B65D019678DDC0FF83C10C8"
set "FAIL=0"

echo ==================================================
echo    定时播放  运行环境自检
echo ==================================================
echo.

rem ---------- 1. 文件是否存在、大小是否对 ----------
echo [1/5] 检查程序文件
if not exist "%EXE%" (
    echo       [X] 找不到 定时播放.exe
    echo           本 自检.bat 必须和 定时播放.exe 放在同一个文件夹里
    echo           当前查找位置: %EXE%
    set "FAIL=1"
    goto SEC3
)
for %%A in ("%EXE%") do set "SIZE=%%~zA"
echo       文件大小: !SIZE! 字节   ^(标准: %EXPECT_SIZE% 字节^)
if "!SIZE!"=="%EXPECT_SIZE%" (
    echo       [OK] 大小一致
) else (
    echo       [X] 大小不一致 —— 文件在拷贝或传输过程中被截断/改写了
    set "FAIL=1"
)

rem ---------- 2. 校验 SHA256 ----------
echo.
echo [2/5] 校验文件完整性
set "SHA="
for /f "skip=1 delims=" %%H in ('certutil -hashfile "%EXE%" SHA256 2^>nul') do (
    if not defined SHA set "SHA=%%H"
)
if not defined SHA (
    echo       [X] 无法计算校验值，文件读取失败
    set "FAIL=1"
    goto SEC3
)
set "SHA=!SHA: =!"
echo       实际: !SHA!
echo       标准: %EXPECT_SHA%
if /i "!SHA!"=="%EXPECT_SHA%" (
    echo       [OK] 校验通过，文件内容完整
) else (
    echo       [X] 校验不通过 —— 文件内容已损坏，必须重新拷贝
    set "FAIL=1"
)

:SEC3
rem ---------- 3. .NET Framework 4.x ----------
echo.
echo [3/5] 检查 .NET Framework 4.x 运行库
set "NETREL="
for /f "tokens=2,*" %%A in ('reg query "HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" /v Release 2^>nul') do set "NETREL=%%B"
if defined NETREL (
    echo       [OK] 已安装   Release = !NETREL!
) else (
    echo       [X] 未安装 .NET Framework 4.x
    echo           这就是程序打不开的原因，不是文件坏了
    echo           解决：装 .NET Framework 4.8 运行库即可
    echo           https://dotnet.microsoft.com/download/dotnet-framework/net48
    set "FAIL=1"
)

rem ---------- 4. 系统信息 ----------
echo.
echo [4/5] 系统信息
echo       架构: %PROCESSOR_ARCHITECTURE%   ^(AMD64=x64  x86=32位^)
for /f "tokens=2,*" %%A in ('reg query "HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion" /v ProductName 2^>nul ^| findstr /i ProductName') do echo       系统: %%B
for /f "tokens=2,*" %%A in ('reg query "HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion" /v CurrentBuild 2^>nul ^| findstr /i CurrentBuild') do echo       内核版本: %%B
for /f "tokens=2,*" %%A in ('reg query "HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion" /v DisplayVersion 2^>nul ^| findstr /i DisplayVersion') do echo       功能版本: %%B

rem ---------- 5. 网络来源标记 ----------
echo.
echo [5/5] 检查"来自网络"标记
set "ZONE=0"
for /f "delims=" %%Z in ('dir /r "%EXE%" 2^>nul ^| findstr /i "Zone.Identifier"') do set "ZONE=1"
if "!ZONE!"=="1" (
    echo       [!] 带网络来源标记，首次运行可能被 SmartScreen 拦下
    echo           解决：右键 定时播放.exe - 属性 - 勾选"解除锁定" - 确定
) else (
    echo       [OK] 无网络来源标记
)

rem ---------- 结论 ----------
echo.
echo ==================================================
if "%FAIL%"=="1" (
    echo   结论：存在问题，请看上面标 [X] 的项
) else (
    echo   结论：文件完整、运行库齐全，本机可以正常运行
)
echo ==================================================
echo.
echo 提示：如果上面全部 OK 但双击仍打不开，请把
echo       本窗口的全部文字截图发给我。
echo.
pause